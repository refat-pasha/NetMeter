using System.Drawing;
using NetMeter.App.Forms;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Settings;

namespace NetMeter.App.Tests;

/// <summary>
/// The chrome that keeps the floating dialogs (Settings, History) reading as windows of
/// their own: a painted hairline edge, the frame band of exposed surface it sits in,
/// and the system drop shadow.
/// </summary>
/// <remarks>
/// Both dialogs are borderless and the same flat colour as the main window, so without
/// this chrome a dialog centred over the main form is separated from it by nothing at
/// all: the two surfaces merge into one, the settings page reads as a page of the main
/// window, and a stray slice of the traffic graph shows under the dialog's bottom edge
/// as though the main window's layout had broken.
/// </remarks>
[Collection(UiCollection.Name)]
public class DialogChromeTests
{
    [Fact]
    public void The_edge_paints_a_full_strength_line_around_the_dialog_surface()
    {
        StaRunner.Run(() =>
        {
            using var surface = new Bitmap(120, 80);

            using (var graphics = Graphics.FromImage(surface))
            {
                graphics.Clear(Theme.Background);
                DialogChrome.PaintEdge(graphics, new Size(120, 80));
            }

            // The centre stays the flat surface; the outermost pixels carry the border
            // colour at full strength. A half-pixel pen smear would come out at half
            // strength, and the dialog would go back to dissolving into the window
            // behind it.
            Assert.Equal(Theme.Background.ToArgb(), surface.GetPixel(60, 40).ToArgb());
            Assert.Equal(Theme.Border.ToArgb(), surface.GetPixel(60, 0).ToArgb());
            Assert.Equal(Theme.Border.ToArgb(), surface.GetPixel(60, 79).ToArgb());
            Assert.Equal(Theme.Border.ToArgb(), surface.GetPixel(0, 40).ToArgb());
            Assert.Equal(Theme.Border.ToArgb(), surface.GetPixel(119, 40).ToArgb());
        });
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void Docked_content_leaves_the_frame_band_free_for_the_edge(float scale)
    {
        DisplayScale.At(scale, () =>
        {
            StaRunner.Run(() =>
            {
                using var settings = new SettingsForm(new NetMeterSettings());
                using var history = new HistoryForm(
                    new HistoryTests.FakeHistoryStore(),
                    () => "all",
                    () => DateTimeOffset.UtcNow,
                    () => 90,
                    TimeZoneInfo.Utc);

                foreach (var form in new Form[] { settings, history })
                {
                    form.CreateControl();
                    form.PerformLayout();

                    var caption = form.Controls.OfType<Control>()
                        .Single(control => control.Name == "captionBar");

                    // The edge is painted on the form's own surface, so it only shows if
                    // docking really does lay the content inside the padding: if the band
                    // ever closes up, the border is painted straight under the bands and
                    // the dialog dissolves again.
                    Assert.Equal(DialogChrome.FramePadding.All, caption.Left);
                    Assert.Equal(DialogChrome.FramePadding.All, caption.Top);
                    Assert.Equal(form.ClientSize.Width - DialogChrome.FramePadding.All, caption.Right);
                }
            });
        });
    }

    [Fact]
    public void The_dialogs_are_created_with_the_system_drop_shadow()
    {
        StaRunner.Run(() =>
        {
            using var settings = new SettingsForm(new NetMeterSettings());
            using var history = new HistoryForm(
                new HistoryTests.FakeHistoryStore(),
                () => "all",
                () => DateTimeOffset.UtcNow,
                () => 90,
                TimeZoneInfo.Utc);

            foreach (var form in new Form[] { settings, history })
            {
                _ = form.Handle;

                // Read back from the window class the form actually created, not from
                // the property that asked for it: the shadow is the depth cue that
                // makes the dialog read as floating, so its absence is the regression.
                var style = NativeMethods.GetClassStyle(form.Handle);

                Assert.True(
                    (style & DialogChrome.DropShadowClassStyle) != 0,
                    $"{form.Name} was created without the drop shadow class style.");
            }
        });
    }
}
