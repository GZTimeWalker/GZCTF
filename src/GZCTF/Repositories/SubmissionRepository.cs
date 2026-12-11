using System.Linq.Expressions;
using GZCTF.Extensions;
using GZCTF.Hubs;
using GZCTF.Hubs.Clients;
using GZCTF.Repositories.Interface;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace GZCTF.Repositories;

public class SubmissionRepository(
    IHubContext<MonitorHub, IMonitorClient> hub,
    AppDbContext context) : RepositoryBase(context), ISubmissionRepository
{
    public async Task<Submission> AddSubmission(Submission submission, CancellationToken token = default)
    {
        await Context.AddAsync(submission, token);
        await Context.SaveChangesAsync(token);

        return submission;
    }

    public Task<Submission?> GetSubmission(int gameId, int challengeId, Guid userId, int submitId,
        CancellationToken token = default)
        => Context.Submissions.IgnoreAutoIncludes().Where(s =>
                s.Id == submitId && s.UserId == userId && s.GameId == gameId && s.ChallengeId == challengeId)
            .SingleOrDefaultAsync(token);

    public Task<int> CountSubmissions(int participationId, int challengeId, CancellationToken token = default) =>
        Context.Submissions.CountAsync(s =>
            s.ParticipationId == participationId && s.ChallengeId == challengeId, token);

    public Task<Submission[]> GetUncheckedFlags(CancellationToken token = default) =>
        Context.Submissions.Where(s => s.Status == AnswerResult.FlagSubmitted)
            .AsNoTracking().Include(e => e.Game).ToArrayAsync(token);

    public Task<Submission[]> GetSubmissions(Game game, AnswerResult? type = null, int count = 100, int skip = 0,
        CancellationToken token = default) =>
        GetSubmissionsByType(type).Where(s => s.GameId == game.Id).TakeAllIfZero(count, skip)
            .Select(DisplayProjection).ToArrayAsync(token);

    public Task<Submission[]> GetSubmissions(GameChallenge challenge, AnswerResult? type = null, int count = 100,
        int skip = 0, CancellationToken token = default) =>
        GetSubmissionsByType(type).Where(s => s.ChallengeId == challenge.Id).TakeAllIfZero(count, skip)
            .Select(DisplayProjection)
            .ToArrayAsync(token);

    public Task<Submission[]> GetSubmissions(Participation team, AnswerResult? type = null, int count = 100,
        int skip = 0, CancellationToken token = default) =>
        GetSubmissionsByType(type).Where(s => s.TeamId == team.TeamId).TakeAllIfZero(count, skip)
            .Select(DisplayProjection)
            .ToArrayAsync(token);

    public Task SendSubmission(Submission submission)
        => hub.Clients.Group($"Game_{submission.GameId}").ReceivedSubmissions(submission);


    private IQueryable<Submission> GetSubmissionsByType(AnswerResult? type = null)
    {
        var subs = Context.Submissions.AsNoTracking().IgnoreAutoIncludes();

        if (type is not null)
            subs = subs.Where(s => s.Status == type.Value);

        return subs.OrderByDescending(s => s.SubmitTimeUtc);
    }

    private static readonly Expression<Func<Submission, Submission>> DisplayProjection = s => new Submission
    {
        Id = s.Id,
        Answer = s.Answer,
        Status = s.Status,
        SubmitTimeUtc = s.SubmitTimeUtc,
        UserId = s.UserId,
        TeamId = s.TeamId,
        ParticipationId = s.ParticipationId,
        GameId = s.GameId,
        ChallengeId = s.ChallengeId,
        User = s.User == null
            ? null
            : new UserInfo
            {
                Id = s.User.Id,
                UserName = s.User.UserName,
                Email = s.User.Email
            },
        Team = new Team
        {
            Id = s.Team!.Id,
            Name = s.Team.Name
        },
        GameChallenge = new GameChallenge
        {
            Id = s.GameChallenge!.Id,
            Title = s.GameChallenge.Title
        }
    };
}
