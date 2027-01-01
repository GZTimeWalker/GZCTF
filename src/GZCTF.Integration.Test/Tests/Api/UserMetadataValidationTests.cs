using System.Net;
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

[Collection(nameof(IntegrationTestCollection))]
public class UserMetadataValidationTests(GZCTFApplicationFactory factory)
{
    private const string Password = "P@ssw0rd!";

    private static string NewKey(string prefix) => $"{prefix}_{Guid.NewGuid():N}";

    private static JsonDocument Doc(object? value) => JsonSerializer.SerializeToDocument(value);

    private static SortedDictionary<string, JsonDocument?> ToMetadata(
        params (string Key, JsonDocument? Value)[] entries)
    {
        var metadata = new SortedDictionary<string, JsonDocument?>();
        foreach (var (key, value) in entries)
            metadata[key] = value;
        return metadata;
    }

    private static string? GetString(SortedDictionary<string, JsonDocument?> metadata, string key) =>
        metadata.TryGetValue(key, out var value) ? value?.RootElement.GetString() : null;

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

    private async Task<TestDataSeeder.SeededUser> CreateUserAsync(CancellationToken ct, Role role = Role.User)
    {
        var userName = TestDataSeeder.RandomName();
        return await TestDataSeeder.CreateUserAsync(factory.Services, userName, Password,
            $"{userName}@example.com", role: role, token: ct);
    }

    private static async Task LoginAsync(HttpClient client, string userName, CancellationToken ct)
    {
        var response = await client.PostAsJsonAsync("/api/Account/LogIn",
            new LoginModel { UserName = userName, Password = Password }, ct);
        response.EnsureSuccessStatusCode();
    }

    private static Task<HttpResponseMessage> UpdateProfileAsync(HttpClient client, CancellationToken ct,
        params (string Key, JsonDocument? Value)[] entries) =>
        client.PutAsJsonAsync("/api/Account/Update",
            new ProfileUpdateModel { Metadata = ToMetadata(entries) }, ct);

    private static Task<HttpResponseMessage> AdminUpdateMetadataAsync(HttpClient adminClient, Guid userId,
        CancellationToken ct, params (string Key, JsonDocument? Value)[] entries) =>
        adminClient.PutAsJsonAsync($"/api/admin/users/{userId}",
            new AdminUserInfoModel { Metadata = ToMetadata(entries) }, ct);

    private static async Task<SortedDictionary<string, JsonDocument?>> GetProfileMetadataAsync(HttpClient client,
        CancellationToken ct)
    {
        var response = await client.GetAsync("/api/Account/Profile", ct);
        response.EnsureSuccessStatusCode();
        var profile = await response.Content.ReadFromJsonAsync<ProfileUserInfoModel>(ct);
        return profile?.Metadata ?? [];
    }

