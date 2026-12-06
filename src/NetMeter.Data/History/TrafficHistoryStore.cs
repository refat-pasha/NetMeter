using Microsoft.EntityFrameworkCore;
using NetMeter.Core.History;

namespace NetMeter.Data.History;

/// <summary>
/// SQLite-backed <see cref="ITrafficHistoryStore"/>.
/// </summary>
/// <remarks>
/// One <see cref="TrafficDbContext"/> serves the whole app, and EF Core forbids two
/// concurrent operations on one context. The monitor writes from its sampling thread
/// (a flush per scope at every minute rollover), the UI reads on its own thread, and
/// shutdown flushes while a chart query is in flight — so every operation passes through
/// one gate, and the context is only ever touched by one caller at a time.
/// </remarks>
public sealed class TrafficHistoryStore : ITrafficHistoryStore, IAsyncDisposable
{
    private const string ScopeMinuteIndexName = "IX_TrafficBuckets_ScopeId_MinuteUtcMs";

    private readonly TrafficDbContext _context;
    private readonly SemaphoreSlim _gate = new(1, 1);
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

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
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

            await EnsureScopeMinuteIndexAsync(cancellationToken).ConfigureAwait(false);

            _initialized = true;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Makes one row per (scope, minute) a database-level guarantee rather than an
    /// application-level hope.
    /// </summary>
    /// <remarks>
    /// The upsert is a read-then-write, so a concurrent double-flush of the same minute
    /// used to be able to insert two rows for it, after which every total double-counted
    /// that minute forever. The unique index makes that impossible; the delete first
    /// removes any duplicates an older build already wrote, because a unique index cannot
    /// be created over rows that violate it.
    /// </remarks>
    private async Task EnsureScopeMinuteIndexAsync(CancellationToken cancellationToken)
    {
        try
        {
            // Keep the newest row of each duplicate group: the later write is the one
            // that carried the fuller minute.
            await _context.Database.ExecuteSqlRawAsync(
                """
                DELETE FROM TrafficBuckets
                WHERE Id NOT IN (
                    SELECT MAX(Id) FROM TrafficBuckets
                    GROUP BY ScopeId, MinuteUtcMs
                );
                """,
                cancellationToken).ConfigureAwait(false);

            // Databases created by an older build carry a plain index of the same name;
            // it has to go before the unique one can take its place.
            await _context.Database.ExecuteSqlRawAsync(
                $"DROP INDEX IF EXISTS \"{ScopeMinuteIndexName}\";",
                cancellationToken).ConfigureAwait(false);

            await _context.Database.ExecuteSqlRawAsync(
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"{ScopeMinuteIndexName}\" "
                + "ON TrafficBuckets (ScopeId, MinuteUtcMs);",
                cancellationToken).ConfigureAwait(false);
        }
        catch (Microsoft.Data.Sqlite.SqliteException)
        {
            // A database that cannot be upgraded keeps working the way it always did:
            // losing the backstop is better than losing the history.
        }
    }

    /// <inheritdoc />
    public async Task UpsertBucketAsync(
        string scopeId,
        TrafficBucket bucket,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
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
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TrafficBucket>> GetBucketsAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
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
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<TrafficTotals> GetTotalsAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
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
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DatedTraffic>> GetDailyTotalsAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        TimeSpan dayStartOffset,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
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

            // Group on the day boundary rather than in SQL: SQLite has no DATE function
            // that understands a timezone offset, and the offset shifts the boundary off
            // the UTC midnight the raw millisecond arithmetic would give. Shifting before
            // dividing makes each group a calendar day in the offset's zone, and shifting
            // the key back expresses that group's start as a UTC instant.
            var offsetMs = (long)dayStartOffset.TotalMilliseconds;

            return buckets
                .GroupBy(entity => (entity.MinuteUtcMs + offsetMs) / MillisecondsPerDay)
                .Select(group => new DatedTraffic(
                    DateTimeOffset.FromUnixTimeMilliseconds((group.Key * MillisecondsPerDay) - offsetMs),
                    group.Sum(entity => entity.BytesReceived),
                    group.Sum(entity => entity.BytesSent)))
                .OrderBy(static daily => daily.PeriodStartUtc)
                .ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<PeakRates> GetPeakRatesAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scopeId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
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
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<int> PruneAsync(DateTimeOffset olderThanUtc, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var cutoffMs = olderThanUtc.ToUnixTimeMilliseconds();

            return await _context.Buckets
                .Where(entity => entity.MinuteUtcMs < cutoffMs)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private const long MillisecondsPerDay = 24L * 60 * 60 * 1000;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // Take the gate so a dispose cannot land in the middle of a query; the shutdown
        // path awaits the monitor's stop first, so this is a formality — but "formality"
        // is what the old fire-and-forget dispose assumed too.
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await _context.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        _gate.Dispose();
        GC.SuppressFinalize(this);
    }
}
