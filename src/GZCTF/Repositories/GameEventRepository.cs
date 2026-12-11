using System.Linq.Expressions;
using GZCTF.Hubs;
using GZCTF.Hubs.Clients;
using GZCTF.Repositories.Interface;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace GZCTF.Repositories;

public class GameEventRepository(
    IHubContext<MonitorHub, IMonitorClient> hub,
    AppDbContext context) : RepositoryBase(context), IGameEventRepository
{
    public async Task<GameEvent> AddEvent(GameEvent gameEvent, CancellationToken token = default)
    {
        await Context.AddAsync(gameEvent, token);
        await SaveAsync(token);

        gameEvent = await Context.GameEvents.AsNoTracking().IgnoreAutoIncludes()
            .Where(s => s.Id == gameEvent.Id)
            .Select(EventProjection)
            .SingleAsync(token);

        await hub.Clients.Group($"Game_{gameEvent.GameId}").ReceivedGameEvent(gameEvent);

        return gameEvent;
    }

    public Task<GameEvent[]> GetEvents(int gameId, bool hideContainer = false, int count = 50, int skip = 0,
        CancellationToken token = default)
    {
        var data = Context.GameEvents.AsNoTracking().IgnoreAutoIncludes().Where(e => e.GameId == gameId);

        if (hideContainer)
            data = data.Where(e => e.Type != EventType.ContainerStart && e.Type != EventType.ContainerDestroy);

        return data.OrderByDescending(e => e.PublishTimeUtc).Skip(skip).Take(count)
            .Select(EventProjection).ToArrayAsync(token);
    }

    private static readonly Expression<Func<GameEvent, GameEvent>> EventProjection = e => new GameEvent
    {
        Id = e.Id,
        PublishTimeUtc = e.PublishTimeUtc,
        UserId = e.UserId,
        TeamId = e.TeamId,
        GameId = e.GameId,
        Type = e.Type,
        Values = e.Values,
        User = e.User == null
            ? null
            : new UserInfo
            {
                Id = e.User.Id,
                UserName = e.User.UserName
            },
        Team = new Team
        {
            Id = e.Team!.Id,
            Name = e.Team.Name
        }
    };
}
