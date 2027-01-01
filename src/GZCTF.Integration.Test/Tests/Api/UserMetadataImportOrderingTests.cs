using System.Collections.Generic;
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

/// <summary>
/// Tests for metadata validation ordering and batch import metadata merging.
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class UserMetadataImportOrderingTests(GZCTFApplicationFactory factory)
{
    private const string Password = "P@ssw0rd!";

    private static string NewKey(string prefix) => $"{prefix}_{Guid.NewGuid():N}";

    private static string NewName(string prefix) => $"{prefix}{Guid.NewGuid():N}"[..20];

    private static string NewEmail(string userName) => $"{userName}@example.com";

    private static JsonDocument Doc(object? value) => JsonSerializer.SerializeToDocument(value);

    private static SortedDictionary<string, JsonDocument?> ToMetadata(
        params (string Key, JsonDocument? Value)[] entries)
    {
        var metadata = new SortedDictionary<string, JsonDocument?>();
        foreach (var (key, value) in entries)
            metadata[key] = value;
        return metadata;
    }

    private static string? GetString(SortedDictionary<string, JsonDocument?>? metadata, string key) =>
        metadata is not null && metadata.TryGetValue(key, out var value) &&
        value is not null && value.RootElement.ValueKind != JsonValueKind.Null
            ? value.RootElement.GetString()
            : null;

    private static bool IsNullOrJsonNull(JsonDocument? value) =>
        value is null || value.RootElement.ValueKind == JsonValueKind.Null;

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
            NewEmail(userName), role: role, token: ct);
    }

    private async Task<TestDataSeeder.SeededUser> CreateAdminAsync(CancellationToken ct) =>
        await CreateUserAsync(ct, Role.Admin);

    private static async Task LoginAsync(HttpClient client, string userName, CancellationToken ct)
    {
        var response = await client.PostAsJsonAsync("/api/Account/LogIn",
            new LoginModel { UserName = userName, Password = Password }, ct);
        response.EnsureSuccessStatusCode();
    }

    private async Task<UserInfo> GetUserFromDbAsync(Guid userId, CancellationToken ct)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId, ct);
    }

    private async Task SetUserMetadataAsync(Guid userId, SortedDictionary<string, JsonDocument?> metadata,
        CancellationToken ct)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entity = await db.Users.SingleAsync(u => u.Id == userId, ct);
        entity.Metadata = metadata;
        await db.SaveChangesAsync(ct);
    }

    private async Task<SortedDictionary<string, JsonDocument?>> GetUserMetadataFromDbAsync(Guid userId,
        CancellationToken ct)
    {
        var user = await GetUserFromDbAsync(userId, ct);
        return user.Metadata ?? [];
    }

    [Fact]
    public async Task AccountUpdate_InvalidMetadata_DoesNotPersistUserNameOrMetadata()
    {
        var ct = TestContext.Current.CancellationToken;
        var key = NewKey("ord");
        await CreateFieldsAsync(ct, new UserMetadataField
        {
            Key = key,
            DisplayName = "Order Field",
            Type = UserMetadataFieldType.Text,
            MaxLength = 4,
            Order = 50
        });

        try
        {
            var user = await CreateUserAsync(ct);
            await SetUserMetadataAsync(user.Id, ToMetadata((key, Doc("ok"))), ct);

            using var client = factory.CreateClient();
            await LoginAsync(client, user.UserName, ct);

            var newName = NewName("acc");
            var invalidResponse = await client.PutAsJsonAsync("/api/Account/Update",
                new ProfileUpdateModel
                {
                    UserName = newName,
                    Metadata = ToMetadata((key, Doc("too-long")))
                }, ct);

            Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

            var afterFailure = await GetUserFromDbAsync(user.Id, ct);
            Assert.Equal(user.UserName, afterFailure.UserName);
            Assert.Equal("ok", GetString(afterFailure.Metadata, key));

            var validResponse = await client.PutAsJsonAsync("/api/Account/Update",
                new ProfileUpdateModel
                {
                    UserName = newName,
                    Metadata = ToMetadata((key, Doc("good")))
                }, ct);

            validResponse.EnsureSuccessStatusCode();

            var afterSuccess = await GetUserFromDbAsync(user.Id, ct);
            Assert.Equal(newName, afterSuccess.UserName);
            Assert.Equal("good", GetString(afterSuccess.Metadata, key));
        }
        finally
        {
            await DeleteFieldsAsync(ct, key);
        }
    }

    [Fact]
    public async Task AdminUpdateUser_InvalidMetadata_DoesNotPersistAccountFields()
    {
        var ct = TestContext.Current.CancellationToken;
        var key = NewKey("aord");
        await CreateFieldsAsync(ct, new UserMetadataField
        {
            Key = key,
            DisplayName = "Admin Order Field",
            Type = UserMetadataFieldType.Text,
            MaxLength = 4,
            Order = 50
        });

        try
        {
            var admin = await CreateAdminAsync(ct);
            using var adminClient = factory.CreateClient();
            await LoginAsync(adminClient, admin.UserName, ct);

            var target = await CreateUserAsync(ct);
            await SetUserMetadataAsync(target.Id, ToMetadata((key, Doc("ok"))), ct);

            var newName = NewName("adm");
            var newEmail = NewEmail(newName);

            var invalidResponse = await adminClient.PutAsJsonAsync($"/api/admin/users/{target.Id}",
                new AdminUserInfoModel
                {
                    UserName = newName,
                    Email = newEmail,
                    EmailConfirmed = false,
                    Metadata = ToMetadata((key, Doc("too-long")))
                }, ct);

            Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

            var afterFailure = await GetUserFromDbAsync(target.Id, ct);
            Assert.Equal(target.UserName, afterFailure.UserName);
            Assert.Equal(target.Email, afterFailure.Email);
            Assert.True(afterFailure.EmailConfirmed);
            Assert.Equal("ok", GetString(afterFailure.Metadata, key));

            var validResponse = await adminClient.PutAsJsonAsync($"/api/admin/users/{target.Id}",
                new AdminUserInfoModel
                {
                    UserName = newName,
                    Email = newEmail,
                    EmailConfirmed = false,
                    Metadata = ToMetadata((key, Doc("good")))
                }, ct);

            validResponse.EnsureSuccessStatusCode();

            var afterSuccess = await GetUserFromDbAsync(target.Id, ct);
            Assert.Equal(newName, afterSuccess.UserName);
            Assert.Equal(newEmail, afterSuccess.Email);
            Assert.False(afterSuccess.EmailConfirmed);
            Assert.Equal("good", GetString(afterSuccess.Metadata, key));
        }
        finally
        {
            await DeleteFieldsAsync(ct, key);
        }
    }

    [Fact]
    public async Task BatchCreate_InvalidMetadata_Returns400AndCreatesNoUsers()
    {
        var ct = TestContext.Current.CancellationToken;
        var key = NewKey("bo");
        var displayName = $"Batch Order {Guid.NewGuid():N}";
        await CreateFieldsAsync(ct, new UserMetadataField
        {
            Key = key,
            DisplayName = displayName,
            Type = UserMetadataFieldType.Text,
            MaxLength = 4,
            Order = 50
        });

        try
        {
            var admin = await CreateAdminAsync(ct);
            using var adminClient = factory.CreateClient();
            await LoginAsync(adminClient, admin.UserName, ct);

            var validName = NewName("bvalid");
            var invalidName = NewName("binvalid");
            var models = new[]
            {
                new UserCreateModel
                {
                    UserName = validName,
                    Password = Password,
                    Email = NewEmail(validName),
                    Metadata = ToMetadata((key, Doc("ok")))
                },
                new UserCreateModel
                {
                    UserName = invalidName,
                    Password = Password,
                    Email = NewEmail(invalidName),
                    Metadata = ToMetadata((key, Doc("too-long")))
                }
            };

            var response = await adminClient.PostAsJsonAsync("/api/admin/users", models, ct);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync(ct);
            Assert.Contains(displayName, body);

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.Users.AnyAsync(
                u => u.UserName == validName || u.UserName == invalidName, ct));
        }
        finally
        {
            await DeleteFieldsAsync(ct, key);
        }
    }

    [Fact]
    public async Task BatchImport_ExistingUser_MergesMetadataAndAllowsExplicitOverrides()
    {
        var ct = TestContext.Current.CancellationToken;
        var keyA = NewKey("ma");
        var keyB = NewKey("mb");
        var keyC = NewKey("mc");
        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = keyA,
                DisplayName = "Merge A",
                Type = UserMetadataFieldType.Text,
                Order = 50
            },
            new UserMetadataField
            {
                Key = keyB,
                DisplayName = "Merge B",
                Type = UserMetadataFieldType.Text,
                Order = 51
            },
            new UserMetadataField
            {
                Key = keyC,
                DisplayName = "Merge C",
                Type = UserMetadataFieldType.Text,
                Order = 52
            });

        try
        {
            var admin = await CreateAdminAsync(ct);
            using var adminClient = factory.CreateClient();
            await LoginAsync(adminClient, admin.UserName, ct);

            var user = await CreateUserAsync(ct);
            await SetUserMetadataAsync(user.Id,
                ToMetadata((keyA, Doc("keepA")), (keyB, Doc("oldB")), (keyC, Doc("oldC"))), ct);

            UserCreateModel BuildModel(SortedDictionary<string, JsonDocument?> metadata) =>
                new()
                {
                    UserName = user.UserName,
                    Password = Password,
                    Email = user.Email,
                    Metadata = metadata
                };

            // Partial re-import: omitted keys must be preserved.
            var partialResponse = await adminClient.PostAsJsonAsync("/api/admin/users",
                new[] { BuildModel(ToMetadata((keyB, Doc("newB")))) }, ct);
            partialResponse.EnsureSuccessStatusCode();

            var metadata = await GetUserMetadataFromDbAsync(user.Id, ct);
            Assert.Equal("keepA", GetString(metadata, keyA));
            Assert.Equal("newB", GetString(metadata, keyB));
            Assert.Equal("oldC", GetString(metadata, keyC));

            // Explicit null must clear the submitted key.
            var clearedResponse = await adminClient.PostAsJsonAsync("/api/admin/users",
                new[] { BuildModel(ToMetadata((keyC, (JsonDocument?)null))) }, ct);
            clearedResponse.EnsureSuccessStatusCode();

            metadata = await GetUserMetadataFromDbAsync(user.Id, ct);
            Assert.Equal("keepA", GetString(metadata, keyA));
            Assert.Equal("newB", GetString(metadata, keyB));
            Assert.True(metadata.TryGetValue(keyC, out var clearedValue));
            Assert.True(IsNullOrJsonNull(clearedValue));

            // Explicit empty value must override the submitted key.
            var emptiedResponse = await adminClient.PostAsJsonAsync("/api/admin/users",
                new[] { BuildModel(ToMetadata((keyB, Doc("")))) }, ct);
            emptiedResponse.EnsureSuccessStatusCode();

            metadata = await GetUserMetadataFromDbAsync(user.Id, ct);
            Assert.Equal("keepA", GetString(metadata, keyA));
            Assert.Equal("", GetString(metadata, keyB));
            Assert.True(metadata.TryGetValue(keyC, out var stillCleared));
            Assert.True(IsNullOrJsonNull(stillCleared));
        }
        finally
        {
            await DeleteFieldsAsync(ct, keyA, keyB, keyC);
        }
    }

    [Fact]
    public async Task BatchCreate_ValidMetadata_FiltersUnknownKeysAndAllowsMissingRequired()
    {
        var ct = TestContext.Current.CancellationToken;
        var optKey = NewKey("bopt");
        var reqKey = NewKey("breq");
        var unknownKey = NewKey("bunk");
        await CreateFieldsAsync(ct,
            new UserMetadataField
            {
                Key = optKey,
                DisplayName = "Batch Opt",
                Type = UserMetadataFieldType.Text,
                Order = 50
            },
            new UserMetadataField
            {
                Key = reqKey,
                DisplayName = "Batch Req",
                Type = UserMetadataFieldType.Text,
                Required = true,
                Order = 51
            });

        try
        {
            var admin = await CreateAdminAsync(ct);
            using var adminClient = factory.CreateClient();
            await LoginAsync(adminClient, admin.UserName, ct);

            var nameA = NewName("bva");
            var nameB = NewName("bvb");
            var nameC = NewName("bvc");
            var models = new[]
            {
                new UserCreateModel
                {
                    UserName = nameA,
                    Password = Password,
                    Email = NewEmail(nameA),
                    Metadata = ToMetadata((optKey, Doc("valueA")), (reqKey, Doc("requiredA")))
                },
                new UserCreateModel
                {
                    UserName = nameB,
                    Password = Password,
                    Email = NewEmail(nameB),
                    Metadata = ToMetadata((optKey, Doc("valueB")), (unknownKey, Doc("ignored")))
                },
                new UserCreateModel
                {
                    UserName = nameC,
                    Password = Password,
                    Email = NewEmail(nameC),
                    Metadata = null
                }
            };

            var response = await adminClient.PostAsJsonAsync("/api/admin/users", models, ct);
            response.EnsureSuccessStatusCode();

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var userA = await db.Users.AsNoTracking().SingleAsync(u => u.UserName == nameA, ct);
            var userB = await db.Users.AsNoTracking().SingleAsync(u => u.UserName == nameB, ct);
            var userC = await db.Users.AsNoTracking().SingleAsync(u => u.UserName == nameC, ct);

            Assert.Equal("valueA", GetString(userA.Metadata, optKey));
            Assert.Equal("requiredA", GetString(userA.Metadata, reqKey));
            Assert.Equal("valueB", GetString(userB.Metadata, optKey));
            Assert.False(userB.Metadata?.ContainsKey(unknownKey) ?? false);
            Assert.False(userB.Metadata?.ContainsKey(reqKey) ?? false);
            Assert.Null(userC.Metadata);
        }
        finally
        {
            await DeleteFieldsAsync(ct, optKey, reqKey);
        }
    }
}
