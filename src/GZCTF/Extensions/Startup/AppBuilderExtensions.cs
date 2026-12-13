using GZCTF.Services.Cache;
using Microsoft.AspNetCore.SignalR.StackExchangeRedis;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Serilog;
using StackExchange.Redis;

namespace GZCTF.Extensions.Startup;

internal static class AppBuilderExtensions
{
    extension(WebApplicationBuilder builder)
    {
        internal void ConfigureWebHost()
        {
            builder.Services.ConfigureHttpJsonOptions(options =>
            {
                options.SerializerOptions.ConfigCustomSerializerOptions();
            });

            builder.Services.AddLocalization(options => options.ResourcesPath = "Resources")
                .Configure<RequestLocalizationOptions>(options =>
                {
                    options
                        .AddSupportedCultures(SupportedCultures)
                        .AddSupportedUICultures(SupportedCultures);

                    options.ApplyCurrentCultureToResponseHeaders = true;
                });

            builder.WebHost.ConfigureKestrel(options =>
            {
                var kestrelSection = builder.Configuration.GetSection("Kestrel");
                options.Configure(kestrelSection);
                kestrelSection.Bind(options);
            }).UseKestrel(options =>
            {
                options.ListenAnyIP(ServerPort);
                options.ListenAnyIP(MetricPort);
            });

            builder.Logging.ClearProviders();
            builder.Logging.SetMinimumLevel(LogLevel.Trace);
            builder.Logging.AddSerilog(dispose: true);
            builder.Host.UseSerilog(dispose: true);
            builder.Configuration.AddEnvironmentVariables("GZCTF_");

            builder.Services.AddServiceDiscovery();
            builder.Services.ConfigureHttpClientDefaults(http =>
            {
                http.AddStandardResilienceHandler();
                http.AddServiceDiscovery();
            });
        }

        internal void ConfigureCacheAndSignalR()
        {
            var signalrBuilder = builder.Services.AddSignalR().AddJsonProtocol(options =>
            {
                options.PayloadSerializerOptions.ConfigCustomSerializerOptions();
            });

            var connectionString = builder.Configuration.GetConnectionString("RedisCache");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                builder.Services.AddDistributedMemoryCache();
                builder.Services.AddSingleton<IAtomicCache, MemoryAtomicCache>();
            }
            else
            {
                var channelPrefix = new RedisChannel("GZCTF", RedisChannel.PatternMode.Literal);

                builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
                {
                    var options = ConfigurationOptions.Parse(connectionString);
                    options.AbortOnConnectFail = false;
                    options.ChannelPrefix = channelPrefix;
                    return ConnectionMultiplexer.Connect(options);
                });

                builder.Services.AddStackExchangeRedisCache(options =>
                {
                    options.InstanceName = CacheKey.KeyPrefix;
                });
                builder.Services.AddSingleton<IAtomicCache, RedisAtomicCache>();
                builder.Services.AddOptions<RedisCacheOptions>()
                    .Configure<IConnectionMultiplexer>((options, redis) =>
                    {
                        options.ConnectionMultiplexerFactory = () => Task.FromResult(redis);
                    });

                signalrBuilder.AddStackExchangeRedis(connectionString, options =>
                {
                    options.Configuration.ChannelPrefix = channelPrefix;
                });

                builder.Services.AddOptions<RedisOptions>()
                    .Configure<IConnectionMultiplexer>((options, redis) =>
                    {
                        options.ConnectionFactory = _ => Task.FromResult(redis);
                    });
            }

            builder.Services.AddMemoryCache();
        }
    }
}
