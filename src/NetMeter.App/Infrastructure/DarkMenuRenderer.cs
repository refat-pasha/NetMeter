using System.Drawing;

namespace NetMeter.App.Infrastructure;

/// <summary>
/// A context-menu renderer that matches the app's dark surface, so the tray menu does not
/// flash a bright white box the moment it opens.
/// </summary>
internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer()
        : base(new DarkColorTable())
    {
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Selected ? Theme.TextPrimary : Theme.TextSecondary;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(Theme.BorderSoft, 1f);

        var bounds = e.Graphics.ClipBounds;
        var y = e.Item.Bounds.Y + (e.Item.Bounds.Height / 2);

        e.Graphics.DrawLine(pen, bounds.Left + 8f, y, bounds.Right - 8f, y);
    }

    protected override void OnRenderItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected)
        {
            return;
        }

        var bounds = new Rectangle(Point.Empty, e.Item.Size);
        bounds.Width -= 2;
        bounds.X += 1;

        if (bounds.Height > 2)
        {
            bounds.Height -= 2;
            bounds.Y += 1;
        }

        using var brush = new SolidBrush(Theme.SurfaceRaised);

        // A flat rectangle reads as cleaner than the default gradient chip.
        e.Graphics.FillRectangle(brush, bounds);
    }
}

/// <summary>Colour table matching the app's palette.</summary>
internal sealed class DarkColorTable : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => Theme.Surface;

    public override Color ImageMarginGradientBegin => Theme.Surface;

    public override Color ImageMarginGradientMiddle => Theme.Surface;

    public override Color ImageMarginGradientEnd => Theme.Surface;

    public override Color MenuBorder => Theme.Border;

    public override Color MenuItemBorder => Color.Transparent;

    public override Color MenuItemSelected => Theme.SurfaceRaised;

    public override Color MenuItemSelectedGradientBegin => Theme.SurfaceRaised;

    public override Color MenuItemSelectedGradientEnd => Theme.SurfaceRaised;

    public override Color SeparatorDark => Theme.BorderSoft;

    public override Color SeparatorLight => Theme.BorderSoft;

    public override Color ToolStripBorder => Theme.Border;
}