    private async Task<SortedDictionary<string, JsonDocument?>> GetUserMetadataFromDbAsync(Guid userId,
        CancellationToken ct)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId, ct);
        return user.Metadata ?? [];
    }

    [Fact]
    public async Task ProfileUpdate_ValidatesTextFields()
    {
        var ct = TestContext.Current.CancellationToken;
        var textKey = NewKey("txt");
        var requiredKey = NewKey("req");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = textKey,
                DisplayName = "Text Field",
                Type = UserMetadataFieldType.Text,
                MaxLength = 4,
                Pattern = "^[a-z]+$",
                Order = 50
            },
            new UserMetadataField
            {
                Key = requiredKey,
                DisplayName = "Required Field",
                Type = UserMetadataFieldType.Text,
                Required = true,
                Order = 51
            });

        try
        {
            var user = await CreateUserAsync(ct);
            using var client = factory.CreateClient();
            await LoginAsync(client, user.UserName, ct);

            (await client.PutAsJsonAsync("/api/Account/Update", new ProfileUpdateModel(), ct))
                .EnsureSuccessStatusCode();

            (await UpdateProfileAsync(client, ct,
                    (textKey, (JsonDocument?)null),
                    (requiredKey, Doc("ok"))))
                .EnsureSuccessStatusCode();

            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (textKey, Doc(123)))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (textKey, Doc("abcde")))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (textKey, Doc("ABC")))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (requiredKey, Doc("")))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (requiredKey, (JsonDocument?)null))).StatusCode);

            (await UpdateProfileAsync(client, ct, (textKey, Doc("abcd")), (requiredKey, Doc("ok"))))
                .EnsureSuccessStatusCode();

            var metadata = await GetProfileMetadataAsync(client, ct);
            Assert.Equal("abcd", GetString(metadata, textKey));
            Assert.Equal("ok", GetString(metadata, requiredKey));
        }
        finally
        {
            await DeleteFieldsAsync(ct, textKey, requiredKey);
        }
    }

    [Fact]
    public async Task ProfileUpdate_ValidatesStructuredFields()
    {
        var ct = TestContext.Current.CancellationToken;
        var numKey = NewKey("num");
        var flagKey = NewKey("flag");
        var selKey = NewKey("sel");
        var multiKey = NewKey("multi");
        var dateKey = NewKey("date");
        var dateTimeKey = NewKey("dt");
        var freeNumKey = NewKey("fnum");
        var freeSelKey = NewKey("fsel");
        var freeMultiKey = NewKey("fmulti");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = numKey,
                DisplayName = "Number Field",
                Type = UserMetadataFieldType.Number,
                MinValue = 1,
                MaxValue = 10,
                Order = 50
            },
            new UserMetadataField
            {
                Key = flagKey,
                DisplayName = "Boolean Field",
                Type = UserMetadataFieldType.Boolean,
                Order = 51
            },
            new UserMetadataField
            {
                Key = selKey,
                DisplayName = "Select Field",
                Type = UserMetadataFieldType.Select,
                Options = ["A", "B"],
                Order = 52
            },
            new UserMetadataField
            {
                Key = multiKey,
                DisplayName = "Multi Select Field",
                Type = UserMetadataFieldType.MultiSelect,
                Options = ["X", "Y"],
                Order = 53
            },
            new UserMetadataField
            {
                Key = dateKey,
                DisplayName = "Date Field",
                Type = UserMetadataFieldType.Date,
                Order = 54
            },
            new UserMetadataField
            {
                Key = dateTimeKey,
                DisplayName = "DateTime Field",
                Type = UserMetadataFieldType.DateTime,
                Order = 55
            },
            new UserMetadataField
            {
                Key = freeNumKey,
                DisplayName = "Unbounded Number",
                Type = UserMetadataFieldType.Number,
                Order = 56
            },
            new UserMetadataField
            {
                Key = freeSelKey,
                DisplayName = "Free Select",
                Type = UserMetadataFieldType.Select,
                Order = 57
            },
            new UserMetadataField
            {
                Key = freeMultiKey,
                DisplayName = "Free Multi Select",
                Type = UserMetadataFieldType.MultiSelect,
                Order = 58
            });

        try
        {
            var user = await CreateUserAsync(ct);
            using var client = factory.CreateClient();
            await LoginAsync(client, user.UserName, ct);

            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (numKey, Doc("not-a-number")))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (numKey, Doc(0)))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (numKey, Doc(11)))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (flagKey, Doc("yes")))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (selKey, Doc(1)))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (selKey, Doc("C")))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (multiKey, Doc("X")))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (multiKey, Doc(new[] { 1 })))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (multiKey, Doc(new[] { "Z" })))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (dateKey, Doc("2024-01-01")))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (dateKey, Doc(1.5)))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await UpdateProfileAsync(client, ct, (dateTimeKey, Doc("2024-01-01T00:00:00Z")))).StatusCode);

            (await UpdateProfileAsync(client, ct,
                    (numKey, Doc(5)),
                    (flagKey, Doc(true)),
                    (selKey, Doc("A")),
                    (multiKey, Doc(new[] { "X", "Y" })),
                    (dateKey, Doc(1704067200000L)),
                    (dateTimeKey, Doc(1704067200000L)),
                    (freeNumKey, Doc(42)),
                    (freeSelKey, Doc("anything")),
                    (freeMultiKey, Doc(new[] { "one" }))))
                .EnsureSuccessStatusCode();

            var metadata = await GetProfileMetadataAsync(client, ct);
            Assert.Equal(5, metadata[numKey]?.RootElement.GetInt32());
            Assert.True(metadata[flagKey]?.RootElement.GetBoolean());
            Assert.Equal("A", GetString(metadata, selKey));
            Assert.True(metadata.TryGetValue(multiKey, out var multiDocument));
            Assert.NotNull(multiDocument);
            var multiValues = multiDocument.RootElement.EnumerateArray().Select(item => item.GetString()).ToArray();
            Assert.Equal(["X", "Y"], multiValues);
            Assert.Equal(1704067200000L, metadata[dateKey]?.RootElement.GetInt64());
            Assert.Equal(1704067200000L, metadata[dateTimeKey]?.RootElement.GetInt64());
            Assert.Equal(42, metadata[freeNumKey]?.RootElement.GetInt32());
            Assert.Equal("anything", GetString(metadata, freeSelKey));
            Assert.Equal(["one"],
                metadata[freeMultiKey]!.RootElement.EnumerateArray().Select(item => item.GetString()).ToArray());
        }
        finally
        {
            await DeleteFieldsAsync(ct, numKey, flagKey, selKey, multiKey, dateKey, dateTimeKey,
                freeNumKey, freeSelKey, freeMultiKey);
        }
    }

    [Fact]
    public async Task ProfileUpdate_PreservesLockedFieldAndIgnoresUnknownKey()
    {
        var ct = TestContext.Current.CancellationToken;
        var lockedKey = NewKey("lock");
        var openKey = NewKey("open");
        var unknownKey = NewKey("unknown");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = lockedKey,
                DisplayName = "Locked Field",
                Type = UserMetadataFieldType.Text,
                Locked = true,
                Order = 50
            },
            new UserMetadataField
            {
                Key = openKey,
                DisplayName = "Open Field",
                Type = UserMetadataFieldType.Text,
                Order = 51
            });

        try
        {
            var user = await CreateUserAsync(ct);

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var entity = await db.Users.SingleAsync(u => u.Id == user.Id, ct);
                entity.Metadata = new SortedDictionary<string, JsonDocument?>
                {
                    [lockedKey] = Doc("locked-value"),
                    [openKey] = Doc("initial"),
                    [unknownKey] = Doc("stale")
                };
                await db.SaveChangesAsync(ct);
            }

            using var client = factory.CreateClient();
            await LoginAsync(client, user.UserName, ct);

            var response = await UpdateProfileAsync(client, ct,
                (lockedKey, Doc("changed")),
                (openKey, Doc("updated")),
                (unknownKey, Doc("ignored")));
            response.EnsureSuccessStatusCode();

            var metadata = await GetProfileMetadataAsync(client, ct);
            Assert.Equal("locked-value", GetString(metadata, lockedKey));
            Assert.Equal("updated", GetString(metadata, openKey));
            Assert.False(metadata.ContainsKey(unknownKey));
        }
        finally
        {
            await DeleteFieldsAsync(ct, lockedKey, openKey);
        }
    }

    [Fact]
    public async Task AdminUpdateUser_ValidatesPreservesAndSkipsUnknownMetadata()
    {
        var ct = TestContext.Current.CancellationToken;
        var textKey = NewKey("atext");
        var bioKey = NewKey("abio");
        var lockedKey = NewKey("alock");
        var unknownKey = NewKey("aunk");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = textKey,
                DisplayName = "Admin Text",
                Type = UserMetadataFieldType.Text,
                Required = true,
                MaxLength = 20,
                Order = 50
            },
            new UserMetadataField
            {
                Key = bioKey,
                DisplayName = "Admin Bio",
                Type = UserMetadataFieldType.Text,
                Order = 51
            },
            new UserMetadataField
            {
                Key = lockedKey,
                DisplayName = "Admin Locked",
                Type = UserMetadataFieldType.Text,
                Locked = true,
                Order = 52
            });

        try
        {
            var admin = await CreateUserAsync(ct, Role.Admin);
            using var adminClient = factory.CreateClient();
            await LoginAsync(adminClient, admin.UserName, ct);

            var target = await CreateUserAsync(ct);

            var accountOnlyResponse = await adminClient.PutAsJsonAsync($"/api/admin/users/{target.Id}",
                new AdminUserInfoModel { EmailConfirmed = true }, ct);
            accountOnlyResponse.EnsureSuccessStatusCode();

            var invalidResponse = await AdminUpdateMetadataAsync(adminClient, target.Id, ct,
                (textKey, Doc("")));
            Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

            var validResponse = await AdminUpdateMetadataAsync(adminClient, target.Id, ct,
                (textKey, Doc("hello")),
                (bioKey, Doc("bio")),
                (lockedKey, Doc("locked")));
            validResponse.EnsureSuccessStatusCode();

            var metadata = await GetUserMetadataFromDbAsync(target.Id, ct);
            Assert.Equal("hello", GetString(metadata, textKey));
            Assert.Equal("bio", GetString(metadata, bioKey));
            Assert.Equal("locked", GetString(metadata, lockedKey));

            var partialResponse = await AdminUpdateMetadataAsync(adminClient, target.Id, ct,
                (bioKey, Doc("new-bio")));
            partialResponse.EnsureSuccessStatusCode();

            metadata = await GetUserMetadataFromDbAsync(target.Id, ct);
            Assert.Equal("hello", GetString(metadata, textKey));
            Assert.Equal("new-bio", GetString(metadata, bioKey));
            Assert.Equal("locked", GetString(metadata, lockedKey));

            var unknownResponse = await AdminUpdateMetadataAsync(adminClient, target.Id, ct,
                (unknownKey, Doc("ignored")));
            unknownResponse.EnsureSuccessStatusCode();

            metadata = await GetUserMetadataFromDbAsync(target.Id, ct);
            Assert.False(metadata.ContainsKey(unknownKey));
            Assert.Equal("hello", GetString(metadata, textKey));
            Assert.Equal("new-bio", GetString(metadata, bioKey));
            Assert.Equal("locked", GetString(metadata, lockedKey));

            var tooLongResponse = await AdminUpdateMetadataAsync(adminClient, target.Id, ct,
                (textKey, Doc(new string('x', 21))));
            Assert.Equal(HttpStatusCode.BadRequest, tooLongResponse.StatusCode);

            metadata = await GetUserMetadataFromDbAsync(target.Id, ct);
            Assert.Equal("hello", GetString(metadata, textKey));
        }
        finally
        {
            await DeleteFieldsAsync(ct, textKey, bioKey, lockedKey);
        }
    }

    [Fact]
    public async Task ProfileUpdate_OmittingRequiredField_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var requiredKey = NewKey("req");
        var optionalKey = NewKey("opt");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = requiredKey,
                DisplayName = "Required Field",
                Type = UserMetadataFieldType.Text,
                Required = true,
                Order = 50
            },
            new UserMetadataField
            {
                Key = optionalKey,
                DisplayName = "Optional Field",
                Type = UserMetadataFieldType.Text,
                Order = 51
            });

        try
        {
            var user = await CreateUserAsync(ct);
            using var client = factory.CreateClient();
            await LoginAsync(client, user.UserName, ct);

            var missingResponse = await UpdateProfileAsync(client, ct, (optionalKey, Doc("value")));
            Assert.Equal(HttpStatusCode.BadRequest, missingResponse.StatusCode);

            var metadata = await GetUserMetadataFromDbAsync(user.Id, ct);
            Assert.False(metadata.ContainsKey(optionalKey));
            Assert.False(metadata.ContainsKey(requiredKey));

            (await UpdateProfileAsync(client, ct,
                    (requiredKey, Doc("filled")),
                    (optionalKey, Doc("value"))))
                .EnsureSuccessStatusCode();

            metadata = await GetUserMetadataFromDbAsync(user.Id, ct);
            Assert.Equal("filled", GetString(metadata, requiredKey));
            Assert.Equal("value", GetString(metadata, optionalKey));
        }
        finally
        {
            await DeleteFieldsAsync(ct, requiredKey, optionalKey);
        }
    }

    [Fact]
    public async Task ProfileUpdate_LockedRequiredFieldOmitted_IsAllowed()
    {
        var ct = TestContext.Current.CancellationToken;
        var lockedKey = NewKey("lreq");
        var openKey = NewKey("open");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = lockedKey,
                DisplayName = "Locked Required Field",
                Type = UserMetadataFieldType.Text,
                Required = true,
                Locked = true,
                Order = 50
            },
            new UserMetadataField
            {
                Key = openKey,
                DisplayName = "Open Field",
                Type = UserMetadataFieldType.Text,
                Order = 51
            });

        try
        {
            var user = await CreateUserAsync(ct);
            using var client = factory.CreateClient();
            await LoginAsync(client, user.UserName, ct);

            (await UpdateProfileAsync(client, ct, (openKey, Doc("updated")))).EnsureSuccessStatusCode();

            var metadata = await GetUserMetadataFromDbAsync(user.Id, ct);
            Assert.Equal("updated", GetString(metadata, openKey));
            Assert.False(metadata.ContainsKey(lockedKey));
        }
        finally
        {
            await DeleteFieldsAsync(ct, lockedKey, openKey);
        }
    }

    [Fact]
    public async Task ProfileUpdate_RequiredMultiSelectEmptyArray_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var multiKey = NewKey("multi");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = multiKey,
                DisplayName = "Required Multi Select",
                Type = UserMetadataFieldType.MultiSelect,
                Required = true,
                Options = ["A", "B"],
                Order = 50
            });

        try
        {
            var user = await CreateUserAsync(ct);
            using var client = factory.CreateClient();
            await LoginAsync(client, user.UserName, ct);

            var emptyResponse = await UpdateProfileAsync(client, ct, (multiKey, Doc(Array.Empty<string>())));
            Assert.Equal(HttpStatusCode.BadRequest, emptyResponse.StatusCode);

            (await UpdateProfileAsync(client, ct, (multiKey, Doc(new[] { "A" })))).EnsureSuccessStatusCode();

            var metadata = await GetProfileMetadataAsync(client, ct);
            Assert.NotNull(metadata[multiKey]);
            Assert.Equal(["A"],
                metadata[multiKey]!.RootElement.EnumerateArray().Select(item => item.GetString()).ToArray());
        }
        finally
        {
            await DeleteFieldsAsync(ct, multiKey);
        }
    }

    [Fact]
    public async Task ProfileUpdate_PathologicalPatternTimeout_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var key = NewKey("slow");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = key,
                DisplayName = "Timeout Field",
                Type = UserMetadataFieldType.Text,
                Pattern = "^(a+)+$",
                Order = 50
            });

        try
        {
            var user = await CreateUserAsync(ct);
            using var client = factory.CreateClient();
            await LoginAsync(client, user.UserName, ct);

            var timeoutResponse = await UpdateProfileAsync(client, ct,
                (key, Doc(new string('a', 40) + "!")));
            Assert.Equal(HttpStatusCode.BadRequest, timeoutResponse.StatusCode);

            (await UpdateProfileAsync(client, ct, (key, Doc("aaa")))).EnsureSuccessStatusCode();
        }
        finally
        {
            await DeleteFieldsAsync(ct, key);
        }
    }

    [Fact]
    public async Task ProfileUpdate_DateFieldRequiresUtcMidnight()
    {
        var ct = TestContext.Current.CancellationToken;
        var dateKey = NewKey("date");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = dateKey,
                DisplayName = "Date Field",
                Type = UserMetadataFieldType.Date,
                Order = 50
            });

        try
        {
            var user = await CreateUserAsync(ct);
            using var client = factory.CreateClient();
            await LoginAsync(client, user.UserName, ct);

            var invalidResponse = await UpdateProfileAsync(client, ct, (dateKey, Doc(1767283200000L)));
            Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

            var metadata = await GetUserMetadataFromDbAsync(user.Id, ct);
            Assert.False(metadata.ContainsKey(dateKey));

            (await UpdateProfileAsync(client, ct, (dateKey, Doc(1704067200000L)))).EnsureSuccessStatusCode();

            metadata = await GetUserMetadataFromDbAsync(user.Id, ct);
            Assert.Equal(1704067200000L, metadata[dateKey]?.RootElement.GetInt64());
        }
        finally
        {
            await DeleteFieldsAsync(ct, dateKey);
        }
    }

    [Fact]
    public async Task AdminUpdateUser_DateFieldRequiresUtcMidnight()
    {
        var ct = TestContext.Current.CancellationToken;
        var dateKey = NewKey("adate");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = dateKey,
                DisplayName = "Admin Date Field",
                Type = UserMetadataFieldType.Date,
                Order = 50
            });

        try
        {
            var admin = await CreateUserAsync(ct, Role.Admin);
            using var adminClient = factory.CreateClient();
            await LoginAsync(adminClient, admin.UserName, ct);

            var target = await CreateUserAsync(ct);

            (await AdminUpdateMetadataAsync(adminClient, target.Id, ct,
                    (dateKey, Doc(1704067200000L))))
                .EnsureSuccessStatusCode();

            var invalidResponse = await AdminUpdateMetadataAsync(adminClient, target.Id, ct,
                (dateKey, Doc(1767283200000L)));
            Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

            var metadata = await GetUserMetadataFromDbAsync(target.Id, ct);
            Assert.Equal(1704067200000L, metadata[dateKey]?.RootElement.GetInt64());
        }
        finally
        {
            await DeleteFieldsAsync(ct, dateKey);
        }
    }

    [Fact]
    public async Task BatchImport_NonMidnightDate_ReturnsBadRequestAndCreatesNoUsers()
    {
        var ct = TestContext.Current.CancellationToken;
        var dateKey = NewKey("bdate");

        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = dateKey,
                DisplayName = "Batch Date Field",
                Type = UserMetadataFieldType.Date,
                Order = 50
            });

        try
        {
            var admin = await CreateUserAsync(ct, Role.Admin);
            using var adminClient = factory.CreateClient();
            await LoginAsync(adminClient, admin.UserName, ct);

            var validName = $"bdv{Guid.NewGuid():N}"[..20];
            var invalidName = $"bdi{Guid.NewGuid():N}"[..20];
            var models = new[]
            {
                new UserCreateModel
                {
                    UserName = validName,
                    Password = Password,
                    Email = $"{validName}@example.com",
                    Metadata = ToMetadata((dateKey, Doc(1704067200000L)))
                },
                new UserCreateModel
                {
                    UserName = invalidName,
                    Password = Password,
                    Email = $"{invalidName}@example.com",
                    Metadata = ToMetadata((dateKey, Doc(1767283200000L)))
                }
            };

            var response = await adminClient.PostAsJsonAsync("/api/admin/users", models, ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.Users.AnyAsync(
                user => user.UserName == validName || user.UserName == invalidName, ct));
        }
        finally
        {
            await DeleteFieldsAsync(ct, dateKey);
        }
    }
}
