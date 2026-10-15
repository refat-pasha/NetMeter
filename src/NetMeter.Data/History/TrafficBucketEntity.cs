using Microsoft.EntityFrameworkCore;

namespace NetMeter.Data.History;

/// <summary>One recorded minute of traffic, as stored.</summary>
public sealed class TrafficBucketEntity
{
    public int Id { get; set; }

    /// <summary>Interface id, or the aggregate scope id.</summary>
    public required string ScopeId { get; set; }

    /// <summary>Start of the minute, in Unix milliseconds.</summary>
    public long MinuteUtcMs { get; set; }

    public long BytesReceived { get; set; }

    public long BytesSent { get; set; }

    public double MaxReceivedBps { get; set; }

    public double MaxSentBps { get; set; }

    public double AverageReceivedBps { get; set; }

    public double AverageSentBps { get; set; }

    public Core.History.TrafficBucket ToBucket() => new(
        DateTimeOffset.FromUnixTimeMilliseconds(MinuteUtcMs),
        BytesReceived,
        BytesSent,
        MaxReceivedBps,
        MaxSentBps,
        AverageReceivedBps,
        AverageSentBps);
}
