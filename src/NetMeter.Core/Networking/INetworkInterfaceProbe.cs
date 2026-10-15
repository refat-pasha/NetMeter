using NetMeter.Core.Models;

namespace NetMeter.Core.Networking;

/// <summary>Reads the cumulative traffic counters Windows keeps per network interface.</summary>
public interface INetworkInterfaceProbe
{
    /// <summary>
    /// Returns a reading for every interface the machine has, including ones that are down,
    /// so the picker can show the full list.
    /// </summary>
    IReadOnlyList<InterfaceReading> ReadAll();

    /// <summary>
    /// Returns the interfaces that are currently carrying traffic: a live link, not the
    /// loopback adapter, and not a virtual filter layer.
    /// </summary>
    IReadOnlyList<InterfaceReading> ReadActive();

    /// <summary>
    /// Returns one reading per physical network card, collapsing the filter layers Windows
    /// stacks on top of each adapter. This is what the monitor reads, so a single Wi-Fi
    /// card is not counted once per installed filter.
    /// </summary>
    IReadOnlyList<InterfaceReading> ReadDistinct();
}
