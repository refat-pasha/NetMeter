using NetMeter.Core.Settings;

namespace NetMeter.App.Infrastructure;

/// <summary>Locations of everything the app writes to disk.</summary>
internal static class AppPaths
{
    public const string ApplicationName = "NetMeter";

    /// <summary>Per-user folder, e.g. <c>%APPDATA%\NetMeter</c>.</summary>
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "NetMeter");

    public static string SettingsFile => Path.Combine(Root, "settings.json");

    public static string DatabaseFile => Path.Combine(Root, "traffic.db");

    public static string LogFile => Path.Combine(Root, "netmeter.log");

    public static string MutexName => "NetMeter-SingleInstance";

    public static string ActivationEventName => "NetMeter-ActivateRequest";

    /// <summary>Builds the settings store pointed at this app's own file.</summary>
    public static JsonSettingsStore CreateSettingsStore() => new(SettingsFile);
}
