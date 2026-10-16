using NetMeter.App.Controls;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Models;

namespace NetMeter.App.Tests;

/// <summary>
/// Drives the custom-painted controls through their full range, so a bad brush, font or
/// coordinate maths shows up as a failing test instead of a white box on screen.
/// </summary>
[Collection(UiCollection.Name)]
public class ControlPaintTests
{
    private static void Paint(Control control)
    {
        control.Size = new Size(360, 300);
        control.CreateControl();
        control.PerformLayout();
        control.Invalidate(true);
        control.Update();
    }

    [Fact]
    public void SpeedDial_paints_across_a_wide_range_of_rates()
    {
        StaRunner.Run(() =>
        {
            using var dial = new SpeedDialControl();

            // The log-scaled needle must stay inside the arc from idle to link saturation.
            foreach (var bytesPerSecond in new double[]
                     {
                         0,
                         1,
                         1024,
                         16_384,
                         256_000,
                         2_000_000,
                         26_000_000,
                         131_072_000,
                     })
            {
                dial.BytesPerSecond = bytesPerSecond;
                dial.PeakBytesPerSecond = bytesPerSecond * 2;
                dial.Caption = "Download";

                Paint(dial);
            }
        });
    }

    [Fact]
    public void SpeedDial_paints_for_both_directions()
    {
        StaRunner.Run(() =>
        {
            foreach (Infrastructure.TrafficDirection direction in Enum.GetValues<Infrastructure.TrafficDirection>())
            {
                using var dial = new SpeedDialControl
                {
                    Direction = direction,
                    BytesPerSecond = 250_000,
                    Caption = direction.ToString(),
                };

                Paint(dial);
            }
        });
    }

    [Fact]
    public void SpeedDial_paints_with_a_peak_below_the_current_reading()
    {
        StaRunner.Run(() =>
        {
            using var dial = new SpeedDialControl
            {
                BytesPerSecond = 500_000,
                PeakBytesPerSecond = 10,
                Caption = "Download",
            };

            Paint(dial);
        });
    }

    [Fact]
    public void SpeedDial_paints_when_narrower_and_taller_than_square()
    {
        StaRunner.Run(() =>
        {
            using var dial = new SpeedDialControl
            {
                BytesPerSecond = 1_000_000,
            };

            // The arc is drawn from a fixed square, so a non-square control must not
            // stretch it into an oval.
            dial.Size = new Size(180, 320);
            Paint(dial);

            // A very short control must not push the readout off the bottom.
            dial.Size = new Size(220, 120);
            Paint(dial);
        });
    }

    [Fact]
    public void SpeedDial_paints_the_caption_and_link_speed_lines()
    {
        StaRunner.Run(() =>
        {
            using var dial = new SpeedDialControl
            {
                BytesPerSecond = 2_000_000,
                Caption = "Download",
                SubCaption = "130 Mbps link",
            };

            Paint(dial);
        });
    }

    [Fact]
    public void SpeedDial_ignores_a_negative_or_invalid_rate()
    {
        StaRunner.Run(() =>
        {
            using var dial = new SpeedDialControl();

            dial.BytesPerSecond = -50_000;
            Assert.Equal(0d, dial.BytesPerSecond);

            // A NaN from a bad counter reading is treated as no traffic rather than
            // poisoning the log-scaled needle maths.
            dial.BytesPerSecond = double.NaN;
            Assert.Equal(0d, dial.BytesPerSecond);

            dial.BytesPerSecond = double.PositiveInfinity;
            Assert.Equal(0d, dial.BytesPerSecond);

            Paint(dial);
        });
    }

    [Fact]
    public void TrafficGraph_paints_across_a_wide_range_of_traffic()
    {
        StaRunner.Run(() =>
        {
            using var graph = new TrafficGraphControl();

            foreach (var scale in new double[] { 1, 1024, 1_000_000, 130_000_000 })
            {
                var samples = Enumerable.Range(0, 60)
                    .Select(index => new TrafficSample(
                        scale * (0.3 + (0.7 * index / 60d)),
                        scale * (0.1 + (0.4 * index / 60d))))
                    .ToList();

                graph.Samples = samples;

                Paint(graph);
            }
        });
    }

    [Fact]
    public void TrafficGraph_paints_with_only_idle_traffic()
    {
        StaRunner.Run(() =>
        {
            using var graph = new TrafficGraphControl();

            graph.Samples = Enumerable.Range(0, 30).Select(_ => TrafficSample.Idle).ToList();

            Paint(graph);
        });
    }

