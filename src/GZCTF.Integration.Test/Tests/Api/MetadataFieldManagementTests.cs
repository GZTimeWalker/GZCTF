using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GZCTF.Integration.Test.Base;
using GZCTF.Models.Data;
using GZCTF.Models.Request.Account;
using GZCTF.Repositories.Interface;
using GZCTF.Utils;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GZCTF.Integration.Test.Tests.Api;

/// <summary>
/// Integration tests for admin metadata field management and public metadata endpoints
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class MetadataFieldManagementTests(GZCTFApplicationFactory factory)
{
    private const string AdminPassword = "Admin@Pass123";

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

    private async Task<UserMetadataField[]> GetAdminFieldsAsync(HttpClient client, CancellationToken ct)
    {
        var response = await client.GetAsync("/api/admin/metadata", ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<UserMetadataField[]>(ct) ?? [];
    }

    private async Task DeleteFieldAsync(string key, CancellationToken ct)
    {
        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IUserMetadataFieldRepository>();
        await repository.DeleteAsync(key, ct);
    }

    [Fact]
    public async Task MetadataCrud_CustomFieldLifecycle()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await CreateAdminClientAsync(ct);

        var key = $"crud_{Guid.NewGuid():N}";
        var missingKey = $"m_{Guid.NewGuid():N}";

        var initial = new UserMetadataField
        {
            Key = key,
            DisplayName = "Initial Field",
            Type = UserMetadataFieldType.Select,
            Required = true,
            Hidden = false,
            Locked = false,
            Order = 50,
            // Only built-in fields may bind to account attributes; creation must
            // force the field back to a custom source.
            Source = UserMetadataFieldSource.Email,
            Options = ["A", "B"],
            DefaultValue = JsonSerializer.SerializeToDocument("A")
        };

        try
        {
            var createResponse = await client.PostAsJsonAsync("/api/admin/metadata", initial, ct);
            Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);

            var duplicateResponse = await client.PostAsJsonAsync("/api/admin/metadata", initial, ct);
            Assert.Equal(HttpStatusCode.BadRequest, duplicateResponse.StatusCode);

            var fields = await GetAdminFieldsAsync(client, ct);
            var created = Assert.Single(fields, field => field.Key == key);
            Assert.Equal(UserMetadataFieldSource.Custom, created.Source);
            Assert.Equal(UserMetadataFieldType.Select, created.Type);
            Assert.True(created.Required);
            Assert.Equal("Initial Field", created.DisplayName);
            Assert.NotNull(created.Options);
            Assert.Equal(["A", "B"], created.Options.ToArray());
            Assert.Equal("A", created.DefaultValue?.RootElement.GetString());

            var update = new UserMetadataField
            {
                Key = key,
                DisplayName = "Updated Field",
                Type = UserMetadataFieldType.Text,
                Required = false,
                Hidden = true,
                Locked = true,
                Order = 51,
                MaxLength = 12,
                Pattern = "^[a-z]+$",
                DefaultValue = JsonSerializer.SerializeToDocument("x")
            };

            var updateResponse = await client.PutAsJsonAsync($"/api/admin/metadata/{key}", update, ct);
            updateResponse.EnsureSuccessStatusCode();

            fields = await GetAdminFieldsAsync(client, ct);
            var updated = Assert.Single(fields, field => field.Key == key);
            Assert.Equal("Updated Field", updated.DisplayName);
            Assert.Equal(UserMetadataFieldType.Text, updated.Type);
            Assert.False(updated.Required);
            Assert.True(updated.Hidden);
            Assert.True(updated.Locked);
            Assert.Equal(51, updated.Order);
            Assert.Equal(12, updated.MaxLength);
            Assert.Equal("^[a-z]+$", updated.Pattern);
            Assert.Equal("x", updated.DefaultValue?.RootElement.GetString());
            Assert.Null(updated.Options);

            var mismatchKey = $"mm_{Guid.NewGuid():N}";
            var mismatch = new UserMetadataField
            {
                Key = mismatchKey,
                DisplayName = "Mismatch"
            };
            var mismatchResponse = await client.PutAsJsonAsync($"/api/admin/metadata/{key}", mismatch, ct);
            Assert.Equal(HttpStatusCode.BadRequest, mismatchResponse.StatusCode);

            var missingUpdate = new UserMetadataField
            {
                Key = missingKey,
                DisplayName = "Missing"
            };
            var missingResponse = await client.PutAsJsonAsync($"/api/admin/metadata/{missingKey}", missingUpdate, ct);
            Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);

            var deleteResponse = await client.DeleteAsync($"/api/admin/metadata/{key}", ct);
            deleteResponse.EnsureSuccessStatusCode();

            fields = await GetAdminFieldsAsync(client, ct);
            Assert.DoesNotContain(fields, field => field.Key == key);

            // Deleting an unknown custom field is a no-op.
            var missingDeleteResponse = await client.DeleteAsync($"/api/admin/metadata/{missingKey}", ct);
            missingDeleteResponse.EnsureSuccessStatusCode();
        }
        finally
        {
            await DeleteFieldAsync(key, ct);
            await DeleteFieldAsync(missingKey, ct);
        }
    }

    [Fact]
    public async Task Metadata_BuiltinFieldUpdate_PreservesFixedPropertiesAndCannotBeDeleted()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await CreateAdminClientAsync(ct);

        var fields = await GetAdminFieldsAsync(client, ct);
        var original = Assert.Single(fields, field => field.Key == "email");
        Assert.Equal(UserMetadataFieldSource.Email, original.Source);

        try
        {
            var attempt = new UserMetadataField
            {
                Key = "email",
                DisplayName = "Email Renamed",
                Type = UserMetadataFieldType.Number,
                Required = true,
                Hidden = !original.Hidden,
                Locked = true,
                Order = original.Order + 7,
                Source = UserMetadataFieldSource.Phone,
                DefaultValue = JsonSerializer.SerializeToDocument(123),
                MaxLength = 5,
                MinValue = 1,
                MaxValue = 2,
                Options = ["X"],
                Pattern = "^a$"
            };

            var updateResponse = await client.PutAsJsonAsync("/api/admin/metadata/email", attempt, ct);
            updateResponse.EnsureSuccessStatusCode();

            var updated = Assert.Single(await GetAdminFieldsAsync(client, ct), field => field.Key == "email");
            Assert.Equal("Email Renamed", updated.DisplayName);
            Assert.Equal(original.Order + 7, updated.Order);
            Assert.Equal(!original.Hidden, updated.Hidden);
            Assert.Equal(UserMetadataFieldSource.Email, updated.Source);
            Assert.Equal(UserMetadataFieldType.Email, updated.Type);
            Assert.False(updated.Required);
            Assert.False(updated.Locked);
            Assert.Null(updated.DefaultValue);
            Assert.Null(updated.MaxLength);
            Assert.Null(updated.MinValue);
            Assert.Null(updated.MaxValue);
            Assert.Null(updated.Options);
            Assert.Null(updated.Pattern);

            var deleteResponse = await client.DeleteAsync("/api/admin/metadata/email", ct);
            Assert.Equal(HttpStatusCode.BadRequest, deleteResponse.StatusCode);
        }
        finally
        {
            var restore = new UserMetadataField
            {
                Key = "email",
                DisplayName = original.DisplayName,
                Order = original.Order,
                Hidden = original.Hidden
            };
            var restoreResponse = await client.PutAsJsonAsync("/api/admin/metadata/email", restore, ct);
            restoreResponse.EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task PublicMetadata_ReturnsCustomFieldsAndPublicPostsWork()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        var metadataResponse = await client.GetAsync("/api/metadata", ct);
        metadataResponse.EnsureSuccessStatusCode();

        var fields = await metadataResponse.Content.ReadFromJsonAsync<UserMetadataField[]>(ct);
        Assert.NotNull(fields);
        Assert.NotEmpty(fields);
        Assert.All(fields, field => Assert.Equal(UserMetadataFieldSource.Custom, field.Source));
        Assert.DoesNotContain(fields, field => field.Key is "email" or "phone");
        Assert.Contains(fields, field => field.Key == "realName");

        var postsResponse = await client.GetAsync("/api/posts", ct);
        postsResponse.EnsureSuccessStatusCode();
    }
}
