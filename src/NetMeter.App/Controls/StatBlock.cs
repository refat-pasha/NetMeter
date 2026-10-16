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

        using var captionFont = Theme.Font(CaptionPoints);
        using var valueFont = new Font(Theme.SemiboldFontFamily, 14f, FontStyle.Regular, GraphicsUnit.Point);
        using var detailFont = Theme.Font(DetailPoints);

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
    /// Three rules, all of which were broken and each of which looks like nothing more than
    /// slightly tight text.
    /// <para>
    /// The bands must not overlap, and the card must be tall enough to hold all three with
    /// padding above the caption and below the detail. The bottom padding went missing when
    /// the cards were sized down, leaving the detail line sitting on the card's edge.
    /// </para>
    /// <para>
    /// Each band must be taller than the text it holds. TextRenderer clips to the rectangle
    /// it is given, so a band with no slack does not overflow gracefully - it slices the
    /// bottom off every letter.
    /// </para>
    /// <para>
    /// The sizing is scale-independent, which is easy to get wrong. The fonts are given in
    /// points, so GDI renders them at the real device DPI, while these bands are design
    /// pixels scaled by <c>Theme.Px</c>. Both grow together, so a band that fits at 100%
    /// still fits at 200% - but only if the band is measured against the font at 96 DPI
    /// rather than against whatever the current display happens to be. The detail band was
    /// 10 for a font needing 10, which fits exactly and therefore clips.
    /// </para>
    /// </remarks>
    internal const int CaptionTop = 7;
    internal const int CaptionHeight = 14;
    internal const int ValueTop = 24;
    internal const int ValueHeight = 23;
    internal const int DetailTop = 50;
    internal const int DetailHeight = 14;

    /// <summary>The card height these bands are laid out for, in design pixels.</summary>
    internal const int PreferredHeight = 70;

    /// <summary>The point size each line is set in, for sizing the bands around them.</summary>
    internal const float CaptionPoints = 8f;
    internal const float DetailPoints = 7.5f;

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
