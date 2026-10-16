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
        var textWidth = Math.Max(0, Width - textLeft - Theme.Px(8));

        using var captionFont = Theme.Font(8f);
        using var valueFont = new Font(Theme.SemiboldFontFamily, 14f, FontStyle.Regular, GraphicsUnit.Point);
        using var detailFont = Theme.Font(7.5f);

        // The three lines get bands that do not overlap and that stay inside the card.
        // Previously the value band and the detail band overlapped, and the detail band
        // ran off the bottom of the card altogether, which left the small text looking
        // detached from the figure above it. The caption was the first thing lost: on the
        // peak card the eye read "1.0 MB/s" and "upload" and never registered the word
        // "peak" that said what the number was.
        TextRenderer.DrawText(
            graphics,
            Caption.ToUpperInvariant(),
            captionFont,
            new Rectangle(textLeft, Theme.Px(CaptionTop), textWidth, Theme.Px(CaptionHeight)),
            Theme.TextSecondary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        TextRenderer.DrawText(
            graphics,
            _value,
            valueFont,
            new Rectangle(textLeft, Theme.Px(ValueTop), textWidth, Theme.Px(ValueHeight)),
            Theme.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        if (Detail.Length > 0)
        {
            TextRenderer.DrawText(
                graphics,
                Detail,
                detailFont,
                new Rectangle(textLeft, Theme.Px(DetailTop), textWidth, Theme.Px(DetailHeight)),
                Accent,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>Where each line sits inside the card, in design pixels.</summary>
    /// <remarks>
    /// These bands assume a card about 56 pixels tall and are laid out so that
    /// <see cref="DetailTop"/> plus <see cref="DetailHeight"/> stays inside it. The value
    /// line is the tallest, so it gets the room and the two small lines are sized to what
    /// the caption font actually needs rather than to a round number.
    /// <para>
    /// They are visible to the test project because the fault they prevent is invisible:
    /// bands that overlap do not throw, do not clip anything, and simply leave the caption
    /// looking like it belongs to nothing.
    /// </para>
    /// </remarks>
    internal const int CaptionTop = 8;
    internal const int CaptionHeight = 12;
    internal const int ValueTop = 22;
    internal const int ValueHeight = 21;
    internal const int DetailTop = 44;
    internal const int DetailHeight = 11;

    /// <summary>The card height these bands are laid out for, in design pixels.</summary>
    internal const int PreferredHeight = 56;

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
