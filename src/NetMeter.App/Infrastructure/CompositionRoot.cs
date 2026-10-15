using NetMeter.Core.History;
using NetMeter.Core.Monitoring;
using NetMeter.Core.Networking;
using NetMeter.Core.Settings;
using NetMeter.Data.History;

namespace NetMeter.App.Infrastructure;

/// <summary>
/// The object graph the app runs on: settings, network probe, traffic history and the
/// sampling monitor.
/// </summary>
internal sealed class CompositionRoot
{
    public required NetMeterSettings Settings { get; init; }

    public required ITrafficHistoryStore HistoryStore { get; init; }

    public required NetworkInterfaceProbe NetworkProbe { get; init; }

    public required TrafficMonitor Monitor { get; init; }

    public required JsonSettingsStore SettingsStore { get; init; }

    private CompositionRoot()
    {
    }

    /// <summary>Creates the whole graph, creating the settings file and database if needed.</summary>
    public static CompositionRoot Build()
    {
        var settingsStore = AppPaths.CreateSettingsStore();
        var settings = settingsStore.Load();

        // Make the persisted choice match reality before anything acts on it.
        var startupWanted = settings.StartWithWindows;
        if (StartupManager.SetStartup(startupWanted) != startupWanted)
        {
            settings.StartWithWindows = StartupManager.IsRegisteredForStartup();
        }

        var networkProbe = new NetworkInterfaceProbe();

        var context = TrafficDbContextFactory.Create(AppPaths.DatabaseFile);
        var historyStore = new TrafficHistoryStore(context);

        var monitor = new TrafficMonitor(
            networkProbe,
            settingsStore,
            historyStore);

        monitor.Faulted += (_, fault) =>
        {
            AppLog.Error($"Monitor fault while '{fault.Operation}'.", fault.Failure);
        };

        return new CompositionRoot
        {
            Settings = settings,
            HistoryStore = historyStore,
            NetworkProbe = networkProbe,
            Monitor = monitor,
            SettingsStore = settingsStore,
        };
    }
}