    [Fact]
    public void TrafficGraph_paints_with_a_single_sample()
    {
        StaRunner.Run(() =>
        {
            using var graph = new TrafficGraphControl
            {
                Samples = [new TrafficSample(100_000, 50_000)],
            };

            Paint(graph);
        });
    }

    [Fact]
    public void TrafficGraph_paints_when_empty()
    {
        StaRunner.Run(() =>
        {
            using var graph = new TrafficGraphControl
            {
                Samples = [],
                EmptyMessage = "Collecting traffic…",
            };

            Paint(graph);
        });
    }

    [Fact]
    public void TrafficGraph_paints_a_download_only_and_upload_only_series()
    {
        StaRunner.Run(() =>
        {
            using var downloadOnly = new TrafficGraphControl
            {
                Samples = Enumerable.Range(0, 40).Select(_ => new TrafficSample(500_000, 0)).ToList(),
            };

            Paint(downloadOnly);

            using var uploadOnly = new TrafficGraphControl
            {
                Samples = Enumerable.Range(0, 40).Select(_ => new TrafficSample(0, 500_000)).ToList(),
            };

            Paint(uploadOnly);
        });
    }

    [Fact]
    public void TrayIcon_painter_produces_a_usable_bitmap_for_every_state()
    {
        StaRunner.Run(() =>
        {
            foreach (var rates in new[]
                     {
                         TrafficRates.Idle,
                         new TrafficRates(1_000, 0),
                         new TrafficRates(0, 1_000),
                         new TrafficRates(1_250_000, 1_250_000),
                     })
            {
                using var bitmap = TrayIconPainter.Draw(rates, 32);

                Assert.Equal(32, bitmap.Width);
                Assert.Equal(32, bitmap.Height);

                // A blank bitmap means the arrows never got drawn.
                Assert.True(CountDrawnPixels(bitmap) > 12, "Nothing was drawn.");
            }
        });
    }

    [Fact]
    public void TrayIcon_painter_honours_the_requested_size()
    {
        StaRunner.Run(() =>
        {
            foreach (var size in new[] { 16, 20, 24, 32, 48 })
            {
                using var bitmap = TrayIconPainter.Draw(new TrafficRates(100_000, 100_000), size);

                Assert.Equal(size, bitmap.Width);
                Assert.Equal(size, bitmap.Height);
            }
        });
    }

