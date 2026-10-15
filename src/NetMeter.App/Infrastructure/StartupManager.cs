using Microsoft.Win32;

namespace NetMeter.App.Infrastructure;

/// <summary>
/// Registers the app in the per-user Run key so it launches at sign-in.
/// </summary>
/// <remarks>
/// This is deliberately the per-user key (HKCU) rather than the machine-wide one: the app
/// stores its settings and database under %APPDATA%, so a machine-wide registration would
/// start it for other users where it cannot read anything.
/// </remarks>
internal static class StartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Namespaced to this app: a bare "NetMeter" (or a leftover "DiskMeter") in a shared
    // Run key risks colliding with another product's entry.
    private const string ValueName = "NetMeter.NetMeter";

    private const string LauncherArgs = "--quiet";

    /// <summary>Whether the app is currently registered to start at sign-in.</summary>
    public static bool IsRegisteredForStartup()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            var value = key?.GetValue(ValueName) as string;

            return !string.IsNullOrWhiteSpace(value);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            AppLog.Warn($"Could not read the Run key: {exception.Message}");
            return false;
        }
    }

    /// <summary>Adds or removes the sign-in entry. Returns whether the registry now matches <paramref name="enable"/>.</summary>
    public static bool SetStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

            if (key is null)
            {
                return false;
            }

            if (enable)
            {
                var executable = Environment.ProcessPath;

                if (string.IsNullOrWhiteSpace(executable))
                {
                    return false;
                }

                // The quote-wrapped path plus --quiet starts the app hidden in the tray.
                key.SetValue(ValueName, $"\"{executable}\" {LauncherArgs}", RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return IsRegisteredForStartup() == enable;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            AppLog.Error("Could not update the Run key.", exception);
            return false;
        }
    }

    /// <summary>Whether the app should start hidden in the tray rather than showing a window.</summary>
    public static bool ShouldStartHidden()
    {
        // --quiet is this app's own registered start-up argument, so it is checked here
        // rather than through the shared helper: passing it must not also imply --compact.
        return HasArgument(LauncherArgs, "/quiet", "--minimized");
    }

    /// <summary>
    /// Whether the app should open straight into the compact readout.
    /// </summary>
    /// <remarks>
    /// The companion to <see cref="ShouldStartHidden"/>: hidden means nothing on screen at
    /// all, while this means the small always-on-top widget and nothing else. Useful at
    /// sign-in for someone who only ever wants to glance at the rates.
    /// </remarks>
    public static bool ShouldStartCompact()
    {
        return HasArgument("--compact");
    }

    private static bool HasArgument(params string[] names) =>
        Environment.GetCommandLineArgs().Any(argument =>
            names.Any(name => string.Equals(argument, name, StringComparison.OrdinalIgnoreCase)));
}
