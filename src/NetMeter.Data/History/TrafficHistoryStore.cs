using Microsoft.EntityFrameworkCore;
using NetMeter.Core.History;

namespace NetMeter.Data.History;

/// <summary>
/// SQLite-backed <see cref="ITrafficHistoryStore"/>.
/// </summary>
public sealed class TrafficHistoryStore : ITrafficHistoryStore, IAsyncDisposable
{
    private readonly TrafficDbContext _context;
    private bool _initialized;

    public TrafficHistoryStore(TrafficDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    /// <summary>Creates the schema if needed and switches the database to WAL mode.</summary>
    /// <remarks>
    /// WAL lets the monitor keep recording while the UI draws a chart, so neither blocks
    /// the other.
    /// </remarks>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
        {
            return;
        }

        await _context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await _context.Database.ExecuteSqlRawAsync(
                "PRAGMA journal_mode=WAL;",
                cancellationToken).ConfigureAwait(false);
        }
        catch (Microsoft.Data.Sqlite.SqliteException)
        {
            // Not fatal: the database still works, just with a plain rollback journal.
        }

        _initialized = true;
    }

    /// <inheritdoc />
    public async Task UpsertBucketAsync(
        string scopeId,
        TrafficBucket bucket,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        var minuteMs = bucket.MinuteUtc.ToUnixTimeMilliseconds();

        var existing = await _context.Buckets
            .FirstOrDefaultAsync(
                entity => entity.ScopeId == scopeId && entity.MinuteUtcMs == minuteMs,
                cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            await _context.Buckets.AddAsync(
                new TrafficBucketEntity
                {
                    ScopeId = scopeId,
                    MinuteUtcMs = minuteMs,
                    BytesReceived = bucket.BytesReceived,
                    BytesSent = bucket.BytesSent,
                    MaxReceivedBps = bucket.MaxReceivedBps,
                    MaxSentBps = bucket.MaxSentBps,
                    AverageReceivedBps = bucket.AverageReceivedBps,
                    AverageSentBps = bucket.AverageSentBps,
                },
                cancellationToken).ConfigureAwait(false);
        }
        else
        {
            // Revise the bucket in place: the monitor writes it again as more samples
            // arrive within the same minute.
            existing.BytesReceived = bucket.BytesReceived;
            existing.BytesSent = bucket.BytesSent;
            existing.MaxReceivedBps = bucket.MaxReceivedBps;
            existing.MaxSentBps = bucket.MaxSentBps;
            existing.AverageReceivedBps = bucket.AverageReceivedBps;
            existing.AverageSentBps = bucket.AverageSentBps;
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TrafficBucket>> GetBucketsAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        var fromMs = fromUtc.ToUnixTimeMilliseconds();
        var toMs = toUtc.ToUnixTimeMilliseconds();

        var buckets = await _context.Buckets
            .AsNoTracking()
            .Where(entity => entity.ScopeId == scopeId
                && entity.MinuteUtcMs >= fromMs
                && entity.MinuteUtcMs <= toMs)
            .OrderBy(entity => entity.MinuteUtcMs)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return buckets.Select(static entity => entity.ToBucket()).ToList();
    }

    /// <inheritdoc />
    public async Task<TrafficTotals> GetTotalsAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        var fromMs = fromUtc.ToUnixTimeMilliseconds();
        var toMs = toUtc.ToUnixTimeMilliseconds();

        // Aggregate in SQL rather than pulling every row into memory: a month of minute
        // buckets is ~43k rows, and a report covering several months would be millions.
        var totals = await _context.Buckets
            .AsNoTracking()
            .Where(entity => entity.ScopeId == scopeId
                && entity.MinuteUtcMs >= fromMs
                && entity.MinuteUtcMs <= toMs)
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Received = group.Sum(entity => entity.BytesReceived),
                Sent = group.Sum(entity => entity.BytesSent),
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return totals is null
            ? TrafficTotals.Empty
            : new TrafficTotals(totals.Received, totals.Sent);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DatedTraffic>> GetDailyTotalsAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        var fromMs = fromUtc.ToUnixTimeMilliseconds();
        var toMs = toUtc.ToUnixTimeMilliseconds();

        var buckets = await _context.Buckets
            .AsNoTracking()
            .Where(entity => entity.ScopeId == scopeId
                && entity.MinuteUtcMs >= fromMs
                && entity.MinuteUtcMs <= toMs)
            .OrderBy(entity => entity.MinuteUtcMs)
            .Select(entity => new { entity.MinuteUtcMs, entity.BytesReceived, entity.BytesSent })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Group on the day boundary rather than in SQL: SQLite has no DATE function that
        // understands a timezone offset, and the caller wants UTC midnight regardless.
        return buckets
            .GroupBy(entity => entity.MinuteUtcMs / MillisecondsPerDay)
            .Select(group => new DatedTraffic(
                DateTimeOffset.FromUnixTimeMilliseconds(group.Key * MillisecondsPerDay),
                group.Sum(entity => entity.BytesReceived),
                group.Sum(entity => entity.BytesSent)))
            .OrderBy(static daily => daily.PeriodStartUtc)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<PeakRates> GetPeakRatesAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        var fromMs = fromUtc.ToUnixTimeMilliseconds();
        var toMs = toUtc.ToUnixTimeMilliseconds();

        // MAX over the stored per-minute maxima, done in SQL so the answer does not depend
        // on loading a day of minutes into memory to reduce in managed code.
        var peak = await _context.Buckets
            .AsNoTracking()
            .Where(entity => entity.ScopeId == scopeId
                && entity.MinuteUtcMs >= fromMs
                && entity.MinuteUtcMs <= toMs)
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Received = group.Max(entity => entity.MaxReceivedBps),
                Sent = group.Max(entity => entity.MaxSentBps),
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return peak is null
            ? PeakRates.None
            : new PeakRates(peak.Received, peak.Sent);
    }

    /// <inheritdoc />
    public async Task<int> PruneAsync(DateTimeOffset olderThanUtc, CancellationToken cancellationToken = default)
    {
        var cutoffMs = olderThanUtc.ToUnixTimeMilliseconds();

        return await _context.Buckets
            .Where(entity => entity.MinuteUtcMs < cutoffMs)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private const long MillisecondsPerDay = 24L * 60 * 60 * 1000;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _context.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }
}
