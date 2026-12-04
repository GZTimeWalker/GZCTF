using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GZCTF.Integration.Test.Base;
using GZCTF.Models.Request.Account;
using Xunit;

namespace GZCTF.Integration.Test.Tests.Api;

/// <summary>
/// Conditional requests to the per-team game details
/// </summary>
[Collection(nameof(IntegrationTestCollection))]
public class GameDetailsCacheTests(GZCTFApplicationFactory factory)
{
    private const string Password = "User@Pass123";

    /// <summary>
    /// A browser shares its HTTP cache between the accounts used in it, so after switching accounts
    /// it revalidates the previous team's cached details. That must not be answered with 304.
    /// </summary>
    [Fact]
    public async Task Details_AfterSwitchingAccount_DoesNotRevalidatePreviousTeam()
    {
        var token = TestContext.Current.CancellationToken;
        var game = await TestDataSeeder.CreateGameAsync(factory.Services, TestDataSeeder.RandomName(), token: token);
        var (userOne, teamOne) = await JoinAsync(game.Id, token);
        var (userTwo, teamTwo) = await JoinAsync(game.Id, token);

        // One client plays the role of one browser
        using var client = factory.CreateClient();
        await LogIn(client, userOne, token);

        var first = await client.GetAsync($"/api/Game/{game.Id}/Details", token);
        first.EnsureSuccessStatusCode();
        Assert.Equal(teamOne.Id, await TeamIdOf(first, token));
        var eTag = first.Headers.ETag;
        Assert.NotNull(eTag);

        // The same account may revalidate its own cached details
        using var revalidated = await GetDetails(client, game.Id, eTag, token);
        Assert.Equal(HttpStatusCode.NotModified, revalidated.StatusCode);

        var logOut = await client.PostAsync("/api/Account/LogOut", null, token);
        logOut.EnsureSuccessStatusCode();
        await LogIn(client, userTwo, token);

        using var second = await GetDetails(client, game.Id, eTag, token);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(teamTwo.Id, await TeamIdOf(second, token));
    }

    private async Task<(TestDataSeeder.SeededUser User, TestDataSeeder.SeededTeam Team)> JoinAsync(int gameId,
        CancellationToken token)
    {
        var user = await TestDataSeeder.CreateUserAsync(factory.Services, TestDataSeeder.RandomName(), Password,
            token: token);
        var team = await TestDataSeeder.CreateTeamAsync(factory.Services, user.Id, TestDataSeeder.RandomName(),
            token: token);
        await TestDataSeeder.JoinGameAsync(factory.Services, gameId, team.Id, user.Id, token: token);
        return (user, team);
    }

    private static async Task LogIn(HttpClient client, TestDataSeeder.SeededUser user, CancellationToken token)
    {
        var response = await client.PostAsJsonAsync("/api/Account/LogIn",
            new LoginModel { UserName = user.UserName, Password = Password }, token);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<HttpResponseMessage> GetDetails(HttpClient client, int gameId,
        System.Net.Http.Headers.EntityTagHeaderValue eTag, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/Game/{gameId}/Details");
        request.Headers.IfNoneMatch.Add(eTag);
        return await client.SendAsync(request, token);
    }

    private static async Task<int> TeamIdOf(HttpResponseMessage response, CancellationToken token)
    {
        var details = await response.Content.ReadFromJsonAsync<JsonElement>(token);
        return details.GetProperty("rank").GetProperty("id").GetInt32();
    }
}
