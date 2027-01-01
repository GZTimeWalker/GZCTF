using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GZCTF.Controllers;
using GZCTF.Models.Data;
using GZCTF.Models.Request.Admin;
using GZCTF.Repositories.Interface;
using GZCTF.Utils;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace GZCTF.Test.UnitTests.Controllers;

public class AdminUserSearchTests
{
    [Fact]
    public async Task SearchUsers_MapsRepositoryResultsToModels()
    {
        var adminId = Guid.Parse("01a26fa9-9e29-76c5-86c7-e0bd47888688");
        var otherId = Guid.Parse("d0000000-0000-4000-8000-000000000001");
        var admin = new UserInfo
        {
            Id = adminId,
            UserName = "Admin",
            Email = "admin@example.invalid",
            PhoneNumber = "13800138000",
            Role = Role.Admin,
            Metadata = new SortedDictionary<string, JsonDocument?>
            {
                ["realName"] = JsonDocument.Parse("\"Admin Real Name\"")
            }
        };
        var other = new UserInfo { Id = otherId, UserName = "Other" };
        var repository = new FakeUserSearchRepository(
        [
            new UserSearchResult(admin,
            [
                new UserSearchMatch("userName", "Admin", false),
                new UserSearchMatch("realName", "Admin Real Name", true)
            ]),
            new UserSearchResult(other, [new UserSearchMatch("email", "other@example.invalid", false)])
        ]);
        var controller = CreateController(repository);

        var result = Assert.IsType<OkObjectResult>(
            await controller.SearchUsers("Admin", TestContext.Current.CancellationToken));

        Assert.Equal("Admin", repository.LastHint);
        var response = Assert.IsType<ArrayResponse<UserSearchResultModel>>(result.Value);
        Assert.Equal(2, response.Length);
        Assert.Equal(2, response.Total);
        Assert.Collection(response.Data,
            item =>
            {
                Assert.Equal(adminId, item.User.Id);
                Assert.Equal("Admin", item.User.UserName);
                Assert.Equal("admin@example.invalid", item.User.Email);
                Assert.Equal("13800138000", item.User.Phone);
                Assert.Equal(Role.Admin, item.User.Role);
                Assert.NotNull(item.User.Metadata);
                Assert.True(item.User.Metadata!.TryGetValue("realName", out var realName));
                Assert.Equal("Admin Real Name", realName!.RootElement.GetString());
                Assert.Collection(item.Matches,
                    match =>
                    {
                        Assert.Equal("userName", match.Field);
                        Assert.Equal("Admin", match.Value);
                        Assert.False(match.IsMetadata);
                    },
                    match =>
                    {
                        Assert.Equal("realName", match.Field);
                        Assert.Equal("Admin Real Name", match.Value);
                        Assert.True(match.IsMetadata);
                    });
            },
            item =>
            {
                Assert.Equal(otherId, item.User.Id);
                Assert.Equal("Other", item.User.UserName);
                var match = Assert.Single(item.Matches);
                Assert.Equal("email", match.Field);
                Assert.Equal("other@example.invalid", match.Value);
                Assert.False(match.IsMetadata);
            });
    }

    [Fact]
    public async Task SearchUsers_EmptyRepositoryResult_ReturnsEmptyResponse()
    {
        var repository = new FakeUserSearchRepository([]);
        var controller = CreateController(repository);

        var result = Assert.IsType<OkObjectResult>(
            await controller.SearchUsers(null, TestContext.Current.CancellationToken));

        Assert.Null(repository.LastHint);
        var response = Assert.IsType<ArrayResponse<UserSearchResultModel>>(result.Value);
        Assert.Empty(response.Data);
        Assert.Equal(0, response.Length);
        Assert.Equal(0, response.Total);
    }

    [Fact]
    public void JsonContext_RegistersUserSearchResponseType() =>
        Assert.NotNull(AppJsonSerializerContext.Default.GetTypeInfo(typeof(ArrayResponse<UserSearchResultModel>)));

    private static AdminController CreateController(IUserSearchRepository searchRepository) =>
        new(userManager: null!, userAccessor: null!, logger: null!, storage: null!,
            cacheHelper: null!, blobService: null!, logRepository: null!, configService: null!,
            gameRepository: null!, teamRepository: null!, serviceProvider: null!,
            containerRepository: null!, metadataRepository: null!, searchRepository: searchRepository,
            participationRepository: null!, localizer: null!);

    private sealed class FakeUserSearchRepository(UserSearchResult[] results) : IUserSearchRepository
    {
        public string? LastHint { get; private set; }

        public Task<UserSearchResult[]> SearchAsync(string? hint, CancellationToken token = default)
        {
            LastHint = hint;
            return Task.FromResult(results);
        }

        public Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginTransactionAsync(
            CancellationToken token = default) => throw new NotImplementedException();

        public void Add(object item) => throw new NotImplementedException();

        public Task<int> CountAsync(CancellationToken token = default) => throw new NotImplementedException();

        public Task SaveAsync(CancellationToken token = default) => throw new NotImplementedException();
    }
}
