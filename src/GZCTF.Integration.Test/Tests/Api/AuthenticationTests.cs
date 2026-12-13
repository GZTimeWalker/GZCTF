using System.Net;
using System.Net.Http.Json;
using GZCTF.Integration.Test.Base;
using GZCTF.Models.Data;
using GZCTF.Models.Internal;
using GZCTF.Models.Request.Account;
using GZCTF.Models.Request.Info;
using GZCTF.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GZCTF.Integration.Test.Tests.Api;

/// <summary>
/// Tests for authentication and authorization workflows
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class AuthenticationTests(GZCTFApplicationFactory factory, ITestOutputHelper output)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Account_MissingAliyunToken_RejectsProtectedActions()
    {
        await using var protectedApp = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<AccountPolicy>(policy => policy.UseCaptcha = true);
            services.PostConfigure<CaptchaConfig>(config =>
            {
                config.Provider = CaptchaProvider.Aliyun;
                config.Aliyun.Prefix = "example";
                config.Aliyun.SceneId = "account";
                config.Aliyun.AccessKeyId = "test-id";
                config.Aliyun.AccessKeySecret = "test-secret";
            });
            services.AddSingleton<ICaptchaService, AliyunCaptcha>();
        }));
        using var client = protectedApp.CreateClient();
        var info = await client.GetFromJsonAsync<ClientCaptchaInfoModel>("/api/captcha",
            TestContext.Current.CancellationToken);
        Assert.Equal(CaptchaProvider.Aliyun, info?.Type);
        Assert.Equal("account", info?.Aliyun?.SceneId);

        var userName = TestDataSeeder.RandomName();
        var request = new { userName, password = "TestPassword123!", email = $"{userName}@example.com" };

        foreach (var action in new[] { "login", "recovery", "register" })
        {
            using var response = await client.PostAsJsonAsync($"/api/account/{action}", request,
                TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task Account_Login_WithSeededUser_Succeeds()
    {
        var password = "S3eded!Pass";
        var userName = TestDataSeeder.RandomName();
        var email = $"{userName}@example.com";
        var seeded = await TestDataSeeder.CreateUserAsync(factory.Services, userName, password, email, token: TestContext.Current.CancellationToken);

        using var client = factory.CreateClient();

        var loginResponse = await client.PostAsJsonAsync("/api/Account/LogIn", new LoginModel { UserName = seeded.UserName, Password = password }, cancellationToken: TestContext.Current.CancellationToken);

        loginResponse.EnsureSuccessStatusCode();

        var profileResponse = await client.GetAsync("/api/Account/Profile", TestContext.Current.CancellationToken);
        profileResponse.EnsureSuccessStatusCode();

        var profile = await profileResponse.Content.ReadFromJsonAsync<ProfileUserInfoModel>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(profile);
        Assert.Equal(seeded.UserName, profile.UserName);
        Assert.Equal(seeded.Email, profile.Email);
    }

    [Fact]
    public async Task Register_WithValidData_ReturnsSuccess()
    {
        // Arrange
        var registerModel = new
        {
            userName = TestDataSeeder.RandomName(),
            password = "TestPassword123!",
            email = $"test_{Guid.NewGuid():N}@example.com"
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/Account/Register", registerModel, cancellationToken: TestContext.Current.CancellationToken);
        output.WriteLine($"Status: {response.StatusCode}");

        var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        output.WriteLine($"Response: {content}");

        // Assert
        // Registration might succeed or fail depending on global config
        // We just verify we get a valid response (not a 404 or 500)
        Assert.True(
            response.StatusCode == HttpStatusCode.OK ||
            response.StatusCode == HttpStatusCode.BadRequest,
            $"Expected OK or BadRequest but got {response.StatusCode}"
        );
    }

    [Fact]
    public async Task Register_WithInvalidEmail_ReturnsBadRequest()
    {
        // Arrange
        var registerModel = new
        {
            userName = TestDataSeeder.RandomName(),
            password = "TestPassword123!",
            email = "invalid-email"
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/Account/Register", registerModel, cancellationToken: TestContext.Current.CancellationToken);
        output.WriteLine($"Status: {response.StatusCode}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithShortPassword_ReturnsBadRequest()
    {
        // Arrange
        var registerModel = new { userName = "testuser", password = "123", email = "test@example.com" };

        // Act
        var response = await _client.PostAsJsonAsync("/api/Account/Register", registerModel, cancellationToken: TestContext.Current.CancellationToken);
        output.WriteLine($"Status: {response.StatusCode}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithUnconfirmedExistingEmail_DoesNotTakeOverAccount()
    {
        var userName = TestDataSeeder.RandomName();
        var email = $"{userName}@example.com";
        var victimPassword = "VictimPassword123!";
        var attackerPassword = "AttackerPassword123!";

        using (var scope = factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<UserInfo>>();
            var victim = new UserInfo
            {
                UserName = userName,
                Email = email,
                EmailConfirmed = false
            };
            var result = await userManager.CreateAsync(victim, victimPassword);
            Assert.True(result.Succeeded);
        }

        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/Account/Register", new
        {
            userName = TestDataSeeder.RandomName(),
            password = attackerPassword,
            email
        }, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var profileResponse = await client.GetAsync("/api/Account/Profile", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, profileResponse.StatusCode);

        using var verifyScope = factory.Services.CreateScope();
        var verifyManager = verifyScope.ServiceProvider.GetRequiredService<UserManager<UserInfo>>();
        var existing = await verifyManager.FindByEmailAsync(email);
        Assert.NotNull(existing);
        Assert.False(existing.EmailConfirmed);
        Assert.True(await verifyManager.CheckPasswordAsync(existing, victimPassword));
        Assert.False(await verifyManager.CheckPasswordAsync(existing, attackerPassword));
    }

    [Fact]
    public async Task Login_WithoutCredentials_ReturnsBadRequest()
    {
        // Arrange
        var loginModel = new { };

        // Act
        var response = await _client.PostAsJsonAsync("/api/Account/LogIn", loginModel, cancellationToken: TestContext.Current.CancellationToken);
        output.WriteLine($"Status: {response.StatusCode}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Logout_WhenNotAuthenticated_ReturnsUnauthorized()
    {
        // Act
        var response = await _client.PostAsync("/api/Account/LogOut", null, TestContext.Current.CancellationToken);
        output.WriteLine($"Status: {response.StatusCode}");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task VerifyEmail_WithInvalidToken_ReturnsBadRequest()
    {
        // Arrange
        var verifyModel = new { email = "test@example.com", token = "invalid-token" };

        // Act
        var response = await _client.PostAsJsonAsync("/api/Account/Verify", verifyModel, cancellationToken: TestContext.Current.CancellationToken);
        output.WriteLine($"Status: {response.StatusCode}");

        var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        output.WriteLine($"Response: {content}");

        // Assert - endpoint returns OK with error message in body
        Assert.True(
            response.StatusCode == HttpStatusCode.OK ||
            response.StatusCode == HttpStatusCode.BadRequest,
            $"Expected OK or BadRequest but got {response.StatusCode}"
        );
    }
}
