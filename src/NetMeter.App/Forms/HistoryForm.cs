using System.Windows.Forms;
using NetMeter.App.Controls;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Formatting;
using NetMeter.Core.History;
using NetMeter.Core.Models;

namespace NetMeter.App.Forms;

/// <summary>
/// Day-by-day recorded traffic, read back from history.
/// </summary>
/// <remarks>
/// The data this shows has been written to the database all along — one bucket per minute,
/// kept for the configured retention — but nothing ever read it back except today's total in
/// the main window. <see cref="ITrafficHistoryStore.GetDailyTotalsAsync"/> already groups
/// those minutes into days, so this window is a reader rather than a new data feature.
/// </remarks>
public partial class HistoryForm : Form
{
    /// <summary>
    /// The range sentinel that asks for everything ever recorded: the span runs from the
    /// first retained day to today rather than a count of days back.
    /// </summary>
    private const int AllTime = 0;

    private readonly ITrafficHistoryStore _store;
    private readonly Func<string> _scopeId;
    private readonly Func<DateTimeOffset> _now;
    private readonly Func<int> _retentionDays;
    private readonly TimeZoneInfo _dayZone;
    private readonly Func<string, string>? _resolveScopeName;

    private IReadOnlyList<DatedTraffic> _days = [];
    private int _requestId;

    public HistoryForm(
        ITrafficHistoryStore store,
        Func<string> scopeId,
        Func<DateTimeOffset> now,
        Func<int> retentionDays,
        TimeZoneInfo? dayZone = null,
        Func<string, string>? resolveScopeName = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _scopeId = scopeId ?? throw new ArgumentNullException(nameof(scopeId));
        _now = now ?? throw new ArgumentNullException(nameof(now));
        _retentionDays = retentionDays ?? throw new ArgumentNullException(nameof(retentionDays));
        _dayZone = dayZone ?? TimeZoneInfo.Local;
        _resolveScopeName = resolveScopeName;

        InitializeComponent();
        ApplyChrome();

        // The bars are labelled in the same zone the days are grouped by, so a day that
        // starts at local midnight is named by the local calendar.
        usageChart.DisplayZone = _dayZone;

        // The default range is the middle of the three. The initial read happens in OnLoad,
        // not here: a form has no window handle until it is shown, and Reload needs one to
        // post its result back to, so loading from the constructor silently did nothing and
        // the window opened empty.
        rangeSelector.SelectedIndex = 1;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        Reload();
    }

    private void ApplyChrome()
    {
        // The frame band: docking lays the bands inside it, leaving the outermost band
        // for the painted edge.
        Padding = DialogChrome.FramePadding;

        foreach (Control control in new Control[] { captionBar, rangeBar, chartHost, summaryBar, footer })
        {
            control.MouseDown += OnChromeMouseDown;
        }
    }

