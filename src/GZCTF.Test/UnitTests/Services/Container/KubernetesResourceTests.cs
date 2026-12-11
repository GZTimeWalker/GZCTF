using System.Collections.Generic;
using GZCTF.Models.Internal;
using GZCTF.Services.Container.Manager;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GZCTF.Test.UnitTests.Services.Container;

public class KubernetesResourceTests
{
    [Fact]
    public void DefaultRatiosKeepExistingRequestFloors()
    {
        var config = new ContainerConfig
        {
            CPUCount = 20,
            MemoryLimit = 4096,
            StorageLimit = 8192
        };
        var options = new KubernetesConfig();

        var resources = KubernetesManager.BuildResourceRequirements(config, options);

        Assert.Equal(new("2000m"), resources.Limits["cpu"]);
        Assert.Equal(new("4096Mi"), resources.Limits["memory"]);
        Assert.Equal(new("8192Mi"), resources.Limits["ephemeral-storage"]);
        Assert.Equal(new("10m"), resources.Requests["cpu"]);
        Assert.Equal(new("32Mi"), resources.Requests["memory"]);
    }

    [Fact]
    public void ConfiguredRatiosScaleHeavyContainersWhileKeepingSmallContainerFloors()
    {
        var options = new KubernetesConfig
        {
            CpuRequestRatio = 0.25,
            MemoryRequestRatio = 0.5
        };

        var heavy = KubernetesManager.BuildResourceRequirements(
            new ContainerConfig { CPUCount = 40, MemoryLimit = 4096, StorageLimit = 8192 },
            options);

        Assert.Equal(new("1000m"), heavy.Requests["cpu"]);
        Assert.Equal(new("2048Mi"), heavy.Requests["memory"]);

        var tiny = KubernetesManager.BuildResourceRequirements(
            new ContainerConfig { CPUCount = 1, MemoryLimit = 48, StorageLimit = 256 },
            options);

        Assert.Equal(new("25m"), tiny.Requests["cpu"]);
        Assert.Equal(new("32Mi"), tiny.Requests["memory"]);
    }

    [Fact]
    public void FullRatioMatchesLimitsAndSubFloorLimitsAreClamped()
    {
        var full = KubernetesManager.BuildResourceRequirements(
            new ContainerConfig { CPUCount = 5, MemoryLimit = 512, StorageLimit = 1024 },
            new KubernetesConfig { CpuRequestRatio = 1.0, MemoryRequestRatio = 1.0 });

        Assert.Equal(new("500m"), full.Requests["cpu"]);
        Assert.Equal(new("512Mi"), full.Requests["memory"]);

        var subFloor = KubernetesManager.BuildResourceRequirements(
            new ContainerConfig { CPUCount = 1, MemoryLimit = 16, StorageLimit = 128 },
            new KubernetesConfig());

        Assert.Equal(new("16Mi"), subFloor.Limits["memory"]);
        Assert.Equal(new("16Mi"), subFloor.Requests["memory"]);
    }

    [Theory]
    [InlineData(-0.5, 0.0)]
    [InlineData(0.0, 0.0)]
    [InlineData(0.25, 0.25)]
    [InlineData(1.5, 1.0)]
    [InlineData(double.NaN, 0.0)]
    [InlineData(double.NegativeInfinity, 0.0)]
    [InlineData(double.PositiveInfinity, 1.0)]
    public void KubernetesConfigClampsOutOfRangeRatios(double input, double expected)
    {
        var options = new KubernetesConfig
        {
            CpuRequestRatio = input,
            MemoryRequestRatio = input
        };

        Assert.Equal(expected, options.CpuRequestRatio);
        Assert.Equal(expected, options.MemoryRequestRatio);
    }

    [Fact]
    public void ConfigurationBindingPopulatesRequestRatios()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ContainerProvider:KubernetesConfig:CpuRequestRatio"] = "0.2",
                ["ContainerProvider:KubernetesConfig:MemoryRequestRatio"] = "0.5"
            })
            .Build();

        var provider = configuration.GetSection(nameof(ContainerProvider)).Get<ContainerProvider>();

        Assert.NotNull(provider?.KubernetesConfig);
        Assert.Equal(0.2, provider.KubernetesConfig.CpuRequestRatio);
        Assert.Equal(0.5, provider.KubernetesConfig.MemoryRequestRatio);
    }
}
