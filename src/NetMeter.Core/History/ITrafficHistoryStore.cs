namespace NetMeter.Core.History;

/// <summary>Stores and retrieves recorded traffic.</summary>
public interface ITrafficHistoryStore
{
    /// <summary>Creates the backing store if it does not exist yet. Called once at startup.</summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Records one minute of traffic for an interface. Replaces any bucket already written
    /// for that minute, so the monitor can revise it as more samples arrive.
    /// </summary>
    Task UpsertBucketAsync(
        string scopeId,
        TrafficBucket bucket,
        CancellationToken cancellationToken = default);

    /// <summary>Returns the buckets for a scope over a window, oldest first.</summary>
    Task<IReadOnlyList<TrafficBucket>> GetBucketsAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default);

    /// <summary>Returns the totals for a scope between two instants.</summary>
    Task<TrafficTotals> GetTotalsAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default);

    /// <summary>Returns daily totals for a scope, for the day-by-day report.</summary>
    Task<IReadOnlyList<DatedTraffic>> GetDailyTotalsAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes every bucket older than the cutoff. Returns the rows removed.</summary>
    Task<int> PruneAsync(DateTimeOffset olderThanUtc, CancellationToken cancellationToken = default);
}
