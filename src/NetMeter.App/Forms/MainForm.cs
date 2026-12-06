using System.ComponentModel;
using System.Drawing.Drawing2D;
using NetMeter.App.Controls;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Formatting;
using NetMeter.Core.History;
using NetMeter.Core.Models;
using NetMeter.Core.Monitoring;
using NetMeter.Core.Networking;
using NetMeter.Core.Settings;

namespace NetMeter.App.Forms;

public partial class MainForm : Form
{
    private readonly List<TrafficSample> _samples = [];
    private readonly object _sampleGate = new();

    private TrafficMonitor? _monitor;
    private ITrafficHistoryStore? _historyStore;

    private IReadOnlyList<InterfaceTraffic> _traffic = [];
    private string _scopeId = TrafficSnapshot.TotalScopeId;
    private TrafficRates _rates;

    private double _peakDownload;
    private double _peakUpload;

    /// <summary>
    /// The zone whose calendar day "today" means. Injectable so tests can pin it;
    /// the app itself runs on the local zone, so "today" starts at the user's
    /// midnight rather than UTC's — for anyone outside UTC, a UTC "today" quietly
    /// moved six hours of their evening into the previous day's figures.
    /// </summary>
    private readonly TimeZoneInfo _dayZone;

    public MainForm(TimeZoneInfo? dayZone = null)
    {
        _dayZone = dayZone ?? TimeZoneInfo.Local;

        InitializeComponent();
        ApplyChrome();
        ConfigureTopmostTimer();
    }

