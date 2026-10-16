using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Controls;

/// <summary>
/// A themed number entry: a rounded surface showing a value, with steppers drawn in the
/// app's own colours.
/// </summary>
/// <remarks>
/// This replaces <see cref="NumericUpDown"/>, which cannot be made to match a dark theme.
/// Setting its <c>BackColor</c> only paints the client area — the border and the spin
/// arrows are drawn by Windows in system colours, so on a dark surface five white boxes sit
/// in the middle of the dialog doing nothing useful.
/// <para>
/// Stepping is done by clicking the top or bottom half of the field, which is easier to hit
/// than two 12-pixel arrows, and the arrows are still drawn so the affordance is visible.
/// </para>
/// </remarks>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public sealed class NumberField : Control
{
    private long _value;
    private bool _hovered;
    private bool _stepUpHovered;
    private bool _stepDownHovered;

    public NumberField()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable,
            value: true);

        DoubleBuffered = true;
        Size = new Size(Theme.Px(132), Theme.Px(28));
        TabStop = true;
    }

    /// <summary>Raised whenever <see cref="Value"/> changes.</summary>
    public event EventHandler? ValueChanged;

    /// <summary>The current value, always within <see cref="Minimum"/> and <see cref="Maximum"/>.</summary>
    [DefaultValue(0L)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public long Value
    {
        get => _value;
        set
        {
            var next = Math.Clamp(value, Minimum, Maximum);

            if (next == _value)
            {
                return;
            }

            _value = next;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Lowest value the field will accept.</summary>
    [DefaultValue(0L)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public long Minimum { get; set; }

    /// <summary>Highest value the field will accept.</summary>
    [DefaultValue(100L)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public long Maximum { get; set; } = 100;

    /// <summary>How much one step adds or subtracts.</summary>
    [DefaultValue(1L)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public long Increment { get; set; } = 1;

    /// <summary>Unit shown after the number, e.g. "days". Blank for none.</summary>
    [DefaultValue("")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Suffix
    {
        get => _suffix;
        set
        {
            value ??= string.Empty;

            if (value == _suffix)
            {
                return;
            }

            _suffix = value;
            Invalidate();
        }
    }

    private string _suffix = string.Empty;

    /// <summary>Width of the stepped area on the right, in design pixels.</summary>
    private static int StepperWidth => Theme.Px(26);

    /// <summary>The upper half, which steps up when clicked.</summary>
    public Rectangle StepUpBounds => new(
        Width - StepperWidth,
        1,
        StepperWidth - 1,
        (Height - 2) / 2);

    /// <summary>The lower half, which steps down when clicked.</summary>
    public Rectangle StepDownBounds => new(
        Width - StepperWidth,
        (Height / 2) + 1,
        StepperWidth - 1,
        Height - (Height / 2) - 2);

    /// <summary>Whether the value can go up right now.</summary>
    public bool CanStepUp => _value < Maximum;

    /// <summary>Whether the value can go down right now.</summary>
    public bool CanStepDown => _value > Minimum;

    private void Step(int direction)
    {
        if (direction < 0 && !CanStepDown)
        {
            return;
        }

        if (direction > 0 && !CanStepUp)
        {
            return;
        }

        Value = _value + (Increment * direction);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (e.Button == MouseButtons.Left)
        {
            Focus();

            // The whole field is the stepper, split across its height: the top half adds, the
            // bottom half subtracts. The arrows are drawn on the right to show that, but
            // clicking is not limited to them — a 26 x 13 target is not something people hit
            // reliably, and the number area is most of the control.
            Step(e.Location.Y < Height / 2 ? 1 : -1);
        }

        base.OnMouseDown(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown
            ? true
            : base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        switch (e.KeyCode)
        {
            case Keys.Up:
                Step(1);
                e.Handled = true;
                break;

            case Keys.Right:
                Step(1);
                e.Handled = true;
                break;

            case Keys.Down:
                Step(-1);
                e.Handled = true;
                break;

            case Keys.Left:
                Step(-1);
                e.Handled = true;
                break;

            case Keys.PageUp:
                Value = _value + (Increment * 10);
                e.Handled = true;
                break;

            case Keys.PageDown:
                Value = _value - (Increment * 10);
                e.Handled = true;
                break;
        }

        base.OnKeyDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var hovered = true;
        var up = CanStepUp && StepUpBounds.Contains(e.Location);
        var down = CanStepDown && StepDownBounds.Contains(e.Location);

        if (hovered != _hovered || up != _stepUpHovered || down != _stepDownHovered)
        {
            _hovered = hovered;
            _stepUpHovered = up;
            _stepDownHovered = down;

            // Only show a pointing hand where a click would actually do something.
            Cursor = up || down ? Cursors.Hand : Cursors.Default;

            Invalidate();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        _stepUpHovered = false;
        _stepDownHovered = false;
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

    protected override bool IsInputChar(char charToTest) =>
        char.IsDigit(charToTest) ? true : base.IsInputChar(charToTest);

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        // Typing a digit replaces the value outright rather than appending, which is what
        // someone tabbing through the dialog expects from a small numeric field.
        if (char.IsDigit(e.KeyChar))
        {
            Value = e.KeyChar - '0';
            e.Handled = true;
        }

        base.OnKeyPress(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);

        using var path = Rounded(bounds, Theme.Px(6f));

        using (var fill = new SolidBrush(_hovered ? Theme.SurfaceRaised : Theme.Surface))
        {
            graphics.FillPath(fill, path);
        }

        using (var border = new Pen(Focused ? Theme.Download : Theme.Border, Theme.Px(1f)))
        {
            graphics.DrawPath(border, path);
        }

        var text = _suffix.Length > 0 ? $"{_value} {_suffix}" : _value.ToString();

        Theme.DrawText(
            graphics,
            text,
            Theme.SettingValue,
            new Rectangle(
                Theme.Px(8),
                0,
                Width - StepperWidth - Theme.Px(10),
                Height),
            Theme.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // A hairline between the two halves, so they read as two actions.
        using (var divider = new Pen(Theme.BorderSoft, Theme.Px(1f)))
        {
            graphics.DrawLine(
                divider,
                Width - StepperWidth,
                Height / 2f,
                Width - Theme.Px(2),
                Height / 2f);
        }

        DrawStepper(graphics, StepUpBounds, up: true, CanStepUp, _stepUpHovered);
        DrawStepper(graphics, StepDownBounds, up: false, CanStepDown, _stepDownHovered);
    }

    private void DrawStepper(Graphics graphics, Rectangle area, bool up, bool enabled, bool hovered)
    {
        var colour = !enabled
            ? Theme.TextDisabled
            : hovered
                ? Theme.TextPrimary
                : Theme.TextSecondary;

        var centre = new PointF(area.X + (area.Width / 2f), area.Y + (area.Height / 2f));

        var size = Theme.Px(3f);

        using var pen = new Pen(colour, Theme.Px(1.4f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };

        if (up)
        {
            graphics.DrawLines(pen,
            [
                new PointF(centre.X - size, centre.Y + size / 2f),
                new PointF(centre.X, centre.Y - size / 2f),
                new PointF(centre.X + size, centre.Y + size / 2f),
            ]);
        }
        else
        {
            graphics.DrawLines(pen,
            [
                new PointF(centre.X - size, centre.Y - size / 2f),
                new PointF(centre.X, centre.Y + size / 2f),
                new PointF(centre.X + size, centre.Y - size / 2f),
            ]);
        }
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