    private void OnChromeMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            NativeMethods.DragWindow(this);
        }
    }

    /// <summary>
    /// The system shadow that separates the window from the main window it floats over.
    /// </summary>
    /// <remarks>
    /// Like the settings dialog, this window is borderless in the same flat colour as
    /// the main one, so without a shadow and a painted edge the two dissolve into a
    /// single surface and the window reads as a page of the app rather than a window
    /// over it.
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

        // The one-pixel padding ApplyChrome sets leaves this band free: docked content
        // lays out inside the padding, so the edge has surface of its own to sit on.
        DialogChrome.PaintEdge(e.Graphics, ClientSize);
    }

    private void OnCloseClick(object? sender, EventArgs e) => Close();

    /// <summary>
    /// Re-reads the range on the UI thread.
    /// </summary>
    /// <remarks>
    /// The read is on a background thread because it goes to SQLite and the window must
    /// stay responsive while a 90-day query runs. Errors are shown in place rather than as
    /// a dialog: a failure to read history is not something the user can do anything about,
    /// and a modal box for it would be more disruptive than the information is worth.
    /// </remarks>
    private void Reload()
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        var requestId = ++_requestId;
        var requested = rangeSelector.SelectedValue;
        var scope = _scopeId();
        var to = _now();

        // Start at midnight of the day `days` back in the zone the user reads — a
        // history "day" is a calendar day, not a UTC one — so the chart shows whole
        // days rather than a partial first one. The all-time range starts at the
        // beginning of recorded history instead of a computed date: the store simply
        // returns everything it still holds, and the span follows from the answer.
        var today = TimeZoneInfo.ConvertTime(to, _dayZone).Date;
        var from = requested == AllTime
            ? DateTimeOffset.MinValue
            : TimeZoneInfo.ConvertTimeToUtc(today.AddDays(-(requested - 1)), _dayZone);

        _ = Task.Run(async () =>
        {
            IReadOnlyList<DatedTraffic> result;
            string? failure = null;

            try
            {
                // The offset pins the store's grouping to the same zone; the offset at
                // `to` is the window's, which is off by an hour only across a DST
                // transition inside the range.
                result = await _store
                    .GetDailyTotalsAsync(scope, from, to, _dayZone.GetUtcOffset(to))
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                result = [];
                failure = ex.Message;
            }

            // The all-time span is however long the history is: the chart runs from the
            // first recorded day to today, not from a fixed count of days back.
            var range = requested;

            if (requested == AllTime)
            {
                range = result.Count == 0
                    ? 1
                    : (today - TimeZoneInfo.ConvertTime(result[0].PeriodStartUtc, _dayZone).Date).Days + 1;
            }

            try
            {
                BeginInvoke(() => Apply(result, requested, range, failure, requestId));
            }
            catch (InvalidOperationException)
            {
                // The window closed while the query was running.
            }
        });
    }

    private void Apply(IReadOnlyList<DatedTraffic> days, int requested, int range, string? failure, int requestId)
    {
        if (IsDisposed)
        {
            return;
        }

        // Reads are started on demand and finish out of order: a slow 90-day query can
        // complete after the 7-day one that replaced it, and applying it here would
        // leave the chart contradicting the range selector that sits above it.
        if (requestId != _requestId)
        {
            return;
        }

        if (failure is not null)
        {
            _days = [];
            usageChart.Days = [];
            usageChart.EmptyMessage = "History could not be read.";
            footer.Text = $"Last error: {failure}";
            return;
        }

        _days = days;

        // The chart lays days out by position, so handing it only the days that were
        // recorded would stretch two consecutive days across the whole month and make them
        // look like the start and end of it. Filling the missing days with nothing puts
        // each bar on the date it belongs to, and the gaps show where the app was off.
        usageChart.Days = FillGaps(days, range);
        usageChart.EmptyMessage = requested == AllTime
            ? "Nothing recorded yet."
            : $"Nothing recorded in the last {range} days.";

        var received = days.Sum(static day => day.BytesReceived);
        var sent = days.Sum(static day => day.BytesSent);
        var recorded = days.Count;

        totalDownloaded.Value = ByteFormatter.Format(received);
        totalDownloaded.Detail = recorded > 0
            ? recorded == 1 ? "1 day recorded" : $"{recorded} days recorded"
            : string.Empty;

        totalUploaded.Value = ByteFormatter.Format(sent);
        totalUploaded.Detail = recorded > 0 && (received + sent) > 0
            ? $"{sent * 100 / (received + sent)}% of all traffic"
            : string.Empty;

        // The average is over recorded days, not calendar days. A day with no row means the
        // app was not running, and averaging it in would understate a typical day.
        averageDownloaded.Value = recorded > 0 ? ByteFormatter.Format(received / recorded) : "—";
        averageDownloaded.Detail = recorded > 0 ? "per recorded day" : string.Empty;

        var peak = recorded > 0
            ? days.Max(static day => Math.Max(day.BytesReceived, day.BytesSent))
            : 0;

        var busiest = recorded > 0
            ? days.First(day => Math.Max(day.BytesReceived, day.BytesSent) == peak).PeriodStartUtc
            : (DateTimeOffset?)null;

        busiestDay.Value = busiest is null
            ? "—"
            : TimeZoneInfo.ConvertTime(busiest.Value, _dayZone).ToString("dd MMM");
        busiestDay.Detail = peak > 0 ? ByteFormatter.FormatRate(peak / 86400d, 0) + "/s avg" : string.Empty;

        // "since the first recorded day" rather than "the last N days": the all-time
        // range has no N, and the date tells the reader when their history began.
        footer.Text = recorded == 0
            ? (requested == AllTime
                ? $"Nothing recorded yet. History is kept for {_retentionDays()} days."
                : $"Nothing recorded in the last {range} days. History is kept for {_retentionDays()} days.")
            : (requested == AllTime
                ? $"Recorded usage for {ScopeName()}, since "
                    + TimeZoneInfo.ConvertTime(days[0].PeriodStartUtc, _dayZone).ToString("dd MMM yyyy")
                    + $". History is kept for {_retentionDays()} days."
                : $"Recorded usage for {ScopeName()}, last {range} days. History is kept for {_retentionDays()} days.");

        usageChart.Invalidate();
    }

    /// <summary>
    /// Expands the recorded days into one entry per calendar day in the range.
    /// </summary>
    /// <remarks>
    /// Days with nothing recorded become zero-byte entries rather than being skipped, so the
    /// chart's time axis stays a time axis. The range is anchored on the day before today:
    /// the current day is still in progress and is usually the one bar a user wants to see.
    /// </remarks>
    private IReadOnlyList<DatedTraffic> FillGaps(IReadOnlyList<DatedTraffic> days, int range)
    {
        var now = _now();
        var today = TimeZoneInfo.ConvertTime(now, _dayZone).Date;
        var first = today.AddDays(-(range - 1));
        var byDay = days.ToDictionary(day => TimeZoneInfo.ConvertTime(day.PeriodStartUtc, _dayZone).Date);

        var filled = new List<DatedTraffic>(range);

        for (var offset = 0; offset < range; offset++)
        {
            var date = first.AddDays(offset);

            filled.Add(byDay.TryGetValue(date, out var day)
                ? day
                : new DatedTraffic(TimeZoneInfo.ConvertTimeToUtc(date, _dayZone), 0, 0));
        }

        return filled;
    }

    /// <summary>Names the scope for a human; the internal total id reads as noise in a sentence.</summary>
    private string ScopeName()
    {
        var id = _scopeId();

        if (id == TrafficSnapshot.TotalScopeId)
        {
            return "all interfaces";
        }

        // A specific adapter is named the way the picker names it ("Wi-Fi"), not by the
        // GUID the monitor knows it by: an identifier in a sentence a person reads is
        // noise. Without a resolver the id is still the honest fallback.
        return _resolveScopeName?.Invoke(id) ?? id;
    }

    private void OnRangeChanged(object? sender, EventArgs e) => Reload();

    /// <summary>Shows the window and brings it to the front, if it is already open.</summary>
    public void ShowAndRaise()
    {
        if (Visible)
        {
            // Already up: raise it rather than re-reading the same range.
            NativeMethods.ForceToForeground(this);
            return;
        }

        Show();
        Reload();
        NativeMethods.ForceToForeground(this);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Dispose();
        base.OnFormClosed(e);
    }
}