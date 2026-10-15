using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Formatting;

namespace NetMeter.App.Controls;

/// <summary>
/// A compact speed gauge: a needle sweeping across a 180° arc, with the live rate read
/// out underneath.
/// </summary>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public sealed class SpeedDialControl : Control
{
    private const float StartAngle = 180f;
    private const float SweepAngle = 180f;

    // Needle travel is scaled logarithmically so a quiet 10 KB/s and a busy 10 MB/s both
    // use the arc. A linear scale would pin everything to the bottom left.
    private const double MaxReferenceBytesPerSecond = 125_000_000d;

    // The dial is a fixed square in the middle of the control; everything else on the
    // control is arranged relative to it. Sizing the arc from the control rectangle
    // instead of a square would stretch it into an oval whenever the control is wider
    // or taller than it is square.
    private static float DialDiameter => Theme.Px(150f);

    private double _bytesPerSecond;
    private double _peakBytesPerSecond;
    private TrafficDirection _direction = TrafficDirection.Download;

    public SpeedDialControl()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw,
            value: true);

        DoubleBuffered = true;
        Size = new Size(Theme.Px(220), Theme.Px(230));
        TabStop = false;
    }

    /// <summary>Current speed in bytes per second.</summary>
    [DefaultValue(0d)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double BytesPerSecond
    {
        get => _bytesPerSecond;
        set
        {
            // A counter difference can come back NaN or infinite (a clock went backwards,
            // or a driver reported gibberish). Both read as no traffic rather than
            // poisoning the log-scaled needle maths with a NaN.
            var next = double.IsFinite(value) ? Math.Max(0d, value) : 0d;

            if (Math.Abs(next - _bytesPerSecond) < 0.5)
            {
                return;
            }

            _bytesPerSecond = next;
            Invalidate();
        }
    }

    /// <summary>Fastest speed seen in the current window, drawn as a faint ghost needle.</summary>
    [DefaultValue(0d)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double PeakBytesPerSecond
    {
        get => _peakBytesPerSecond;
        set
        {
            var next = double.IsFinite(value) ? Math.Max(0d, value) : 0d;

            if (Math.Abs(next - _peakBytesPerSecond) < 1d)
            {
                return;
            }

            _peakBytesPerSecond = next;
            Invalidate();
        }
    }

    /// <summary>Which direction this dial represents.</summary>
    [DefaultValue(TrafficDirection.Download)]
    public TrafficDirection Direction
    {
        get => _direction;
        set
        {
            if (value == _direction)
            {
                return;
            }

            _direction = value;
            Invalidate();
        }
    }

    /// <summary>Caption under the reading, e.g. "Download" or "Upload".</summary>
    [DefaultValue("Download")]
    public string Caption { get; set; } = "Download";

    /// <summary>Link speed shown as a secondary line under the caption, if known.</summary>
    [DefaultValue("")]
    public string SubCaption { get; set; } = string.Empty;

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var dial = GetDialBounds();
        var accent = Theme.For(_direction);

        DrawArc(graphics, dial, accent);
        DrawPeak(graphics, dial, accent);
        DrawNeedle(graphics, dial, accent);
        DrawReadout(graphics, dial, accent);
    }

    /// <summary>
    /// The square box the arc lives in, centred in the control.
    /// </summary>
    /// <remarks>
    /// The gauge sweeps only the upper half of this square, so the lower half is empty and
    /// the reading is drawn inside it — that is where a real instrument puts its readout,
    /// and it keeps the whole dial compact instead of stacking a number under a large gap.
    /// </remarks>
    private RectangleF GetDialBounds()
    {
        // Only the optional link-speed line sits outside the square, below the arc.
        var reservedBelow = SubCaption.Length > 0 ? Theme.Px(22) : Theme.Px(2);

        var available = Height - reservedBelow;
        var diameter = Math.Min(DialDiameter, Math.Min(Width, available));

        var top = Math.Max(0f, (available - diameter) / 2f);

        return new RectangleF(
            (Width - diameter) / 2f,
            top,
            diameter,
            diameter);
    }

    private void DrawArc(Graphics graphics, RectangleF dial, Color accent)
    {
        var stroke = Math.Max(Theme.Px(6f), dial.Width * 0.075f);

        // A recessed track reads as a physical channel the needle runs in. It has to be
        // visible against the background even at zero: a dial with no arc is indistinguishable
        // from a dial that failed to draw.
        using var trackPen = new Pen(Theme.GetTrackColor(), stroke);
        graphics.DrawArc(trackPen, dial, StartAngle, SweepAngle);

        // The filled portion of the sweep, so progress is legible without reading numbers.
        var sweep = (float)(SweepAngle * ScaleFraction(_bytesPerSecond));

        if (sweep > 0.5f)
        {
            using var progressPen = new Pen(accent, stroke)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            };

            graphics.DrawArc(progressPen, dial, StartAngle, sweep);
        }
    }

    private PointF NeedlePoint(RectangleF dial, double bytesPerSecond)
    {
        var angle = StartAngle + (float)(SweepAngle * ScaleFraction(bytesPerSecond));
        var radius = dial.Width * 0.44f;
        var radians = angle * Math.PI / 180d;

        return new PointF(
            dial.X + (dial.Width / 2f) + (radius * (float)Math.Cos(radians)),
            dial.Y + (dial.Height / 2f) + (radius * (float)Math.Sin(radians)));
    }

    private static double ScaleFraction(double bytesPerSecond)
    {
        if (bytesPerSecond <= 0)
        {
            return 0d;
        }

        var floor = 1024d;
        var value = Math.Max(bytesPerSecond, floor);
        var fraction = Math.Log(value / floor) / Math.Log(MaxReferenceBytesPerSecond / floor);

        return Math.Clamp(fraction, 0d, 1d);
    }

    private void DrawNeedle(Graphics graphics, RectangleF dial, Color accent)
    {
        var tip = NeedlePoint(dial, _bytesPerSecond);
        var pivot = new PointF(dial.X + (dial.Width / 2f), dial.Y + (dial.Height / 2f));

        // The needle is drawn short and thick, then a hub covers the join.
        var shortened = new PointF(
            pivot.X + ((tip.X - pivot.X) * 0.78f),
            pivot.Y + ((tip.Y - pivot.Y) * 0.78f));

        using var needlePen = new Pen(Theme.TextPrimary, Theme.Px(2.5f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };

        graphics.DrawLine(needlePen, pivot, shortened);

        var hubRadius = Math.Max(Theme.Px(3f), dial.Width * 0.045f);

        using var hubBrush = new SolidBrush(Theme.TextPrimary);
        graphics.FillEllipse(hubBrush, pivot.X - hubRadius, pivot.Y - hubRadius, hubRadius * 2f, hubRadius * 2f);

        using var hubInner = new SolidBrush(accent);
        graphics.FillEllipse(
            hubInner,
            pivot.X - (hubRadius * 0.42f),
            pivot.Y - (hubRadius * 0.42f),
            hubRadius * 0.84f,
            hubRadius * 0.84f);
    }

    private void DrawPeak(Graphics graphics, RectangleF dial, Color accent)
    {
        if (_peakBytesPerSecond <= _bytesPerSecond)
        {
            return;
        }

        var tip = NeedlePoint(dial, _peakBytesPerSecond);
        var pivot = new PointF(dial.X + (dial.Width / 2f), dial.Y + (dial.Height / 2f));

        // A faint dashed needle marks the fastest speed seen, so a burst that is already
        // over is still legible.
        using var peakPen = new Pen(Color.FromArgb(130, Theme.Lighten(accent, 0.55f)), Theme.Px(1.5f))
        {
            DashStyle = DashStyle.Dash,
        };

        graphics.DrawLine(peakPen, pivot, tip);
    }

    private void DrawReadout(Graphics graphics, RectangleF dial, Color accent)
    {
        // Split the speed into a number and a unit so the value can be much larger.
        var formatted = FormatForDial(_bytesPerSecond);

        var valueFont = Theme.DialValue;
        var unitFont = Theme.DialUnit;

        var flags = TextFormatFlags.HorizontalCenter
            | TextFormatFlags.NoPadding
            | TextFormatFlags.NoPrefix;

        var valueMeasure = Theme.MeasureText(formatted.Value, valueFont, flags);
        var unitMeasure = Theme.MeasureText(formatted.Unit, unitFont, flags);

        var totalWidth = valueMeasure.Width + unitMeasure.Width;
        var centreX = dial.X + (dial.Width / 2f);

        // The needle pivots at the centre of the square. The reading sits just below that
        // pivot, inside the lower half of the arc, which is otherwise empty space.
        var pivotY = dial.Y + (dial.Height / 2f);
        var valueTop = (int)(pivotY + Theme.Px(14f));
        var valueLeft = (int)(centreX - (totalWidth / 2f));

        Theme.DrawText(
            graphics,
            formatted.Value,
            valueFont,
            new Rectangle(valueLeft, valueTop, valueMeasure.Width, valueMeasure.Height + Theme.Px(4)),
            Theme.TextPrimary,
            flags);

        Theme.DrawText(
            graphics,
            formatted.Unit,
            unitFont,
            new Rectangle(valueLeft + valueMeasure.Width, valueTop + Theme.Px(3), unitMeasure.Width, unitMeasure.Height + Theme.Px(4)),
            accent,
            flags);

        var captionTop = valueTop + valueMeasure.Height - Theme.Px(2);

        Theme.DrawText(
            graphics,
            Caption,
            Theme.DialLabel,
            new Rectangle((int)dial.X, captionTop, (int)dial.Width, Theme.Px(16)),
            Theme.TextSecondary,
            flags);

        if (SubCaption.Length > 0)
        {
            // Below the arc, where the gauge has nothing left to draw.
            Theme.DrawText(
                graphics,
                SubCaption,
                Theme.DialLabel,
                new Rectangle((int)dial.X, (int)dial.Bottom + Theme.Px(5), (int)dial.Width, Theme.Px(14)),
                Theme.TextDisabled,
                flags);
        }
    }

    private static (string Value, string Unit) FormatForDial(double bytesPerSecond)
    {
        if (bytesPerSecond <= 0)
        {
            return ("0", "B/s");
        }

        var text = ByteFormatter.Format(bytesPerSecond, 2);
        var separator = text.IndexOf(' ');

        return separator < 0
            ? (text, string.Empty)
            : (text[..separator], text[(separator + 1)..] + "/s");
    }
}
