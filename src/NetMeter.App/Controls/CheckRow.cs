using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Controls;

/// <summary>
/// A themed check row: a clickable strip with a custom-drawn tick and a caption.
/// </summary>
/// <remarks>
/// This replaces <see cref="CheckBox"/>. <c>FlatStyle.Flat</c> recolours the border and
/// nothing else — the box itself and its tick are drawn by Windows in system colours, which
/// on a dark surface leaves a grey square that belongs to no palette in the app.
/// </remarks>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public sealed class CheckRow : Control
{
    private bool _checked;
    private bool _hovered;

    public CheckRow()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable,
            value: true);

        DoubleBuffered = true;
        Size = new Size(Theme.Px(240), Theme.Px(30));
        TabStop = true;
    }

    /// <summary>Raised whenever <see cref="Checked"/> changes.</summary>
    public event EventHandler? CheckedChanged;

    /// <summary>Whether the row is on.</summary>
    [DefaultValue(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (value == _checked)
            {
                return;
            }

            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Side of the tick box, in design pixels.</summary>
    private static int BoxSize => Theme.Px(17);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (e.Button == MouseButtons.Left)
        {
            Focus();
            Checked = !Checked;
        }

        base.OnMouseDown(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Space ? true : base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (e.KeyCode == Keys.Space)
        {
            Checked = !Checked;
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (!_hovered)
        {
            _hovered = true;
            Invalidate();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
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
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);

        using var path = Rounded(bounds, Theme.Px(6f));

        var fill = _hovered ? Theme.SurfaceRaised : Theme.Surface;

        using (var fillBrush = new SolidBrush(fill))
        {
            graphics.FillPath(fillBrush, path);
        }

        using (var border = new Pen(Focused ? Theme.Download : Theme.BorderSoft, Theme.Px(1f)))
        {
            graphics.DrawPath(border, path);
        }

        var box = new Rectangle(
            Theme.Px(9),
            (Height - BoxSize) / 2,
            BoxSize,
            BoxSize);

        DrawBox(graphics, box);

        Theme.DrawText(
            graphics,
            Text,
            Theme.Body,
            new Rectangle(
                box.Right + Theme.Px(9),
                0,
                Width - box.Right - Theme.Px(14),
                Height),
            Theme.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    private void DrawBox(Graphics graphics, Rectangle box)
    {
        using var path = Rounded(box, Theme.Px(4f));

        if (_checked)
        {
            using var fill = new SolidBrush(Theme.Download);
            graphics.FillPath(fill, path);
        }
        else
        {
            using var fill = new SolidBrush(_hovered ? Theme.SurfaceRaised : Theme.Surface);
            graphics.FillPath(fill, path);

            using var border = new Pen(Theme.Border, Theme.Px(1f));
            graphics.DrawPath(border, path);
        }

        if (!_checked)
        {
            return;
        }

        // The tick, drawn in the background colour so it reads as a cut-out rather than a
        // stroke fighting with the fill.
        using var pen = new Pen(Theme.Background, Theme.Px(2f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };

        var left = box.X + (box.Width * 0.26f);
        var middle = box.X + (box.Width * 0.44f);
        var right = box.X + (box.Width * 0.74f);
        var middleY = box.Y + (box.Height * 0.52f);
        var bottomY = box.Y + (box.Height * 0.74f);

        graphics.DrawLines(pen,
        [
            new PointF(left, middleY),
            new PointF(middle, bottomY),
            new PointF(right, box.Y + (box.Height * 0.28f)),
        ]);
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