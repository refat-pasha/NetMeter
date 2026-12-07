using NetMeter.App.Infrastructure;
using NetMeter.Core.Settings;

namespace NetMeter.App.Forms;

public partial class SettingsForm : Form
{
    /// <summary>
    /// The edited copy. The dialog never writes to the settings instance it was handed.
    /// </summary>
    /// <remarks>
    /// Editing the live instance in place looks harmless but is not: the monitor reads
    /// those same values while the dialog is open, so a value can be observed half-applied,
    /// and Cancel has no clean way to abandon the edit. Working on a clone means
    /// <see cref="Result"/> is only ever a complete, deliberate set of values.
    /// </remarks>
    private readonly NetMeterSettings _settings;

    public SettingsForm(NetMeterSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings.Clone();

        InitializeComponent();
        ApplyChrome();
        Populate();
    }

    /// <summary>
    /// The edited settings. Only meaningful once the dialog has closed with OK; after
    /// Cancel these values were never applied to anything.
    /// </summary>
    public NetMeterSettings Result => _settings;

    /// <summary>Raised when the user asks to start or stop the app at sign-in.</summary>
    public event EventHandler<bool>? StartupPreferenceChanged;

    /// <summary>Shows the window and brings it to the front when it is already open.</summary>
    public void ShowAndRaise()
    {
        Show();
        WindowState = FormWindowState.Normal;

        NativeMethods.ForceToForeground(this);
        BringToFront();
        Focus();
    }

    private void ApplyChrome()
    {
        // The frame band: docking lays the rows inside it, leaving the outermost band
        // for the painted edge. The designer sets the same value before this runs.
        Padding = DialogChrome.FramePadding;

        foreach (Control control in new Control[] { captionBar, host })
        {
            control.MouseDown += OnChromeMouseDown;
        }

        SyncStartupCheckbox();
    }

    private void OnChromeMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            NativeMethods.DragWindow(this);
        }
    }

    /// <summary>
    /// The system shadow that separates the dialog from the window it floats over.
    /// </summary>
    /// <remarks>
    /// The dialog and the main window are the same flat colour, so without this and the
    /// painted edge below, the two dissolve into one surface — the settings page reads
    /// as though the main window had changed shape, with a stray slice of its traffic
    /// graph left showing below.
    /// </remarks>
    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;

            DialogChrome.ApplyDropShadow(ref parameters);

            return parameters;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        // The one-pixel padding the designer sets leaves this band free: docked content
        // lays out inside the padding, so the edge has surface of its own to sit on.
        DialogChrome.PaintEdge(e.Graphics, ClientSize);
    }

    private void Populate()
    {
        intervalNumeric.Value = _settings.PollIntervalMs;
        windowNumeric.Value = _settings.GraphWindowSeconds;
        retentionNumeric.Value = _settings.HistoryRetentionDays;

        dailyQuotaNumeric.Value = ToMegabytes(_settings.DailyQuotaBytes);
        monthlyQuotaNumeric.Value = ToMegabytes(_settings.MonthlyQuotaBytes);

        notifyCheck.Checked = _settings.NotifyOnQuotaExceeded;
        trayCheck.Checked = _settings.MinimizeToTrayOnClose;
    }

    private void SyncStartupCheckbox()
    {
        startupCheck.Checked = StartupManager.IsRegisteredForStartup();
    }

    /// <summary>Bytes as whole megabytes, which is the unit the field is labelled in.</summary>
    private static long ToMegabytes(long bytes) =>
        bytes <= 0 ? 0 : Math.Clamp(bytes / (1024 * 1024), 0, 1_048_576);

    private static long FromMegabytes(long megabytes) =>
        megabytes <= 0 ? 0 : Math.Min(megabytes * 1024 * 1024, long.MaxValue);

    private void OnSaveClick(object? sender, EventArgs e)
    {
        _settings.PollIntervalMs = (int)intervalNumeric.Value;
        _settings.GraphWindowSeconds = (int)windowNumeric.Value;
        _settings.HistoryRetentionDays = (int)retentionNumeric.Value;
        _settings.DailyQuotaBytes = FromMegabytes(dailyQuotaNumeric.Value);
        _settings.MonthlyQuotaBytes = FromMegabytes(monthlyQuotaNumeric.Value);

        ArgumentOutOfRangeException.ThrowIfLessThan(_settings.PollIntervalMs, NetMeterSettings.MinPollMs);
        ArgumentOutOfRangeException.ThrowIfLessThan(_settings.GraphWindowSeconds, NetMeterSettings.MinGraphSeconds);
        _settings.NotifyOnQuotaExceeded = notifyCheck.Checked;
        _settings.MinimizeToTrayOnClose = trayCheck.Checked;

        var wantsStartup = startupCheck.Checked;
        if (wantsStartup != StartupManager.IsRegisteredForStartup())
        {
            StartupPreferenceChanged?.Invoke(this, wantsStartup);
        }

        _settings.StartWithWindows = StartupManager.IsRegisteredForStartup();

        DialogResult = DialogResult.OK;
        Close();
    }

    private void OnCancelClick(object? sender, EventArgs e)
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Dispose();
        base.OnFormClosed(e);
    }
}
