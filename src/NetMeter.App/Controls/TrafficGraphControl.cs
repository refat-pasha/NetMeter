using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Controls;

/// <summary>One point in the live graph.</summary>
/// <param name="DownloadBytesPerSecond">Download speed at this instant.</param>
/// <param name="UploadBytesPerSecond">Upload speed at this instant.</param>
public readonly record struct TrafficSample(double DownloadBytesPerSecond, double UploadBytesPerSecond)
{
    public static TrafficSample Idle { get; } = new(0d, 0d);
}

/// <summary>
/// A scrolling oscilloscope-style graph of live traffic.
/// </summary>
/// <remarks>
/// The newest sample is at the right edge and older ones scroll off the left. The y-axis is
/// auto-scaled to the busiest sample in the window, so a quiet connection and a saturated
/// one both read clearly without the trace flattening against the top.
/// </remarks>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public sealed class TrafficGraphControl : Control
{
    private static readonly Color DownloadLine = Theme.Download;
    private static readonly Color UploadLine = Theme.Upload;

    private IReadOnlyList<TrafficSample> _samples = [];

    public TrafficGraphControl()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw,
            value: true);

        DoubleBuffered = true;
        Size = new Size(Theme.Px(420), Theme.Px(112));
        TabStop = false;
    }

    /// <summary>Samples to plot, oldest first. The last one is the live edge.</summary>
    [DefaultValue(null)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<TrafficSample> Samples
    {
        get => _samples;
        set
        {
            _samples = value ?? [];

            // Recomputed here rather than only in OnPaint, so a caller reading
            // AxisScale right after assigning Samples sees the scale that matches
            // the new data — not the previous frame's, and not zero before the
            // first paint.
            AxisScale = AxisScaleFor(_samples);

            Invalidate();
        }
    }

    /// <summary>Text shown instead of a line when there is no data yet.</summary>
    [DefaultValue("Collecting traffic…")]
    public string EmptyMessage { get; set; } = "Collecting traffic…";

    /// <summary>The current y-axis ceiling, for the caller to show as a label.</summary>
    public double AxisScale { get; private set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using var backgroundBrush = new SolidBrush(Theme.SurfaceSunken);
        graphics.FillRectangle(backgroundBrush, ClientRectangle);

        var plot = GetPlotBounds();

        DrawGrid(graphics, plot);

        if (_samples.Count < 2)
        {
            DrawEmptyMessage(graphics, plot);
            return;
        }

        var scale = AxisScaleFor(_samples);

        DrawSeries(
            graphics,
            plot,
            _samples,
            static sample => sample.DownloadBytesPerSecond,
            scale,
            DownloadLine,
            aboveUpload: true);

        DrawSeries(
            graphics,
            plot,
            _samples,
            static sample => sample.UploadBytesPerSecond,
            scale,
            UploadLine,
            aboveUpload: false);

        DrawLatestEdge(graphics, plot, _samples[^1], scale);
    }

    private RectangleF GetPlotBounds()
    {
        // A right-hand gutter keeps the live-edge dots off the rounded corner.
        return new RectangleF(Theme.Px(8f), Theme.Px(6f), Width - Theme.Px(18f), Height - Theme.Px(16f));
    }

    private static double AxisScaleFor(IReadOnlyList<TrafficSample> samples)
    {
        var peak = 0d;

        foreach (var sample in samples)
        {
            peak = Math.Max(peak, Math.Max(sample.DownloadBytesPerSecond, sample.UploadBytesPerSecond));
        }

        if (peak <= 0)
        {
            return 1024d;
        }

        // Round the axis up to a clean 1/2/5 x power-of-ten so the label reads as a real
        // number rather than something like 3741029.
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(peak)));
        var normalised = peak / magnitude;

        var step = normalised switch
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

        for (var step = 0; step <= 4; step++)
        {
            var y = plot.Y + (plot.Height * step / 4f);
            graphics.DrawLine(gridPen, plot.X, y, plot.X + plot.Width, y);
        }

        using var borderPen = new Pen(Theme.BorderSoft, Theme.Px(1f));
        graphics.DrawRectangle(borderPen, plot.X, plot.Y, plot.Width, plot.Height);
    }

    private void DrawSeries(
        Graphics graphics,
        RectangleF plot,
        IReadOnlyList<TrafficSample> samples,
        Func<TrafficSample, double> selector,
        double scale,
        Color line,
        bool aboveUpload)
    {
        var points = new PointF[samples.Count];

        for (var index = 0; index < samples.Count; index++)
        {
            points[index] = Map(samples, index, selector, plot, scale);
        }

        if (points.Length >= 3)
        {
            // Fill under the line, closed along the bottom of the plot.
            var polygon = new PointF[points.Length + 2];
            Array.Copy(points, polygon, points.Length);
            polygon[points.Length] = new PointF(points[^1].X, plot.Bottom);
            polygon[points.Length + 1] = new PointF(points[0].X, plot.Bottom);

            using var fillPath = new GraphicsPath();
            fillPath.AddPolygon(polygon);

            using var fillBrush = new LinearGradientBrush(
                new PointF(plot.X, plot.Y),
                new PointF(plot.X, plot.Bottom),
                aboveUpload ? Color.FromArgb(58, line) : Color.FromArgb(52, line),
                Color.FromArgb(4, line));

            graphics.FillPath(fillBrush, fillPath);
        }

        using var linePen = new Pen(line, Theme.Px(1.8f))
        {
            LineJoin = LineJoin.Round,
        };

        graphics.DrawCurve(linePen, points, 0.2f);
    }

    private void DrawLatestEdge(Graphics graphics, RectangleF plot, TrafficSample latest, double scale)
    {
        var download = MapValue(plot, latest.DownloadBytesPerSecond, scale);
        var upload = MapValue(plot, latest.UploadBytesPerSecond, scale);

        var radius = Theme.Px(3.4f);

        using var downloadBrush = new SolidBrush(DownloadLine);
        using var uploadBrush = new SolidBrush(UploadLine);

        graphics.FillEllipse(downloadBrush, plot.Right - radius, download.Y - radius, radius * 2f, radius * 2f);
        graphics.FillEllipse(uploadBrush, plot.Right - radius, upload.Y - radius, radius * 2f, radius * 2f);
    }

    private static PointF MapValue(RectangleF plot, double bytesPerSecond, double scale)
    {
        var fraction = scale <= 0 ? 0d : Math.Clamp(bytesPerSecond / scale, 0d, 1d);

        return new PointF(plot.Right, plot.Bottom - (float)(plot.Height * fraction));
    }

    private PointF Map(
        IReadOnlyList<TrafficSample> samples,
        int index,
        Func<TrafficSample, double> selector,
        RectangleF plot,
        double scale)
    {
        var fraction = scale <= 0 ? 0d : Math.Clamp(selector(samples[index]) / scale, 0d, 1d);

        // Index 0 is the oldest, so it sits on the left; the newest sample is pinned to the
        // right edge so the graph always ends flush with the live edge.
        var x = samples.Count == 1
            ? plot.Right
            : plot.X + (float)(plot.Width * index / (double)(samples.Count - 1));

        return new PointF(x, plot.Bottom - (float)(plot.Height * fraction));
    }

    private void DrawEmptyMessage(Graphics graphics, RectangleF plot)
    {
        using var font = Theme.Font(8.5f);
        using var brush = new SolidBrush(Theme.TextDisabled);

        var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
        };

        graphics.DrawString(EmptyMessage, font, brush, plot, format);
    }
}
