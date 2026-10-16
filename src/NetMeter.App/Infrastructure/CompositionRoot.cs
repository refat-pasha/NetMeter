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
    /// <summary>
    /// The one settings object the whole app reads and writes.
    /// </summary>
    /// <remarks>
    /// This is deliberately not a field. It used to be a second object loaded here, while
    /// the monitor loaded its own copy, and the two drifted apart: the dialog applied
    /// changes to the monitor's instance while the tray kept reading this one, and on the
    /// way out <c>Shutdown</c> saved this stale instance over the top - so every setting
    /// the user had just changed was quietly undone when the app closed. Delegating to the
    /// monitor makes a second copy impossible.
    /// </remarks>
    public NetMeterSettings Settings => Monitor.Settings;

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

        // The reconciled instance is handed to the monitor rather than letting it load a
        // second copy of its own, so there is exactly one settings object in the process.
        var monitor = new TrafficMonitor(
            networkProbe,
            settingsStore,
            historyStore,
            settings: settings);

        monitor.Faulted += (_, fault) =>
        {
            AppLog.Error($"Monitor fault while '{fault.Operation}'.", fault.Failure);
        };

        return new CompositionRoot
        {
            HistoryStore = historyStore,
            NetworkProbe = networkProbe,
            Monitor = monitor,
            SettingsStore = settingsStore,
        };
    }

    /// <summary>Builds a graph over already-created parts, so tests can supply their own.</summary>
    internal static CompositionRoot Create(
        ITrafficHistoryStore historyStore,
        NetworkInterfaceProbe networkProbe,
        TrafficMonitor monitor,
        JsonSettingsStore settingsStore)
    {
        ArgumentNullException.ThrowIfNull(historyStore);
        ArgumentNullException.ThrowIfNull(networkProbe);
        ArgumentNullException.ThrowIfNull(monitor);
        ArgumentNullException.ThrowIfNull(settingsStore);

        return new CompositionRoot
        {
            HistoryStore = historyStore,
            NetworkProbe = networkProbe,
            Monitor = monitor,
            SettingsStore = settingsStore,
        };
    }
}
