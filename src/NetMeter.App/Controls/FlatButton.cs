using System.ComponentModel;
using System.Drawing.Drawing2D;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Controls;

/// <summary>A borderless, theme-aware button used throughout the app.</summary>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public sealed class FlatButton : Control, IButtonControl
{
    private bool _hovered;
    private bool _pressed;
    private bool _isPrimary;
    private bool _isDefault;

    public FlatButton()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw,
            value: true);

        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        Size = new Size(Theme.Px(80), Theme.Px(28));
    }

    /// <summary>Switches to the accent-filled style for the form's main action.</summary>
    [DefaultValue(false)]
    public bool IsPrimary
    {
        get => _isPrimary;
        set
        {
            if (value == _isPrimary)
            {
                return;
            }

            _isPrimary = value;
            Invalidate();
        }
    }

    /// <summary>Colour for the primary style and for hovered text.</summary>
    [DefaultValue(typeof(Color), "0x009BD66C")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Accent { get; set; } = Theme.Download;

    /// <summary>Raised when the button is activated, by mouse or keyboard.</summary>
    public event EventHandler? Clicked;

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnClick(EventArgs e)
    {
        Clicked?.Invoke(this, e);
        base.OnClick(e);
    }

    /// <summary>Lets Enter and Space activate the control.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            e.Handled = true;
            Clicked?.Invoke(this, EventArgs.Empty);
        }

        base.OnKeyDown(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData switch
        {
            Keys.Space => true,
            Keys.Enter => true,
            _ => base.IsInputKey(keyData),
        };

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var bounds = new Rectangle(0, 0, Width, Height);

        using (var backgroundPath = CreateRoundedPath(bounds, Theme.Px(6)))
        {
            using var backgroundBrush = new SolidBrush(GetFillColor());
            graphics.FillPath(backgroundBrush, backgroundPath);

            if (_isPrimary)
            {
                // A filled button only needs an outline when it is the default button.
                if (_isDefault)
                {
                    using var defaultPen = new Pen(Theme.TextPrimary, Theme.Px(1.5f));
                    graphics.DrawPath(defaultPen, backgroundPath);
                }
            }
            else
            {
                using var borderPen = new Pen(Theme.Border, Theme.Px(1f));
                graphics.DrawPath(borderPen, backgroundPath);
            }
        }

        var textColor = _isPrimary
            ? Theme.Background
            : _hovered ? Theme.TextPrimary : Theme.TextSecondary;

        TextRenderer.DrawText(
            graphics, Text, Font, bounds, textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    private Color GetFillColor()
    {
        if (_isPrimary)
        {
            return _pressed
                ? Theme.Darken(Accent, 0.25f)
                : _hovered ? Theme.Lighten(Accent, 0.12f) : Accent;
        }

        return _pressed
            ? Theme.Border
            : _hovered ? Theme.SurfaceRaised : Theme.Surface;
    }

    /// <summary>
    /// Implemented explicitly so this control can serve as a form's AcceptButton or
    /// CancelButton. Declaring it that way keeps <see cref="Control.DialogResult"/> from
    /// being shadowed with a misleading public property.
    /// </summary>
    DialogResult IButtonControl.DialogResult { get; set; } = System.Windows.Forms.DialogResult.None;

    void IButtonControl.NotifyDefault(bool value)
    {
        _isDefault = value;
        Invalidate();
    }

    /// <summary>
    /// Activates the button programmatically, exactly as a click, Enter or Space would.
    /// </summary>
    /// <remarks>
    /// The explicit <see cref="IButtonControl"/> implementation above exists only so a form
    /// can treat this as its AcceptButton. This is the public one, matching
    /// <see cref="Button.PerformClick"/>: without it the control cannot be activated from
    /// code at all, which makes keyboard-driven and automated use impossible.
    /// </remarks>
    public void PerformClick() => OnClick(EventArgs.Empty);

    private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();

        if (radius <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var diameter = radius * 2;

        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();

        return path;
    }
}
