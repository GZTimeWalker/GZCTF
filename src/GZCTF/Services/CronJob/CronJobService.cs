using System.Reflection;
using Cronos;
using GZCTF.Services.Cache;

namespace GZCTF.Services.CronJob;

public delegate Task CronJob(AsyncServiceScope scope, ILogger<CronJobService> logger);

public record CronJobEntry(CronJob Job, CronExpression Expression);

public class CronJobService(IAtomicCache cache, IServiceScopeFactory provider, ILogger<CronJobService> logger)
    : IHostedService, IDisposable
{
    private static readonly TimeSpan LockExpiry = TimeSpan.FromMinutes(2);
    private readonly byte[] _lockToken = Guid.NewGuid().ToByteArray();
    private readonly Dictionary<string, CronJobEntry> _jobs = [];
    private readonly Lock _jobsLock = new();
    private bool _disposed;
    private bool _holdLock;
    private Timer? _timer;

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _timer?.Dispose();
        GC.SuppressFinalize(this);
    }

    public async Task StartAsync(CancellationToken token)
    {
        if (await TryHoldLock())
            LaunchCronJob();
        else
            LaunchWatchDog();
    }

    public Task StopAsync(CancellationToken token)
    {
        StopCronJob();
        return DropLock();
    }

    ~CronJobService()
    {
        Dispose();
    }

    /// <summary>
    /// Add a job to the cron job service
    /// </summary>
    public bool AddJob(CronJob job)
    {
        lock (_jobsLock)
        {
            var (name, entry) = job.ToEntry();
            if (!_jobs.TryAdd(name, entry))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Remove a job from the cron job service
    /// </summary>
    /// <param name="job"></param>
    public bool RemoveJob(string job)
    {
        lock (_jobsLock)
        {
            if (!_jobs.Remove(job))
                return false;
        }

        return true;
    }

    private void LaunchCronJob()
    {
        var methods = typeof(RuntimeCronJobs).GetMethods(BindingFlags.Static | BindingFlags.Public);
        foreach (var method in methods)
        {
            var attr = method.GetCustomAttribute<CronJobAttribute>();
            if (attr is null)
                continue;

            AddJob(method.CreateDelegate<CronJob>());
        }

        _timer = new Timer(_ => Task.Run(Execute),
            null, TimeSpan.FromSeconds(60 - DateTime.UtcNow.Second), TimeSpan.FromMinutes(1));

        logger.SystemLog(StaticLocalizer[nameof(Resources.Program.CronJob_Started)],
            TaskStatus.Success, LogLevel.Debug);
    }

    private void StopCronJob()
    {
        _timer?.Change(Timeout.Infinite, 0);
        lock (_jobsLock)
        {
            _jobs.Clear();
        }

        logger.SystemLog(StaticLocalizer[nameof(Resources.Program.CronJob_Stopped)], TaskStatus.Exit,
            LogLevel.Debug);
    }

    private async Task<bool> TryHoldLock()
    {
        if (_holdLock)
            return true;

        _holdLock = await cache.TryAddAsync(CacheKey.CronJobLock, _lockToken, LockExpiry);
        return _holdLock;
    }

    private async Task DropLock()
    {
        if (!_holdLock)
            return;

        await cache.RemoveIfEqualAsync(CacheKey.CronJobLock, _lockToken);
        _holdLock = false;
    }

    private void LaunchWatchDog()
    {
        var delay = Random.Shared.Next(30, 120);

        _timer = new Timer(async void (_) =>
        {
            try
            {
                if (!await TryHoldLock())
                    return;

                _timer?.Change(Timeout.Infinite, 0);
                LaunchCronJob();
            }
            catch (Exception e)
            {
                logger.SystemLog(StaticLocalizer[nameof(Resources.Program.CronJob_ExecuteFailed),
                        "WatchDog", e.Message],
                    TaskStatus.Failed, LogLevel.Warning);
            }
        }, null, TimeSpan.FromSeconds(delay), TimeSpan.FromMinutes(5));

        logger.SystemLog(StaticLocalizer[nameof(Resources.Program.CronJob_LaunchedWatchDog)],
            TaskStatus.Pending, LogLevel.Debug);
    }

    private async Task Execute()
    {
        var now = DateTime.UtcNow;
        var last = now - TimeSpan.FromSeconds(30);
        List<Task> handles = [];

        if (!await cache.RefreshIfEqualAsync(CacheKey.CronJobLock, _lockToken, LockExpiry))
        {
            _holdLock = false;
            if (!await TryHoldLock())
                return;
        }

        lock (_jobsLock)
        {
            foreach (var (job, entry) in _jobs)
            {
                if (entry.Expression.GetNextOccurrence(last) is not { } next ||
                    Math.Abs((next - now).TotalSeconds) > 30D)
                    continue;

                handles.Add(Task.Run(async () =>
                {
                    await using var scope = provider.CreateAsyncScope();

                    try
                    {
                        await entry.Job(scope, logger);
                    }
                    catch (Exception e)
                    {
                        logger.SystemLog(
                            StaticLocalizer[nameof(Resources.Program.CronJob_ExecuteFailed), job, e.Message],
                            TaskStatus.Failed, LogLevel.Warning);
                    }
                }));
            }
        }

        await Task.WhenAll(handles);
    }
}
