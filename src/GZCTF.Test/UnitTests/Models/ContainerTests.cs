using System;
using GZCTF.Models.Data;
using GZCTF.Models.Request.Admin;
using Xunit;

namespace GZCTF.Test.UnitTests.Models;

public class ContainerTests
{
    [Fact]
    public void Entry_UsesPublicHost_WhenConfigured()
    {
        var container = new Container
        {
            IP = "10.0.0.1",
            Port = 80,
            PublicHost = "challenge.example.com",
            PublicPort = 8080
        };

        Assert.Equal("challenge.example.com:8080", container.Entry);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Entry_FallsBackToContainerIP_WhenPublicHostUnset(string? publicHost)
    {
        var container = new Container
        {
            IP = "10.0.0.1",
            Port = 80,
            PublicHost = publicHost,
            PublicPort = 8080
        };

        Assert.Equal("10.0.0.1:8080", container.Entry);
    }

    [Fact]
    public void InstanceModel_FallsBackToContainerIP_WhenPublicHostEmpty()
    {
        var container = new Container
        {
            IP = "10.0.0.1",
            Port = 80,
            PublicHost = string.Empty,
            PublicPort = 8080
        };

        var model = ContainerInstanceModel.FromContainer(container);

        Assert.Equal("10.0.0.1", model.Host);
        Assert.Equal(8080, model.Port);
    }

    [Fact]
    public void Entry_ReturnsContainerId_WhenProxy()
    {
        var id = Guid.Parse("11111111-1111-4111-8111-111111111111");
        var container = new Container
        {
            Id = id,
            IsProxy = true,
            IP = "10.0.0.1",
            Port = 80,
            PublicHost = "challenge.example.com",
            PublicPort = 8080
        };

        Assert.Equal(id.ToString(), container.Entry);
    }

    [Fact]
    public void EntryAndInstanceModel_FallBackToContainerPort_WhenPublicPortUnset()
    {
        var container = new Container
        {
            IP = "10.0.0.1",
            Port = 80,
            PublicHost = null,
            PublicPort = null
        };

        var model = ContainerInstanceModel.FromContainer(container);

        Assert.Equal("10.0.0.1:80", container.Entry);
        Assert.Equal("10.0.0.1", model.Host);
        Assert.Equal(80, model.Port);
    }
}
