using System.Reflection;
using NetMeter.App.Controls;
using NetMeter.App.Infrastructure;
using NetMeter.Core.History;
using NetMeter.Core.Models;

namespace NetMeter.App.Tests;

/// <summary>
/// Covers the history window and the two controls it is built from.
/// </summary>
/// <remarks>
/// This window reads data that has been written to disk for as long as the app has been
/// running, and which nothing had ever read back. The aggregation it depends on
/// (<c>GetDailyTotalsAsync</c>) existed but was called by nothing, so these tests are as much
/// about the wiring as the drawing.
/// </remarks>
[Collection(UiCollection.Name)]
public class HistoryTests
{
    private static void Click(Control target, Point location) =>
        typeof(Control)
            .GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(target, [new MouseEventArgs(MouseButtons.Left, 1, location.X, location.Y, 0)]);

    private static void Paint(Control control)
    {
        control.CreateControl();
        control.PerformLayout();
        control.Invalidate(true);
        control.Update();
    }

    private static IReadOnlyList<DatedTraffic> Days(int count, long bytesPerDay = 1_000_000)
    {
        var start = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);

        return Enumerable.Range(0, count)
            .Select(index => new DatedTraffic(
                start.AddDays(index),
                bytesPerDay + (index * 1_000),
                bytesPerDay / 2))
            .ToList();
    }

    [Fact]
    public void The_chart_scales_to_its_busiest_day()
    {
        StaRunner.Run(() =>
        {
            using var chart = new UsageChartControl { Days = Days(7) };

            var scale = chart.AxisScale;

            // The scale has to be at least the busiest bar, or the tallest day is clipped.
            var busiest = chart.Days.Max(day => Math.Max(day.BytesReceived, day.BytesSent));
            Assert.True(scale >= busiest, $"Scale {scale} is below the busiest day {busiest}.");
        });
    }

    [Fact]
    public void The_chart_scales_across_every_range_and_extreme()
    {
        StaRunner.Run(() =>
        {
            using var chart = new UsageChartControl();

            foreach (var (count, bytes) in new[]
                     {
                         (1, 0L),
                         (7, 1L),
                         (90, 1024L),
                         (30, 500L * 1024 * 1024),
                         (90, 40L * 1024 * 1024 * 1024),
                     })
            {
                chart.Days = Days(count, bytes);
                Paint(chart);

                var busiest = chart.Days.Count == 0
                    ? 0
                    : chart.Days.Max(day => Math.Max(day.BytesReceived, day.BytesSent));

                Assert.True(
                    chart.AxisScale >= busiest,
                    $"{count} days at {bytes}B/day scaled to {chart.AxisScale}, below {busiest}.");
            }
        });
    }

    [Fact]
    public void The_chart_paints_empty_and_with_no_data_at_all()
    {
        StaRunner.Run(() =>
        {
            using var chart = new UsageChartControl { Days = [] };
            Paint(chart);

            chart.Days = null!;
            Assert.Empty(chart.Days);
            Paint(chart);
        });
    }

    [Fact]
    public void The_range_selector_reports_which_range_was_chosen()
    {
        StaRunner.Run(() =>
        {
            using var selector = new SegmentedSelector
            {
                Options =
                [
                    new SegmentedSelector.Option("7 days", 7),
                    new SegmentedSelector.Option("30 days", 30),
                    new SegmentedSelector.Option("90 days", 90),
                ],
            };

            // Nothing is selected but the first, until something says otherwise.
            Assert.Equal(7, selector.SelectedValue);

            Click(selector, selector.OptionBounds(2).Location);
            Assert.Equal(90, selector.SelectedValue);

            Click(selector, selector.OptionBounds(0).Location);
            Assert.Equal(7, selector.SelectedValue);
        });
    }

    [Fact]
    public void The_range_selector_fires_once_per_real_change()
    {
        StaRunner.Run(() =>
        {
            using var selector = new SegmentedSelector
            {
                Options =
                [
                    new SegmentedSelector.Option("7 days", 7),
                    new SegmentedSelector.Option("30 days", 30),
                ],
            };

            var changes = 0;
            selector.SelectionChanged += (_, _) => changes++;

            // It starts on the first option, so clicking it is not a change. Clicking the
            // second is, and clicking it again is not.
            Click(selector, selector.OptionBounds(1).Location);
            Click(selector, selector.OptionBounds(1).Location);

            Assert.Equal(1, changes);
        });
    }

    [Fact]
    public void The_range_selector_paints_with_and_without_options()
    {
        StaRunner.Run(() =>
        {
            using var selector = new SegmentedSelector();

            selector.Options = [];
            Paint(selector);

            selector.Options =
            [
                new SegmentedSelector.Option("7 days", 7),
                new SegmentedSelector.Option("30 days", 30),
            ];

            Paint(selector);

            selector.SelectedIndex = 1;
            Paint(selector);

            selector.SelectedIndex = 0;
            Paint(selector);
        });
    }

    [Fact]
    public void The_history_window_opens_and_summarises_what_it_reads()
    {
        StaRunner.Run(() =>
        {
            var days = Days(30);

            var store = new FakeHistoryStore
            {
                Daily = days,
                Totals = new TrafficTotals(
                    days.Sum(static d => d.BytesReceived),
                    days.Sum(static d => d.BytesSent)),
            };

            var now = new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero);

            using var form = new Forms.HistoryForm(
                store,
                () => "wifi0",
                () => now,
                () => 90, TimeZoneInfo.Utc);

            // Shown, not just created: the read is posted back with BeginInvoke, which
            // needs a real window handle, and a form that was never shown has none.
            form.Show();
            form.PerformLayout();

            Pump(form, () => store.LastScope is not null);
            form.Hide();

            Assert.Equal("wifi0", store.LastScope);
            Assert.Equal(now, store.LastTo);
        });
    }

    [Fact]
    public void The_history_window_asks_for_whole_days()
    {
        StaRunner.Run(() =>
        {
            var store = new FakeHistoryStore { Daily = [] };

            // The window defaults to the middle range, 30 days. Asked at 12:00 on the 30th,
            // it must start at midnight on the 1st, not at noon on the 1st — otherwise the
            // first bar covers half a day and the totals quietly lose twelve hours.
            var now = new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero);

            using var form = new Forms.HistoryForm(store, () => "all", () => now, () => 90, TimeZoneInfo.Utc);
            form.Show();
            form.PerformLayout();
            Pump(form, () => store.LastFrom is not null);
            form.Hide();

            Assert.NotNull(store.LastFrom);
            Assert.Equal(
                new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero),
                store.LastFrom!.Value);
        });
    }

    [Fact]
    public void The_history_window_survives_a_failing_store()
    {
        StaRunner.Run(() =>
        {
            var store = new FakeHistoryStore { Throw = true };

            using var form = new Forms.HistoryForm(store, () => "all", () => DateTimeOffset.UtcNow, () => 30, TimeZoneInfo.Utc);
            form.Show();
            form.PerformLayout();
            Pump(form, () => store.Attempts > 0);
            form.Hide();

            // A read failure must not take the app down or leave the window unusable.
            Assert.True(form.IsHandleCreated);
        });
    }

    [Fact]
    public void The_axis_divides_into_round_numbers_rather_than_ones()
    {
        // A ceiling that is merely a power of ten still splits into thirds that no one
        // would write down: 5 GB over three bands labels as 5, 3, 2 and 0. The scale is
        // chosen band-first so every line lands on a multiple of 1, 2 or 5 times a power
        // of ten, and the labels come out as 6, 4, 2, 0.
        foreach (var bytes in new long[]
                 {
                     1L,
                     999L,
                     1024L * 1024,
                     500L * 1024 * 1024,
                     1L * 1024 * 1024 * 1024,
                     4_200_000_000L,
                     40L * 1024 * 1024 * 1024,
                     512L * 1024 * 1024 * 1024,
                 })
        {
            var scale = UsageChartControl.AxisScaleFor(Days(7, bytes));

            var band = scale / 3d;
            var magnitude = Math.Pow(10, Math.Floor(Math.Log10(band)));
            var mantissa = band / magnitude;

            Assert.True(
                Math.Abs(mantissa - 1) < 1e-9
                || Math.Abs(mantissa - 2) < 1e-9
                || Math.Abs(mantissa - 5) < 1e-9,
                $"{bytes}B scaled to {scale}: a band of {band} is {mantissa}x10^{Math.Log10(magnitude)}, not a round number.");

            Assert.True(scale >= bytes, $"Scale {scale} is below the busiest day {bytes}.");
        }
    }

    [Theory]
    [InlineData(30, 4)]
    [InlineData(90, 8)]
    [InlineData(7, 1)]
    [InlineData(1, 1)]
    public void The_last_day_is_always_labelled_and_crowded_marks_step_aside(int count, int every)
    {
        var marked = UsageChartControl.LabelIndices(count, every).ToList();

        Assert.NotEmpty(marked);
        Assert.Equal(count - 1, marked[^1]);

        // No two labels closer than a full step, or they overprint into a smudge.
        for (var i = 1; i < marked.Count; i++)
        {
            Assert.True(
                marked[i] - marked[i - 1] >= every,
                $"Labels {marked[i - 1]} and {marked[i]} are closer than the {every}-day step.");
        }
    }

    [Fact]
    public void Every_range_labels_its_own_number_of_days()
    {
        // Seven days with a step of one names every one of them.
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], UsageChartControl.LabelIndices(7, 1).ToArray());

        // A step wider than the range still names the ends, and the last is not repeated.
        Assert.Equal([0, 29], UsageChartControl.LabelIndices(30, 29).ToArray());
        Assert.Equal([], UsageChartControl.LabelIndices(0, 1).ToArray());
        Assert.Equal([0], UsageChartControl.LabelIndices(1, 1).ToArray());
    }

    [Fact]
    public void The_chart_keeps_empty_days_so_the_axis_stays_a_time_axis()
    {
        StaRunner.Run(() =>
        {
            // Two consecutive days recorded inside a thirty day window. Plotted by
            // position, as the chart reads its input, they must land on their own dates
            // rather than being stretched across the month as if a fortnight had passed
            // between them.
            var now = new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero);

            var store = new FakeHistoryStore
            {
                Daily =
                [
                    new DatedTraffic(now.AddDays(-1), 2_000, 1_000),
                    new DatedTraffic(now, 3_000, 500),
                ],
            };

            using var form = new Forms.HistoryForm(store, () => "all", () => now, () => 90, TimeZoneInfo.Utc);
            form.Show();
            Pump(form, () => ChartOf(form).Days.Count > 0);
            form.Hide();

            var chart = Find<UsageChartControl>(form, "usageChart");

            Assert.Equal(30, chart.Days.Count);
            Assert.Equal(2_000, chart.Days[^2].BytesReceived);
            Assert.Equal(3_000, chart.Days[^1].BytesReceived);

            // Everything before the recorded days is present and empty.
            Assert.All(chart.Days.Take(28), day =>
            {
                Assert.Equal(0, day.BytesReceived);
                Assert.Equal(0, day.BytesSent);
            });
        });
    }

    [Fact]
    public void The_summary_counts_recorded_days_not_calendar_days()
    {
        StaRunner.Run(() =>
        {
            var now = new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero);

            var store = new FakeHistoryStore
            {
                Daily =
                [
                    new DatedTraffic(now.AddDays(-1), 4_000, 0),
                    new DatedTraffic(now, 2_000, 0),
                ],
            };

            using var form = new Forms.HistoryForm(store, () => "all", () => now, () => 90, TimeZoneInfo.Utc);
            form.Show();
            Pump(form, () => Find<StatBlock>(form, "DownloadedCard").Value.Length > 0);
            form.Hide();

            var summary = Find<Panel>(form, "summaryBar");

            var downloaded = Find<StatBlock>(summary, "DownloadedCard");
            var average = Find<StatBlock>(summary, "DailyaverageCard");

            Assert.Equal("5.9 KB", downloaded.Value);
            Assert.Equal("2 days recorded", downloaded.Detail);

            // 6000 bytes over the two days that have records. Divided by the thirty
            // calendar days in the range it would read 0.2 KB instead, understating a
            // typical day by a factor of fifteen.
            Assert.Equal("2.9 KB", average.Value);
            Assert.Equal("per recorded day", average.Detail);
        });
    }

    [Fact]
    public void The_footer_names_the_scope_without_leaking_the_internal_id()
    {
        StaRunner.Run(() =>
        {
            var now = new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero);

            var store = new FakeHistoryStore { Daily = [new DatedTraffic(now, 1_000, 1_000)] };

            using var total = new Forms.HistoryForm(
                store, () => TrafficSnapshot.TotalScopeId, () => now, () => 90, TimeZoneInfo.Utc);

            total.Show();
            Pump(total, () => Find<StatBlock>(total, "DownloadedCard").Value.Length > 0);
            total.Hide();

            var footer = (Label)total.Controls["footer"]!;

            Assert.Contains("all interfaces", footer.Text, StringComparison.Ordinal);
            Assert.DoesNotContain(TrafficSnapshot.TotalScopeId, footer.Text, StringComparison.Ordinal);

            using var named = new Forms.HistoryForm(store, () => "wifi0", () => now, () => 90, TimeZoneInfo.Utc);

            named.Show();
            Pump(named, () => Find<StatBlock>(named, "DownloadedCard").Value.Length > 0);
            named.Hide();

            Assert.Contains("wifi0", ((Label)named.Controls["footer"]!).Text, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void All_time_runs_from_the_first_recorded_day_to_today()
    {
        StaRunner.Run(() =>
        {
            var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

            // Recorded history older than the 30-day default: Oct 1 is 68 days before
            // Dec 7, so the all-time view must span days the default range cannot see.
            var store = new FakeHistoryStore
            {
                Daily =
                [
                    new DatedTraffic(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), 1_000, 500),
                    new DatedTraffic(new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero), 2_000, 500),
                    new DatedTraffic(new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero), 3_000, 500),
                ],
            };

            using var form = new Forms.HistoryForm(store, () => "all", () => now, () => 90, TimeZoneInfo.Utc);
            form.Show();
            form.PerformLayout();

            Pump(form, () => ChartOf(form).Days.Count > 0);

            // The default range is the second option; all time is the fourth.
            var selector = Find<SegmentedSelector>(form, "rangeSelector");

            Assert.Equal(30, ChartOf(form).Days.Count);

            selector.SelectedIndex = 3;
            Pump(form, () => ChartOf(form).Days.Count > 30);

            var chart = ChartOf(form);

            // Oct 1 to Dec 7 inclusive is 68 days, and the first bar is the first
            // recorded day — the span follows the history, not a count of days back.
            Assert.Equal(68, chart.Days.Count);
            Assert.Equal(
                new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero),
                chart.Days[0].PeriodStartUtc);

            // Every recorded day counts, including the one the 30-day range left out.
            Assert.Equal("5.9 KB", Find<StatBlock>(form, "DownloadedCard").Value);
            Assert.Equal("3 days recorded", Find<StatBlock>(form, "DownloadedCard").Detail);

            var footer = (Label)form.Controls["footer"]!;

            Assert.Contains("since 01 Oct 2026", footer.Text, StringComparison.Ordinal);
            Assert.DoesNotContain("last 0 days", footer.Text, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void All_time_with_nothing_recorded_says_so()
    {
        StaRunner.Run(() =>
        {
            var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

            using var form = new Forms.HistoryForm(
                new FakeHistoryStore { Daily = [] }, () => "all", () => now, () => 90, TimeZoneInfo.Utc);
            form.Show();
            form.PerformLayout();

            Find<SegmentedSelector>(form, "rangeSelector").SelectedIndex = 3;

            Pump(form, () => ((Label)form.Controls["footer"]!).Text.Contains("Nothing recorded yet."));

            Assert.Equal("Nothing recorded yet.", ChartOf(form).EmptyMessage);
        });
    }

    [Fact]
    public void A_named_adapter_is_resolved_for_the_footer()
    {
        StaRunner.Run(() =>
        {
            var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

            var store = new FakeHistoryStore
            {
                Daily = [new DatedTraffic(new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero), 1_000, 500)],
            };

            using var form = new Forms.HistoryForm(
                store,
                () => "{71553972-CB58-4DD0-ADF7-FCCB0437F077}",
                () => now,
                () => 90,
                TimeZoneInfo.Utc,
                resolveScopeName: _ => "Wi-Fi");
            form.Show();
            form.PerformLayout();

            Pump(form, () => ((Label)form.Controls["footer"]!).Text.Length > 0);

            var footer = (Label)form.Controls["footer"]!;

            Assert.Contains("Wi-Fi", footer.Text, StringComparison.Ordinal);
            Assert.DoesNotContain("{71553972", footer.Text, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void An_empty_range_says_so_rather_than_showing_a_blank_chart()
    {
        StaRunner.Run(() =>
        {
            var store = new FakeHistoryStore { Daily = [] };

            using var form = new Forms.HistoryForm(
                store, () => "all", () => new DateTimeOffset(2026, 10, 30, 0, 0, 0, TimeSpan.Zero), () => 90, TimeZoneInfo.Utc);

            form.Show();
            Pump(form, () => ChartOf(form).Days.Count > 0);
            form.Hide();

            var chart = Find<UsageChartControl>(form, "usageChart");

            Assert.All(chart.Days, day => Assert.Equal(0, day.BytesReceived));
            Assert.Equal(30, chart.Days.Count);
            Assert.Contains("Nothing recorded", chart.EmptyMessage, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void The_four_bands_line_up_from_top_to_bottom()
    {
        StaRunner.Run(() =>
        {
            var form = new Forms.HistoryForm(
                new FakeHistoryStore { Daily = [] },
                () => "all",
                () => new DateTimeOffset(2026, 10, 30, 0, 0, 0, TimeSpan.Zero),
                () => 90,
                TimeZoneInfo.Utc);

            // Docking is only resolved once the window is laid out, so the form has to be
            // shown before its bands mean anything.
            form.Show();
            form.PerformLayout();

            // Every band the window lays out has to have a height to draw into, and the
            // bands must not collide: a chart that overlaps the cards below it hides them.
            var names = new[] { "captionBar", "rangeBar", "chartHost", "summaryBar", "footer" };
            var bands = names.Select(name => (Name: name, Bounds: form.Controls[name]!.Bounds)).ToList();

            var rows = bands.OrderBy(band => band.Bounds.Top).ToList();

            for (var i = 1; i < rows.Count; i++)
            {
                var previous = rows[i - 1].Bounds;
                var current = rows[i].Bounds;

                Assert.True(
                    previous.Bottom <= current.Top,
                    $"{rows[i - 1].Name} ends at {previous.Bottom} but {rows[i].Name} starts at {current.Top}.");
            }

            // The last band finishes flush with the inner edge of the border, which sits a padding
            // inside the client rectangle.
            Assert.Equal(form.ClientSize.Height - form.Padding.Bottom, rows[^1].Bounds.Bottom);

            form.Hide();
        });
    }

    [Theory]
    [InlineData(7)]
    [InlineData(30)]
    [InlineData(90)]
    public void Day_labels_never_overlap_each_other(int range)
    {
        StaRunner.Run(() =>
        {
            // The spacing has to come from the measured width of a label, not from the
            // control's width: the two disagree once the value axis has taken its gutter,
            // and the labels at the ends then get dragged inward onto their neighbours.
            foreach (var width in new[] { Theme.Px(320), Theme.Px(560), Theme.Px(900) })
            {
                using var chart = new UsageChartControl
                {
                    Size = new Size(width, Theme.Px(240)),
                    Days = Days(range),
                };

                using var font = Theme.Font(7f);

                var plot = new RectangleF(
                    Theme.Px(46),
                    Theme.Px(6),
                    width - Theme.Px(46) - Theme.Px(8),
                    Theme.Px(240) - Theme.Px(6) - Theme.Px(16));

                var labels = chart.DayLabelBounds(plot, font);

                Assert.NotEmpty(labels);

                for (var i = 1; i < labels.Count; i++)
                {
                    var previous = labels[i - 1].Bounds;
                    var current = labels[i].Bounds;

                    Assert.True(
                        previous.Right <= current.Left,
                        $"{range} days at width {width}: '{previous}' and '{current}' overlap.");
                }

                // And none of them may run off the plot.
                foreach (var (bounds, _) in labels)
                {
                    Assert.True(bounds.Left >= 0, $"{range} days at width {width}: {bounds} starts left of the control.");
                    Assert.True(
                        bounds.Right <= width,
                        $"{range} days at width {width}: {bounds} runs past the control.");
                }

                // Avoiding overlap must not be achieved by dropping everything. A chart
                // that labelled only its last day satisfied the no-overlap check while
                // throwing away the entire axis, so the count is checked as well.
                var plotWidth = width - Theme.Px(46) - Theme.Px(8);
                var labelWidth = TextRenderer.MeasureText("31 Sep", font).Width + Theme.Px(8);

                var room = (int)Math.Floor(plotWidth / (double)Math.Max(1, labelWidth));

                var expected = Math.Min(range, Math.Max(2, room));

                Assert.True(
                    labels.Count >= Math.Min(range, 2),
                    $"{range} days at width {width}: only {labels.Count} labels were drawn.");

                Assert.True(
                    labels.Count <= expected + 1,
                    $"{range} days at width {width}: {labels.Count} labels drawn but only {expected} fit.");
            }
        });
    }

    private static T Find<T>(Control root, string name)
        where T : Control
    {
        foreach (Control child in root.Controls)
        {
            if (child is T typed && child.Name == name)
            {
                return typed;
            }

            var found = Descend<T>(child, name);

            if (found is not null)
            {
                return found;
            }
        }

        throw new InvalidOperationException($"No {typeof(T).Name} named '{name}' under {root.Name}.");
    }

    private static T? Descend<T>(Control root, string name)
        where T : Control
    {
        foreach (Control child in root.Controls)
        {
            if (child is T typed && child.Name == name)
            {
                return typed;
            }

            var found = Descend<T>(child, name);

            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The chart the window is currently showing.</summary>
    private static UsageChartControl ChartOf(Form form) =>
        Find<UsageChartControl>(form, "usageChart");

    /// <summary>
    /// Pumps messages until <paramref name="until"/> is true, or the window is closed.
    /// </summary>
    /// <remarks>
    /// The window reads its data on a background thread and posts the result back through
    /// BeginInvoke, so a test that asserts on what it read has to wait for that round trip.
    /// A fixed sleep is the wrong tool: it is either too short when the rest of the suite is
    /// competing for the CPU, or a needless two seconds when it is not. Waiting for the
    /// condition itself is both faster and reliable.
    /// </remarks>
    private static void Pump(Form form, Func<bool> until, int timeoutMs = 10_000)
    {
        _ = form.Handle;

        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);

        while (DateTime.UtcNow < deadline)
        {
            Application.DoEvents();

            if (until())
            {
                // Let anything queued behind the callback - a repaint, a layout - run too.
                Application.DoEvents();
                return;
            }

            Thread.Sleep(20);
        }

        Application.DoEvents();

        if (!until())
        {
            throw new TimeoutException(
                $"{form.GetType().Name} never reached the expected state within {timeoutMs}ms.");
        }
    }

    /// <summary>A store that answers from memory, so the window can be driven without SQLite.</summary>
    internal sealed class FakeHistoryStore : ITrafficHistoryStore
    {
        public IReadOnlyList<DatedTraffic> Daily { get; init; } = [];

        public TrafficTotals Totals { get; init; } = TrafficTotals.Empty;

        public bool Throw { get; init; }

        /// <summary>How many times the window asked for data, successful or not.</summary>
        public int Attempts { get; private set; }

        public string? LastScope { get; private set; }

        public DateTimeOffset? LastFrom { get; private set; }

        public DateTimeOffset LastTo { get; private set; }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task UpsertBucketAsync(string scopeId, TrafficBucket bucket, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<IReadOnlyList<TrafficBucket>> GetBucketsAsync(
            string scopeId,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TrafficBucket>>([]);

        public Task<TrafficTotals> GetTotalsAsync(
            string scopeId,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Totals);

        public Task<IReadOnlyList<DatedTraffic>> GetDailyTotalsAsync(
            string scopeId,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            TimeSpan dayStartOffset,
            CancellationToken cancellationToken = default)
        {
            Attempts++;

            if (Throw)
            {
                throw new InvalidOperationException("The database is not available.");
            }

            LastScope = scopeId;
            LastFrom = fromUtc;
            LastTo = toUtc;

            return Task.FromResult(Daily);
        }

        public PeakRates Peaks { get; set; } = PeakRates.None;

        public int PeakQueries { get; private set; }

        public DateTimeOffset? PeakFrom { get; private set; }

        public Task<PeakRates> GetPeakRatesAsync(
            string scopeId,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            CancellationToken cancellationToken = default)
        {
            PeakQueries++;
            PeakFrom = fromUtc;

            return Task.FromResult(Peaks);
        }

        public Task<int> PruneAsync(DateTimeOffset olderThanUtc, CancellationToken cancellationToken = default)
            => Task.FromResult(0);
    }
}
