namespace NetMeter.Core.History;

/// <summary>One recorded minute of traffic.</summary>
/// <param name="MinuteUtc">Start of the minute this bucket covers, in UTC.</param>
/// <param name="BytesReceived">Total downloaded during the minute.</param>
/// <param name="BytesSent">Total uploaded during the minute.</param>
/// <param name="MaxReceivedBps">Fastest download burst seen during the minute.</param>
/// <param name="MaxSentBps">Fastest upload burst seen during the minute.</param>
/// <param name="AverageReceivedBps">Mean download speed across the minute.</param>
/// <param name="AverageSentBps">Mean upload speed across the minute.</param>
public readonly record struct TrafficBucket(
    DateTimeOffset MinuteUtc,
    long BytesReceived,
    long BytesSent,
    double MaxReceivedBps,
    double MaxSentBps,
    double AverageReceivedBps,
    double AverageSentBps);

/// <summary>Traffic totals over a range of time.</summary>
public sealed record TrafficTotals(long BytesReceived, long BytesSent)
{
    public static TrafficTotals Empty { get; } = new(0, 0);

    public long TotalBytes => BytesReceived + BytesSent;
}

/// <summary>A dated total, for the "today / this month" summaries.</summary>
public readonly record struct DatedTraffic(DateTimeOffset PeriodStartUtc, long BytesReceived, long BytesSent);

/// <summary>
/// The fastest rates recorded for a scope over a range of time, in bytes per second.
/// </summary>
/// <remarks>
/// Recovered from the per-minute maxima rather than from live sampling, so a day's peak
/// survives a restart. A peak held only in memory is the peak since launch, which is not
/// the same thing at all once the app has been restarted mid-afternoon.
/// </remarks>
public readonly record struct PeakRates(double MaxReceivedBps, double MaxSentBps)
{
    public static PeakRates None => new(0d, 0d);

    public bool HasAny => MaxReceivedBps > 0d || MaxSentBps > 0d;
}
