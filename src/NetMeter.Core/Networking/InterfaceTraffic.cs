using NetMeter.Core.Models;

namespace NetMeter.Core.Networking;

/// <summary>An interface reading paired with the speed measured since the last one.</summary>
public sealed class InterfaceTraffic
{
    public required InterfaceReading Interface { get; init; }

    public required TrafficRates Rates { get; init; }

    public bool IsIdle => Rates.IsIdle;

    /// <summary>Live rate as a fraction of the link speed, for the dial's fill.</summary>
    /// <remarks>
    /// Clamped to 1 so a burst above the advertised link speed (which happens with
    /// server-grade 1 Gbps links under load) does not overflow the gauge.
    /// </remarks>
    public double LinkUtilisation => Interface.LinkSpeedBitsPerSecond > 0
        ? Math.Clamp(Rates.TotalBytesPerSecond * 8d / Interface.LinkSpeedBitsPerSecond, 0d, 1d)
        : 0d;
}
