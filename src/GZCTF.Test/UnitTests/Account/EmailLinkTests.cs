using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GZCTF.Controllers;
using GZCTF.Extensions.Startup;
using GZCTF.Models;
using GZCTF.Models.Data;
using GZCTF.Models.Internal;
using GZCTF.Models.Request.Account;
using GZCTF.Models.Request.Info;
using GZCTF.Services;
using GZCTF.Services.Cache;
using GZCTF.Services.Config;
using GZCTF.Services.Mail;
using GZCTF.Utils;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GZCTF.Test.UnitTests.Account;

public sealed class EmailLinkTests
{
    [Theory]
    [InlineData("https://ctf.example.com", "https://ctf.example.com")]
    [InlineData("  https://ctf.example.com/  ", "https://ctf.example.com")]
    [InlineData("https://ctf.example.com:8443/", "https://ctf.example.com:8443")]
    [InlineData("https://example.com/ctf/", "https://example.com/ctf")]
    [InlineData("http://[::1]:8080/", "http://[::1]:8080")]
    public void TryBuildEmailLink_UsesConfiguredSiteUrl_AndIgnoresRequestHost(string configuredSiteUrl,
        string expectedBase)
    {
        var ok = AccountController.TryBuildEmailLink(
            configuredSiteUrl,
            fallbackScheme: "http",
            fallbackHost: new HostString("untrusted.host.invalid"),
            action: "reset",
            token: "sample-token==",
            email: "alice@example.com",
            out var link);

        Assert.True(ok);
        Assert.StartsWith($"{expectedBase}/account/reset?", link, StringComparison.Ordinal);
        Assert.DoesNotContain("untrusted.host.invalid", link, StringComparison.OrdinalIgnoreCase);

        var model = new GlobalConfig { SiteUrl = configuredSiteUrl };
        var results = new List<ValidationResult>();
        Assert.True(Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryBuildEmailLink_FallsBackToRequestHost_WhenSiteUrlIsUnconfigured(string? configuredSiteUrl)
    {
        var ok = AccountController.TryBuildEmailLink(
            configuredSiteUrl,
            fallbackScheme: "https",
            fallbackHost: new HostString("ctf.local", 8443),
            action: "verify",
            token: "verify-token",
            email: "bob@example.com",
            out var link);

        Assert.True(ok);
        Assert.StartsWith("https://ctf.local:8443/account/verify?", link, StringComparison.Ordinal);

        var model = new GlobalConfig { SiteUrl = configuredSiteUrl };
        var results = new List<ValidationResult>();
        Assert.True(Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true));
    }

    [Theory]
    [InlineData("ctf.example.com")]
    [InlineData("ftp://ctf.example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:pass@ctf.example.com")]
    [InlineData("https://ctf.example.com?next=1")]
    [InlineData("https://ctf.example.com#frag")]
    [InlineData("https://ctf.example.com\\@other.example")]
    [InlineData("https://ctf.example.com//nested")]
    public void TryBuildEmailLink_FailsClosed_AndRejectsValidation_WhenSiteUrlIsMalformed(string invalidSiteUrl)
    {
        var ok = AccountController.TryBuildEmailLink(
            invalidSiteUrl,
            fallbackScheme: "http",
            fallbackHost: new HostString("untrusted.host.invalid"),
            action: "reset",
            token: "token",
            email: "alice@example.com",
            out var link);

        Assert.False(ok);
        Assert.Equal(string.Empty, link);

        var model = new GlobalConfig { SiteUrl = invalidSiteUrl };
        var results = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true));
        Assert.Contains(results, r => r.MemberNames is not null && string.Join(",", r.MemberNames).Contains(nameof(GlobalConfig.SiteUrl)));
    }

    [Fact]
    public void TryBuildEmailLink_UrlEscapesQueryParameters_ForUrlSearchParamsRoundTrip()
    {
        // 'alice~1@example.com' encodes to Base64 containing '+' and '==', which query parsers decode to spaces if unescaped.
        const string rawEmail = "alice~1@example.com";
        const string rawToken = "tok+with/special=chars==";
        Assert.Contains('+', Codec.Base64.Encode(rawEmail));

        var ok = AccountController.TryBuildEmailLink(
            "https://ctf.example.com",
            fallbackScheme: "http",
            fallbackHost: new HostString("localhost"),
            action: "confirm",
            token: rawToken,
            email: rawEmail,
            out var link);

        Assert.True(ok);
        var query = QueryHelpers.ParseQuery(new Uri(link).Query);
        Assert.Equal(rawToken, query["token"].ToString());
        Assert.Equal(rawEmail, Codec.Base64.Decode(query["email"].ToString()));
    }

    [Fact]
    public void DefaultGlobalConfig_OmitsNullSiteUrlFromInitialSeed_AndBindsFromConfiguration()
    {
        var seeded = ConfigService.GetConfigs(new GlobalConfig());
        Assert.DoesNotContain(seeded, c => c.ConfigKey == $"{nameof(GlobalConfig)}:{nameof(GlobalConfig.SiteUrl)}");

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{nameof(GlobalConfig)}:{nameof(GlobalConfig.SiteUrl)}"] = "https://ctf.example.org"
            })
            .Build();

        var bound = configuration.GetSection(nameof(GlobalConfig)).Get<GlobalConfig>();
        Assert.Equal("https://ctf.example.org", bound?.SiteUrl);
    }

    [Fact]
    public async Task Recovery_UsesConfiguredSiteUrl_AndResetsPasswordEndToEnd()
    {
        using var harness = new AccountHarness(siteUrl: "https://ctf.university.edu/");

        var recoveryResult = await harness.InvokeAsync(
            c => c.Recovery(new RecoveryModel { Email = harness.User.Email }),
            requestHost: "untrusted-header.invalid");

        Assert.IsType<OkObjectResult>(recoveryResult);
        Assert.NotNull(harness.MailSender.LastLink);

        var uri = new Uri(harness.MailSender.LastLink!);
        Assert.Equal("https", uri.Scheme);
        Assert.Equal("ctf.university.edu", uri.Host);
        Assert.Equal("/account/reset", uri.AbsolutePath);

        var query = QueryHelpers.ParseQuery(uri.Query);
        var resetResult = await harness.InvokeAsync(c => c.PasswordReset(new PasswordResetModel
        {
            RToken = query["token"].ToString(),
            Email = query["email"].ToString(),
            Password = "NewSecurePassword123!"
        }));

        Assert.IsType<OkResult>(resetResult);
        Assert.True(await harness.UserManager.CheckPasswordAsync(harness.User, "NewSecurePassword123!"));
    }

    [Fact]
    public async Task Recovery_ReturnsBadRequest_AndDoesNotSendMail_WhenConfiguredSiteUrlIsInvalid()
    {
        using var harness = new AccountHarness(siteUrl: "not-a-valid-origin");

        var result = await harness.InvokeAsync(
            c => c.Recovery(new RecoveryModel { Email = harness.User.Email }),
            requestHost: "untrusted-header.invalid");

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode ?? StatusCodes.Status400BadRequest);
        Assert.Null(harness.MailSender.LastLink);
    }

    private sealed class RecordingMailSender : IMailSender
    {
        public string? LastLink { get; private set; }

        public Task SendMailContent(MailContent content) => Task.CompletedTask;

        public bool SendConfirmEmailUrl(string? userName, string? email, string? confirmLink,
            IStringLocalizer<Program> localizer, IOptionsSnapshot<GlobalConfig> options)
        {
            LastLink = confirmLink;
            return true;
        }

        public bool SendChangeEmailUrl(string? userName, string? email, string? resetLink,
            IStringLocalizer<Program> localizer, IOptionsSnapshot<GlobalConfig> options)
        {
            LastLink = resetLink;
            return true;
        }

        public bool SendResetPasswordUrl(string? userName, string? email, string? resetLink,
            IStringLocalizer<Program> localizer, IOptionsSnapshot<GlobalConfig> options)
        {
            LastLink = resetLink;
            return true;
        }
    }

    private sealed class NoopCaptchaService : ICaptchaService
    {
        public ClientCaptchaInfoModel ClientInfo() => new();
        public Task<bool> VerifyAsync(ModelWithCaptcha model, HttpContext context, CancellationToken token = default) =>
            Task.FromResult(true);
    }

    private sealed class InMemoryUserStore : IUserPasswordStore<UserInfo>, IUserEmailStore<UserInfo>,
        IUserSecurityStampStore<UserInfo>
    {
        private readonly List<UserInfo> _users = [];

        public void Dispose() { }
        public Task<string> GetUserIdAsync(UserInfo user, CancellationToken token) => Task.FromResult(user.Id.ToString());
        public Task<string?> GetUserNameAsync(UserInfo user, CancellationToken token) => Task.FromResult(user.UserName);
        public Task SetUserNameAsync(UserInfo user, string? name, CancellationToken token)
        {
            user.UserName = name;
            return Task.CompletedTask;
        }

        public Task<string?> GetNormalizedUserNameAsync(UserInfo user, CancellationToken token) =>
            Task.FromResult(user.NormalizedUserName);

        public Task SetNormalizedUserNameAsync(UserInfo user, string? normalizedName, CancellationToken token)
        {
            user.NormalizedUserName = normalizedName;
            return Task.CompletedTask;
        }

        public Task<IdentityResult> CreateAsync(UserInfo user, CancellationToken token)
        {
            if (user.Id == Guid.Empty)
                user.Id = Guid.NewGuid();
            _users.Add(user);
            return Task.FromResult(IdentityResult.Success);
        }

        public Task<IdentityResult> UpdateAsync(UserInfo user, CancellationToken token) =>
            Task.FromResult(IdentityResult.Success);

        public Task<IdentityResult> DeleteAsync(UserInfo user, CancellationToken token)
        {
            _users.Remove(user);
            return Task.FromResult(IdentityResult.Success);
        }

        public Task<UserInfo?> FindByIdAsync(string userId, CancellationToken token) =>
            Task.FromResult(_users.SingleOrDefault(u => u.Id.ToString() == userId));

        public Task<UserInfo?> FindByNameAsync(string normalizedUserName, CancellationToken token) =>
            Task.FromResult(_users.SingleOrDefault(u => u.NormalizedUserName == normalizedUserName));

        public Task SetPasswordHashAsync(UserInfo user, string? passwordHash, CancellationToken token)
        {
            user.PasswordHash = passwordHash;
            return Task.CompletedTask;
        }

        public Task<string?> GetPasswordHashAsync(UserInfo user, CancellationToken token) =>
            Task.FromResult(user.PasswordHash);

        public Task<bool> HasPasswordAsync(UserInfo user, CancellationToken token) =>
            Task.FromResult(!string.IsNullOrEmpty(user.PasswordHash));

        public Task SetEmailAsync(UserInfo user, string? email, CancellationToken token)
        {
            user.Email = email;
            return Task.CompletedTask;
        }

        public Task<string?> GetEmailAsync(UserInfo user, CancellationToken token) => Task.FromResult(user.Email);

        public Task<bool> GetEmailConfirmedAsync(UserInfo user, CancellationToken token) =>
            Task.FromResult(user.EmailConfirmed);

        public Task SetEmailConfirmedAsync(UserInfo user, bool confirmed, CancellationToken token)
        {
            user.EmailConfirmed = confirmed;
            return Task.CompletedTask;
        }

        public Task<UserInfo?> FindByEmailAsync(string normalizedEmail, CancellationToken token) =>
            Task.FromResult(_users.SingleOrDefault(u => u.NormalizedEmail == normalizedEmail));

        public Task<string?> GetNormalizedEmailAsync(UserInfo user, CancellationToken token) =>
            Task.FromResult(user.NormalizedEmail);

        public Task SetNormalizedEmailAsync(UserInfo user, string? normalizedEmail, CancellationToken token)
        {
            user.NormalizedEmail = normalizedEmail;
            return Task.CompletedTask;
        }

        public Task SetSecurityStampAsync(UserInfo user, string stamp, CancellationToken token)
        {
            user.SecurityStamp = stamp;
            return Task.CompletedTask;
        }

        public Task<string?> GetSecurityStampAsync(UserInfo user, CancellationToken token) =>
            Task.FromResult(user.SecurityStamp);
    }

    private sealed class AccountHarness : IDisposable
    {
        private readonly ServiceProvider _services;
        public UserManager<UserInfo> UserManager { get; }
        public RecordingMailSender MailSender { get; } = new();
        public UserInfo User { get; } = new()
        {
            UserName = "alice",
            Email = "alice~1@example.com",
            EmailConfirmed = true
        };

        public AccountHarness(string? siteUrl)
        {
            var builder = WebApplication.CreateBuilder();
            builder.Environment.EnvironmentName = "Production";
            builder.ConfigureIdentity();
            builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
            builder.Services.AddLocalization(o => o.ResourcesPath = "Resources");
            builder.Services.AddDistributedMemoryCache();
            builder.Services.AddSingleton<CacheHelper>();
            builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql());
            builder.Services.AddSingleton<IUserStore<UserInfo>, InMemoryUserStore>();
            builder.Services.AddSingleton<IMailSender>(MailSender);
            builder.Services.AddSingleton<ICaptchaService, NoopCaptchaService>();
            builder.Services.AddScoped<CurrentUserAccessor>();
            builder.Services.AddSingleton<UserVisitRecorder>();
            builder.Services.Configure<AccountPolicy>(o =>
            {
                o.EmailConfirmationRequired = true;
                o.UseCaptcha = false;
            });
            builder.Services.Configure<GlobalConfig>(o => o.SiteUrl = siteUrl);
            builder.Services.AddOptions<ManagedConfig>();
            builder.Services.AddScoped<IConfigService>(sp => new ConfigService(
                null!,
                sp.GetRequiredService<Microsoft.Extensions.Caching.Distributed.IDistributedCache>(),
                NullLogger<ConfigService>.Instance,
                sp.GetRequiredService<IOptionsSnapshot<GlobalConfig>>(),
                sp.GetRequiredService<IOptionsSnapshot<ManagedConfig>>(),
                builder.Configuration));

            _services = builder.Services.BuildServiceProvider();
            UserManager = _services.GetRequiredService<UserManager<UserInfo>>();
            var created = UserManager.CreateAsync(User, "InitialPassword123!").GetAwaiter().GetResult();
            Assert.True(created.Succeeded);
        }

        public async Task<IActionResult> InvokeAsync(Func<AccountController, Task<IActionResult>> call,
            string requestHost = "ctf.local")
        {
            await using var scope = _services.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var httpContext = new DefaultHttpContext
            {
                RequestServices = sp
            };
            httpContext.Request.Scheme = "http";
            httpContext.Request.Host = new HostString(requestHost);

            var controller = new AccountController(
                sp.GetRequiredService<IMailSender>(),
                null!,
                sp.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(),
                sp.GetRequiredService<ICaptchaService>(),
                sp.GetRequiredService<IConfigService>(),
                sp.GetRequiredService<IOptionsSnapshot<AccountPolicy>>(),
                sp.GetRequiredService<IOptionsSnapshot<GlobalConfig>>(),
                sp.GetRequiredService<UserManager<UserInfo>>(),
                sp.GetRequiredService<CurrentUserAccessor>(),
                sp.GetRequiredService<SignInManager<UserInfo>>(),
                NullLogger<AccountController>.Instance,
                sp.GetRequiredService<IStringLocalizer<Program>>())
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext }
            };

            return await call(controller);
        }

        public void Dispose() => _services.Dispose();
    }
}
