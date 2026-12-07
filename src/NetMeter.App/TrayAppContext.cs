using NetMeter.App.Forms;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Formatting;
using NetMeter.Core.Models;
using NetMeter.Core.Monitoring;
using NetMeter.Core.Settings;

namespace NetMeter.App;

/// <summary>
/// The application's lifetime: owns the monitor, the main window and the tray icon.
/// </summary>
internal sealed class TrayAppContext : ApplicationContext
{
    private readonly CompositionRoot _root;
    private readonly NotifyIcon _trayIcon;
    private readonly TrayIconUpdater _trayIconUpdater;
    private readonly MainForm _mainForm;
    private HistoryForm? _historyForm;
    private bool _settingsDialogOpen;
    private bool _exiting;

    public TrayAppContext()
    {
        _root = CompositionRoot.Build();

        _mainForm = new MainForm
        {
            // Keep a workbook-ish title in the tray caption too.
            Text = AppPaths.ApplicationName,
        };

        _mainForm.FormClosed += OnMainFormClosed;
        _mainForm.SettingsRequested += OnSettingsRequested;
        _mainForm.HistoryRequested += OnHistoryRequested;
        _mainForm.ScopeChanged += OnScopeChanged;

        _trayIcon = new NotifyIcon
        {
            Visible = true,
            Text = BuildTrayText(TrafficRates.Idle),
        };

        _trayIcon.DoubleClick += OnTrayDoubleClick;
        _trayIcon.BalloonTipClicked += OnTrayBalloonClicked;
        _trayIcon.ContextMenuStrip = BuildTrayMenu();

        _trayIconUpdater = new TrayIconUpdater(_trayIcon, Theme.Px(32));

        _mainForm.Attach(_root.Monitor, _root.HistoryStore);

        // Hand the readout back where the user last dragged it.
        if (_root.Settings.CompactLeft is { } left && _root.Settings.CompactTop is { } top)
        {
            _mainForm.CompactPosition = new Point(left, top);
        }

        // Attach alone does not create the form's window, and BeginInvoke below (and the
        // monitor's first sample) need a handle to post to.
        _ = _mainForm.Handle;

        _root.Monitor.Sampled += OnSampled;
        _root.Monitor.QuotaExceeded += OnQuotaExceeded;
    }

    /// <summary>Starts the monitor and, unless started hidden, shows the window.</summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await _root.Monitor.StartAsync(cancellationToken).ConfigureAwait(false);

