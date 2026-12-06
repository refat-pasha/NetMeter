using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Formatting;

namespace NetMeter.App.Controls;

/// <summary>
/// The compact always-visible readout: one pill showing the download and upload rates side
/// by side.
/// </summary>
/// <remarks>
/// This is the whole point of the minimised form — two numbers you glance at, not a
/// dashboard. It draws no gauges, no graph and no totals, and no captions: the two colours
/// already say which rate is which, so labelling them only crowds a bar this small.
/// <para>
/// The whole bar is a drag handle, because a drag handle you have to aim at is a drag
/// handle people never find. That rules out the obvious implementation: the system's
/// caption-drag is a modal loop that starts on mouse-down and so consumes the second click
/// of a double-click. So the drag is done here with mouse capture instead, and the
/// double-click is recognised by comparing timestamps, which leaves the two gestures
/// independent of each other.
/// </para>
/// </remarks>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public sealed class CompactMeterControl : Control
{
    /// <summary>Width of the download segment as a fraction of the whole bar.</summary>
    private const float DownloadFraction = 0.5f;

    private double _downloadBytesPerSecond;
    private double _uploadBytesPerSecond;
    private Point _pressScreen;
    private int _lastPressTicks;
    private bool _dragging;
    private bool _moved;

    public CompactMeterControl()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw,
            value: true);

        DoubleBuffered = true;
        Size = new Size(Theme.Px(132), Theme.Px(28));
        TabStop = false;

        ToolTip = new ToolTip { InitialDelay = 400, ReshowDelay = 100 };

        // The bar has no labelled controls, so say how it works rather than leaving the
        // user to guess at a rectangle.
        ToolTip.SetToolTip(this, "Drag to move. Double-click to open Net Meter.");

        MouseCaptureChanged += OnCaptureLost;
    }

    /// <summary>Shown on hover, explaining the gestures.</summary>
    private ToolTip? ToolTip { get; set; }

    /// <summary>Raised when the user asks to return to the full window.</summary>
    public event EventHandler? RestoreRequested;

    /// <summary>Raised when a drag begins, so the owner can record where to measure from.</summary>
    public event EventHandler? DragStarted;

    /// <summary>
    /// Raised during a drag with the cursor's movement in screen pixels.
    /// </summary>
    /// <remarks>
    /// A delta rather than an absolute position: the bar is moving under the cursor, so its
    /// own coordinates shift as it goes and an absolute point would feed back on itself.
    /// </remarks>
    public event Action<Point>? DragMoved;

    /// <summary>Raised when the drag ends, whatever the outcome.</summary>
    public event EventHandler? DragEnded;

    /// <summary>Current download rate.</summary>
    [DefaultValue(0d)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double DownloadBytesPerSecond
    {
        get => _downloadBytesPerSecond;
        set => Set(ref _downloadBytesPerSecond, value, 0.5d);
    }

    /// <summary>Current upload rate.</summary>
    [DefaultValue(0d)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double UploadBytesPerSecond
    {
        get => _uploadBytesPerSecond;
        set => Set(ref _uploadBytesPerSecond, value, 0.5d);
    }


    /// <summary>A point inside the download segment, for tests and hit-testing.</summary>
    public Point DownloadPoint => new(Width / 4, Height / 2);

    /// <summary>A point inside the upload segment, for tests and hit-testing.</summary>
    public Point UploadPoint => new(Width - (Width / 4), Height / 2);

    /// <summary>How far the cursor must travel before a press counts as a drag.</summary>
    private static int DragThreshold => SystemInformation.DragSize.Width;

    private void Set(ref double field, double value, double epsilon)
    {
        var next = double.IsFinite(value) ? Math.Max(0d, value) : 0d;

        if (Math.Abs(next - field) < epsilon)
        {
            return;
        }

        field = next;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (e.Button != MouseButtons.Left)
        {
            base.OnMouseDown(e);
            return;
        }

        var now = Environment.TickCount;
        var screen = Cursor.Position;

        // A second press inside the system double-click interval — and within the
        // system double-click distance, which a timestamp alone ignores — is a
        // double-click, and nothing is dragged. Comparing timestamps rather than
        // relying on WM_LBUTTONDBLCLK is what lets the same surface be both a drag
        // handle and a double-click target.
        var withinTime = now - _lastPressTicks >= 0 && now - _lastPressTicks <= SystemInformation.DoubleClickTime;
        var withinDistance = Math.Abs(screen.X - _pressScreen.X) <= SystemInformation.DoubleClickSize.Width
            && Math.Abs(screen.Y - _pressScreen.Y) <= SystemInformation.DoubleClickSize.Height;

        if (_lastPressTicks != 0 && withinTime && withinDistance)
        {
            _lastPressTicks = 0;
            _dragging = false;
            _moved = false;
            Capture = false;

            RestoreRequested?.Invoke(this, EventArgs.Empty);
            base.OnMouseDown(e);
            return;
        }

        _lastPressTicks = now;
        _pressScreen = screen;
        _dragging = false;
        _moved = false;

        // Capture keeps receiving the moves once the cursor leaves the tiny bar.
        Capture = true;
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (Capture)
        {
            // Measured from the press in absolute screen coordinates, so it stays correct
            // once the window starts following the cursor. The event's own Location would
            // not be: it is relative to this control, which is itself moving.
            var delta = new Point(
                Cursor.Position.X - _pressScreen.X,
                Cursor.Position.Y - _pressScreen.Y);

            if (!_dragging)
            {
                if (Math.Abs(delta.X) < DragThreshold && Math.Abs(delta.Y) < DragThreshold)
                {
                    base.OnMouseMove(e);
                    return;
                }

                _dragging = true;
                _moved = true;

                // A drag is not the first half of a double-click: press, drag, release,
                // press again inside the interval used to read as one, and the bar would
                // restore the full window instead of starting the second drag.
                _lastPressTicks = 0;

                DragStarted?.Invoke(this, EventArgs.Empty);
            }

            DragMoved?.Invoke(delta);
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (e.Button == MouseButtons.Left && Capture)
        {
            Capture = false;

            if (_dragging)
            {
                _dragging = false;
                _lastPressTicks = 0;
                DragEnded?.Invoke(this, EventArgs.Empty);
            }

            // A press that never moved is left alone: it is either the first half of a
            // double-click, or nothing at all.
        }

        base.OnMouseUp(e);
    }

    /// <summary>
    /// Ends a drag whose capture was lost without a mouse-up.
    /// </summary>
    /// <remarks>
    /// Alt-tabbing or a focus steal in the middle of a drag releases the capture without one.
    /// Without this the control would stay stuck in its dragging state, and the owner would
    /// keep following a cursor that is no longer dragging anything.
    /// </remarks>
    private void OnCaptureLost(object? sender, EventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        DragEnded?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Whether the last press began a drag rather than a click.</summary>
    [DefaultValue(false)]
    public bool IsDragging => _dragging;

    /// <summary>Whether the last press moved far enough to count as a drag.</summary>
    [DefaultValue(false)]
    public bool HasMoved => _moved;

    /// <summary>
    /// Disposes the tooltip along with the control. A <see cref="ToolTip"/> owns a native
    /// window that outlives the control it is attached to, so leaving it to the finalizer
    /// leaks that window for the lifetime of the process.
    /// </summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ToolTip?.Dispose();
            ToolTip = null;
        }

        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var bar = new Rectangle(0, 0, Width, Height);

        // The two segments are drawn as one fully-rounded bar with a seam down the middle,
        // so they read as a single object split in two rather than two separate chips.
        using var outline = BuildBarPath(bar);

        using (var baseFill = new SolidBrush(Theme.Surface))
        {
            graphics.FillPath(baseFill, outline);
        }

        var split = Width / 2;

        DrawSegment(graphics, new Rectangle(0, 0, split, bar.Height), bar, Theme.CompactDownload);
        DrawSegment(graphics, new Rectangle(split, 0, Width - split, bar.Height), bar, Theme.CompactUpload);

        using (var edge = new Pen(Theme.Border, Theme.Px(1f)))
        {
            graphics.DrawPath(edge, outline);
        }

        DrawFace(graphics, _downloadBytesPerSecond, Theme.CompactDownload, 0, split, bar);
        DrawFace(graphics, _uploadBytesPerSecond, Theme.CompactUpload, split, Width - split, bar);
    }

    /// <summary>
    /// Fills one segment, tinted with its direction colour.
    /// </summary>
    /// <remarks>
    /// The fill is clipped to the bar's outline, so each segment gets the rounded outer
    /// end and leaves the seam square — which is what makes the two halves look like one
    /// folded card rather than two buttons.
    /// </remarks>
    private void DrawSegment(Graphics graphics, Rectangle segment, Rectangle bar, Color colour)
    {
        using var clip = BuildBarPath(bar);

        graphics.SetClip(clip);
        using var tint = new SolidBrush(Color.FromArgb(78, colour));
        graphics.FillRectangle(tint, segment);
        graphics.ResetClip();
    }

    /// <summary>
    /// The outline of the whole bar: a pill, rounded to half its height.
    /// </summary>
    /// <remarks>
    /// Internal so the corner geometry can be asserted on. A pill whose corners are square
    /// paints without complaint and looks wrong only at its actual size, which is exactly
    /// the sort of fault no "did it construct" test will ever notice.
    /// </remarks>
    internal static GraphicsPath BarPathFor(Rectangle bar) => BuildBarPath(bar);

    private static GraphicsPath BuildBarPath(Rectangle bar)
    {
        var radius = bar.Height / 2f;
        var diameter = radius * 2f;

        var path = new GraphicsPath();

        path.AddArc(new RectangleF(bar.Left, bar.Top, diameter, diameter), 180f, 90f);
        path.AddArc(new RectangleF(bar.Right - diameter, bar.Top, diameter, diameter), 270f, 90f);
        path.AddArc(new RectangleF(bar.Right - diameter, bar.Bottom - diameter, diameter, diameter), 0f, 90f);
        path.AddArc(new RectangleF(bar.Left, bar.Bottom - diameter, diameter, diameter), 90f, 90f);
        path.CloseFigure();

        return path;
    }

    /// <summary>
    /// One half of the bar: a single rate, in that direction's colour, centred.
    /// </summary>
    /// <remarks>
    /// The text is inset from the segment's edges because the bar is a pill. At the height
    /// of a line of text the corner has already curved inward, so a glyph that starts at
    /// the very edge is sliced by the curve and reads as a different character - "2.65 KB/s"
    /// came out as "?65 KB/s". Both the drawn rectangle and the width offered to the fitter
    /// use the same inset, so fitting and drawing cannot disagree.
    /// </remarks>
    private void DrawFace(Graphics graphics, double bytesPerSecond, Color colour, int x, int width, Rectangle bar)
    {
        const TextFormatFlags Centred =
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

        var inset = Theme.Px(4);
        var usable = Math.Max(Theme.Px(8), width - (inset * 2));

        var (text, font) = FitRate(bytesPerSecond, usable);

        Theme.DrawText(
            graphics,
            text,
            font,
            new Rectangle(x + inset, bar.Top, usable, bar.Height),
            colour,
            Centred);
    }

    /// <summary>
    /// Picks the largest size and precision at which a rate still fits its segment.
    /// </summary>
    /// <remarks>
    /// The bar is small and "92.15 KB/s" does not fit at the normal size. Shrinking and
    /// dropping a decimal is better than letting it clip: a cut-off number reads as a
    /// different, wrong speed, while "92 KB/s" is merely less precise.
    /// </remarks>
    /// <summary>Exposed so the fitting rules can be asserted without painting.</summary>
    internal static (string Text, Font Font) FitRateFor(double bytesPerSecond, int available)
        => FitRate(bytesPerSecond, available);

    private static (string Text, Font Font) FitRate(double bytesPerSecond, int available)
    {
        const TextFormatFlags Centred =
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

        (Font Font, int Decimals)[] steps =
        [
            (Theme.CompactValue, 2),
            (Theme.CompactValue, 1),
            (Theme.CompactValueSmall, 1),
            (Theme.CompactValueSmall, 0),
            (Theme.CompactValueTiny, 0),
        ];

        foreach (var (font, decimals) in steps)
        {
            var candidate = ByteFormatter.FormatRate(bytesPerSecond, decimals);

            if (Theme.MeasureText(candidate, font, Centred).Width <= available)
            {
                return (candidate, font);
            }
        }

        // Nothing on the ladder fits, so shorten the unit rather than return something
        // unmeasured. Returning the last candidate unchecked was how a rate ended up
        // running off the end of its own segment.
        var shortest = ByteFormatter.FormatRate(bytesPerSecond, 0).Replace("/s", string.Empty, StringComparison.Ordinal);

        return Theme.MeasureText(shortest, Theme.CompactValueTiny, Centred).Width <= available
            ? (shortest, Theme.CompactValueTiny)
            : (ByteFormatter.FormatRate(bytesPerSecond, 0), Theme.CompactValueTiny);
    }
}
