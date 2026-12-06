using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Controls;

/// <summary>
/// A row of mutually exclusive choices, drawn as one joined group.
/// </summary>
/// <remarks>
/// Used for the history range. Three options do not justify a dropdown: it would hide the
/// choices behind a click and a second click to discover what they were.
/// </remarks>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public sealed class SegmentedSelector : Control
{
    private int _selectedIndex;
    private int _hoveredIndex = -1;

    public SegmentedSelector()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable,
            value: true);

        DoubleBuffered = true;
        Size = new Size(Theme.Px(150), Theme.Px(26));
        TabStop = true;
    }

    /// <summary>Raised when the selected option changes.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>One option: a caption and the value it stands for.</summary>
    /// <param name="Caption">What the user reads, e.g. "7 days".</param>
    /// <param name="Value">What the owner acts on, e.g. a day count.</param>
    public readonly record struct Option(string Caption, int Value);

    private Option[] _options = [];

    /// <summary>The choices, left to right.</summary>
    [DefaultValue(null)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Option[] Options
    {
        get => _options;
        set
        {
            _options = value ?? [];
            _selectedIndex = Math.Clamp(_selectedIndex, 0, Math.Max(0, _options.Length - 1));
            _hoveredIndex = -1;
            Invalidate();
        }
    }

    /// <summary>Index of the chosen option.</summary>
    [DefaultValue(0)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            var next = Math.Clamp(value, 0, Math.Max(0, _options.Length - 1));

            if (next == _selectedIndex)
            {
                return;
            }

            _selectedIndex = next;
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>The value behind the chosen option, or 0 when there are none.</summary>
    public int SelectedValue =>
        _selectedIndex >= 0 && _selectedIndex < _options.Length ? _options[_selectedIndex].Value : 0;

    /// <summary>Where one option starts, in control coordinates.</summary>
    public Rectangle OptionBounds(int index)
    {
        if (_options.Length == 0)
        {
            return Rectangle.Empty;
        }

        var index2 = Math.Clamp(index, 0, _options.Length - 1);
        var slot = Width / (float)_options.Length;

        return new Rectangle(
            (int)(slot * index2),
            0,
            (int)slot + (index2 == _options.Length - 1 ? (Width - (int)(slot * _options.Length)) : 0),
            Height);
    }

    /// <summary>Which option covers a point, or -1.</summary>
    private int IndexAt(Point location)
    {
        for (var index = 0; index < _options.Length; index++)
        {
            if (OptionBounds(index).Contains(location))
            {
                return index;
            }
        }

        return -1;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (e.Button == MouseButtons.Left)
        {
            var index = IndexAt(e.Location);

            if (index >= 0)
            {
                Focus();
                SelectedIndex = index;
            }
        }

        base.OnMouseDown(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right ? true : base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        switch (e.KeyCode)
        {
            case Keys.Left:
                SelectedIndex = _selectedIndex - 1;
                e.Handled = true;
                break;

            case Keys.Right:
                SelectedIndex = _selectedIndex + 1;
                e.Handled = true;
                break;
        }

        base.OnKeyDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var index = IndexAt(e.Location);

        if (index != _hoveredIndex)
        {
            _hoveredIndex = index;
            Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoveredIndex = -1;
        Cursor = Cursors.Default;
        Invalidate();

        base.OnMouseLeave(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        if (_options.Length == 0)
        {
            return;
        }

        using var outline = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), Theme.Px(6f));

        using (var border = new Pen(Focused ? Theme.Download : Theme.Border, Theme.Px(1f)))
        {
            graphics.DrawPath(border, outline);
        }

        for (var index = 0; index < _options.Length; index++)
        {
            var bounds = OptionBounds(index);
            var chosen = index == _selectedIndex;

            if (chosen)
            {
                using var fill = new SolidBrush(Theme.Download);
                FillSegment(graphics, bounds, fill);
            }
            else if (index == _hoveredIndex)
            {
                using var hover = new SolidBrush(Theme.SurfaceRaised);
                FillSegment(graphics, bounds, hover);
            }

            if (index > 0)
            {
                using var divider = new Pen(
                    chosen ? Theme.Blend(Theme.Download, Theme.Background, 0.25) : Theme.BorderSoft,
                    Theme.Px(1f));

                graphics.DrawLine(divider, bounds.X, Theme.Px(5), bounds.X, Height - Theme.Px(5));
            }

            Theme.DrawText(
                graphics,
                _options[index].Caption,
                Theme.Small,
                bounds,
                chosen ? Theme.Background : Theme.TextSecondary,
                TextFormatFlags.HorizontalCenter
                    | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>
    /// Fills one segment, shaped by the group's outline rather than by its own.
    /// </summary>
    /// <remarks>
    /// The chosen segment has to take the rounded corners on the outside of the group and a
    /// square edge where it meets its neighbour. Building that path by hand from arcs and
    /// lines depends on the order they are added, and when it went wrong the fill silently
    /// vanished, leaving dark text on a dark segment that reads as a blank button.
    /// Intersecting the outline with the segment's rectangle cannot go wrong.
    /// </remarks>
    private void FillSegment(Graphics graphics, Rectangle bounds, Brush brush)
    {
        // The Region copies the path's geometry, so the path itself is still this
        // method's to dispose — on hover and selection this runs on every paint, and
        // a leaked GpPath per repaint is exactly the handle drain the theme caches exist
        // to prevent.
        using var outline = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), Theme.Px(6f));
        using var shape = new Region(outline);

        shape.Intersect(bounds);

        graphics.FillRegion(brush, shape);
    }

    private static GraphicsPath Rounded(Rectangle bounds, float radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2f;

        path.AddArc(new RectangleF(bounds.Left, bounds.Top, diameter, diameter), 180f, 90f);
        path.AddArc(new RectangleF(bounds.Right - diameter, bounds.Top, diameter, diameter), 270f, 90f);
        path.AddArc(new RectangleF(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter), 0f, 90f);
        path.AddArc(new RectangleF(bounds.Left, bounds.Bottom - diameter, diameter, diameter), 90f, 90f);
        path.CloseFigure();

        return path;
    }
}