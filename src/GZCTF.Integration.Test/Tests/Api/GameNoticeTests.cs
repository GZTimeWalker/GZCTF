using System.Net.Http.Json;
using GZCTF.Integration.Test.Base;
using GZCTF.Models.Request.Account;
using GZCTF.Models.Request.Edit;
using GZCTF.Utils;
using Xunit;

namespace GZCTF.Integration.Test.Tests.Api;

/// <summary>
/// Integration tests for writing and reading game notices stored in jsonb
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class GameNoticeTests(GZCTFApplicationFactory factory)
{
    private const string AdminPassword = "Admin@Pass123";

    [Fact]
    public async Task Notices_JsonbRoundTrip_IsPubliclyReadable()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await TestDataSeeder.CreateUserAsync(factory.Services, TestDataSeeder.RandomName(),
            AdminPassword, role: Role.Admin, token: ct);

        using var adminClient = factory.CreateClient();
        var loginResponse = await adminClient.PostAsJsonAsync("/api/Account/LogIn",
            new LoginModel { UserName = admin.UserName, Password = AdminPassword }, ct);
        loginResponse.EnsureSuccessStatusCode();

        var game = await TestDataSeeder.CreateGameAsync(factory.Services,
            $"Notice Jsonb Game {Guid.NewGuid():N}", token: ct);
        var content = $"notice-{Guid.NewGuid():N}";

        var createResponse = await adminClient.PostAsJsonAsync($"/api/Edit/Games/{game.Id}/Notices",
            new GameNoticeModel { Content = content }, ct);
        createResponse.EnsureSuccessStatusCode();

        // Game notices are public once the game has started; reading them
        // exercises the jsonb Values column end to end.
        using var publicClient = factory.CreateClient();
        var noticesResponse = await publicClient.GetAsync($"/api/Game/{game.Id}/Notices", ct);
        noticesResponse.EnsureSuccessStatusCode();
        var body = await noticesResponse.Content.ReadAsStringAsync(ct);
        Assert.Contains(content, body);
    }
}
