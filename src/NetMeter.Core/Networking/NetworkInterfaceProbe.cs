using System.Net.NetworkInformation;
using NetMeter.Core.Models;

namespace NetMeter.Core.Networking;

/// <summary>
/// Reads interface counters through <see cref="NetworkInterface"/>.
/// </summary>
/// <remarks>
/// Each interface is read defensively. A virtual adapter (VPN, Hyper-V, container bridge)
/// can throw or block on statistics, and one misbehaving adapter must not take the whole
/// reading down — a gap in the graph is recoverable, a dead monitor loop is not.
/// </remarks>
public sealed class NetworkInterfaceProbe : INetworkInterfaceProbe
{
    /// <inheritdoc />
    public IReadOnlyList<InterfaceReading> ReadAll()
    {
        var readings = new List<InterfaceReading>();

        NetworkInterface[] interfaces;
        try
        {
            interfaces = NetworkInterface.GetAllNetworkInterfaces();
        }
        catch (NetworkInformationException)
        {
            return readings;
        }

        foreach (var adapter in interfaces)
        {
            var reading = TryRead(adapter);
            if (reading is not null)
            {
                readings.Add(reading);
            }
        }

        return readings;
    }

    /// <inheritdoc />
    public IReadOnlyList<InterfaceReading> ReadActive() =>
        ReadAll()
            .Where(static reading => reading.IsUp
                && reading.Kind != NetworkInterfaceKind.Loopback
                && !IsVirtual(reading))
            .OrderByDescending(static reading => reading.Kind == NetworkInterfaceKind.Ethernet)
            .ThenByDescending(static reading => reading.Kind == NetworkInterfaceKind.Wireless)
            .ThenBy(static reading => reading.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>
    /// Returns one reading per <em>physical</em> network card, collapsing the filter
    /// layers Windows stacks on top of each adapter.
    /// </summary>
    /// <remarks>
    /// This is what the monitor should read. One Wi-Fi card appears as "Wi-Fi",
    /// "Wi-Fi-WFP Native MAC Layer…", "Wi-Fi-Native WiFi Filter Driver…",
    /// "Wi-Fi-QoS Packet Scheduler…" and "Wi-Fi-WFP 802.3 MAC Layer…" — five adapters,
    /// five times the counted bytes, all sharing one MAC address. Summing them reports
    /// roughly 5x the real download.
    /// </remarks>
    public IReadOnlyList<InterfaceReading> ReadDistinct()
    {
        var readings = ReadAll()
            .Where(static reading => reading.IsUp
                && reading.Kind != NetworkInterfaceKind.Loopback
                && !IsVirtual(reading)
                && !IsDisconnectedStub(reading))
            .ToList();

        // An adapter with no MAC address cannot be matched to a physical card, so it is
        // its own group rather than being drawn together with every other such adapter.
        var byHardware = new Dictionary<string, InterfaceReading>(StringComparer.OrdinalIgnoreCase);
        var ungrouped = new List<InterfaceReading>();

        foreach (var reading in readings)
        {
            if (reading.PhysicalAddress.Length == 0)
            {
                ungrouped.Add(reading);
                continue;
            }

            if (!byHardware.TryGetValue(reading.PhysicalAddress, out var current) || IsBetter(reading, current))
            {
                byHardware[reading.PhysicalAddress] = reading;
            }
        }

        return byHardware.Values
            .Concat(ungrouped)
            .OrderByDescending(static reading => reading.Kind == NetworkInterfaceKind.Ethernet)
            .ThenByDescending(static reading => reading.Kind == NetworkInterfaceKind.Wireless)
            .ThenBy(static reading => reading.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Whether an adapter is a Windows placeholder rather than something real.
    /// </summary>
    /// <remarks>
    /// A machine with one Wi-Fi card still lists several "Local Area Connection" adapters
    /// that have no MAC address, no description and never carry a byte. They are harmless
    /// to the totals, but they are noise in a picker whose whole job is to show the one
    /// connection you care about.
    /// <para>
    /// An adapter with no MAC, no description and no traffic is treated as one of these.
    /// The traffic test matters: a genuinely connected adapter that has simply not moved
    /// any bytes yet must still be listed.
    /// </para>
    /// </remarks>
    private static bool IsDisconnectedStub(InterfaceReading reading) =>
        reading.PhysicalAddress.Length == 0
        && reading.Description.Length == 0
        && reading.BytesReceived == 0
        && reading.BytesSent == 0;

    /// <summary>
    /// Picks the adapter that best represents a MAC address group: the live one first, then
    /// the one with the plainest name, which is the card itself rather than a filter layer.
    /// </summary>
    private static bool IsBetter(InterfaceReading candidate, InterfaceReading current)
    {
        if (candidate.IsUp != current.IsUp)
        {
            return candidate.IsUp;
        }

        var candidateScore = NamingScore(candidate.Name);
        var currentScore = NamingScore(current.Name);

        return candidateScore != currentScore
            ? candidateScore > currentScore
            : string.CompareOrdinal(candidate.Name, current.Name) < 0;
    }

    /// <summary>
    /// Scores how much a name looks like the adapter itself rather than a filter layer.
    /// "Wi-Fi" scores 1; "Wi-Fi-QoS Packet Scheduler-0000" scores 0.
    /// </summary>
    private static int NamingScore(string name)
    {
        var score = name.Length == 0 ? 0 : 1;

        if (name.Contains("Filter", StringComparison.OrdinalIgnoreCase)
            || name.Contains("QoS", StringComparison.OrdinalIgnoreCase)
            || name.Contains("WFP", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Native", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Layer", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Pseudo", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith("-0000", StringComparison.Ordinal))
        {
            score = 0;
        }

        return score;
    }

    private static InterfaceReading? TryRead(NetworkInterface? adapter)
    {
        if (adapter is null)
        {
            return null;
        }

        try
        {
            var isUp = adapter.OperationalStatus == OperationalStatus.Up;

            // IPv4 statistics cover the traffic that actually reaches the internet. The
            // IPv6 counters are available but would double-count nothing and add noise.
            var statistics = adapter.GetIPv4Statistics();

            return new InterfaceReading
            {
                Id = adapter.Id,
                Name = adapter.Name,
                Description = adapter.Description,
                IsUp = isUp,
                BytesReceived = statistics.BytesReceived,
                BytesSent = statistics.BytesSent,
                LinkSpeedBitsPerSecond = adapter.Speed,
                PhysicalAddress = adapter.GetPhysicalAddress().ToString() ?? string.Empty,
                Kind = MapKind(adapter.NetworkInterfaceType),
            };
        }
        catch (NetworkInformationException)
        {
            return null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or PlatformNotSupportedException)
        {
            return null;
        }
    }

    private static NetworkInterfaceKind MapKind(NetworkInterfaceType type) => type switch
    {
        NetworkInterfaceType.Ethernet => NetworkInterfaceKind.Ethernet,
        NetworkInterfaceType.Wireless80211 => NetworkInterfaceKind.Wireless,
        NetworkInterfaceType.Wwanpp or NetworkInterfaceType.Wwanpp2 => NetworkInterfaceKind.Cellular,
        NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp => NetworkInterfaceKind.Tunnel,
        NetworkInterfaceType.Loopback => NetworkInterfaceKind.Loopback,
        _ => NetworkInterfaceKind.Other,
    };

    /// <summary>
    /// Filters out the virtual adapters Windows leaves behind: WAN Miniport (VPN/L2TP),
    /// tunnel, and debug adapters. They report counters but carry no real internet
    /// traffic, so including them adds phantom spikes and clutters the picker.
    /// </summary>
    private static bool IsVirtual(InterfaceReading reading)
    {
        if (reading.Kind is NetworkInterfaceKind.Tunnel or NetworkInterfaceKind.Ppp)
        {
            return true;
        }

        return reading.Name.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase)
            || reading.Name.Contains("Loopback", StringComparison.OrdinalIgnoreCase)
            || reading.Name.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
            || reading.Name.Contains("Tunnel", StringComparison.OrdinalIgnoreCase)
            || reading.Name.Contains("Debug", StringComparison.OrdinalIgnoreCase)
            || reading.Description.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase)
            || reading.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase)
            || reading.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
            || reading.Description.Contains("Tunnel", StringComparison.OrdinalIgnoreCase)
            || reading.Description.Contains("Loopback", StringComparison.OrdinalIgnoreCase);
    }
}
