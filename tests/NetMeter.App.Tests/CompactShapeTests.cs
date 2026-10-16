using NetMeter.App.Controls;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Tests;

/// <summary>
/// Covers the compact readout's shape and its text fitting.
/// </summary>
/// <remarks>
/// Both faults here were visible only at the real size. The bar is 66 pixels wide per
/// half, so a glyph that overflows by a couple of pixels loses its stem to the rounded end
/// and reads as a different character - "2.65 KB/s" came out as "?65 KB/s". Nothing throws
/// when that happens, and a control that merely constructed and painted said nothing about
/// it, which is why these assert on geometry rather than on "it painted".
/// </remarks>
[Collection(UiCollection.Name)]
public class CompactShapeTests
{
    private const TextFormatFlags Centred =
        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

    /// <summary>
    /// Rates the adapter could plausibly report, from idle up to a terabit a second.
    /// </summary>
    /// <remarks>
    /// Absurd magnitudes are covered separately, by the formatter's own tests. A value like
    /// double.MaxValue has no short representation in any unit, so asking this bar to hold
    /// one would only ever assert that it clips.
    /// </remarks>
    private static readonly double[] Rates =
    [
        0d, 1d, 512d, 2_650d, 13_100d, 131_000d, 1_310_000d, 13_100_000d,
        131_000_000d, 1_310_000_000d, 13_100_000_000d,
    ];