    /// <summary>The start of the current day in <see cref="_dayZone"/>, as a UTC instant.</summary>
    private DateTimeOffset StartOfTodayUtc()
    {
        var today = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, _dayZone).Date;
        return TimeZoneInfo.ConvertTimeToUtc(today, _dayZone);
    }

    /// <summary>The bands of the full view, hidden as a group in compact mode.</summary>
    private Control[] _fullViewBands = [];

    /// <summary>Where the window sat before it was minimised, so it can go back.</summary>
    private Rectangle _restoreBounds;

    /// <summary>The full view's MinimumSize, swapped out while the compact view is up.</summary>
    private Size _fullViewMinimum;

    // These mirror the designer's ClientSize, and exist so switching modes does not have to
    // hard-code numbers that the designer also owns.
    private const int FullWidth = 460;
    private const int FullHeight = 584;
    private const int CompactWidth = 132;
    private const int CompactHeight = 28;

    /// <summary>Where the user last dragged the compact readout to, if anywhere.</summary>
    private Point? _compactPosition;

    /// <summary>
    /// Where the compact readout should appear, as set by the owner from saved settings.
    /// </summary>
    /// <remarks>
    /// An always-on-top widget that reappears in the same spot every time it is minimised
    /// is unusable: the user drags it somewhere clear, it goes away, and it comes back on
    /// top of what they were doing. The position is remembered across restarts.
    /// </remarks>
    [DefaultValue(null)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Point? CompactPosition
    {
        get => _compactPosition;
        set => _compactPosition = value;
    }

    /// <summary>Whether the window is currently showing the compact readout.</summary>
    public bool IsCompact { get; private set; }

    /// <summary>Seconds of history currently in the rolling buffer.</summary>
    public int SampleCount
    {
        get
        {
            lock (_sampleGate)
            {
                return _samples.Count;
            }
        }
    }

    /// <summary>Wires the form to a running monitor.</summary>
    public void Attach(TrafficMonitor monitor, ITrafficHistoryStore historyStore)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        ArgumentNullException.ThrowIfNull(historyStore);

        _monitor = monitor;
        _historyStore = historyStore;
        _scopeId = monitor.Settings.SelectedInterfaceId ?? TrafficSnapshot.TotalScopeId;

        // The picker needs the real adapter list, which the monitor already read on startup.
        interfacePicker.SetInterfaces(monitor.GetKnownInterfaces(), monitor.Settings.SelectedInterfaceId);

        _traffic = monitor.GetLatest();
        RenderAll();

        // Seed the day's peak from history on every launch. ResetWindow covers a change of
        // adapter but is not called here, so without this the card read "peak today" while
        // showing only what had been sampled since the app started - which is the one case
        // the stored maxima exist to fix.
        _ = RestorePeakAsync();

        monitor.Sampled += OnSampled;
    }

    /// <summary>Detaches from the monitor so its background loop stops updating a closing form.</summary>
    public void Detach()
    {
        if (_monitor is not null)
        {
            _monitor.Sampled -= OnSampled;
            _monitor = null;
        }
    }

    /// <summary>Shows the window and brings it to the front, restoring from the tray.</summary>
    public void ShowAndRaise()
    {
        // Asking for the app means asking for the whole app. Coming back from the tray
        // while still compact would look like the window failed to open.
        ExitCompactMode();

        Show();
        WindowState = FormWindowState.Normal;

        NativeMethods.ForceToForeground(this);
        BringToFront();
        Focus();
    }

    /// <summary>Raised when the user picks a different connection.</summary>
    public event EventHandler<string>? ScopeChanged;

    /// <summary>Raised when the user asks for the settings window.</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>Raised when the user asks for the day-by-day history window.</summary>
    public event EventHandler? HistoryRequested;

    private void OnHistoryClick(object? sender, EventArgs e) => HistoryRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Right-click menu for the compact readout.
    /// </summary>
    /// <remarks>
    /// The compact view is two numbers with no buttons of its own, so without this there
    /// would be no way back to the full window, or out of the app, except via the tray icon.
    /// </remarks>
    [DefaultValue(null)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ContextMenuStrip? CompactMenu
    {
        get => _compactMenu;
        set
        {
            _compactMenu = value;

            if (_compactMenu is not null)
            {
                compactMeter.ContextMenuStrip = _compactMenu;
            }
        }
    }

    private ContextMenuStrip? _compactMenu;

    private NetMeterSettings Settings => _monitor?.Settings ?? new NetMeterSettings();

    private void ApplyChrome()
    {
        // A one PHYSICAL pixel frame at every scale, as the shape tests pin: a border
        // this thin is a hairline, and hairlines stay one pixel wide on a 4K display.
        Padding = new Padding(1);
        _fullViewPadding = Padding;

        foreach (Control control in new Control[]
                 {
                     headerBar, connectionHost, dialHost, reportHost, graphHost, statusStrip,
                     appTitle, appSubtitle, graphCaption, graphScaleLabel,
                 })
        {
            control.MouseDown += OnChromeMouseDown;
        }

        downloadDial.MouseDown += OnChromeMouseDown;
        uploadDial.MouseDown += OnChromeMouseDown;
        trafficGraph.MouseDown += OnChromeMouseDown;

        // The compact readout raises this from its own strip and its own double-click.
        compactMeter.RestoreRequested += OnCompactRestoreRequested;
        compactMeter.DragStarted += OnCompactDragStarted;
        compactMeter.DragMoved += OnCompactDragMoved;
        compactMeter.DragEnded += OnCompactDragEnded;

        // Every band of the full view, so compact mode can swap them out wholesale.
        _fullViewBands =
        [
            headerBar, connectionHost, dialHost, reportHost, graphHost, statusStrip,
        ];

        // Prime the dials so they never show an empty arc before the first sample lands.
        downloadDial.Direction = Infrastructure.TrafficDirection.Download;
        uploadDial.Direction = Infrastructure.TrafficDirection.Upload;
    }

    private void OnChromeMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            NativeMethods.DragWindow(this);
        }
    }

    private void OnSampled(object? sender, TrafficTick tick)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(new Action(() => OnSampled(sender, tick)));
            }
            catch (InvalidOperationException)
            {
                // The form is closing; the next sample will simply be ignored.
            }

            return;
        }

        _traffic = tick.PerInterface;
        _scopeId = tick.ScopeId;
        _rates = tick.Rates;

        AppendSample(tick.Rates);
        RenderAll();
    }

    private string? ResolveSelectedId() =>
        _scopeId == TrafficSnapshot.TotalScopeId ? null : _scopeId;

    private void AppendSample(TrafficRates rates)
    {
        lock (_sampleGate)
        {
            _samples.Add(new TrafficSample(rates.BytesReceivedPerSecond, rates.BytesSentPerSecond));

            _peakDownload = Math.Max(_peakDownload, rates.BytesReceivedPerSecond);
            _peakUpload = Math.Max(_peakUpload, rates.BytesSentPerSecond);

            var window = Math.Max(1, Settings.GraphWindowSeconds);
            var interval = Math.Max(250, Settings.PollIntervalMs);
            var maxSamples = Math.Max(2, window * 1000 / interval);

            while (_samples.Count > maxSamples)
            {
                _samples.RemoveAt(0);
            }
        }
    }

    private void RenderAll()
    {
        RenderPicker();
        RenderDials();
        RenderGraph();
        RenderReport();
        RenderStatus();
        RenderCompact();
    }

    /// <summary>
    /// Updates the compact readout. It shows the same rates as the dials, so it stays
    /// correct while it is hidden — no repaint cost when it is not on screen.
    /// </summary>
    private void RenderCompact()
    {
        var (rates, _) = ResolveScope();

        compactMeter.DownloadBytesPerSecond = rates.BytesReceivedPerSecond;
        compactMeter.UploadBytesPerSecond = rates.BytesSentPerSecond;

        // No connection name. The compact readout carries the two rates and nothing else:
        // naming the adapter cost a line of height that the bar needed, and left the
        // corners of what should be a pill square. The full window says which adapter it
        // is watching, and switching there switches the pill too.
    }

    private void RenderPicker()
    {
        // Fed from the traffic the tick already carried rather than a fresh adapter
        // enumeration: re-reading every network card on the UI thread, once a second
        // forever, is tens of milliseconds of stall the tick's own data makes pointless.
        interfacePicker.SetInterfaces(
            _traffic.Select(static traffic => traffic.Interface).ToList(),
            ResolveSelectedId());
    }

    private void RenderDials()
    {
        var (rates, label) = ResolveScope();

        downloadDial.BytesPerSecond = rates.BytesReceivedPerSecond;
        uploadDial.BytesPerSecond = rates.BytesSentPerSecond;
        downloadDial.PeakBytesPerSecond = _peakDownload;
        uploadDial.PeakBytesPerSecond = _peakUpload;
        downloadDial.Caption = "Download";
        uploadDial.Caption = "Upload";

        var speed = ResolveLinkSpeed();
        downloadDial.SubCaption = speed;
        uploadDial.SubCaption = speed;
    }

    private string ResolveLinkSpeed()
    {
        var reading = _traffic.FirstOrDefault(traffic =>
            string.Equals(traffic.Interface.Id, _scopeId, StringComparison.OrdinalIgnoreCase));

        var bits = reading?.Interface.LinkSpeedBitsPerSecond ?? 0;

        return bits > 0
            ? $"{bits / 1_000_000} Mbps link"
            : string.Empty;
    }

    private (TrafficRates Rates, string Label) ResolveScope()
    {
        // A named interface always wins, so the dials follow the picker.
        if (!string.IsNullOrEmpty(_scopeId) && _scopeId != TrafficSnapshot.TotalScopeId)
        {
            var match = _traffic.FirstOrDefault(traffic =>
                string.Equals(traffic.Interface.Id, _scopeId, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
            {
                return (match.Rates, match.Interface.Name);
            }
        }

        return (_rates, TrafficSnapshot.TotalScopeName);
    }

    private void RenderGraph()
    {
        lock (_sampleGate)
        {
            trafficGraph.Samples = _samples.ToList();
        }

        trafficGraph.EmptyMessage = _samples.Count < 2
            ? "Collecting traffic…"
            : "No traffic in this window";

        graphScaleLabel.Text = $"scale {Core.Formatting.ByteFormatter.FormatRate(trafficGraph.AxisScale, 0)}";
    }

    private void RenderReport()
    {
        var downloadedToday = 0L;
        var uploadedToday = 0L;

        if (_historyStore is not null)
        {
            try
            {
                var startOfDay = StartOfTodayUtc();
                var totalsTask = _historyStore.GetTotalsAsync(_scopeId, startOfDay, DateTimeOffset.UtcNow);
                totalsTask.Wait(TimeSpan.FromMilliseconds(400));

                if (totalsTask.IsCompletedSuccessfully)
                {
                    downloadedToday = totalsTask.Result.BytesReceived;
                    uploadedToday = totalsTask.Result.BytesSent;
                }
            }
            catch (Exception failure)
            {
                AppLog.Warn($"Could not read today's totals: {failure.Message}");
            }
        }

        statDownloaded.Value = ByteFormatter.Format(downloadedToday);
        statUploaded.Value = ByteFormatter.Format(uploadedToday);

        // Every rate on screen is formatted the same way. The peak figure was printed
        // twice - once in a card's detail line with no decimals and once on the peak card
        // with one - so the same number read as "1021 KB/s" in one place and "1020.9 KB/s"
        // in the one next to it, which made both look like a mistake. One formatter, one
        // set of decimals, and the unit still follows the magnitude: KB/s below a
        // megabyte a second, MB/s above it.
        var peak = Math.Max(_peakDownload, _peakUpload);

        statDownloaded.Detail = _peakDownload > 0 ? $"peak {ByteFormatter.FormatRate(_peakDownload, PeakDecimals)}" : string.Empty;
        statUploaded.Detail = _peakUpload > 0 ? $"peak {ByteFormatter.FormatRate(_peakUpload, PeakDecimals)}" : string.Empty;

        statPeak.Value = peak > 0 ? ByteFormatter.FormatRate(peak, PeakDecimals) : "—";

        // "upload" on its own, under a number already labelled "peak", said nothing a
        // reader could not also infer wrongly. These say which direction the figure came
        // from and that it is the fastest of the two.
        statPeak.Detail = peak > 0
            ? _peakDownload >= _peakUpload ? "fastest download" : "fastest upload"
            : string.Empty;
    }

    /// <summary>Decimals used for every rate shown on the report cards.</summary>
    private const int PeakDecimals = 1;

    private void RenderStatus()
    {
        var (rates, _) = ResolveScope();
        var quiet = rates.IsIdle;

        statusDot.BackColor = quiet ? Theme.TextDisabled : Theme.Download;
        statusLabel.Text = quiet ? "Idle" : "Live";
        statusLabel.ForeColor = quiet ? Theme.TextSecondary : Theme.Download;
        updatedLabel.Text = $"Sampled {RelativeTimeFormatter.From(DateTimeOffset.UtcNow)}";
    }

    private void OnInterfaceSelected(object? sender, string scopeId)
    {
        _scopeId = scopeId;
        ResetWindow();

        if (_monitor is not null)
        {
            _monitor.Settings.SelectedInterfaceId = scopeId == TrafficSnapshot.TotalScopeId ? null : scopeId;
        }

        RenderAll();

        ScopeChanged?.Invoke(this, scopeId);
    }

    private void ResetWindow()
    {
        lock (_sampleGate)
        {
            _samples.Clear();
            _peakDownload = 0;
            _peakUpload = 0;
        }

        // The peak card says "peak today", so the starting point has to be today's peak
        // and not zero. Sampling alone would reset the day's high-water mark every time
        // the app was restarted, which is the difference between a peak and a high point
        // in the last ten minutes.
        _ = RestorePeakAsync();

        RenderAll();
    }

    /// <summary>Seeds the running peak from today's recorded history, for the current scope.</summary>
    private async Task RestorePeakAsync()
    {
        if (_historyStore is null)
        {
            return;
        }

        var scope = _scopeId;
        var startOfDay = StartOfTodayUtc();

        PeakRates stored;

        try
        {
            // The store must exist before it can be read: on a first launch this read
            // races the monitor's own InitializeAsync, and losing that race meant a
            // "no such table" fault and a peak card that never seeded.
            await _historyStore.InitializeAsync();

            // No ConfigureAwait here: the continuation calls RenderReport, which touches
            // controls, and must come back to the UI thread this method was started on.
            // With the real store the await is genuinely asynchronous, so the ConfigureAwait
            // that used to be here ran the render on a thread-pool thread.
            stored = await _historyStore
                .GetPeakRatesAsync(scope, startOfDay, DateTimeOffset.UtcNow);
        }
        catch (Exception failure)
        {
            AppLog.Warn($"Could not read today's peak: {failure.Message}");
            return;
        }

        lock (_sampleGate)
        {
            // Guarded on the scope, because the read is asynchronous and the user can
            // switch adapter while it is in flight. Seeding the peak from another adapter's
            // history would be worse than showing none.
            if (_scopeId != scope || !stored.HasAny)
            {
                return;
            }

            _peakDownload = Math.Max(_peakDownload, stored.MaxReceivedBps);
            _peakUpload = Math.Max(_peakUpload, stored.MaxSentBps);
        }

        RenderReport();
    }

    private void OnSampleClick(object? sender, EventArgs e)
    {
        if (_monitor is null)
        {
            return;
        }

        _ = _monitor.SampleOnceAsync();
    }

    private void OnSettingsClick(object? sender, EventArgs e)
    {
        SettingsRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Shrinks the window to the compact readout and parks it against the right-hand edge of
    /// the working area.
    /// </summary>
    /// <remarks>
    /// The window is not hidden. A minimised app that leaves nothing on screen has to be
    /// found again from the tray, which defeats the purpose of watching a speed: the point
    /// of this mode is a couple of numbers that stay visible without stealing focus.
    /// </remarks>
    public void EnterCompactMode()
    {
        if (IsCompact)
        {
            return;
        }

        // Save the full-view position once. After a restore, Bounds already equals the saved
        // value, so re-entering compact must not overwrite it with the compact size.
        if (_restoreBounds.IsEmpty || Bounds != _restoreBounds)
        {
            _restoreBounds = Bounds;
        }

        foreach (var band in _fullViewBands)
        {
            band.Visible = false;
        }

        compactHost.Visible = true;

        IsCompact = true;

        // Stay above whatever the user switches to. A minimised window that sinks behind
        // the full-screen app you just opened is not a readout, it is clutter — the whole
        // reason to have this mode is that the rates stay visible while you work.
        TopMost = true;
        RaiseCompactToTop();
        _topmostTimer.Start();

        // Compact mode has no MinimumSize to honour: the full view's minimum is larger than
        // the whole compact window, and leaving it in place would clamp the resize away.
        // The new minimum must be set BEFORE the resize, not from the current Size — which
        // at this point is still the full-view size, and would clamp the shrink to itself.
        _fullViewMinimum = MinimumSize;
        MinimumSize = new Size(Theme.Px(CompactWidth), Theme.Px(CompactHeight));

        // Setting Location here must not overwrite the remembered spot with the one the
        // code just chose, so tracking is paused around the resize.
        _suppressPositionTracking = true;

        try
        {
            Size = new Size(Theme.Px(CompactWidth), Theme.Px(CompactHeight));
            Location = ResolveCompactPosition();
        }
        finally
        {
            _suppressPositionTracking = false;
        }

        // Clip the window to the pill. Rounding the readout's own corners was not enough:
        // compact mode is this same window shrunk down, and a window is always a rectangle,
        // so its background still filled the four corners the pill left empty and the
        // readout read as a rounded rectangle sitting inside a square outline.
        ApplyCompactShape();

        // Entering from a hidden window (the tray menu's "Minimise to a small readout"
        // after closing to the tray) must actually show the widget, or the menu item
        // appears to do nothing. Without activation: the user has not asked for focus.
        if (!Visible)
        {
            NativeMethods.ShowWithoutActivating(this);
        }

        RenderCompact();
    }

    /// <summary>
    /// Gives the window the readout's outline, or gives it back its ordinary rectangle.
    /// </summary>
    /// <remarks>
    /// A window region is the only thing that makes the corners genuinely round: the form's
    /// own background is opaque and rectangular, so anything it paints outside the pill is
    /// visible whether or not the control drew a curve there. It also means clicks on the
    /// corners fall through to whatever is behind, which is what a readout that looks like a
    /// floating pill should do.
    /// <para>
    /// Applied after the resize, because the region is in window coordinates and the
    /// readout's height is what sets the radius.
    /// </para>
    /// </remarks>
    /// <summary>
    /// The form's one pixel padding, which compact mode removes and the full view restores.
    /// </summary>
    /// <remarks>
    /// Captured from the form rather than hard-coded, so changing the padding for the
    /// dashboard cannot leave the readout's frame behind.
    /// </remarks>
    private Padding _fullViewPadding = new(1);

    private void ApplyCompactShape()
    {
        Region? previous = Region;

        // The form carries a one pixel padding so the full view reads as having an edge.
        // In compact mode that padding is a frame of the window's own background all the
        // way around the readout - a dark rectangle with the pill sitting inside it. The
        // readout is the whole window here, so the padding goes.
        Padding = IsCompact ? Padding.Empty : _fullViewPadding;

        if (IsCompact)
        {
            var radius = ClientSize.Height / 2f;

            using var path = new GraphicsPath();

            var diameter = radius * 2f;
            var width = ClientSize.Width - 1f;
            var height = ClientSize.Height - 1f;

            path.AddArc(new RectangleF(0f, 0f, diameter, diameter), 180f, 90f);
            path.AddArc(new RectangleF(width - diameter, 0f, diameter, diameter), 270f, 90f);
            path.AddArc(new RectangleF(width - diameter, height - diameter, diameter, diameter), 0f, 90f);
            path.AddArc(new RectangleF(0f, height - diameter, diameter, diameter), 90f, 90f);
            path.CloseFigure();

            previous?.Dispose();

            Region = new Region(path);
        }
        else
        {
            previous?.Dispose();
            Region = null;
        }
    }

    /// <summary>
    /// Where to put the compact readout: wherever the user last dragged it, or the
    /// right-hand edge of the working area the first time.
    /// </summary>
    private Point ResolveCompactPosition()
    {
        var area = Screen.FromControl(this).WorkingArea;

        if (_compactPosition is not { } saved)
        {
            return DefaultCompactPosition(area);
        }

        // The remembered spot is clamped rather than trusted outright: the user may have
        // unplugged the monitor the widget was on, and restoring an off-screen position
        // would lose the window completely.
        return ClampToWorkingArea(saved, area);
    }

    /// <summary>The first-run position: bottom right, just above the taskbar.</summary>
    private Point DefaultCompactPosition(Rectangle area) => new(
        area.Right - Width - Theme.Px(12),
        area.Bottom - Height - Theme.Px(12));

    /// <summary>Keeps the whole window inside the working area.</summary>
    private Point ClampToWorkingArea(Point wanted, Rectangle area)
    {
        var left = Math.Clamp(wanted.X, area.Left, Math.Max(area.Left, area.Right - Width));
        var top = Math.Clamp(wanted.Y, area.Top, Math.Max(area.Top, area.Bottom - Height));

        return new Point(left, top);
    }

    /// <summary>Keeps a remembered window rectangle inside the working area it overlaps.</summary>
    private Rectangle ClampToWorkingArea(Rectangle wanted)
    {
        // FromRectangle rather than FromControl: at this moment the window is still the
        // compact widget, which may sit on a different monitor from the one the full
        // window remembers. If that monitor is gone, the nearest one wins.
        var area = Screen.FromRectangle(wanted).WorkingArea;

        var left = Math.Clamp(wanted.Left, area.Left, Math.Max(area.Left, area.Right - wanted.Width));
        var top = Math.Clamp(wanted.Top, area.Top, Math.Max(area.Top, area.Bottom - wanted.Height));

        return new Rectangle(left, top, wanted.Width, wanted.Height);
    }

    /// <summary>
    /// Remembers where the user put the widget, as soon as they move it.
    /// </summary>
    /// <remarks>
    /// Captured on move rather than on restore, so a crash while the widget is up does not
    /// lose the position.
    /// </remarks>
    protected override void OnMove(EventArgs e)
    {
        base.OnMove(e);

        if (IsCompact && !_suppressPositionTracking)
        {
            _compactPosition = Location;
        }
    }

    private bool _suppressPositionTracking;

    /// <summary>
    /// Keeps the compact readout at the head of the topmost band, and out of the way of
    /// full-screen video, while it is on screen.
    /// </summary>
    /// <remarks>
    /// A fullscreen video player becomes topmost itself and, being activated more recently,
    /// lands above a widget that set the flag earlier. Polling for that is what keeps the
    /// rates readable. The interval is short because the thing being waited on is a person
    /// pressing full-screen and expecting the readout to get out of the way at once; at two
    /// seconds it lingered over the opening of a film, which is exactly when it is most
    /// annoying. The check itself is two cheap Win32 calls, so the cost is negligible
    /// even in compact mode, and the timer does not run at all otherwise.
    /// </remarks>
    private readonly System.Windows.Forms.Timer _topmostTimer = new() { Interval = 300 };

    private void ConfigureTopmostTimer()
    {
        _topmostTimer.Tick += (_, _) => RaiseCompactToTop();
    }

    private void RaiseCompactToTop()
    {
        if (!IsCompact || IsDisposed || !IsHandleCreated)
        {
            return;
        }

        if (NativeMethods.IsFullScreenPresentationShowing(this))
        {
            // Get out of the way of whatever is being watched. Coming back is handled
            // below, so nothing is lost by hiding rather than covering the video.
            if (!_hiddenForFullScreen)
            {
                _hiddenForFullScreen = true;
                Hide();
            }

            return;
        }

        if (_hiddenForFullScreen)
        {
            _hiddenForFullScreen = false;

            // Shown without activation: the user has not asked for this window, so taking
            // focus from whatever they just came back to would be rude.
            NativeMethods.ShowWithoutActivating(this);
        }

        NativeMethods.RaiseWithinTopmost(this);
    }

    private bool _hiddenForFullScreen;

    /// <summary>Restores the full window from the compact readout.</summary>
    public void ExitCompactMode()
    {
        if (!IsCompact)
        {
            return;
        }

        compactHost.Visible = false;

        foreach (var band in _fullViewBands)
        {
            band.Visible = true;
        }

        IsCompact = false;

        // The restore jumps back to where the full window was, so stop the move that
        // causes from overwriting the remembered compact position.
        _suppressPositionTracking = true;

        // Always-on-top belongs to the compact readout only. A floating full dashboard
        // would sit over everything the user is trying to do.
        TopMost = false;
        _topmostTimer.Stop();

        MinimumSize = _fullViewMinimum;

        if (_restoreBounds.IsEmpty)
        {
            Size = new Size(Theme.Px(FullWidth), Theme.Px(FullHeight));
        }
        else
        {
            // Clamped rather than trusted: the monitor the full window lived on can be
            // unplugged while the widget is compact, and a window with no taskbar button
            // that lands off-screen is unreachable for good.
            Bounds = ClampToWorkingArea(_restoreBounds);
        }

        _suppressPositionTracking = false;

        // The window was clipped to a pill for compact mode; the full view is an ordinary
        // rectangle and would otherwise come back with its corners bitten off.
        ApplyCompactShape();

        RenderAll();
    }

    /// <summary>Switches between the full window and the compact readout.</summary>
    public void ToggleCompactMode()
    {
        if (IsCompact)
        {
            ExitCompactMode();
        }
        else
        {
            EnterCompactMode();
        }
    }

    private void OnMinimizeClick(object? sender, EventArgs e) => EnterCompactMode();

    private void OnCompactRestoreRequested(object? sender, EventArgs e) => ExitCompactMode();

    private void OnCompactDragStarted(object? sender, EventArgs e)
    {
        _compactDragOrigin = Location;
        _compactDragging = true;
    }

    private void OnCompactDragMoved(Point delta)
    {
        if (!_compactDragging)
        {
            return;
        }

        // The bar is following the cursor, so its own coordinates shift as it moves; the
        // drag is measured from where the window was when the drag began.
        Location = new Point(
            _compactDragOrigin.X + delta.X,
            _compactDragOrigin.Y + delta.Y);
    }

    private void OnCompactDragEnded(object? sender, EventArgs e) => _compactDragging = false;

    private Point _compactDragOrigin;
    private bool _compactDragging;

    private void OnCloseButtonClick(object? sender, EventArgs e)
    {
        Close();
    }

    private void OnStatusStripPaint(object? sender, PaintEventArgs e)
    {
        using var pen = new Pen(Theme.BorderSoft, Theme.Px(1f));
        e.Graphics.DrawLine(pen, 0, 0, statusStrip.Width, 0);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Closing with the X normally hides the window and keeps the monitor running,
        // matching how a tray app is expected to behave.
        if (_monitor is not null && Settings.MinimizeToTrayOnClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Detach();
        _topmostTimer.Stop();
        _topmostTimer.Dispose();
        base.OnFormClosed(e);
    }
}
