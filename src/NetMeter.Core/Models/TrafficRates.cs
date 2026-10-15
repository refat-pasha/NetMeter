namespace NetMeter.Core.Models;

/// <summary>Aggregated live traffic for a group of interfaces.</summary>
/// <param name="BytesReceivedPerSecond">Download speed in bytes per second.</param>
/// <param name="BytesSentPerSecond">Upload speed in bytes per second.</param>
public readonly record struct TrafficRates(double BytesReceivedPerSecond, double BytesSentPerSecond)
{
    /// <summary>No traffic at all.</summary>
    public static TrafficRates Idle { get; } = new(0d, 0d);

    /// <summary>Combined rate in both directions.</summary>
    public double TotalBytesPerSecond => BytesReceivedPerSecond + BytesSentPerSecond;

    /// <summary>Whether both directions are effectively idle.</summary>
    public bool IsIdle => TotalBytesPerSecond < 1d;
}
