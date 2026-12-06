using NetMeter.App.Infrastructure;

namespace NetMeter.App;

/// <summary>The application entry point.</summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // A single-instance lock, so a second launch wakes this one instead of duplicating it.
        using var instance = SingleInstance.Acquire();

        if (!instance.IsOwner)
        {
            // Another copy is already running and has been asked to show itself.
            return;
        }

        ApplicationConfiguration.Initialize();

        // Every pixel value in the UI is expressed in design space and scaled by
        // Theme.Scale. WinForms' own auto-scaling does not reach hand-drawn geometry, so
        // the scale is computed once here, from the DPI the first window will use.
        Theme.Scale = Theme.ScaleForFirstWindow();

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += OnThreadException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        AppLog.Info("Net Meter starting.");

        TrayAppContext? context = null;

        try
        {
            context = new TrayAppContext();

            instance.WatchForActivationRequests(context.ShowMainWindow);

            // The monitor's first sample runs before the message loop starts, so the window
            // never opens showing zeros.
            context.StartAsync().GetAwaiter().GetResult();

            Application.Run(context);
        }
        catch (Exception failure)
        {
            // A startup failure is unrecoverable, so report it and stop rather than
            // leaving a dead tray icon behind. The context is disposed first: its
            // constructor already put the icon in the notification area, and an
            // exception here would otherwise leave it hovering there over a dead
            // process until the user brushed the mouse past it.
            context?.Dispose();

            AppLog.Error("Net Meter failed during startup and will now exit.", failure);

            MessageBox.Show(
                $"Net Meter could not start:\n\n{failure.Message}\n\nSee {AppLog.Path} for details.",
                "Net Meter",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            AppLog.Info("Net Meter stopping.");
            Theme.DisposeResources();
        }
    }

    private static void OnThreadException(object sender, System.Threading.ThreadExceptionEventArgs e)
    {
        AppLog.Error("Unhandled exception on the UI thread.", e.Exception);

        MessageBox.Show(
            $"Net Meter hit an unexpected problem:\n\n{e.Exception.Message}",
            "Net Meter",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception failure)
        {
            AppLog.Error("Unhandled exception.", failure);
        }
        else
        {
            AppLog.Error("Unhandled exception of unknown type.");
        }
    }
}
