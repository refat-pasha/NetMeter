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

    /// <summary>
    /// Returns daily totals for a scope, for the day-by-day report.
    /// </summary>
    /// <param name="dayStartOffset">
    /// The UTC offset whose midnight the day boundaries fall on, so a "day" is the
    /// user's calendar day rather than the UTC one. <see cref="TimeSpan.Zero"/> groups
    /// by the UTC day.
    /// </param>
    Task<IReadOnlyList<DatedTraffic>> GetDailyTotalsAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        TimeSpan dayStartOffset,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the fastest rates recorded for a scope between two instants, in bytes per
    /// second.
    /// </summary>
    /// <remarks>
    /// Read back from the stored per-minute maxima so that a day's peak still reflects the
    /// whole day after the app has been restarted. Live sampling alone can only know about
    /// the current run.
    /// </remarks>
    Task<PeakRates> GetPeakRatesAsync(
        string scopeId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes every bucket older than the cutoff. Returns the rows removed.</summary>
    Task<int> PruneAsync(DateTimeOffset olderThanUtc, CancellationToken cancellationToken = default);
}
