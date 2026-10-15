using NetMeter.Core.Models;
using NetMeter.Core.Networking;

namespace NetMeter.Core.Tests;

public class NetworkInterfaceProbeTests
{
    [Fact]
    public void ReadAll_returns_every_interface_with_its_counters()
    {
        var probes = new NetworkInterfaceProbe().ReadAll();

        // A machine with no adapters at all cannot run the app, so this is a real
        // precondition rather than a nice-to-have.
        Assert.NotEmpty(probes);
    }

    [Fact]
    public void ReadAll_never_reports_a_negative_counter()
    {
        var probes = new NetworkInterfaceProbe().ReadAll();

        Assert.All(probes, reading =>
        {
            Assert.True(reading.BytesReceived >= 0, $"{reading.Id} reported negative received bytes.");
            Assert.True(reading.BytesSent >= 0, $"{reading.Id} reported negative sent bytes.");
        });
    }

    [Fact]
    public void ReadAll_gives_every_reading_a_stable_id_and_a_name()
    {
        var probes = new NetworkInterfaceProbe().ReadAll();

        Assert.All(probes, reading =>
        {
            Assert.False(string.IsNullOrWhiteSpace(reading.Id), "An interface had no id.");
            Assert.False(string.IsNullOrWhiteSpace(reading.Name), $"{reading.Id} had no name.");
        });
    }

    [Fact]
    public void ReadAll_labels_every_reading_with_a_recognised_kind()
    {
        var probes = new NetworkInterfaceProbe().ReadAll();

        Assert.All(probes, reading =>
            Assert.True(Enum.IsDefined(reading.Kind), $"{reading.Id} had an unrecognised kind."));
    }

    [Fact]
    public void ReadActive_excludes_the_loopback_adapter()
    {
        var probes = new NetworkInterfaceProbe().ReadActive();

        Assert.DoesNotContain(probes, reading => reading.Kind == NetworkInterfaceKind.Loopback);
    }

    [Fact]
    public void ReadActive_only_lists_connections_that_are_up()
    {
        var probes = new NetworkInterfaceProbe().ReadActive();

        Assert.All(probes, reading => Assert.True(reading.IsUp));
    }

    [Fact]
    public void ReadActive_drops_virtual_adapters()
    {
        var probes = new NetworkInterfaceProbe().ReadActive();

        Assert.DoesNotContain(probes, reading => reading.Kind == NetworkInterfaceKind.Tunnel);
        Assert.DoesNotContain(probes, reading =>
            reading.Name.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
            || reading.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ReadActive_is_a_subset_of_ReadAll()
    {
        var all = new NetworkInterfaceProbe().ReadAll();
        var active = new NetworkInterfaceProbe().ReadActive();

        var activeIds = active.Select(static reading => reading.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var allIds = all.Select(static reading => reading.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Subset(allIds, activeIds);
    }

    [Fact]
    public void ReadActive_puts_physical_adapters_first()
    {
        var probes = new NetworkInterfaceProbe().ReadActive();

        if (probes.Count < 2)
        {
            // Nothing to order when only one connection is online.
            return;
        }

        var kinds = probes.Select(static reading => reading.Kind).ToList();
        var firstUnknown = kinds.FindIndex(kind => kind is not (NetworkInterfaceKind.Ethernet or NetworkInterfaceKind.Wireless));

        if (firstUnknown < 0)
        {
            return;
        }

        // Anything after the first non-physical adapter must itself not be physical.
        Assert.DoesNotContain(
            kinds[(firstUnknown + 1)..],
            kind => kind is NetworkInterfaceKind.Ethernet or NetworkInterfaceKind.Wireless);
    }

    [Fact]
    public void ReadActive_drops_wan_miniport_adapters()
    {
        // Windows always creates a set of WAN Miniport adapters for VPN and dial-up.
        // They carry no internet traffic, and listing them makes the picker unusable.
        var probes = new NetworkInterfaceProbe().ReadActive();

        Assert.DoesNotContain(probes, reading =>
            reading.Name.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase)
            || reading.Description.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ReadActive_drops_tunnel_and_debug_adapters()
    {
        var probes = new NetworkInterfaceProbe().ReadActive();

        Assert.DoesNotContain(probes, reading =>
            reading.Kind is NetworkInterfaceKind.Tunnel or NetworkInterfaceKind.Ppp);
    }

    [Fact]
    public void ReadDistinct_collapses_the_filter_layers_on_one_card()
    {
        // One Wi-Fi card, exposed by Windows as six adapters that all share a MAC.
        // Reporting six entries would multiply the counted traffic by six.
        var probes = new NetworkInterfaceProbe().ReadDistinct();

        var macs = probes
            .Where(static reading => reading.PhysicalAddress.Length > 0)
            .Select(static reading => reading.PhysicalAddress)
            .ToList();

        Assert.DoesNotContain(macs.GroupBy(mac => mac, StringComparer.OrdinalIgnoreCase), group => group.Count() > 1);
    }

    [Fact]
    public void ReadDistinct_keeps_the_plainly_named_adapter_for_a_mac_group()
    {
        // The card itself is named "Wi-Fi"; its layers are named
        // "Wi-Fi-WFP Native MAC Layer…" and so on. The plainest name wins.
        var probes = new NetworkInterfaceProbe().ReadDistinct();

        var wifi = probes.FirstOrDefault(reading =>
            reading.PhysicalAddress.Length > 0
            && reading.Name.StartsWith("Wi-Fi", StringComparison.OrdinalIgnoreCase));

        Assert.NotNull(wifi);
        Assert.Equal("Wi-Fi", wifi.Name);
    }

    [Fact]
    public void DisplayName_falls_back_to_the_adapter_description()
    {
        var reading = new InterfaceReading
        {
            Id = "x",
            Name = string.Empty,
            Description = "Generic PnP Monitor",
        };

        Assert.Equal("Generic PnP Monitor", reading.DisplayName);
    }

    [Fact]
    public void DisplayName_prefers_the_connection_name()
    {
        var reading = new InterfaceReading
        {
            Id = "x",
            Name = "Wi-Fi",
            Description = "Intel(R) Wi-Fi 6 AX201",
        };

        Assert.Equal("Wi-Fi", reading.DisplayName);
    }
}
