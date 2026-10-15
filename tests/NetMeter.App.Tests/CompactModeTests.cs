using System.Drawing.Text;
using System.Reflection;
using NetMeter.App.Controls;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Formatting;

namespace NetMeter.App.Tests;

/// <summary>
/// Covers switching between the full window and the compact readout.
/// </summary>
/// <remarks>
/// Compact mode hides six docked panels, shrinks the window, repositions it and can hide
/// itself entirely. Each of those is a place where the window can end up smaller than its
/// contents, stuck, or unreachable.
/// </remarks>
[Collection(UiCollection.Name)]
public class CompactModeTests
{
    private static Control[] Bands(Control form) =>
        [form, .. Descendants(form)];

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

    private static CompactMeterControl Meter(Control form) =>
        Descendants(form).OfType<CompactMeterControl>().Single();

    private static void Click(Control target, Point location) =>
        Invoke(target, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, location.X, location.Y, 0));

    /// <summary>Where the cursor is parked before a press, so a move can clear the threshold.</summary>
    private static readonly Point DragOrigin = new(300, 300);

    /// <summary>A left press that starts the drag gesture.</summary>
    private static void Press(Control target, Point location)
    {
        Cursor.Position = DragOrigin;

        Invoke(target, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, location.X, location.Y, 0));
    }

    /// <summary>
    /// A cursor move well past the drag threshold. The control measures the real cursor
    /// rather than the synthetic event, so the cursor itself has to travel.
    /// </summary>
    private static void Move(Control target)
    {
        Cursor.Position = new Point(
            DragOrigin.X + SystemInformation.DragSize.Width + 40,
            DragOrigin.Y + SystemInformation.DragSize.Height + 40);

        Invoke(target, "OnMouseMove", new MouseEventArgs(MouseButtons.Left, 0, 0, 0, 0));
    }

    private static void Release(Control target) =>
        Invoke(target, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0));

    /// <summary>
    /// Two presses close enough together in time to read as a double-click.
    /// </summary>
    private static void DoubleClick(Control target, Point location)
    {
        Press(target, location);
        Release(target);
        Press(target, location);
        Release(target);
    }

    private static void Invoke(Control target, string method, EventArgs args) =>
        typeof(Control)
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(target, [args]);

    private static FlatButton Find(Control parent, string name) =>
        Descendants(parent).OfType<FlatButton>().Single(control => control.Name == name);

    [Fact]
    public void Entering_compact_hides_the_full_view_and_shows_the_readout()
    {
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;
            form.PerformLayout();

            Assert.False(form.IsCompact);

            form.EnterCompactMode();

            Assert.True(form.IsCompact);

            var visible = Bands(form)
                .Where(control => control.Visible)
                .Select(control => control.GetType().Name)
                .ToList();

            // A dashboard in miniature would be a bug, not a feature.
            Assert.DoesNotContain(nameof(SpeedDialControl), visible);
            Assert.DoesNotContain(nameof(TrafficGraphControl), visible);
            Assert.DoesNotContain(nameof(StatBlock), visible);
            Assert.DoesNotContain(nameof(InterfacePickerControl), visible);
        });
    }

    [Fact]
    public void Compact_window_starts_in_the_lower_right()
    {
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;
            form.PerformLayout();

            form.EnterCompactMode();

            var area = Screen.FromControl(form).WorkingArea;

            Assert.True(form.Width <= Theme.Px(160), $"Compact width {form.Width} is not small.");
            Assert.True(form.Height <= Theme.Px(80), $"Compact height {form.Height} is not small.");

            // Right of centre, and low down: the notification-area corner.
            var fromRight = area.Right - form.Bounds.Right;
            var fromLeft = form.Bounds.Left - area.Left;
            var fromBottom = area.Bottom - form.Bounds.Bottom;
            var fromTop = form.Bounds.Top - area.Top;

            Assert.True(fromRight < fromLeft, $"Not on the right: {form.Bounds} in {area}.");
            Assert.True(fromBottom < fromTop, $"Not at the bottom: {form.Bounds} in {area}.");
        });
    }

    [Fact]
    public void Compact_window_stays_inside_the_working_area()
    {
        // Shrinking a form can push it off-screen if its position is not re-clamped, and the
        // usual symptom is a widget the user cannot get back because it is under the taskbar.
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;
            form.PerformLayout();

            form.EnterCompactMode();

            var area = Screen.FromControl(form).WorkingArea;

            Assert.True(form.Bounds.Top >= area.Top - 1, $"Top {form.Bounds.Top} is above {area.Top}.");
            Assert.True(form.Bounds.Bottom <= area.Bottom + 1, $"Bottom {form.Bounds.Bottom} is below {area.Bottom}.");
            Assert.True(form.Bounds.Left >= area.Left - 1, $"Left {form.Bounds.Left} is left of {area.Left}.");
            Assert.True(form.Bounds.Right <= area.Right + 1, $"Right {form.Bounds.Right} is right of {area.Right}.");
        });
    }

    [Fact]
    public void A_remembered_position_off_screen_is_pulled_back_into_view()
    {
        // Monitors get unplugged. Restoring a position on a display that is no longer there
        // would leave the widget unreachable with no obvious way to get it back.
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;
            form.PerformLayout();

            form.CompactPosition = new Point(-40_000, -40_000);
            form.EnterCompactMode();

            var area = Screen.FromControl(form).WorkingArea;

            Assert.True(form.Bounds.Left >= area.Left, $"Left {form.Bounds.Left} is off-screen.");
            Assert.True(form.Bounds.Top >= area.Top, $"Top {form.Bounds.Top} is off-screen.");
            Assert.True(form.Bounds.Right <= area.Right, $"Right {form.Bounds.Right} is off-screen.");
            Assert.True(form.Bounds.Bottom <= area.Bottom, $"Bottom {form.Bounds.Bottom} is off-screen.");
        });
    }

    [Fact]
    public void The_compact_readout_comes_back_where_the_user_left_it()
    {
        // Re-snapshoting to the corner on every minimise would make dragging pointless:
        // move it somewhere clear, restore, minimise, and it lands on top of you again.
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;
            form.PerformLayout();

            form.EnterCompactMode();

            var moved = new Point(form.Location.X - 240, form.Location.Y - 160);
            form.Location = moved;

            form.ExitCompactMode();
            form.EnterCompactMode();

            Assert.Equal(moved, form.Location);
        });
    }

    [Fact]
    public void Leaving_compact_restores_the_full_window_and_its_size()
    {
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;
            form.PerformLayout();

            var fullBounds = form.Bounds;

            form.EnterCompactMode();
            form.ExitCompactMode();

            Assert.False(form.IsCompact);
            Assert.Equal(fullBounds, form.Bounds);
        });
    }

    [Fact]
    public void Toggling_compact_twice_does_not_lose_the_original_window_size()
    {
        // The classic failure: the restore position is captured on the way out, so the
        // second compact pass saves the compact size as the "full" size and the window can
        // never grow again.
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;
            form.PerformLayout();

            var fullBounds = form.Bounds;

            form.EnterCompactMode();
            form.ExitCompactMode();
            form.EnterCompactMode();
            form.ExitCompactMode();

            Assert.Equal(fullBounds, form.Bounds);
            Assert.Equal(Theme.Px(460), form.ClientSize.Width);
            Assert.Equal(Theme.Px(584), form.ClientSize.Height);
        });
    }

    [Fact]
    public void Compact_mode_is_always_on_top_and_gives_that_up_on_restore()
    {
        // The point of the readout is that the rates stay visible while the user works.
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;
            form.PerformLayout();

            Assert.False(form.TopMost, "The full window should not float above other apps.");

            form.EnterCompactMode();
            Assert.True(form.TopMost, "The compact readout must stay above other windows.");

            form.ExitCompactMode();
            Assert.False(form.TopMost, "The restored window must stop floating.");
        });
    }

    [Fact]
    public void Double_clicking_the_compact_readout_restores_the_full_window()
    {
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;
            form.PerformLayout();

            form.EnterCompactMode();

            DoubleClick(Meter(form), new Point(20, Meter(form).Height - 8));

            Assert.False(form.IsCompact, "Double-clicking the readout did not restore the window.");
        });
    }

    [Fact]
    public void Anywhere_on_the_bar_can_be_dragged()
    {
        // A drag handle you have to aim at is a drag handle people never find. The whole bar
        // moves it.
        StaRunner.Run(() =>
        {
            // A fresh control per point: two presses close together are a double-click, and
            // reusing one control would make the second attempt a restore, not a drag.
            using var probe = new CompactMeterControl();

            foreach (var point in new[]
                     {
                         probe.DownloadPoint,
                         probe.UploadPoint,
                         new Point(2, 2),
                         new Point(probe.Width - 2, probe.Height - 2),
                     })
            {
                using var meter = new CompactMeterControl();

                var started = 0;
                var ended = 0;
                var moved = 0;
                meter.DragStarted += (_, _) => started++;
                meter.DragEnded += (_, _) => ended++;
                meter.DragMoved += _ => moved++;

                Press(meter, point);
                Move(meter);
                Release(meter);

                Assert.True(meter.HasMoved, $"Pressing at {point} did not start a drag.");
                Assert.Equal(1, started);
                Assert.Equal(1, ended);

                // A drag has to report how far the cursor travelled, not merely decide that
                // it is one. An earlier version started the drag and then never said, so the
                // window sat still and looked impossible to move.
                Assert.True(moved > 0, "The drag reported no movement at all.");
            }
        });
    }

    [Fact]
    public void Dragging_and_double_clicking_both_work_on_the_same_pixels()
    {
        // The obvious implementation of "drag anywhere" uses the system's modal caption
        // drag, which starts on mouse-down and therefore eats the second click of a
        // double-click. These two tests together are what catches that regression.
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;
            form.PerformLayout();

            form.EnterCompactMode();

            var meter = Meter(form);
            var start = meter.UploadPoint;

            // A drag moves the window.
            var before = form.Location;

            Press(meter, start);
            Move(meter);
            Release(meter);

            Assert.NotEqual(before, form.Location);
            Assert.True(form.IsCompact, "Dragging must not leave compact mode.");

            // A quick second press at the same spot restores it.
            DoubleClick(meter, start);

            Assert.False(form.IsCompact, "Double-clicking the readout did not restore the window.");
        });
    }

    [Fact]
    public void The_window_is_not_in_the_taskbar()
    {
        // This is a tray app. A taskbar button duplicating the notification-area icon is
        // the wrong shape for it, and the user asked for the hidden-icons list instead.
        StaRunner.Run(() =>
        {
            using var mainForm = new Forms.MainForm();
            using var settingsForm = new Forms.SettingsForm(new NetMeter.Core.Settings.NetMeterSettings());

            Assert.False(mainForm.ShowInTaskbar);
            Assert.False(settingsForm.ShowInTaskbar);
        });
    }

    [Fact]
    public void The_minimize_button_actually_switches_modes()
    {
        // The mode switch is only useful if the button reaches it, and a designer event
        // that was renamed or never wired fails silently: the window simply does nothing.
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;
            form.PerformLayout();

            var minimize = Find(form, "minimizeButton");

            minimize.PerformClick();
            Assert.True(form.IsCompact, "Clicking minimize did not enter compact mode.");
        });
    }

    [Fact]
    public void The_compact_readout_has_a_menu_so_it_can_be_escaped()
    {
        StaRunner.Run(() =>
        {
            using var form = new Forms.MainForm();
            _ = form.Handle;

            using var menu = new ContextMenuStrip();
            menu.Items.Add("Exit");

            form.CompactMenu = menu;

            Assert.Same(menu, Meter(form).ContextMenuStrip);
        });
    }

    [Theory]
    [InlineData(0d)]
    [InlineData(999d)]
    [InlineData(2_000_000d)]
    [InlineData(125_000_000d)]
    [InlineData(9_876_543_210d)]
    public void Compact_readout_text_fits_its_segment(double bytesPerSecond)
    {
        // The bar is a single row: two equal segments, each holding one rate. A rate too wide
        // for its segment is silently clipped with no ellipsis, and the bar then reads as a
        // wrong speed rather than a truncated one.
        StaRunner.Run(() =>
        {
            using var meter = new CompactMeterControl
            {
                Size = new Size(Theme.Px(132), Theme.Px(28)),
                DownloadBytesPerSecond = bytesPerSecond,
                UploadBytesPerSecond = bytesPerSecond,
            };

            const TextFormatFlags Centred =
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

            // The download segment is the narrow one, and it is what decides whether every
            // rate can be shown at all: if the smallest size the control knows about cannot
            // fit it, DrawFace has nothing left to fall back to and the text is clipped.
            var narrow = meter.Width / 2;
            var smallest = ByteFormatter.FormatRate(bytesPerSecond, 0);

            Assert.True(
                Theme.MeasureText(smallest, Theme.CompactValueTiny, Centred).Width <= narrow,
                $"'{smallest}' needs {Theme.MeasureText(smallest, Theme.CompactValueTiny, Centred).Width}px "
                + $"but the narrow segment is only {narrow}px.");
        });
    }

    [Fact]
    public void The_bar_is_one_row_of_two_numbers_with_no_captions()
    {
        // The user asked for the colours alone to say which rate is which: a word like
        // "upload" costs about as much room as the number it labels. The height is what
        // proves no caption line crept back in — a bar tall enough for a second row of text
        // is the regression.
        //
        // Only the height is asserted. Whether the text actually reached the screen cannot
        // be checked here: DrawToBitmap drives WM_PRINT, which hand-painted controls ignore,
        // so a pixel-count of the result would pass whether the bar drew both numbers or
        // drew nothing at all. A check that cannot fail is worse than no check.
        StaRunner.Run(() =>
        {
            using var meter = new CompactMeterControl
            {
                DownloadBytesPerSecond = 4_900_000,
                UploadBytesPerSecond = 101_500,
            };

            // One line of text plus a couple of pixels of padding on each side.
            Assert.True(
                meter.Height <= Theme.Px(34),
                $"The bar is {meter.Height}px tall, which is room for more than one row.");

            // And it must still be able to paint both halves at real-world values.
            meter.CreateControl();
            meter.PerformLayout();
            meter.Invalidate(true);
            meter.Update();
        });
    }

    [Fact]
    public void Compact_readout_clamps_a_bad_rate_rather_than_drawing_it()
    {
        StaRunner.Run(() =>
        {
            using var meter = new CompactMeterControl();

            meter.DownloadBytesPerSecond = double.NaN;
            meter.UploadBytesPerSecond = -5;

            Assert.Equal(0d, meter.DownloadBytesPerSecond);
            Assert.Equal(0d, meter.UploadBytesPerSecond);

            meter.DownloadBytesPerSecond = 2_000_000;
            meter.CreateControl();
            meter.PerformLayout();
            meter.Invalidate(true);
            meter.Update();
        });
    }
}