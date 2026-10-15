namespace NetMeter.Core.Models;

/// <summary>
/// A single traffic sample: the live rates at a moment, plus the running totals.
/// </summary>
public sealed class TrafficSnapshot
{
    public const string TotalScopeId = "__total__";
    public const string TotalScopeName = "All connections";

    /// <summary>Identifier of the interface this sample is for, or <see cref="TotalScopeId"/>.</summary>
    public required string ScopeId { get; init; }

    /// <summary>Human name of that interface, or <see cref="TotalScopeName"/>.</summary>
    public required string ScopeName { get; init; }

    /// <summary>Live download speed in bytes per second.</summary>
    public double BytesReceivedPerSecond { get; init; }

    /// <summary>Live upload speed in bytes per second.</summary>
    public double BytesSentPerSecond { get; init; }

    /// <summary>Bytes received over the interface since Windows started.</summary>
    public long TotalBytesReceived { get; init; }

    /// <summary>Bytes sent over the interface since Windows started.</summary>
    public long TotalBytesSent { get; init; }

    public DateTimeOffset TakenAtUtc { get; init; } = DateTimeOffset.UtcNow;

    public TrafficRates Rates => new(BytesReceivedPerSecond, BytesSentPerSecond);

    public bool IsIdle => Rates.IsIdle;
}
