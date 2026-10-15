using System.Drawing.Drawing2D;
using NetMeter.Core.Models;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Controls;

/// <summary>
/// Draws the tray icon: two small arrows showing download and upload activity.
/// </summary>
/// <remarks>
/// Kept separate from the updater because drawing is pure and easy to test, while owning
/// a GDI icon handle is a lifetime concern.
/// </remarks>
public static class TrayIconPainter
{
    /// <summary>Renders a square tray icon at <paramref name="size"/> pixels.</summary>
    public static Bitmap Draw(TrafficRates rates, int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);

        var bitmap = new Bitmap(size, size);

        using var graphics = Graphics.FromImage(bitmap);

        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.Transparent);

        var inset = Math.Max(1f, size * 0.10f);
        var box = new RectangleF(inset, inset, size - (2 * inset), size - (2 * inset));

        // Down arrow on the left, up arrow on the right, each with a bar whose length is
        // proportional to the rate.
        var half = box.Width / 2f;

        DrawArrow(graphics, rates.BytesReceivedPerSecond, Theme.Download,
            new RectangleF(box.X, box.Y, half, box.Height), down: true, size);

        DrawArrow(graphics, rates.BytesSentPerSecond, Theme.Upload,
            new RectangleF(box.X + half, box.Y, half, box.Height), down: false, size);

        return bitmap;
    }

    private static void DrawArrow(
        Graphics graphics,
        double bytesPerSecond,
        Color color,
        RectangleF box,
        bool down,
        int size)
    {
        var active = bytesPerSecond > 512d;
        var colour = active ? color : Theme.TextDisabled;

        var thickness = Math.Max(1f, size * 0.10f);
        var centreX = box.X + (box.Width / 2f);

        using var pen = new Pen(colour, thickness)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };

        var stemTop = down ? box.Y + (box.Height * 0.22f) : box.Y + (box.Height * 0.78f);
        var stemBottom = down ? box.Y + (box.Height * 0.78f) : box.Y + (box.Height * 0.22f);

        graphics.DrawLine(pen, centreX, stemTop, centreX, stemBottom);

        // Arrowhead.
        var headSize = Math.Max(2f, size * 0.16f);
        var headY = down ? stemBottom : stemTop;

        using var headBrush = new SolidBrush(colour);

        PointF[] head = down
            ?
            [
                new PointF(centreX - headSize, headY),
                new PointF(centreX + headSize, headY),
                new PointF(centreX, headY + headSize),
            ]
            :
            [
                new PointF(centreX - headSize, headY),
                new PointF(centreX + headSize, headY),
                new PointF(centreX, headY - headSize),
            ];

        graphics.FillPolygon(headBrush, head);
    }
}