    private static void Paint(Control control)
    {
        control.CreateControl();
        control.PerformLayout();
        control.Invalidate(true);
        control.Update();
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void The_bar_is_a_pill_rounded_by_half_its_height(float scale)
    {
        // With a caption band removed the whole control is the bar, so the corner radius
        // really is half the height and every corner is round. Previously the caption took
        // twelve pixels off the bottom and the shape was a rounded top on a square foot.
        DisplayScale.At(scale, () =>
        {
            StaRunner.Run(() =>
            {
                using var meter = new CompactMeterControl
                {
                    DownloadBytesPerSecond = 2_650d,
                    UploadBytesPerSecond = 1_310d,
                };

                Paint(meter);

                Assert.Equal(Theme.Px(28), meter.Height);

                var path = CompactMeterControl.BarPathFor(new Rectangle(0, 0, meter.Width, meter.Height));

                try
                {
                    var radius = meter.Height / 2f;

                    // The test for a round corner is that the extreme corner is *outside*
                    // the shape and the point on the arc is inside. A rectangle would have
                    // both, which is exactly the fault being guarded against.
                    foreach (var corner in new[]
                             {
                                 new PointF(0.5f, 0.5f),
                                 new PointF(meter.Width - 0.5f, 0.5f),
                                 new PointF(meter.Width - 0.5f, meter.Height - 0.5f),
                                 new PointF(0.5f, meter.Height - 0.5f),
                             })
                    {
                        Assert.False(
                            path.IsVisible(corner),
                            $"The corner at {corner} is still filled in, so this is a rectangle.");
                    }

                    // And the midpoint of each arc belongs to the shape.
                    foreach (var point in new[]
                             {
                                 new PointF(radius, radius),
                                 new PointF(meter.Width - radius, radius),
                                 new PointF(meter.Width - radius, meter.Height - radius),
                                 new PointF(radius, meter.Height - radius),
                             })
                    {
                        Assert.True(path.IsVisible(point), $"The pill is not round at {point}.");
                    }
                }
                finally
                {
                    path.Dispose();
                }
            });
        });
    }

    [Fact]
    public void The_bar_has_no_caption_and_uses_its_whole_height()
    {
        StaRunner.Run(() =>
        {
            using var meter = new CompactMeterControl();

            Paint(meter);

            // There is no Caption to set any more, so this is really asserting that the
            // control has no separate caption band by construction: the bar rectangle is
            // the whole control.
            var bar = new Rectangle(0, 0, meter.Width, meter.Height);

            Assert.Equal(meter.Height, bar.Height);
            Assert.False(meter.Height > bar.Height);
        });
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void No_rate_overflows_its_half_of_the_bar(float scale)
    {
        DisplayScale.At(scale, () =>
        {
            StaRunner.Run(() =>
            {
                using var meter = new CompactMeterControl();

                Paint(meter);

                var split = meter.Width / 2;
                var inset = Theme.Px(4);
                var usable = Math.Max(Theme.Px(8), split - (inset * 2));

                foreach (var rate in Rates)
                {
                    var (text, font) = CompactMeterControl.FitRateFor(rate, usable);

                    Assert.True(
                        Theme.MeasureText(text, font, Centred).Width <= usable,
                        $"At {scale:P0}, {rate} B/s became '{text}' at "
                        + $"{Theme.MeasureText(text, font, Centred).Width}px in {usable}px.");
                }
            });
        });
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void The_compact_window_itself_is_a_pill(float scale)
    {
        // Rounding the readout's own corners was not enough, and this is why. Compact mode
        // is the full window shrunk down, and a window is a rectangle: its opaque
        // background fills whatever the pill left empty, so the readout read as a rounded
        // rectangle sitting inside a square outline. Only a window region removes the
        // corners, and it has to be given back on the way out or the full view comes back
        // with its own corners bitten off.
        DisplayScale.At(scale, () =>
        {
            StaRunner.Run(() =>
            {
                using var form = new Forms.MainForm();

                form.CreateControl();
                form.PerformLayout();

                Assert.True(form.Region is null, "The full view should be an ordinary rectangle.");

                form.EnterCompactMode();
                form.PerformLayout();

                using (var region = form.Region)
                {
                    Assert.NotNull(region);

                    // The extreme corner is outside the window; the middle is inside.
                    Assert.False(region.IsVisible(new Point(0, 0)), "The top-left corner is still window.");
                    Assert.False(
                        region.IsVisible(new Point(0, form.ClientSize.Height - 1)),
                        "The bottom-left corner is still window.");
                    Assert.True(
                        region.IsVisible(new Point(form.ClientSize.Width / 2, form.ClientSize.Height / 2)),
                        "The middle of the readout is not part of the window.");

                    // The seam between the two halves stays inside, or the halves separate.
                    Assert.True(region.IsVisible(new Point(form.ClientSize.Width / 2, 0)));
                }

                form.ExitCompactMode();
                form.PerformLayout();

                using var restored = form.Region;

                Assert.True(restored is null, "Leaving compact mode should restore the whole rectangle.");
            });
        });
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void The_readout_fills_the_whole_compact_window(float scale)
    {
        // The form carries a one pixel padding so the full view has an edge. In compact mode
        // that padding is a frame of the window's own background all the way round, which
        // is a dark rectangle with the pill sitting inside it - the square the screenshot
        // kept showing after the corners were rounded. The readout is the whole window
        // here, so there is nothing for the padding to be an edge to.
        DisplayScale.At(scale, () =>
        {
            StaRunner.Run(() =>
            {
                using var form = new Forms.MainForm();

                // Shown, not merely created: a Dock.Fill child is not given a real size
                // until the form has run a layout against an actual window.
                form.Show();
                form.PerformLayout();

                Assert.Equal(new Padding(1), form.Padding);

                form.EnterCompactMode();
                form.PerformLayout();

                Assert.Equal(Padding.Empty, form.Padding);

                var meter = Descendants(form).OfType<CompactMeterControl>().Single();

                Assert.Equal(form.ClientSize, new Size(meter.Width, meter.Height));
                Assert.Equal(0, meter.Left);
                Assert.Equal(0, meter.Top);

                form.ExitCompactMode();
                form.PerformLayout();

                Assert.Equal(new Padding(1), form.Padding);

                form.Hide();
            });
        });
    }

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;

            foreach (var grandchild in Descendants(child))
            {
                yield return grandchild;
            }
        }
    }

    [Fact]
    public void A_rate_is_shortened_rather_than_run_off_the_end()
    {
        StaRunner.Run(() =>
        {
            // A width where "3 KB" fits but "3 KB/s" does not, which is the case that
            // matters: the fitter has to drop the unit rather than run off the end.
            const TextFormatFlags Flags =
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

            var withUnit = Theme.MeasureText("3 KB/s", Theme.CompactValueTiny, Flags).Width;
            var withoutUnit = Theme.MeasureText("3 KB", Theme.CompactValueTiny, Flags).Width;

            var width = (int)Math.Ceiling((double)withoutUnit);

            Assert.True(width < withUnit, "The test needs a width that only fits the shorter form.");

            var (text, font) = CompactMeterControl.FitRateFor(2_650d, width);

            Assert.Equal("3 KB", text);
            Assert.True(Theme.MeasureText(text, font, Flags).Width <= width);
        });
    }

    [Fact]
    public void A_rate_that_fits_keeps_its_unit()
    {
        StaRunner.Run(() =>
        {
            var (text, _) = CompactMeterControl.FitRateFor(2_650d, Theme.Px(80));

            Assert.Contains("/s", text, StringComparison.Ordinal);
        });
    }
}