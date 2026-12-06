using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Formatting;
using NetMeter.Core.History;

namespace NetMeter.App.Controls;

/// <summary>
/// A day-by-day bar chart of recorded traffic.
/// </summary>
/// <remarks>
/// Download and upload are drawn as two bars per day rather than stacked, because the
/// question this chart answers is "which day was heaviest", and stacking makes the second
/// series impossible to compare against the first.
/// </remarks>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public sealed class UsageChartControl : Control
{
    private IReadOnlyList<DatedTraffic> _days = [];

    public UsageChartControl()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw,
            value: true);

        DoubleBuffered = true;
        Size = new Size(Theme.Px(520), Theme.Px(260));
        TabStop = false;
    }

    /// <summary>Days to plot, oldest first. One entry is one calendar day.</summary>
    [DefaultValue(null)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<DatedTraffic> Days
    {
        get => _days;
        set
        {
            _days = value ?? [];

            // The scale follows from the data, not from drawing, so it is available before the
            // first paint and can be asserted on without rendering anything.
            AxisScale = AxisScaleFor(_days);

            Invalidate();
        }
    }

    /// <summary>Shown instead of the chart when there is nothing to plot.</summary>
    [DefaultValue("Nothing recorded yet.")]
    public string EmptyMessage { get; set; } = "Nothing recorded yet.";

    /// <summary>
    /// The zone the day labels name a date in. The bars are placed by position and carry
    /// no date of their own; the label is the only place a date is read, and a day that
    /// starts at local midnight is named by the local calendar, not the UTC one.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TimeZoneInfo DisplayZone { get; set; } = TimeZoneInfo.Local;

    /// <summary>The day's total that set the chart's scale, in bytes.</summary>
    public double AxisScale { get; private set; }

    /// <summary>Gutter for the day labels under the bars, in design pixels.</summary>
    private static int LabelGutter => Theme.Px(16);

    /// <summary>Gutter for the value axis on the left, in design pixels.</summary>
    private static int AxisGutter => Theme.Px(46);

    /// <summary>How many bands the plot is divided into, top to bottom.</summary>
    private const int AxisBands = 3;

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var plot = new RectangleF(
            AxisGutter,
            Theme.Px(6),
            Width - AxisGutter - Theme.Px(8),
            Height - Theme.Px(6) - LabelGutter);

        if (_days.Count == 0)
        {
            DrawEmpty(graphics, plot);
            return;
        }

        DrawGrid(graphics, plot);
        DrawBars(graphics, plot);
        DrawDayLabels(graphics, plot);
    }

    private void DrawEmpty(Graphics graphics, RectangleF plot)
    {
        using var font = Theme.Font(9f);
        using var brush = new SolidBrush(Theme.TextDisabled);

        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
        };

        graphics.DrawString(EmptyMessage, font, brush, plot, format);
    }

    /// <summary>
    /// The tallest day, rounded up to a height whose every gridline is a round number.
    /// </summary>
    /// <remarks>
    /// Rounding the total to a power of ten is not enough on its own: the plot is divided
    /// into three, and a 5 GB ceiling split three ways lands the gridlines on 3.3 GB and
    /// 1.7 GB, which then print as an axis reading "5, 3, 2, 0" — a scale that looks like a
    /// mistake. Rounding the size of one band instead puts every label on a multiple of a
    /// round number, so the same data reads "6, 4, 2, 0".
    /// </remarks>
    internal static double AxisScaleFor(IReadOnlyList<DatedTraffic> days)
    {
        var peak = 0d;

        foreach (var day in days)
        {
            peak = Math.Max(peak, Math.Max(day.BytesReceived, day.BytesSent));
        }

        if (peak <= 0)
        {
            return 1d;
        }

        var band = NiceCeiling(peak / AxisBands);

        return band * AxisBands;
    }

    /// <summary>Rounds up to the next 1, 2 or 5 times a power of ten.</summary>
    private static double NiceCeiling(double value)
    {
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
        var step = (value / magnitude) switch
        {
            <= 1 => 1d,
            <= 2 => 2d,
            <= 5 => 5d,
            _ => 10d,
        };

        return step * magnitude;
    }

    private void DrawGrid(Graphics graphics, RectangleF plot)
    {
        using var gridPen = new Pen(Color.FromArgb(26, 32, 43), Theme.Px(1f));
        using var labelFont = Theme.Font(7f);

        // Every gridline is labelled, including the top one. Leaving the top blank made the
        // axis read "2 GB" at the ceiling while the bars were being scaled against 3 GB, so
        // the tallest days looked like they overflowed the chart.
        var lineHeight = Theme.Px(16);

        for (var step = 0; step <= AxisBands; step++)
        {
            var y = plot.Y + (plot.Height * step / AxisBands);

            graphics.DrawLine(gridPen, plot.X, y, plot.Right, y);

            Theme.DrawText(
                graphics,
                ByteFormatter.Format(AxisScale * (1d - (step / (double)AxisBands)), 0),
                labelFont,
                new Rectangle(0, (int)y - (lineHeight / 2), AxisGutter - Theme.Px(6), lineHeight),
                Theme.TextDisabled,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    private void DrawBars(Graphics graphics, RectangleF plot)
    {
        var slot = plot.Width / _days.Count;

        // A bar never takes more than two fifths of its slot, and is capped so that a
        // short range does not draw slabs: at 90 days the slot is about five pixels, and
        // a pair of bars needs the gap between them to stay legible.
        var barWidth = Math.Max(Theme.Px(1), (float)Math.Min(slot * 0.4f, Theme.Px(14)));

        var gap = Math.Max(Theme.Px(1), (float)(slot * 0.12));

        for (var index = 0; index < _days.Count; index++)
        {
            var day = _days[index];

            var centre = plot.X + (slot * (index + 0.5f));

            DrawBar(graphics, day.BytesReceived, centre - barWidth - (gap / 2f), barWidth, plot, Theme.CompactDownload);
            DrawBar(graphics, day.BytesSent, centre + (gap / 2f), barWidth, plot, Theme.CompactUpload);
        }
    }

    private void DrawBar(Graphics graphics, long bytes, float x, float width, RectangleF plot, Color colour)
    {
        if (AxisScale <= 0)
        {
            return;
        }

        var height = (float)(plot.Height * Math.Clamp(bytes / AxisScale, 0d, 1d));

        if (height <= 0)
        {
            return;
        }

        using var brush = new SolidBrush(colour);
        graphics.FillRectangle(brush, x, plot.Bottom - height, width, height);
    }

    /// <summary>
    /// Labels a handful of days under the chart rather than all of them.
    /// </summary>
    /// <remarks>
    /// Ninety labels in the space for seven would overlap into a grey smear, and a label
    /// nobody can read is worse than no label. How many fit is worked out from the measured
    /// width of a label against the width of the plot, so the count follows the window it
    /// is in. The last day is always labelled, and where it crowds its neighbour the
    /// neighbour gives way.
    /// </remarks>
    private void DrawDayLabels(Graphics graphics, RectangleF plot)
    {
        if (_days.Count == 0)
        {
            return;
        }

        using var font = Theme.Font(7f);

        foreach (var (bounds, index) in DayLabelBounds(plot, font))
        {
            var day = TimeZoneInfo.ConvertTime(_days[index].PeriodStartUtc, DisplayZone);

            Theme.DrawText(
                graphics,
                $"{day.Day} {day:MMM}",
                font,
                bounds,
                Theme.TextDisabled,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>Where each day label goes, paired with the day index it names.</summary>
    /// <remarks>
    /// Split out from the drawing so the spacing can be asserted on. The bug this replaced
    /// was invisible to every test that only checked the control built: the labels were
    /// spaced from the control's width rather than from how wide they actually are, so once
    /// the value axis took its gutter there was no longer room for that many, and the ends
    /// were dragged inward until they sat on top of their neighbours.
    /// </remarks>
    internal IReadOnlyList<(Rectangle Bounds, int Index)> DayLabelBounds(RectangleF plot, Font font)
    {
        if (_days.Count == 0)
        {
            return [];
        }

        // How many labels fit is decided by how wide the labels actually are, not by how
        // many slots the control happens to divide into.
        var textWidth = WidestDayLabel(font) + (float)Theme.Px(8);

        var fits = Math.Max(2, (int)Math.Floor(plot.Width / Math.Max(1f, textWidth)));

        var every = Math.Max(1, (int)Math.Ceiling(_days.Count / (double)fits));

        var slot = plot.Width / _days.Count;
        var top = Height - LabelGutter;

        // Each label owns exactly as much room as it needs, centred on its day, and is
        // nudged back inside the plot only when it would otherwise run off the end. That
        // nudge can push a label onto the one before it, so the list is walked backwards
        // and anything the label to its right has crowded out is dropped. Walking backwards
        // means the final day always survives, which is the one a reader is looking for.
        var placed = new List<(Rectangle Bounds, int Index)>();

        var indices = LabelIndices(_days.Count, every).ToList();

        for (var i = indices.Count - 1; i >= 0; i--)
        {
            var index = indices[i];
            var centre = plot.X + (slot * (index + 0.5f));

            var left = Math.Clamp(centre - (textWidth / 2f), 0f, Math.Max(0f, plot.Right - textWidth));

            var bounds = new Rectangle((int)left, top, (int)textWidth, LabelGutter);

            // placed[0] is the label immediately to the right, because the list is built from the
            // right-hand end backwards. The candidate has to clear it completely.
            if (placed.Count > 0 && bounds.Right > placed[0].Bounds.Left)
            {
                continue;
            }

            placed.Insert(0, (bounds, index));
        }

        return placed;
    }

    /// <summary>The width of the widest day label, measured against the real font.</summary>
    private static float WidestDayLabel(Font font)
    {
        var widest = 0f;

        // The labels are drawn in the current culture — the chart writes "31 Oct" as the
        // calendar writes it — so the widest one has to be measured in that culture too:
        // sized from "31 Sep", a non-English locale's longer month names left the real
        // labels wider than the room reserved for them, and neighbours overprinted.
        foreach (var month in CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedMonthNames)
        {
            if (!string.IsNullOrEmpty(month))
            {
                widest = Math.Max(widest, TextRenderer.MeasureText($"31 {month}", font).Width);
            }
        }

        return widest;
    }

    /// <summary>
    /// Which days get a label: every <paramref name="every"/>-th, plus the last one.
    /// </summary>
    /// <remarks>
    /// The last day is always worth naming — it is the one a user looks for — but adding it
    /// unconditionally can leave it sitting on top of the mark before it, as happened when
    /// the second-to-last happened to land one slot away. In that case the earlier mark
    /// gives way rather than the two overprinting into an unreadable smudge.
    /// </remarks>
    internal static IEnumerable<int> LabelIndices(int count, int every)
    {
        if (count <= 0)
        {
            return [];
        }

        var last = count - 1;
        var step = Math.Max(1, every);

        var marked = new List<int>();

        for (var index = 0; index <= last; index += step)
        {
            marked.Add(index);
        }

        if (marked.Count > 0 && marked[^1] == last)
        {
            marked.RemoveAt(marked.Count - 1);
        }

        if (marked.Count > 1 && last - marked[^1] < step)
        {
            marked.RemoveAt(marked.Count - 1);
        }

        marked.Add(last);

        return marked;
    }
}
