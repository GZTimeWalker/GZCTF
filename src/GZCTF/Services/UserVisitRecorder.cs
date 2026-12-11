using System.Collections.Concurrent;
using System.Net;
using Microsoft.EntityFrameworkCore;

namespace GZCTF.Services;

/// <summary>
/// Coalesce per-request visit information and flush it to the database in
/// batches instead of writing on the request path.
/// </summary>
public sealed class UserVisitRecorder(
    IServiceScopeFactory scopeFactory,
    ILogger<UserVisitRecorder> logger) : IHostedService, IDisposable
{
    private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(30);
    private readonly ConcurrentDictionary<Guid, VisitSnapshot> _pending = new();
    private readonly CancellationTokenSource _cts = new();
    private Task? _worker;
    private bool _disposed;

    public void Record(Guid userId, IPAddress? address)
    {
        var now = DateTimeOffset.UtcNow;
        _pending.AddOrUpdate(userId,
            _ => new VisitSnapshot(now, address),
            (_, current) => new VisitSnapshot(now, address ?? current.Address));
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _worker = Task.Run(() => FlushLoopAsync(_cts.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _cts.Cancel();

        if (_worker is not null)
        {
            try
            {
                await _worker;
            }
            catch (OperationCanceledException)
            {
            }
        }

        try
        {
            await FlushAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to flush pending visit records on shutdown");
        }
    }

    private async Task FlushLoopAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(FlushInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(token))
            {
                try
                {
                    await FlushAsync(token);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to flush visit records");
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task FlushAsync(CancellationToken token)
    {
        if (_pending.IsEmpty)
            return;

        var entries = _pending.ToArray();
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        foreach (var entry in entries)
        {
            if (!_pending.TryRemove(entry))
                continue;

            try
            {
                await UpdateAsync(context, entry.Key, entry.Value, token);
            }
            catch (OperationCanceledException)
            {
                _pending.TryAdd(entry.Key, entry.Value);
                throw;
            }
            catch (Exception ex)
            {
                _pending.TryAdd(entry.Key, entry.Value);
                logger.LogWarning(ex, "Failed to flush visit records, {PendingCount} users remain pending",
                    _pending.Count);
                break;
            }
        }
    }

    private static Task<int> UpdateAsync(AppDbContext context, Guid userId, VisitSnapshot snapshot,
        CancellationToken token)
    {
        var visitedAt = snapshot.VisitedAt;
        var query = context.Users.Where(u => u.Id == userId);

        return snapshot.Address is { } address
            ? query.ExecuteUpdateAsync(setters => setters
                .SetProperty(u => u.LastVisitedUtc, visitedAt)
                .SetProperty(u => u.IP, address), token)
            : query.ExecuteUpdateAsync(setters => setters
                .SetProperty(u => u.LastVisitedUtc, visitedAt), token);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _cts.Dispose();
    }

    private sealed record VisitSnapshot(DateTimeOffset VisitedAt, IPAddress? Address);
}
