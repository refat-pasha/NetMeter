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
    private readonly ITrafficHistoryStore _store;
    private readonly Func<string> _scopeId;
    private readonly Func<DateTimeOffset> _now;
    private readonly Func<int> _retentionDays;

    private IReadOnlyList<DatedTraffic> _days = [];

    public HistoryForm(
        ITrafficHistoryStore store,
        Func<string> scopeId,
        Func<DateTimeOffset> now,
        Func<int> retentionDays)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _scopeId = scopeId ?? throw new ArgumentNullException(nameof(scopeId));
        _now = now ?? throw new ArgumentNullException(nameof(now));
        _retentionDays = retentionDays ?? throw new ArgumentNullException(nameof(retentionDays));

        InitializeComponent();
        ApplyChrome();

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
        Padding = new Padding(1);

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

        var days = rangeSelector.SelectedValue;
        var scope = _scopeId();
        var to = _now();

        // Start at UTC midnight of the day `days` back, so the chart shows whole days
        // rather than a partial first one.
        var from = to.UtcDateTime.Date.AddDays(-(days - 1));

        _ = Task.Run(async () =>
        {
            IReadOnlyList<DatedTraffic> result;
            string? failure = null;

            try
            {
                result = await _store
                    .GetDailyTotalsAsync(scope, new DateTimeOffset(from, TimeSpan.Zero), to)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                result = [];
                failure = ex.Message;
            }

            try
            {
                BeginInvoke(() => Apply(result, days, failure));
            }
            catch (InvalidOperationException)
            {
                // The window closed while the query was running.
            }
        });
    }

    private void Apply(IReadOnlyList<DatedTraffic> days, int range, string? failure)
    {
        if (IsDisposed)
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
        usageChart.EmptyMessage = $"Nothing recorded in the last {range} days.";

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

        busiestDay.Value = busiest is null ? "—" : busiest.Value.ToString("dd MMM");
        busiestDay.Detail = peak > 0 ? ByteFormatter.FormatRate(peak / 86400d, 0) + "/s avg" : string.Empty;

        footer.Text = recorded == 0
            ? $"Nothing recorded in the last {range} days. History is kept for {_retentionDays()} days."
            : $"Recorded usage for {ScopeName()}, last {range} days. History is kept for {_retentionDays()} days.";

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
        var to = _now();
        var first = to.UtcDateTime.Date.AddDays(-(range - 1));
        var byDay = days.ToDictionary(day => day.PeriodStartUtc.UtcDateTime.Date);

        var filled = new List<DatedTraffic>(range);

        for (var offset = 0; offset < range; offset++)
        {
            var date = first.AddDays(offset);

            filled.Add(byDay.TryGetValue(date, out var day)
                ? day
                : new DatedTraffic(new DateTimeOffset(date, TimeSpan.Zero), 0, 0));
        }

        return filled;
    }

    /// <summary>Names the scope for a human; the internal total id reads as noise in a sentence.</summary>
    private string ScopeName() =>
        _scopeId() == TrafficSnapshot.TotalScopeId ? "all interfaces" : _scopeId();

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