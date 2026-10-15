namespace NetMeter.Core.Models;

/// <summary>
/// One monotonic counter reading from a single network interface.
/// </summary>
/// <remarks>
/// These are the raw cumulative counters Windows maintains per interface, exactly as
/// Task Manager and DU Meter read them. They never decrease while the interface is up,
/// but they do reset when a link drops and comes back, which
/// <see cref="Networking.TrafficCalculator"/> is there to handle.
/// </remarks>
public sealed class InterfaceReading
{
    /// <summary>Stable identifier Windows assigns to the adapter.</summary>
    public required string Id { get; init; }

    /// <summary>Connection name, e.g. "Wi-Fi" or "Ethernet 2".</summary>
    public required string Name { get; init; }

    /// <summary>Adapter description, e.g. "Intel(R) Wi-Fi 6 AX201".</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Total bytes received since the adapter started.</summary>
    public long BytesReceived { get; init; }

    /// <summary>Total bytes sent since the adapter started.</summary>
    public long BytesSent { get; init; }

    /// <summary>Whether the adapter currently has a live link.</summary>
    public bool IsUp { get; init; }

    /// <summary>
    /// The adapter's hardware address as a hex string, or empty for adapters that have
    /// none (virtual miniports, tunnel endpoints).
    /// </summary>
    /// <remarks>
    /// Windows exposes one physical network card through several filter layers, and every
    /// one of them reports the <em>same</em> counters and the <em>same</em> MAC address.
    /// Grouping by this value is what collapses those duplicates down to one entry, so
    /// traffic is not multiplied by the number of layers installed.
    /// </remarks>
    public string PhysicalAddress { get; init; } = string.Empty;

    /// <summary>Link speed in bits per second, or 0 when it is not reported.</summary>
    public long LinkSpeedBitsPerSecond { get; init; }

    public NetworkInterfaceKind Kind { get; init; } = NetworkInterfaceKind.Other;

    /// <summary>Name shown in the interface picker, falling back to the adapter description.</summary>
    public string DisplayName => Name.Length > 0 ? Name : Description;

    /// <summary>Two-line label for the interface chip: connection name over adapter model.</summary>
    public string ChipLabel => Description.Length > 0 && !Description.Equals(Name, StringComparison.OrdinalIgnoreCase)
        ? Description
        : DisplayName;
}
