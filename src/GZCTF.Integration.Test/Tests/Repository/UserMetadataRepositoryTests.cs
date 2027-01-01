using System.Text.Json;
using GZCTF.Integration.Test.Base;
using GZCTF.Models;
using GZCTF.Models.Data;
using GZCTF.Repositories.Interface;
using GZCTF.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GZCTF.Integration.Test.Tests.Repository;

/// <summary>
/// Integration tests for metadata field persistence and EF value comparison
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class UserMetadataRepositoryTests(GZCTFApplicationFactory factory)
{
    private static JsonDocument Doc(string value) => JsonSerializer.SerializeToDocument(value);

    [Fact]
    public async Task FieldRepository_UpdateExistingAndDelete()
    {
        var ct = TestContext.Current.CancellationToken;
        var key = $"repo_{Guid.NewGuid():N}";
        var missingKey = $"missing_{Guid.NewGuid():N}";

        try
        {
            // Updating a missing field is checked by the API layer and is a no-op
            // at the repository level.
            using (var scope = factory.Services.CreateScope())
            {
                var repository = scope.ServiceProvider.GetRequiredService<IUserMetadataFieldRepository>();
                Assert.Null(await repository.GetByKeyAsync(missingKey, ct));
                await repository.UpdateAsync(new UserMetadataField
                {
                    Key = missingKey,
                    DisplayName = "Missing Field",
                    Type = UserMetadataFieldType.Text,
                    Order = 59
                }, ct);
                Assert.Null(await repository.GetByKeyAsync(missingKey, ct));
            }

            using (var scope = factory.Services.CreateScope())
            {
                var repository = scope.ServiceProvider.GetRequiredService<IUserMetadataFieldRepository>();
                await repository.CreateAsync(new UserMetadataField
                {
                    Key = key,
                    DisplayName = "Repository Field",
                    Type = UserMetadataFieldType.Text,
                    Order = 60
                }, ct);

                // Update on an existing key replaces its values.
                await repository.UpdateAsync(new UserMetadataField
                {
                    Key = key,
                    DisplayName = "Repository Field Updated",
                    Type = UserMetadataFieldType.Number,
                    Order = 61
                }, ct);

                var loaded = await repository.GetByKeyAsync(key, ct);
                Assert.NotNull(loaded);
                Assert.Equal("Repository Field Updated", loaded.DisplayName);
                Assert.Equal(UserMetadataFieldType.Number, loaded.Type);
                Assert.Equal(61, loaded.Order);

                await repository.DeleteAsync(key, ct);
                Assert.Null(await repository.GetByKeyAsync(key, ct));

                // Deleting an already removed field is a no-op.
                await repository.DeleteAsync(key, ct);
            }
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IUserMetadataFieldRepository>();
            await repository.DeleteAsync(key, ct);
        }
    }

    [Fact]
    public async Task MetadataComparer_DetectsValueChangesAndEquality()
    {
        var ct = TestContext.Current.CancellationToken;
        var userName = TestDataSeeder.RandomName();
        var seeded = await TestDataSeeder.CreateUserAsync(factory.Services, userName, "P@ssw0rd!",
            $"{userName}@example.com", token: ct);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == seeded.Id, ct);
        user.Metadata = new SortedDictionary<string, JsonDocument?>
        {
            ["a"] = Doc("1"),
            ["b"] = null
        };
        await db.SaveChangesAsync(ct);

        // Entry count differs.
        user.Metadata = new SortedDictionary<string, JsonDocument?>
        {
            ["a"] = Doc("1"),
            ["b"] = null,
            ["c"] = Doc("3")
        };
        await db.SaveChangesAsync(ct);

        // Same entry count, but one key is missing from the new metadata.
        user.Metadata = new SortedDictionary<string, JsonDocument?>
        {
            ["a"] = Doc("1"),
            ["b"] = null,
            ["d"] = Doc("4")
        };
        await db.SaveChangesAsync(ct);

        // Same keys, but a scalar value differs.
        user.Metadata = new SortedDictionary<string, JsonDocument?>
        {
            ["a"] = Doc("1"),
            ["b"] = null,
            ["d"] = Doc("5")
        };
        await db.SaveChangesAsync(ct);

        // One side of a stored value is null.
        user.Metadata = new SortedDictionary<string, JsonDocument?>
        {
            ["a"] = null,
            ["b"] = null,
            ["d"] = Doc("5")
        };
        await db.SaveChangesAsync(ct);

        // The other side of a stored value is null.
        user.Metadata = new SortedDictionary<string, JsonDocument?>
        {
            ["a"] = Doc("1"),
            ["b"] = null,
            ["d"] = Doc("5")
        };
        await db.SaveChangesAsync(ct);

        // Same keys and equal values, represented by new JsonDocument instances.
        user.Metadata = new SortedDictionary<string, JsonDocument?>
        {
            ["a"] = Doc("1"),
            ["b"] = null,
            ["d"] = Doc("5")
        };
        await db.SaveChangesAsync(ct);

        using var verifyScope = factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var restored = await verifyDb.Users.AsNoTracking().SingleAsync(u => u.Id == seeded.Id, ct);
        Assert.NotNull(restored.Metadata);
        Assert.Equal("5", restored.Metadata!["d"]?.RootElement.GetString());
        Assert.True(!restored.Metadata.TryGetValue("b", out var nullEntry)
                    || nullEntry is null
                    || nullEntry.RootElement.ValueKind == JsonValueKind.Null);
        Assert.False(restored.Metadata.ContainsKey("c"));
    }
}
