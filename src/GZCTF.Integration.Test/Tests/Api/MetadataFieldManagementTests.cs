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
            // Creation forces the source back to Custom.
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
                Source = UserMetadataFieldSource.Email,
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
            Assert.Equal(UserMetadataFieldSource.Custom, updated.Source);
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

    [Fact]
    public async Task Metadata_RejectsInvalidKeyPatternAndDefaultValue()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await CreateAdminClientAsync(ct);

        var invalidKey = $"bad key {Guid.NewGuid():N}";
        var patternKey = $"pattern_{Guid.NewGuid():N}";
        var defaultKey = $"default_{Guid.NewGuid():N}";

        try
        {
            var badKeyResponse = await client.PostAsJsonAsync("/api/admin/metadata",
                new UserMetadataField { Key = invalidKey, DisplayName = "Bad Key" }, ct);
            Assert.Equal(HttpStatusCode.BadRequest, badKeyResponse.StatusCode);

            var badPatternResponse = await client.PostAsJsonAsync("/api/admin/metadata",
                new UserMetadataField
                {
                    Key = patternKey,
                    DisplayName = "Bad Pattern",
                    Type = UserMetadataFieldType.Text,
                    Pattern = "["
                }, ct);
            Assert.Equal(HttpStatusCode.BadRequest, badPatternResponse.StatusCode);

            UserMetadataField[] invalidDefaults =
            [
                new()
                {
                    Key = defaultKey,
                    DisplayName = "Too Long",
                    Type = UserMetadataFieldType.Text,
                    MaxLength = 3,
                    DefaultValue = JsonSerializer.SerializeToDocument("abcd")
                },
                new()
                {
                    Key = defaultKey,
                    DisplayName = "Wrong Type",
                    Type = UserMetadataFieldType.Text,
                    DefaultValue = JsonSerializer.SerializeToDocument(123)
                },
                new()
                {
                    Key = defaultKey,
                    DisplayName = "Bad Option",
                    Type = UserMetadataFieldType.Select,
                    Options = ["A", "B"],
                    DefaultValue = JsonSerializer.SerializeToDocument("C")
                },
                new()
                {
                    Key = defaultKey,
                    DisplayName = "Bad Range",
                    Type = UserMetadataFieldType.Number,
                    MinValue = 1,
                    MaxValue = 5,
                    DefaultValue = JsonSerializer.SerializeToDocument(9)
                },
                new()
                {
                    Key = defaultKey,
                    DisplayName = "Bad Pattern Default",
                    Type = UserMetadataFieldType.Text,
                    Pattern = "^[a-z]+$",
                    DefaultValue = JsonSerializer.SerializeToDocument("ABC")
                }
            ];

            foreach (var field in invalidDefaults)
            {
                using (field)
                {
                    var response = await client.PostAsJsonAsync("/api/admin/metadata", field, ct);
                    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
                }
            }

            var fields = await GetAdminFieldsAsync(client, ct);
            Assert.DoesNotContain(fields, field => field.Key == invalidKey);
            Assert.DoesNotContain(fields, field => field.Key == patternKey);
            Assert.DoesNotContain(fields, field => field.Key == defaultKey);
        }
        finally
        {
            await DeleteFieldAsync(invalidKey, ct);
            await DeleteFieldAsync(patternKey, ct);
            await DeleteFieldAsync(defaultKey, ct);
        }
    }

    [Fact]
    public async Task Metadata_UpdateRejectsInvalidDefinition()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await CreateAdminClientAsync(ct);

        var key = $"upddef_{Guid.NewGuid():N}";

        using (var scope = factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IUserMetadataFieldRepository>();
            await repository.CreateAsync(new UserMetadataField
            {
                Key = key,
                DisplayName = "Original Field",
                Type = UserMetadataFieldType.Text,
                Pattern = "^[a-z]+$",
                Order = 50
            }, ct);
        }

        try
        {
            var badPatternResponse = await client.PutAsJsonAsync($"/api/admin/metadata/{key}",
                new UserMetadataField
                {
                    Key = key,
                    DisplayName = "Bad Pattern",
                    Type = UserMetadataFieldType.Text,
                    Pattern = "["
                }, ct);
            Assert.Equal(HttpStatusCode.BadRequest, badPatternResponse.StatusCode);

            using var longDefault = JsonSerializer.SerializeToDocument("abcd");
            var badDefaultResponse = await client.PutAsJsonAsync($"/api/admin/metadata/{key}",
                new UserMetadataField
                {
                    Key = key,
                    DisplayName = "Bad Default",
                    Type = UserMetadataFieldType.Text,
                    MaxLength = 3,
                    DefaultValue = longDefault
                }, ct);
            Assert.Equal(HttpStatusCode.BadRequest, badDefaultResponse.StatusCode);

            var updated = Assert.Single(await GetAdminFieldsAsync(client, ct), field => field.Key == key);
            Assert.Equal("Original Field", updated.DisplayName);
            Assert.Equal("^[a-z]+$", updated.Pattern);
            Assert.Null(updated.DefaultValue);
        }
        finally
        {
            await DeleteFieldAsync(key, ct);
        }
    }

    [Fact]
    public async Task Metadata_AcceptsBlankPatternAndEmptyRequiredDefault()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await CreateAdminClientAsync(ct);

        var blankPatternKey = $"blank_{Guid.NewGuid():N}";
        var requiredDefaultKey = $"reqdef_{Guid.NewGuid():N}";

        try
        {
            var blankPatternResponse = await client.PostAsJsonAsync("/api/admin/metadata",
                new UserMetadataField
                {
                    Key = blankPatternKey,
                    DisplayName = "Blank Pattern",
                    Type = UserMetadataFieldType.Text,
                    Pattern = "   "
                }, ct);
            blankPatternResponse.EnsureSuccessStatusCode();

            using var emptyDefault = JsonSerializer.SerializeToDocument("");
            var requiredDefaultResponse = await client.PostAsJsonAsync("/api/admin/metadata",
                new UserMetadataField
                {
                    Key = requiredDefaultKey,
                    DisplayName = "Required Empty Default",
                    Type = UserMetadataFieldType.Text,
                    Required = true,
                    MaxLength = 3,
                    DefaultValue = emptyDefault
                }, ct);
            requiredDefaultResponse.EnsureSuccessStatusCode();

            var fields = await GetAdminFieldsAsync(client, ct);
            Assert.Contains(fields, field => field.Key == blankPatternKey);
            Assert.Contains(fields, field => field.Key == requiredDefaultKey);
        }
        finally
        {
            await DeleteFieldAsync(blankPatternKey, ct);
            await DeleteFieldAsync(requiredDefaultKey, ct);
        }
    }

    [Fact]
    public async Task Metadata_RejectsInvalidConstraintDefinitions()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await CreateAdminClientAsync(ct);

        var rangeKey = $"range_{Guid.NewGuid():N}";
        var selectKey = $"sel_{Guid.NewGuid():N}";
        var multiKey = $"multi_{Guid.NewGuid():N}";
        var dateKey = $"datedef_{Guid.NewGuid():N}";

        try
        {
            var rangeResponse = await client.PostAsJsonAsync("/api/admin/metadata",
                new UserMetadataField
                {
                    Key = rangeKey,
                    DisplayName = "Invalid Range",
                    Type = UserMetadataFieldType.Number,
                    MinValue = 10,
                    MaxValue = 5
                }, ct);
            Assert.Equal(HttpStatusCode.BadRequest, rangeResponse.StatusCode);

            UserMetadataField[] invalidOptions =
            [
                new()
                {
                    Key = selectKey,
                    DisplayName = "Select Without Options",
                    Type = UserMetadataFieldType.Select
                },
                new()
                {
                    Key = selectKey,
                    DisplayName = "Select With Blank Options",
                    Type = UserMetadataFieldType.Select,
                    Options = ["", "   "]
                },
                new()
                {
                    Key = multiKey,
                    DisplayName = "Multi Without Options",
                    Type = UserMetadataFieldType.MultiSelect
                },
                new()
                {
                    Key = multiKey,
                    DisplayName = "Multi With Blank Options",
                    Type = UserMetadataFieldType.MultiSelect,
                    Options = ["   "]
                }
            ];

            foreach (var field in invalidOptions)
            {
                using (field)
                {
                    var response = await client.PostAsJsonAsync("/api/admin/metadata", field, ct);
                    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
                }
            }

            using var nonMidnightDate = JsonSerializer.SerializeToDocument(1767283200000L);
            var dateResponse = await client.PostAsJsonAsync("/api/admin/metadata",
                new UserMetadataField
                {
                    Key = dateKey,
                    DisplayName = "Invalid Date Default",
                    Type = UserMetadataFieldType.Date,
                    DefaultValue = nonMidnightDate
                }, ct);
            Assert.Equal(HttpStatusCode.BadRequest, dateResponse.StatusCode);

            var fields = await GetAdminFieldsAsync(client, ct);
            Assert.DoesNotContain(fields, field => field.Key == rangeKey);
            Assert.DoesNotContain(fields, field => field.Key == selectKey);
            Assert.DoesNotContain(fields, field => field.Key == multiKey);
            Assert.DoesNotContain(fields, field => field.Key == dateKey);
        }
        finally
        {
            await DeleteFieldAsync(rangeKey, ct);
            await DeleteFieldAsync(selectKey, ct);
            await DeleteFieldAsync(multiKey, ct);
            await DeleteFieldAsync(dateKey, ct);
        }
    }

    [Fact]
    public async Task Metadata_UpdateRejectsInvalidConstraintDefinitions()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await CreateAdminClientAsync(ct);

        var numberKey = $"updnum_{Guid.NewGuid():N}";
        var selectKey = $"upsel_{Guid.NewGuid():N}";

        using (var scope = factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IUserMetadataFieldRepository>();
            await repository.CreateAsync(new UserMetadataField
            {
                Key = numberKey,
                DisplayName = "Number Field",
                Type = UserMetadataFieldType.Number,
                MinValue = 1,
                MaxValue = 10,
                Order = 50
            }, ct);
            await repository.CreateAsync(new UserMetadataField
            {
                Key = selectKey,
                DisplayName = "Select Field",
                Type = UserMetadataFieldType.Select,
                Options = ["A", "B"],
                Order = 51
            }, ct);
        }

        try
        {
            var invalidRangeResponse = await client.PutAsJsonAsync($"/api/admin/metadata/{numberKey}",
                new UserMetadataField
                {
                    Key = numberKey,
                    DisplayName = "Invalid Range",
                    Type = UserMetadataFieldType.Number,
                    MinValue = 10,
                    MaxValue = 5
                }, ct);
            Assert.Equal(HttpStatusCode.BadRequest, invalidRangeResponse.StatusCode);

            var invalidOptionsResponse = await client.PutAsJsonAsync($"/api/admin/metadata/{selectKey}",
                new UserMetadataField
                {
                    Key = selectKey,
                    DisplayName = "Invalid Options",
                    Type = UserMetadataFieldType.Select,
                    Options = []
                }, ct);
            Assert.Equal(HttpStatusCode.BadRequest, invalidOptionsResponse.StatusCode);

            var fields = await GetAdminFieldsAsync(client, ct);
            var numberField = Assert.Single(fields, field => field.Key == numberKey);
            Assert.Equal("Number Field", numberField.DisplayName);
            Assert.Equal(1, numberField.MinValue);
            Assert.Equal(10, numberField.MaxValue);

            var selectField = Assert.Single(fields, field => field.Key == selectKey);
            Assert.Equal("Select Field", selectField.DisplayName);
            Assert.Equal(["A", "B"], selectField.Options!.ToArray());
        }
        finally
        {
            await DeleteFieldAsync(numberKey, ct);
            await DeleteFieldAsync(selectKey, ct);
        }
    }

    [Fact]
    public async Task Metadata_AcceptsValidConstraintDefinitions()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await CreateAdminClientAsync(ct);

        var rangeKey = $"okrange_{Guid.NewGuid():N}";
        var equalRangeKey = $"okeq_{Guid.NewGuid():N}";
        var selectKey = $"oksel_{Guid.NewGuid():N}";
        var multiKey = $"okmulti_{Guid.NewGuid():N}";
        var dateKey = $"okdate_{Guid.NewGuid():N}";

        try
        {
            var rangeResponse = await client.PostAsJsonAsync("/api/admin/metadata",
                new UserMetadataField
                {
                    Key = rangeKey,
                    DisplayName = "Valid Range",
                    Type = UserMetadataFieldType.Number,
                    MinValue = 1,
                    MaxValue = 10
                }, ct);
            rangeResponse.EnsureSuccessStatusCode();

            var equalRangeResponse = await client.PostAsJsonAsync("/api/admin/metadata",
                new UserMetadataField
                {
                    Key = equalRangeKey,
                    DisplayName = "Equal Range",
                    Type = UserMetadataFieldType.Number,
                    MinValue = 5,
                    MaxValue = 5
                }, ct);
            equalRangeResponse.EnsureSuccessStatusCode();

            var selectResponse = await client.PostAsJsonAsync("/api/admin/metadata",
                new UserMetadataField
                {
                    Key = selectKey,
                    DisplayName = "Valid Select",
                    Type = UserMetadataFieldType.Select,
                    Options = ["A", "  "]
                }, ct);
            selectResponse.EnsureSuccessStatusCode();

            using var multiDefault = JsonSerializer.SerializeToDocument(new[] { "X" });
            var multiResponse = await client.PostAsJsonAsync("/api/admin/metadata",
                new UserMetadataField
                {
                    Key = multiKey,
                    DisplayName = "Valid Multi Select",
                    Type = UserMetadataFieldType.MultiSelect,
                    Options = ["X", "Y"],
                    DefaultValue = multiDefault
                }, ct);
            multiResponse.EnsureSuccessStatusCode();

            using var midnightDate = JsonSerializer.SerializeToDocument(1704067200000L);
            var dateResponse = await client.PostAsJsonAsync("/api/admin/metadata",
                new UserMetadataField
                {
                    Key = dateKey,
                    DisplayName = "Valid Date Default",
                    Type = UserMetadataFieldType.Date,
                    DefaultValue = midnightDate
                }, ct);
            dateResponse.EnsureSuccessStatusCode();

            var fields = await GetAdminFieldsAsync(client, ct);
            Assert.Contains(fields, field => field.Key == rangeKey);
            Assert.Contains(fields, field => field.Key == equalRangeKey);
            Assert.Contains(fields, field => field.Key == selectKey);
            Assert.Contains(fields, field => field.Key == multiKey);
            Assert.Contains(fields, field => field.Key == dateKey);
        }
        finally
        {
            await DeleteFieldAsync(rangeKey, ct);
            await DeleteFieldAsync(equalRangeKey, ct);
            await DeleteFieldAsync(selectKey, ct);
            await DeleteFieldAsync(multiKey, ct);
            await DeleteFieldAsync(dateKey, ct);
        }
    }
}
