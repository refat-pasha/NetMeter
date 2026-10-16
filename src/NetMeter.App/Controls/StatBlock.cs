using System.ComponentModel;
using System.Drawing.Drawing2D;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Controls;

/// <summary>A rounded card showing a labelled figure, used for the traffic totals.</summary>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public sealed class StatBlock : Control
{
    private string _value = string.Empty;

    public StatBlock()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw,
            value: true);

        DoubleBuffered = true;
        Size = new Size(Theme.Px(130), Theme.Px(62));
        TabStop = false;
    }

    /// <summary>The small caption above the figure.</summary>
    [DefaultValue("")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Caption { get; set; } = string.Empty;

    /// <summary>The main figure, e.g. "1.46 GB".</summary>
    [DefaultValue("")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Value
    {
        get => _value;
        set
        {
            value ??= string.Empty;

            if (value == _value)
            {
                return;
            }

            _value = value;
            Invalidate();
        }
    }

    /// <summary>Tint of the accent stripe and the figure.</summary>
    [DefaultValue(typeof(Color), "0x00FFFFFF")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Accent { get; set; } = Theme.TextPrimary;

    /// <summary>Optional second line, e.g. a peak rate or a quota fraction.</summary>
    [DefaultValue("")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Detail { get; set; } = string.Empty;

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);

        // The corner radius is scaled like everything else. Left unscaled it stays at eight
        // pixels on a card that grows with the display, so the rounding quietly flattens
        // out at higher scales instead of holding its shape.
        using var cardPath = CreateRoundedPath(bounds, Theme.Px(8f));

        using var cardBrush = new SolidBrush(Theme.Surface);
        graphics.FillPath(cardBrush, cardPath);

        using var cardBorder = new Pen(Theme.BorderSoft, Theme.Px(1f));
        graphics.DrawPath(cardBorder, cardPath);

        // A short stripe down the left edge, tinted by the value's meaning.
        using var stripeBrush = new SolidBrush(Accent);
        graphics.FillRectangle(
            stripeBrush,
            new Rectangle(Theme.Px(2), Theme.Px(12), Theme.Px(3), Height - Theme.Px(24)));

        var textLeft = Theme.Px(14);

        using var captionFont = Theme.Font(7.5f);
        using var valueFont = new Font(Theme.SemiboldFontFamily, 14f, FontStyle.Regular, GraphicsUnit.Point);
        using var detailFont = Theme.Font(7.5f);

        TextRenderer.DrawText(
            graphics,
            Caption.ToUpperInvariant(),
            captionFont,
            new Rectangle(textLeft, Theme.Px(10), Width - textLeft - Theme.Px(8), Theme.Px(14)),
            Theme.TextSecondary,
            TextFormatFlags.Left | TextFormatFlags.NoPadding);

        TextRenderer.DrawText(
            graphics,
            _value,
            valueFont,
            new Rectangle(textLeft, Theme.Px(26), Width - textLeft - Theme.Px(8), Theme.Px(26)),
            Theme.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.NoPadding);

        if (Detail.Length > 0)
        {
            TextRenderer.DrawText(
                graphics,
                Detail,
                detailFont,
                new Rectangle(textLeft, Theme.Px(45), Width - textLeft - Theme.Px(8), Theme.Px(14)),
                Accent,
                TextFormatFlags.Left | TextFormatFlags.NoPadding);
        }
    }

    private static GraphicsPath CreateRoundedPath(Rectangle bounds, float radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2;

        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();

        return path;
    }
}