        _mainForm.BeginInvoke(() =>
        {
            var current = CurrentRates();
            _trayIconUpdater.Update(current);
            _trayIcon.Text = BuildTrayText(current);

            if (StartupManager.ShouldStartHidden())
            {
                // Launched at sign-in: sit quietly in the tray until asked for.
                return;
            }

            _mainForm.ShowAndRaise();

            if (StartupManager.ShouldStartCompact())
            {
                _mainForm.EnterCompactMode();
            }
        });
    }

    /// <summary>Shows the main window in response to another launch asking for it.</summary>
    public void ShowMainWindow()
    {
        if (_mainForm.IsDisposed || !_mainForm.IsHandleCreated)
        {
            return;
        }

        _mainForm.ShowAndRaise();
    }

    private ContextMenuStrip BuildTrayMenu()
    {
        var menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            RenderMode = ToolStripRenderMode.Professional,
            Renderer = new DarkMenuRenderer(),
            Font = Theme.Small,
            BackColor = Theme.Surface,
            ForeColor = Theme.TextPrimary,
        };

        var openItem = new ToolStripMenuItem("Open Net Meter", null, OnOpenClick) { Font = Theme.Small };
        var historyItem = new ToolStripMenuItem("History…", null, OnHistoryRequested) { Font = Theme.Small };
        var compactItem = new ToolStripMenuItem("Minimise to a small readout", null, OnCompactToggleClick)
        {
            Font = Theme.Small,
            CheckOnClick = false,
        };

        // Compact mode has no chrome of its own, so the tray menu is its only route to the
        // full window and to quitting. It needs the same items the menu already has.
        var compactMenu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            RenderMode = ToolStripRenderMode.Professional,
            Renderer = new DarkMenuRenderer(),
            Font = Theme.Small,
            BackColor = Theme.Surface,
            ForeColor = Theme.TextPrimary,
        };

        compactMenu.Items.Add(new ToolStripMenuItem("Restore full window", null, OnOpenClick) { Font = Theme.Small });
        compactMenu.Items.Add(new ToolStripMenuItem("Sample now", null, OnSampleNowClick) { Font = Theme.Small });
        compactMenu.Items.Add(new ToolStripSeparator());
        compactMenu.Items.Add(new ToolStripMenuItem("History…", null, OnHistoryRequested) { Font = Theme.Small });
        compactMenu.Items.Add(new ToolStripMenuItem("Settings", null, OnSettingsRequested) { Font = Theme.Small });
        compactMenu.Items.Add(new ToolStripSeparator());
        compactMenu.Items.Add(new ToolStripMenuItem("Exit", null, OnExitClick) { Font = Theme.Small });

        _mainForm.CompactMenu = compactMenu;
        var sampleItem = new ToolStripMenuItem("Sample now", null, OnSampleNowClick) { Font = Theme.Small };
        var settingsItem = new ToolStripMenuItem("Settings", null, OnSettingsRequested) { Font = Theme.Small };
        var exitItem = new ToolStripMenuItem("Exit", null, OnExitClick) { Font = Theme.Small };

        menu.Items.Add(openItem);
        menu.Items.Add(compactItem);
        menu.Items.Add(historyItem);
        menu.Items.Add(sampleItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(settingsItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        return menu;
    }

    /// <summary>Shows the day-by-day history window, reusing it if it is already open.</summary>
    private void ShowHistory()
    {
        if (_historyForm is { IsDisposed: false })
        {
            _historyForm.ShowAndRaise();
            return;
        }

        var form = new HistoryForm(
            _root.HistoryStore,
            () => _root.Monitor.Settings.SelectedInterfaceId ?? TrafficSnapshot.TotalScopeId,
            () => DateTimeOffset.UtcNow,
            () => _root.Settings.HistoryRetentionDays,
            resolveScopeName: id => _root.Monitor.GetLatest(id)?.Interface.Name ?? id);

        _historyForm = form;

        // Closed windows are replaced on the next open, rather than kept alive holding a
        // database handle and a stale chart for no benefit.
        form.FormClosed += (_, _) => _historyForm = null;

        form.Show(_mainForm);
    }

    private void OnHistoryRequested(object? sender, EventArgs e) => ShowHistory();

    private void OnCompactToggleClick(object? sender, EventArgs e)
    {
        if (_mainForm.IsDisposed || !_mainForm.IsHandleCreated)
        {
            return;
        }

        _mainForm.ToggleCompactMode();
    }

    private TrafficRates CurrentRates()
    {
        var latest = _root.Monitor.GetLatest(_root.Monitor.Settings.SelectedInterfaceId ?? TrafficSnapshot.TotalScopeId);

        return latest?.Rates ?? TrafficRates.Idle;
    }

    private void OnSampled(object? sender, TrafficTick tick)
    {
        if (_exiting)
        {
            return;
        }

        try
        {
            _mainForm.BeginInvoke(() =>
            {
                if (_exiting || !_trayIcon.Visible)
                {
                    return;
                }

                _trayIconUpdater.Update(tick.Rates);
                _trayIcon.Text = BuildTrayText(tick.Rates);
            });
        }
        catch (InvalidOperationException)
        {
            // Shutting down; nothing left to update.
        }
    }

    private void OnQuotaExceeded(object? sender, QuotaAlert alert)
    {
        if (_exiting || !_root.Settings.NotifyOnQuotaExceeded)
        {
            return;
        }

        try
        {
            _mainForm.BeginInvoke(() =>
            {
                if (_exiting || !_trayIcon.Visible)
                {
                    return;
                }

                var period = alert.Period == QuotaPeriod.Daily ? "today" : "this month";

                _trayIcon.ShowBalloonTip(
                    12000,
                    $"Download limit passed ({period})",
                    $"{ByteFormatter.Format(alert.BytesReceived)} downloaded, past the "
                    + $"{ByteFormatter.Format(alert.QuotaBytes)} limit.",
                    ToolTipIcon.Info);
            });
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static string BuildTrayText(TrafficRates rates) =>
        $"↓ {ByteFormatter.FormatRate(rates.BytesReceivedPerSecond)}   "
        + $"↑ {ByteFormatter.FormatRate(rates.BytesSentPerSecond)}";

    private void OnTrayDoubleClick(object? sender, EventArgs e) => ShowMainWindow();

    private void OnTrayBalloonClicked(object? sender, EventArgs e) => ShowMainWindow();

    private void OnOpenClick(object? sender, EventArgs e) => ShowMainWindow();

    private void OnSampleNowClick(object? sender, EventArgs e)
    {
        _ = _root.Monitor.SampleOnceAsync();
    }

    private void OnSettingsRequested(object? sender, EventArgs e) => ShowSettings();

    private void OnScopeChanged(object? sender, string scopeId)
    {
        _root.Settings.SelectedInterfaceId = scopeId == TrafficSnapshot.TotalScopeId ? null : scopeId;

        _ = _root.Monitor.UpdateSettingsAsync(_root.Settings);
    }

    private void ShowSettings()
    {
        // The dialog is modal, but the tray menu stays clickable while it is up. Without
        // the flag, a second "Settings" stacked a second dialog on the first, and
        // whichever was OK'd last silently overwrote the other's edits.
        if (_settingsDialogOpen)
        {
            return;
        }

        var form = new SettingsForm(_root.Settings);

        _settingsDialogOpen = true;

        try
        {
            form.StartupPreferenceChanged += (_, enable) =>
            {
                var applied = StartupManager.SetStartup(enable);

                if (!applied)
                {
                    MessageBox.Show(
                        form,
                        "Windows would not let Net Meter change its startup entry.\n\n"
                        + "Try again, or check with your administrator if this machine is managed.",
                        "Net Meter",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }

                _root.Settings.StartWithWindows = StartupManager.IsRegisteredForStartup();
            };

            var result = form.ShowDialog(_mainForm);

            if (result == DialogResult.OK)
            {
                var edited = form.Result;

                // Start from the live settings rather than a hand-written field list: a new
                // setting added to the dialog would otherwise be silently dropped here, and
                // would only be noticed once a user reported that changing it did nothing.
                var next = _root.Settings.Clone();
                next.CopyFrom(edited);

                // The dialog deliberately has no connection picker, so it reports these as
                // whatever was already in effect. Carrying the live values across keeps the
                // user's chosen adapter from being reset by opening settings at all.
                next.SelectedInterfaceId = _root.Settings.SelectedInterfaceId;
                next.MonitoredInterfaceIds = [.. _root.Settings.MonitoredInterfaceIds];

                // The startup entry is owned by the registry, not by our copy of the flag, so
                // trust what Windows actually reports rather than what was requested.
                next.StartWithWindows = StartupManager.IsRegisteredForStartup();

                _ = _root.Monitor.UpdateSettingsAsync(next);
            }
        }
        finally
        {
            _settingsDialogOpen = false;
        }
    }

    private void OnExitClick(object? sender, EventArgs e) => _ = ShutdownAsync();

    private void OnMainFormClosed(object? sender, FormClosedEventArgs e) => _ = ShutdownAsync();

    /// <summary>
    /// Stops the monitor, removes the tray icon and exits the message loop, in that order.
    /// </summary>
    /// <remarks>
    /// Each step is awaited before the next: the flush, the monitor's stop and the store's
    /// dispose used to be fired together and left behind as the message loop was killed,
    /// so the "flush the last partial minute" comment described a write the process
    /// abandoned on its way out — the last minute of traffic was lost on virtually every
    /// exit, and the store could be disposed mid-write.
    /// </remarks>
    public async Task ShutdownAsync()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;

        try
        {
            _trayIcon.Visible = false;
            _trayIconUpdater.Dispose();

            _root.Monitor.Sampled -= OnSampled;
            _root.Monitor.QuotaExceeded -= OnQuotaExceeded;

            // Remember where the user parked the compact readout.
            if (_mainForm.CompactPosition is { } compact)
            {
                _root.Settings.CompactLeft = compact.X;
                _root.Settings.CompactTop = compact.Y;
            }

            _root.SettingsStore.Save(_root.Settings);

            // Stopping the monitor flushes whatever the current minute holds.
            try
            {
                await _root.Monitor.StopAsync();
            }
            catch (Exception failure)
            {
                AppLog.Error("Stopping the monitor failed during shutdown.", failure);
            }

            if (_root.HistoryStore is IAsyncDisposable disposable)
            {
                try
                {
                    await disposable.DisposeAsync();
                }
                catch (Exception failure)
                {
                    AppLog.Error("Closing the history store failed during shutdown.", failure);
                }
            }

            _trayIcon.Dispose();
            _mainForm.Dispose();
        }
        catch (Exception failure)
        {
            AppLog.Error("Shutdown failed.", failure);
        }
        finally
        {
            ExitThread();
        }
    }

    protected override void Dispose(bool disposing)
    {
        // The orderly path is ShutdownAsync; this covers the abnormal one (a startup
        // failure disposing the context before the message loop ever ran), where there
        // is nothing to post continuations back to.
        if (disposing && !_exiting)
        {
            _exiting = true;

            _trayIcon.Visible = false;
            _trayIconUpdater.Dispose();

            try
            {
                _root.Monitor.StopAsync().GetAwaiter().GetResult();
            }
            catch (Exception failure)
            {
                AppLog.Error("Stopping the monitor during dispose failed.", failure);
            }

            if (_root.HistoryStore is IAsyncDisposable disposable)
            {
                try
                {
                    disposable.DisposeAsync().AsTask().GetAwaiter().GetResult();
                }
                catch (Exception failure)
                {
                    AppLog.Error("Closing the history store during dispose failed.", failure);
                }
            }

            _trayIcon.Dispose();
            _mainForm.Dispose();
        }

        base.Dispose(disposing);
    }
}
