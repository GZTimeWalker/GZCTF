using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using GZCTF.Integration.Test.Base;
using GZCTF.Models;
using GZCTF.Models.Data;
using GZCTF.Models.Request.Account;
using GZCTF.Models.Request.Admin;
using GZCTF.Repositories.Interface;
using GZCTF.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GZCTF.Integration.Test.Tests.Api;

/// <summary>
/// Integration tests for admin user search over account fields and custom metadata
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class UserSearchTests(GZCTFApplicationFactory factory)
{
    private const string Password = "P@ssw0rd!";
    private const string AdminPassword = "Admin@Pass123";

    private static readonly JsonSerializerOptions SearchJsonOptions = CreateSearchJsonOptions();

    private static string NewKey(string prefix) => $"{prefix}_{Guid.NewGuid():N}";

    private static JsonDocument Doc(object? value) => JsonSerializer.SerializeToDocument(value);

    private static JsonSerializerOptions CreateSearchJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new DateTimeOffsetJsonConverter());
        options.Converters.Add(new IPAddressJsonConverter());
        return options;
    }

    private sealed class SearchResponse
    {
        public UserSearchResultModel[] Data { get; set; } = [];
        public int Length { get; set; }
        public int Total { get; set; }
    }

    private async Task<HttpClient> CreateAdminClientAsync(CancellationToken ct)
    {
        var admin = await TestDataSeeder.CreateUserAsync(factory.Services, TestDataSeeder.RandomName(),
            AdminPassword, role: Role.Admin, token: ct);
        var client = factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync("/api/Account/LogIn",
            new LoginModel { UserName = admin.UserName, Password = AdminPassword }, ct);
        loginResponse.EnsureSuccessStatusCode();
        return client;
    }

    private async Task CreateFieldsAsync(CancellationToken ct, params UserMetadataField[] fields)
    {
        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IUserMetadataFieldRepository>();
        foreach (var field in fields)
            await repository.CreateAsync(field, ct);
    }

    private async Task DeleteFieldsAsync(CancellationToken ct, params string[] keys)
    {
        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IUserMetadataFieldRepository>();
        foreach (var key in keys)
            await repository.DeleteAsync(key, ct);
    }

    private async Task SetUserMetadataAsync(Guid userId, SortedDictionary<string, JsonDocument?> metadata,
        string? phone, CancellationToken ct)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
        user.Metadata = metadata;
        if (phone is not null)
            user.PhoneNumber = phone;
        await db.SaveChangesAsync(ct);
    }

    private static async Task<SearchResponse> SearchAsync(HttpClient adminClient, string? hint,
        CancellationToken ct)
    {
        var url = hint is null
            ? "/api/admin/users/search"
            : $"/api/admin/users/search?hint={Uri.EscapeDataString(hint)}";
        var response = await adminClient.PostAsync(url, null, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SearchResponse>(SearchJsonOptions, ct) ?? new SearchResponse();
    }

    [Fact]
    public async Task Search_MatchesBasicAndMetadataFields()
    {
        var ct = TestContext.Current.CancellationToken;
        using var adminClient = await CreateAdminClientAsync(ct);

        var tag = Guid.NewGuid().ToString("N")[..8];
        var textKey = NewKey("stxt");
        var hiddenKey = NewKey("shid");
        var skillsKey = NewKey("sskl");
        var numKey = NewKey("snum");
        var flagKey = NewKey("sflg");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = textKey,
                DisplayName = "Search Text",
                Type = UserMetadataFieldType.Text,
                Locked = true,
                Order = 70
            },
            new UserMetadataField
            {
                Key = hiddenKey,
                DisplayName = "Search Hidden",
                Type = UserMetadataFieldType.Text,
                Hidden = true,
                Order = 71
            },
            new UserMetadataField
            {
                Key = skillsKey,
                DisplayName = "Search Skills",
                Type = UserMetadataFieldType.MultiSelect,
                Options = [$"alpha-{tag}", $"beta-{tag}"],
                Order = 72
            },
            new UserMetadataField
            {
                Key = numKey,
                DisplayName = "Search Number",
                Type = UserMetadataFieldType.Number,
                Order = 73
            },
            new UserMetadataField
            {
                Key = flagKey,
                DisplayName = "Search Flag",
                Type = UserMetadataFieldType.Boolean,
                Order = 74
            });

        try
        {
            var actualUserName = $"u{tag}";
            var email = $"m{tag}@example.com";
            var user = await TestDataSeeder.CreateUserAsync(factory.Services, actualUserName, Password,
                email, token: ct);

            var numberValue = 900000000 + Random.Shared.Next(0, 99999999);
            var numberText = numberValue.ToString(CultureInfo.InvariantCulture);
            var phone = $"139{Random.Shared.Next(10000000, 99999999)}";

            await SetUserMetadataAsync(user.Id, new SortedDictionary<string, JsonDocument?>
            {
                [textKey] = Doc($"value {tag}"),
                [hiddenKey] = Doc($"hidden {tag}"),
                [skillsKey] = Doc(new[] { $"alpha-{tag}", $"beta-{tag}" }),
                [numKey] = Doc(numberValue),
                [flagKey] = Doc(true)
            }, phone, ct);

            // Metadata values, hidden fields, locked fields and account fields all
            // match in one search, with deterministic match ordering.
            var byTag = await SearchAsync(adminClient, tag, ct);
            Assert.Equal(1, byTag.Length);
            Assert.Equal(1, byTag.Total);
            var item = Assert.Single(byTag.Data);
            Assert.Equal(user.Id, item.User.Id);
            Assert.Equal(actualUserName, item.User.UserName);
            Assert.Equal(
                ["userName", "email", textKey, hiddenKey, skillsKey],
                item.Matches.Select(match => match.Field).ToArray());
            Assert.False(item.Matches[0].IsMetadata);
            Assert.Equal(actualUserName, item.Matches[0].Value);
            Assert.False(item.Matches[1].IsMetadata);
            Assert.Equal(email, item.Matches[1].Value);
            Assert.True(item.Matches[2].IsMetadata);
            Assert.Equal($"value {tag}", item.Matches[2].Value);
            Assert.True(item.Matches[3].IsMetadata);
            Assert.Equal($"hidden {tag}", item.Matches[3].Value);
            Assert.True(item.Matches[4].IsMetadata);
            Assert.Equal($"alpha-{tag}, beta-{tag}", item.Matches[4].Value);

            // Numeric, boolean, phone and ID fields are searchable too.
            var byNumber = await SearchAsync(adminClient, numberText, ct);
            var numberItem = Assert.Single(byNumber.Data, result => result.User.Id == user.Id);
            Assert.Contains(numberItem.Matches,
                match => match.Field == numKey && match.IsMetadata && match.Value == numberText);

            var byFlag = await SearchAsync(adminClient, "true", ct);
            var flagItem = Assert.Single(byFlag.Data, result => result.User.Id == user.Id);
            Assert.Contains(flagItem.Matches,
                match => match.Field == flagKey && match.IsMetadata && match.Value == "true");

            var byPhone = await SearchAsync(adminClient, phone, ct);
            var phoneItem = Assert.Single(byPhone.Data, result => result.User.Id == user.Id);
            Assert.Contains(phoneItem.Matches,
                match => match.Field == "phone" && !match.IsMetadata && match.Value == phone);

            var idText = user.Id.ToString();
            var byId = await SearchAsync(adminClient, idText, ct);
            var idItem = Assert.Single(byId.Data, result => result.User.Id == user.Id);
            Assert.Contains(idItem.Matches,
                match => match.Field == "id" && !match.IsMetadata && match.Value == idText);

            // Empty hints return an empty result, and non-matching hints take the
            // early-return path of the repository.
            foreach (var hint in new string?[] { null, "", "   " })
            {
                var empty = await SearchAsync(adminClient, hint, ct);
                Assert.Empty(empty.Data);
                Assert.Equal(0, empty.Length);
                Assert.Equal(0, empty.Total);
            }

            var noMatch = await SearchAsync(adminClient, $"no-such-{Guid.NewGuid():N}", ct);
            Assert.Empty(noMatch.Data);
        }
        finally
        {
            await DeleteFieldsAsync(ct, textKey, hiddenKey, skillsKey, numKey, flagKey);
        }
    }

    [Fact]
    public async Task Search_AbnormalNonObjectMetadata_DoesNotBreakSearch()
    {
        var ct = TestContext.Current.CancellationToken;
        using var adminClient = await CreateAdminClientAsync(ct);

        var userName = $"bad{Guid.NewGuid().ToString("N")[..8]}";
        var user = await TestDataSeeder.CreateUserAsync(factory.Services, userName, Password,
            $"{userName}@example.com", token: ct);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlAsync(
                $"UPDATE \"AspNetUsers\" SET \"Metadata\" = '[]'::jsonb WHERE \"Id\" = {user.Id}", ct);
        }

        var result = await SearchAsync(adminClient, userName, ct);
        var item = Assert.Single(result.Data, entry => entry.User.Id == user.Id);
        Assert.Null(item.User.Metadata);
        Assert.Contains(item.Matches, match => match.Field == "userName" && !match.IsMetadata);
    }

    [Fact]
    public async Task Search_LimitsToThirtyResults_AndBatchCreateStoresMetadata()
    {
        var ct = TestContext.Current.CancellationToken;
        using var adminClient = await CreateAdminClientAsync(ct);

        var key = NewKey("batch");
        await CreateFieldsAsync(ct, new UserMetadataField
        {
            Key = key,
            DisplayName = "Batch Field",
            Type = UserMetadataFieldType.Text,
            Order = 80
        });

        try
        {
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var token = $"batch-{suffix}";
            var models = Enumerable.Range(0, 31).Select(index => new UserCreateModel
            {
                UserName = $"b{suffix}{index:D2}",
                Password = Password,
                Email = $"b{suffix}{index:D2}@example.com",
                Metadata = new SortedDictionary<string, JsonDocument?>
                {
                    [key] = Doc(token)
                }
            }).ToArray();

            var createResponse = await adminClient.PostAsJsonAsync("/api/admin/users", models, ct);
            createResponse.EnsureSuccessStatusCode();

            var result = await SearchAsync(adminClient, token, ct);
            Assert.Equal(30, result.Data.Length);
            Assert.Equal(30, result.Length);
            Assert.Equal(30, result.Total);
            Assert.All(result.Data, entry => Assert.Contains(entry.Matches,
                match => match.Field == key && match.IsMetadata && match.Value == token));
        }
        finally
        {
            await DeleteFieldsAsync(ct, key);
        }
    }
}