    [Fact]
    public void TrayIcon_painter_rejects_a_zero_size()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TrayIconPainter.Draw(TrafficRates.Idle, 0));
    }

    [Fact]
    public void TrafficRates_idle_is_a_real_idle_reading()
    {
        var idle = TrafficRates.Idle;

        Assert.True(idle.IsIdle);
        Assert.Equal(0d, idle.TotalBytesPerSecond);
    }

    [Fact]
    public void InterfacePicker_paints_with_and_without_a_selection()
    {
        StaRunner.Run(() =>
        {
            using var picker = new InterfacePickerControl();

            Paint(picker);

            var adapters = new[]
            {
                MakeAdapter("eth0", "Ethernet"),
                MakeAdapter("wifi0", "Wi-Fi"),
            };

            picker.SetInterfaces(adapters, "eth0");
            Paint(picker);

            // A single adapter offers no "all connections" choice.
            picker.SetInterfaces(adapters.Take(1).ToArray(), null);
            Paint(picker);

            // No adapters at all must not throw.
            picker.SetInterfaces([], null);
            Paint(picker);
        });
    }

    [Fact]
    public void InterfacePicker_reports_the_chosen_interface()
    {
        StaRunner.Run(() =>
        {
            var adapters = new[]
            {
                MakeAdapter("eth0", "Ethernet"),
                MakeAdapter("wifi0", "Wi-Fi"),
            };

            var selections = new List<string>();

            using var picker = new InterfacePickerControl();
            picker.SelectionChanged += (_, id) => selections.Add(id);

            picker.SetInterfaces(adapters, null);

            Assert.Empty(selections);

            picker.SetInterfaces(adapters, "wifi0");

            var selection = Assert.Single(selections);
            Assert.Equal("wifi0", selection);
        });
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void StatBlock_lines_are_banded_inside_the_card(float scale)
    {
        // The fault this guards against throws nothing and clips nothing. The value band
        // and the detail band overlapped, and the detail band ran off the bottom of the
        // card, so the caption stopped reading as the caption of the figure under it - on
        // the peak card the word "peak" was simply lost at normal size.
        DisplayScale.At(scale, () =>
        {
            var caption = new Rectangle(0, Theme.Px(StatBlock.CaptionTop), 100, Theme.Px(StatBlock.CaptionHeight));
            var value = new Rectangle(0, Theme.Px(StatBlock.ValueTop), 100, Theme.Px(StatBlock.ValueHeight));
            var detail = new Rectangle(0, Theme.Px(StatBlock.DetailTop), 100, Theme.Px(StatBlock.DetailHeight));

            var card = Theme.Px(StatBlock.PreferredHeight);

            Assert.True(caption.Bottom <= value.Top, $"caption ends at {caption.Bottom}, value starts at {value.Top}.");
            Assert.True(value.Bottom <= detail.Top, $"value ends at {value.Bottom}, detail starts at {detail.Top}.");
            Assert.True(detail.Bottom <= card, $"detail ends at {detail.Bottom}, past the {card}px card.");

            StaRunner.Run(() =>
            {
                using var block = new StatBlock
                {
                    Caption = "Peak today",
                    Value = "11.0 KB/s",
                    Detail = "fastest upload",
                };

                block.Size = new Size(Theme.Px(138), Theme.Px(StatBlock.PreferredHeight));

                Paint(block);
            });
        });
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void StatBlock_bands_have_slack_for_the_text_they_hold(float scale)
    {
        // TextRenderer clips to the rectangle it is given, so a band with no slack does not
        // overflow gracefully - it slices the bottom off every letter. That is exactly what
        // happened to the detail line: the band was sized to what the text appeared to
        // need, fitted with nothing to spare, and the glyphs came out half-erased.
        //
        // The arithmetic is deliberately done in design pixels at 96 DPI rather than
        // against the current display. The fonts are set in points, so GDI renders them at
        // the real device DPI, while the bands are design pixels scaled by Theme.Px. Both
        // grow together, which means the requirement does not change with the scale - and
        // a test that measures against the live font instead would report the same numbers
        // at every scale while the real app clipped.
        StaRunner.Run(() =>
        {
            const double PointsToPixelsAt96Dpi = 96d / 72d;
            const int Slack = 2;

            var bands = new (string Name, int Height, float Points)[]
            {
                ("caption", StatBlock.CaptionHeight, StatBlock.CaptionPoints),
                ("value", StatBlock.ValueHeight, ValuePoints),
                ("detail", StatBlock.DetailHeight, StatBlock.DetailPoints),
            };

            foreach (var (name, height, points) in bands)
            {
                var needed = (int)Math.Ceiling(points * PointsToPixelsAt96Dpi);

                Assert.True(
                    height >= needed + Slack,
                    $"At {scale:P0} the {name} band is {height}px for a {points}pt font needing "
                    + $"{needed}px. Below {needed + Slack} it has no slack and the glyphs clip.");
            }
        });
    }

    /// <summary>The point size the figure line is set in.</summary>
    private const float ValuePoints = 14f;

    [Fact]
    public void StatBlock_paints_with_and_without_a_value()
    {
        StaRunner.Run(() =>
        {
            using var block = new StatBlock { Caption = "Downloaded today" };

            block.Value = string.Empty;
            Paint(block);

            block.Value = "1.46 GB";
            block.Detail = "peak 2.1 MB/s";
            Paint(block);
        });
    }

    [Fact]
    public void FlatButton_paints_in_primary_and_secondary_styles()
    {
        StaRunner.Run(() =>
        {
            using var button = new FlatButton { Text = "Sample now" };
            Paint(button);

            button.IsPrimary = true;
            Paint(button);
        });
    }

    private static InterfaceReading MakeAdapter(string id, string name) => new()
    {
        Id = id,
        Name = name,
        Description = $"Adapter hardware {id}",
        BytesReceived = 1_000,
        BytesSent = 500,
        IsUp = true,
        LinkSpeedBitsPerSecond = 100_000_000,
        PhysicalAddress = $"MAC-{id}",
        Kind = id == "eth0" ? NetworkInterfaceKind.Ethernet : NetworkInterfaceKind.Wireless,
    };

    private static int CountDrawnPixels(Bitmap bitmap)
    {
        var count = 0;

        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).A > 8)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
