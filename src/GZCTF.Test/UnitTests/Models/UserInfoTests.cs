using System.Collections.Generic;
using System.Text.Json;
using GZCTF.Models.Data;
using GZCTF.Models.Request.Account;
using GZCTF.Models.Request.Admin;
using MemoryPack;
using Xunit;

namespace GZCTF.Test.UnitTests.Models;

public class UserInfoTests
{
    [Fact]
    public void UpdateUserInfo_ProfileUpdateModel_UpdatesPhone()
    {
        var user = new UserInfo();
        var model = new ProfileUpdateModel
        {
            Phone = "new phone",
            Metadata = new SortedDictionary<string, JsonDocument?>
            {
                ["key1"] = JsonSerializer.Deserialize<JsonDocument>("\"value1\"")
            }
        };

        user.UpdateUserInfo(model);

        Assert.Equal("new phone", user.PhoneNumber);
    }

    [Fact]
    public void UpdateUserInfo_UserCreateModel_UpdatesMetadata()
    {
        var user = new UserInfo();
        var metadata = new SortedDictionary<string, JsonDocument?>
        {
            ["key3"] = JsonSerializer.Deserialize<JsonDocument>("\"value3\"")
        };
        var model = new UserCreateModel
        {
            UserName = "test",
            Password = "password",
            Email = "test@example.com",
            Metadata = metadata
        };

        user.UpdateUserInfo(model);

        Assert.NotNull(user.Metadata);
        Assert.Equal("value3", user.Metadata["key3"]?.RootElement.GetString());
    }

    [Fact]
    public void UpdateUserInfo_UserCreateModel_NullMetadata_KeepsExistingMetadata()
    {
        var metadata = new SortedDictionary<string, JsonDocument?>
        {
            ["key1"] = JsonSerializer.Deserialize<JsonDocument>("\"keep\"")
        };
        var user = new UserInfo { Metadata = metadata };
        var model = new UserCreateModel
        {
            UserName = "test",
            Password = "password",
            Email = "test@example.com",
            Metadata = null
        };

        user.UpdateUserInfo(model);

        Assert.Same(metadata, user.Metadata);
        Assert.Equal("keep", user.Metadata!["key1"]?.RootElement.GetString());
    }

    [Fact]
    public void UpdateUserInfo_UserCreateModel_MergesMetadataWithExisting()
    {
        var user = new UserInfo
        {
            Metadata = new SortedDictionary<string, JsonDocument?>
            {
                ["key1"] = JsonSerializer.SerializeToDocument("keep"),
                ["key2"] = JsonSerializer.SerializeToDocument("old")
            }
        };
        var model = new UserCreateModel
        {
            UserName = "test",
            Password = "password",
            Email = "test@example.com",
            Metadata = new SortedDictionary<string, JsonDocument?>
            {
                ["key2"] = JsonSerializer.SerializeToDocument("new"),
                ["key3"] = JsonSerializer.SerializeToDocument("added")
            }
        };

        user.UpdateUserInfo(model);

        Assert.NotNull(user.Metadata);
        Assert.Equal(3, user.Metadata.Count);
        Assert.Equal("keep", user.Metadata["key1"]?.RootElement.GetString());
        Assert.Equal("new", user.Metadata["key2"]?.RootElement.GetString());
        Assert.Equal("added", user.Metadata["key3"]?.RootElement.GetString());
    }

    [Fact]
    public void UpdateUserInfo_UserCreateModel_ExplicitNullMetadataValueClearsSubmittedKey()
    {
        var user = new UserInfo
        {
            Metadata = new SortedDictionary<string, JsonDocument?>
            {
                ["key1"] = JsonSerializer.SerializeToDocument("keep"),
                ["key2"] = JsonSerializer.SerializeToDocument("old")
            }
        };
        var model = new UserCreateModel
        {
            UserName = "test",
            Password = "password",
            Email = "test@example.com",
            Metadata = new SortedDictionary<string, JsonDocument?>
            {
                ["key2"] = null
            }
        };

        user.UpdateUserInfo(model);

        Assert.NotNull(user.Metadata);
        Assert.True(user.Metadata.TryGetValue("key2", out var cleared));
        Assert.Null(cleared);
        Assert.Equal("keep", user.Metadata["key1"]?.RootElement.GetString());
    }

    [Fact]
    public void UpdateUserInfo_UserCreateModel_EmptyMetadataKeepsExistingKeys()
    {
        var user = new UserInfo
        {
            Metadata = new SortedDictionary<string, JsonDocument?>
            {
                ["key1"] = JsonSerializer.SerializeToDocument("keep")
            }
        };
        var model = new UserCreateModel
        {
            UserName = "test",
            Password = "password",
            Email = "test@example.com",
            Metadata = new SortedDictionary<string, JsonDocument?>()
        };

        user.UpdateUserInfo(model);

        Assert.NotNull(user.Metadata);
        Assert.Equal("keep", user.Metadata["key1"]?.RootElement.GetString());
    }

    [Fact]
    public void UpdateUserInfo_ProfileUpdateModel_NullMetadata_DoesNotUpdate()
    {
        var initialMetadata = new SortedDictionary<string, JsonDocument?>
        {
            ["key1"] = JsonSerializer.Deserialize<JsonDocument>("\"initial\"")
        };
        var user = new UserInfo { Metadata = initialMetadata };
        var model = new ProfileUpdateModel { Metadata = null };

        user.UpdateUserInfo(model);

        Assert.NotNull(user.Metadata);
        Assert.Equal("initial", user.Metadata["key1"]?.RootElement.GetString());
    }

    [Fact]
    public void Post_MemoryPackRoundTrip_IgnoresAuthorMetadata()
    {
        var post = new Post
        {
            Id = "test0001",
            Title = "Test Title",
            Summary = "Test Summary",
            Content = "Test Content",
            Author = new UserInfo
            {
                UserName = "author",
                Metadata = new SortedDictionary<string, JsonDocument?>
                {
                    ["key1"] = JsonSerializer.Deserialize<JsonDocument>("\"value1\"")
                }
            }
        };

        var bytes = MemoryPackSerializer.Serialize(post);
        var restored = MemoryPackSerializer.Deserialize<Post>(bytes);

        Assert.NotNull(restored);
        Assert.Equal(post.Title, restored.Title);
        Assert.NotNull(restored.Author);
        Assert.Equal("author", restored.Author.UserName);
        Assert.Null(restored.Author.Metadata);
    }
}
