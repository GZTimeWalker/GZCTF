using System.Data;
using GZCTF.Repositories.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;

namespace GZCTF.Repositories;

public class UserSearchRepository(
    AppDbContext context,
    IUserMetadataFieldRepository metadataRepository) : RepositoryBase(context), IUserSearchRepository
{
    public async Task<UserSearchResult[]> SearchAsync(string? hint, CancellationToken token = default)
    {
        var trimmedHint = hint?.Trim() ?? string.Empty;

        // NUL bytes cannot be sent to PostgreSQL as text parameters.
        if (trimmedHint.Length == 0 || trimmedHint.Contains('\0'))
            return [];

        var metadataKeys = (await metadataRepository.GetAllAsync(token))
            .Where(pair => pair.Value.Source == UserMetadataFieldSource.Custom)
            .OrderBy(pair => pair.Value.Order)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => pair.Key)
            .ToArray();

        var pattern = $"%{EscapeLike(trimmedHint)}%";

        // One repeatable-read snapshot covers the candidate query and the matches
        // query, so a concurrent profile update cannot make a returned user lose
        // its matches between the two statements.
        await using var transaction =
            await Context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);

        // Materialize Metadata as NULL when the top-level value is not a JSON object:
        // such abnormal data cannot be deserialized into MetadataStore and is ignored
        // by the search predicates as well.
        var userColumns = Context.Model.FindEntityType(typeof(GZCTF.Models.Data.UserInfo))!
            .GetProperties()
            .Select(property => property.Name == nameof(GZCTF.Models.Data.UserInfo.Metadata)
                ? $"CASE WHEN jsonb_typeof(u.\"{property.GetColumnName()}\") = 'object' THEN u.\"{property.GetColumnName()}\" ELSE NULL END AS \"{property.GetColumnName()}\""
                : $"u.\"{property.GetColumnName()}\"")
            .ToArray();
        var userSelectSql = string.Join(", ", userColumns);

        // The trigram index over gzctf_user_search_text only narrows down candidates;
        // the shared predicate below applies the exact matching rules on every field,
        // including hidden custom metadata fields.
        var userSearchSql = $"""
            SELECT {userSelectSql}
            FROM "AspNetUsers" AS u
            WHERE gzctf_user_search_text(u."Id", u."UserName", u."Email", u."PhoneNumber", u."Metadata")
                LIKE lower(@pattern) ESCAPE '\'
              AND (
                  {UserSearchPredicateSql}
              )
            ORDER BY u."Id"
            LIMIT 30
            """;

        var users = await Context.Users
            .FromSqlRaw(userSearchSql,
                new NpgsqlParameter("pattern", NpgsqlDbType.Text) { Value = pattern },
                new NpgsqlParameter("hint", NpgsqlDbType.Text) { Value = trimmedHint },
                new NpgsqlParameter("keys", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = metadataKeys })
            .AsNoTracking()
            .ToArrayAsync(token);

        if (users.Length == 0)
        {
            await transaction.CommitAsync(token);
            return [];
        }

        // Compute matches for all returned users (at most 30) in a single batch query
        // inside the same snapshot, using the same shared SQL predicates as the filter.
        var matchesSql = $$"""
            WITH selected_users AS (
                SELECT u."Id", u."UserName", u."Email", u."PhoneNumber", u."Metadata"
                FROM "AspNetUsers" AS u
                WHERE u."Id" = ANY(@userIds)
            ),
            matched_fields AS (
                SELECT u."Id" AS user_id, 'userName' AS field, u."UserName" AS value,
                       false AS is_metadata, 0 AS sort_order
                FROM selected_users AS u
                WHERE {{UserNameMatchPredicateSql}}
                UNION ALL
                SELECT u."Id", 'email', u."Email", false, 1
                FROM selected_users AS u
                WHERE {{EmailMatchPredicateSql}}
                UNION ALL
                SELECT u."Id", 'phone', u."PhoneNumber", false, 2
                FROM selected_users AS u
                WHERE {{PhoneMatchPredicateSql}}
                UNION ALL
                SELECT u."Id", 'id', u."Id"::text, false, 3
                FROM selected_users AS u
                WHERE {{IdMatchPredicateSql}}
                UNION ALL
                SELECT
                    u."Id" AS user_id,
                    k.key AS field,
                    CASE
                        WHEN jsonb_typeof(m.value) = 'array' THEN (
                            SELECT string_agg(coalesce(a.value, ''), ', ' ORDER BY a.ord)
                            FROM jsonb_array_elements_text(m.value) WITH ORDINALITY AS a(value, ord)
                        )
                        ELSE m.value #>> '{}'
                    END AS value,
                    true AS is_metadata,
                    10 + k.ord AS sort_order
                FROM selected_users AS u
                CROSS JOIN LATERAL unnest(@keys) WITH ORDINALITY AS k(key, ord)
                CROSS JOIN LATERAL jsonb_each({{MetadataObjectSql}}) AS m
                WHERE m.key = k.key
                  AND ({{MetadataValueMatchPredicateSql}})
            )
            SELECT user_id, field, value, is_metadata, sort_order
            FROM matched_fields
            ORDER BY user_id, sort_order
            """;

        Dictionary<Guid, List<UserSearchMatch>> matchesByUser = [];
        var connection = Context.Database.GetDbConnection();
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = matchesSql;
            command.Parameters.Add(new NpgsqlParameter("hint", NpgsqlDbType.Text) { Value = trimmedHint });
            command.Parameters.Add(new NpgsqlParameter("keys", NpgsqlDbType.Array | NpgsqlDbType.Text)
            {
                Value = metadataKeys
            });
            command.Parameters.Add(new NpgsqlParameter("userIds", NpgsqlDbType.Array | NpgsqlDbType.Uuid)
            {
                Value = users.Select(user => user.Id).ToArray()
            });

            using var reader = await command.ExecuteReaderAsync(token);
            while (await reader.ReadAsync(token))
            {
                var userId = reader.GetGuid(0);
                if (!matchesByUser.TryGetValue(userId, out var matches))
                {
                    matches = [];
                    matchesByUser[userId] = matches;
                }

                matches.Add(new UserSearchMatch(
                    reader.GetString(1),
                    reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    reader.GetBoolean(3)));
            }
        }

        await transaction.CommitAsync(token);

        return users.Select(user => new UserSearchResult(
            user,
            matchesByUser.TryGetValue(user.Id, out var matches) ? matches.ToArray() : []
        )).ToArray();
    }

    internal static string EscapeLike(string value) =>
        value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    // Shared SQL predicates for admin user search. Both the candidate query and the
    // matches batch query inline these exact fragments so PostgreSQL lower()/strpos()
    // semantics cannot drift between returning a user and explaining the match.
    private const string UserNameMatchPredicateSql =
        """strpos(lower(coalesce(u."UserName", '')), lower(@hint)) > 0""";

    private const string EmailMatchPredicateSql =
        """strpos(lower(coalesce(u."Email", '')), lower(@hint)) > 0""";

    private const string PhoneMatchPredicateSql =
        """strpos(lower(coalesce(u."PhoneNumber", '')), lower(@hint)) > 0""";

    private const string IdMatchPredicateSql =
        """strpos(lower(u."Id"::text), lower(@hint)) > 0""";

    // Non-object top-level Metadata values (JSON null/array/scalar) are treated as
    // empty objects so jsonb_each never throws on abnormal data. Literal braces are
    // avoided in these shared fragments because EF's FromSqlRaw treats the SQL as a
    // composite format string: jsonb_build_object() and array[]::text[] behave like
    // '{}'::jsonb and #>> '{}' respectively.
    private const string MetadataObjectSql = """
        CASE jsonb_typeof(u."Metadata")
            WHEN 'object' THEN u."Metadata"
            ELSE jsonb_build_object()
        END
        """;

    private const string MetadataValueMatchPredicateSql = """
        (
            jsonb_typeof(m.value) = 'array'
            AND EXISTS (
                SELECT 1
                FROM jsonb_array_elements_text(m.value) AS e(value)
                WHERE strpos(lower(e.value), lower(@hint)) > 0
            )
        )
        OR (
            jsonb_typeof(m.value) <> 'array'
            AND strpos(lower(m.value #>> array[]::text[]), lower(@hint)) > 0
        )
        """;

    private const string MetadataMatchPredicateSql = $"""
        EXISTS (
            SELECT 1
            FROM jsonb_each({MetadataObjectSql}) AS m
            WHERE m.key = ANY(@keys)
              AND ({MetadataValueMatchPredicateSql})
        )
        """;

    private const string UserSearchPredicateSql = $"""
        ({UserNameMatchPredicateSql})
        OR ({EmailMatchPredicateSql})
        OR ({PhoneMatchPredicateSql})
        OR ({IdMatchPredicateSql})
        OR {MetadataMatchPredicateSql}
        """;
}
