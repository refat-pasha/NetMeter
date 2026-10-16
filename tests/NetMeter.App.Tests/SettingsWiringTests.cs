using NetMeter.App.Infrastructure;
using NetMeter.Core.Monitoring;
using NetMeter.Core.Networking;
using NetMeter.Core.Settings;

namespace NetMeter.App.Tests;

/// <summary>
/// Pins the wiring that carries a settings change from the dialog to the disk.
/// </summary>
/// <remarks>
/// The app used to hold two settings objects: one loaded by the composition root and one
/// loaded again by the monitor's own constructor. Nothing about that fails loudly. The
/// dialog applied changes to the monitor's copy, the tray carried on reading the root's
/// copy, and shutdown saved the root's stale copy straight over the top - so a setting
/// would appear to change, work for the rest of the session, and then quietly revert to
/// its old value the moment the app closed.
/// <para>
/// No test caught it because every test exercised one object at a time. These assert the
/// invariant itself: one object, and every view of it sees the same thing.
/// </para>
/// </remarks>
[Collection(UiCollection.Name)]
public class SettingsWiringTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "netmeter-settings-" + Guid.NewGuid().ToString("N"));

    private readonly JsonSettingsStore _store;

    public SettingsWiringTests()
    {
        Directory.CreateDirectory(_directory);
        _store = new JsonSettingsStore(Path.Combine(_directory, "settings.json"));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // A leftover temp directory is not worth failing a test over.
        }
    }

    private CompositionRoot Build(out TrafficMonitor monitor)
    {
        var settings = _store.Load();
        settings.Normalize();

        monitor = new TrafficMonitor(
            new NetworkInterfaceProbe(),
            _store,
            new HistoryTests.FakeHistoryStore(),
            settings: settings);

        return CompositionRoot.Create(
            new HistoryTests.FakeHistoryStore(),
            new NetworkInterfaceProbe(),
            monitor,
            _store);
    }

    [Fact]
    public void The_monitor_adopts_the_settings_instance_it_is_handed()
    {
        // This is the load-bearing assertion. The monitor used to ignore any settings it
        // was given and load its own copy, which is what created the second object. Every
        // other test here routes through the graph, so without this one the split-brain
        // would be invisible again.
        var settings = _store.Load();
        settings.Normalize();

        var monitor = new TrafficMonitor(
            new NetworkInterfaceProbe(),
            _store,
            new HistoryTests.FakeHistoryStore(),
            settings: settings);

        Assert.Same(settings, monitor.Settings);
    }

    [Fact]
    public void The_monitor_still_loads_settings_when_given_none()
    {
        var monitor = new TrafficMonitor(
            new NetworkInterfaceProbe(),
            _store,
            new HistoryTests.FakeHistoryStore());

        Assert.NotNull(monitor.Settings);
        Assert.NotSame(_store.Load(), monitor.Settings);
        Assert.Equal(new NetMeterSettings().PollIntervalMs, monitor.Settings.PollIntervalMs);
    }

    [Fact]
    public void The_graph_and_the_monitor_share_one_settings_object()
    {
        var root = Build(out var monitor);

        Assert.Same(monitor.Settings, root.Settings);
    }

    [Fact]
    public async Task A_change_reaches_the_graph_rather_than_a_second_copy()
    {
        var root = Build(out _);

        var edited = root.Settings.Clone();
        edited.PollIntervalMs = 2500;
        edited.HistoryRetentionDays = 30;
        edited.NotifyOnQuotaExceeded = false;

        await root.Monitor.UpdateSettingsAsync(edited);

        // Read back through the graph, which is how the tray and the windows read them.
        Assert.Equal(2500, root.Settings.PollIntervalMs);
        Assert.Equal(30, root.Settings.HistoryRetentionDays);
        Assert.False(root.Settings.NotifyOnQuotaExceeded);
    }

    [Fact]
    public async Task A_change_survives_being_written_back_out()
    {
        // This is the failure as it was seen: the edit reached the disk, then shutdown
        // saved the stale copy over it. Saving whatever the graph reports must not lose it.
        var root = Build(out _);

        var edited = root.Settings.Clone();
        edited.PollIntervalMs = 2500;
        edited.GraphWindowSeconds = 300;
        edited.DailyQuotaBytes = 5L * 1024 * 1024 * 1024;

        await root.Monitor.UpdateSettingsAsync(edited);

        // What Shutdown does.
        _store.Save(root.Settings);

        var reloaded = _store.Load();

        Assert.Equal(2500, reloaded.PollIntervalMs);
        Assert.Equal(300, reloaded.GraphWindowSeconds);
        Assert.Equal(5L * 1024 * 1024 * 1024, reloaded.DailyQuotaBytes);
    }

    [Fact]
    public async Task A_change_made_through_the_graph_is_not_lost_by_a_later_update()
    {
        // Picking a connection calls UpdateSettingsAsync with whatever the graph reports.
        // When the graph held a stale copy, that call overwrote the dialog's changes.
        var root = Build(out _);

        var edited = root.Settings.Clone();
        edited.PollIntervalMs = 2500;

        await root.Monitor.UpdateSettingsAsync(edited);

        root.Settings.SelectedInterfaceId = "wifi0";
        await root.Monitor.UpdateSettingsAsync(root.Settings);

        Assert.Equal(2500, _store.Load().PollIntervalMs);
        Assert.Equal("wifi0", _store.Load().SelectedInterfaceId);
    }

    [Fact]
    public async Task The_compact_position_written_through_the_graph_is_kept()
    {
        // The compact readout's position is written straight onto the graph's settings at
        // shutdown, with no other save in between. With a second copy in play the write
        // landed on an object nobody ever saved, so the pill forgot its place every run.
        var root = Build(out _);

        root.Settings.CompactLeft = 1234;
        root.Settings.CompactTop = 567;

        await root.Monitor.UpdateSettingsAsync(root.Settings);

        var reloaded = _store.Load();

        Assert.Equal(1234, reloaded.CompactLeft);
        Assert.Equal(567, reloaded.CompactTop);
    }
}