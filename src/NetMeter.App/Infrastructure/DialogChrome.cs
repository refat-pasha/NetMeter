using System.Drawing;
using System.Windows.Forms;

namespace NetMeter.App.Infrastructure;

/// <summary>
/// The chrome the floating windows (Settings, History) wear so they read as windows of
/// their own rather than panels dissolving into the main window behind them.
/// </summary>
/// <remarks>
/// Both dialogs are borderless and painted the same flat ink as the main window. With no
/// edge and no shadow, a dialog centred over the main form is separated from it by
/// nothing at all: the two surfaces are the same colour, so the composite reads as one
/// window — the main window's header floating above a settings page, and a stray slice
/// of the traffic graph left hanging under the dialog's bottom edge. A hairline in the
/// app's border colour plus the system drop shadow is all it takes to restore the
/// "dialog floating above a window" reading.
/// </remarks>
internal static class DialogChrome
{
    /// <summary>
    /// CS_DROPSHADOW: the system draws a soft shadow behind the window, which is the
    /// depth cue that makes a borderless dialog read as floating above what it covers.
    /// </summary>
    public const int DropShadowClassStyle = 0x00020000;

    /// <summary>
    /// Paints the dialog's hairline edge.
    /// </summary>
    /// <remarks>
    /// Both dialogs carry a one-pixel padding, and docking lays content out inside the
    /// padding, so the outermost band is exposed form surface — exactly where this draws.
    /// The main window's edge is left to the desktop behind it; a dialog's edge has to
    /// be drawn, because what is behind it is the app's own dark surface.
    /// <para>
    /// Filled rectangles rather than a pen: GDI+ centres a pen on its path, so a
    /// one-pixel pen drawn at the window's outer boundary lands half off the surface and
    /// comes out as a half-strength smear instead of a line. Fills land on whole pixels.
    /// </para>
    /// </remarks>
    public static void PaintEdge(Graphics graphics, Size size)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        using var brush = new SolidBrush(Theme.Border);

        graphics.FillRectangle(brush, 0, 0, size.Width, EdgeThickness);
        graphics.FillRectangle(brush, 0, size.Height - EdgeThickness, size.Width, EdgeThickness);
        graphics.FillRectangle(brush, 0, 0, EdgeThickness, size.Height);
        graphics.FillRectangle(brush, size.Width - EdgeThickness, 0, EdgeThickness, size.Height);
    }

    /// <summary>
    /// The frame band the dialogs pad their contents by, which is also the edge's
    /// thickness: one design pixel, but never zero, so a fractional scale cannot make
    /// the edge disappear entirely or leave it half-covered by docked content.
    /// </summary>
    internal static Padding FramePadding => new(Math.Max(1, Theme.Px(1)));

    private static int EdgeThickness => FramePadding.All;

    /// <summary>
    /// Adds the drop shadow to a window's creation parameters. Call from
    /// <see cref="System.Windows.Forms.Form.CreateParams"/>.
    /// </summary>
    public static void ApplyDropShadow(ref CreateParams parameters)
    {
        parameters.ClassStyle |= DropShadowClassStyle;
    }
}
