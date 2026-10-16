using System.Reflection;
using NetMeter.App.Controls;

namespace NetMeter.App.Tests;

/// <summary>
/// Covers the two controls that replaced the stock Windows ones in the settings dialog.
/// </summary>
/// <remarks>
/// <c>NumericUpDown</c> and <c>CheckBox</c> cannot be themed: setting their <c>BackColor</c>
/// only paints the client area, and the borders, spin arrows and tick are drawn by the OS in
/// system colours. These replacements are hand-painted, so their behaviour is ours to test —
/// clamping, stepping and toggling are all reachable by clicking.
/// </remarks>
[Collection(UiCollection.Name)]
public class SettingsControlTests
{
    private static void Click(Control target, Point location) =>
        typeof(Control)
            .GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(target, [new MouseEventArgs(MouseButtons.Left, 1, location.X, location.Y, 0)]);

    private static void Key(Control target, Keys key) =>
        typeof(Control)
            .GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(target, [new KeyEventArgs(key)]);

    private static void Paint(Control control)
    {
        control.CreateControl();
        control.PerformLayout();
        control.Invalidate(true);
        control.Update();
    }

    [Fact]
    public void NumberField_clamps_a_value_into_range()
    {
        StaRunner.Run(() =>
        {
            using var field = new NumberField
            {
                Minimum = 250,
                Maximum = 10_000,
                Increment = 100,
                Value = 1_000,
            };

            // A hand-edited settings file, or a stale saved value, must not be able to put
            // the monitor into a range it cannot sample in.
            field.Value = 5;
            Assert.Equal(250, field.Value);

            field.Value = 999_999;
            Assert.Equal(10_000, field.Value);
        });
    }

    [Fact]
    public void NumberField_steps_up_and_down()
    {
        StaRunner.Run(() =>
        {
            using var field = new NumberField
            {
                Minimum = 0,
                Maximum = 1_000,
                Increment = 100,
                Value = 500,
            };

            Click(field, new Point(field.Width / 2, 2));
            Assert.Equal(600, field.Value);

            Click(field, new Point(field.Width / 2, field.Height - 3));
            Assert.Equal(500, field.Value);
        });
    }

    [Fact]
    public void NumberField_stops_at_the_ends_rather_than_overshooting()
    {
        StaRunner.Run(() =>
        {
            using var field = new NumberField
            {
                Minimum = 0,
                Maximum = 100,
                Increment = 50,
                Value = 100,
            };

            Assert.False(field.CanStepUp);

            Click(field, new Point(field.Width / 2, 2));
            Assert.Equal(100, field.Value);

            field.Value = 0;
            Assert.False(field.CanStepDown);

            Click(field, new Point(field.Width / 2, field.Height - 3));
            Assert.Equal(0, field.Value);
        });
    }

    [Fact]
    public void NumberField_responds_to_the_arrow_keys()
    {
        StaRunner.Run(() =>
        {
            using var field = new NumberField
            {
                Minimum = 0,
                Maximum = 1_000,
                Increment = 10,
                Value = 100,
            };

            Key(field, Keys.Up);
            Assert.Equal(110, field.Value);

            Key(field, Keys.Down);
            Assert.Equal(100, field.Value);

            Key(field, Keys.PageUp);
            Assert.Equal(200, field.Value);
        });
    }

    [Fact]
    public void NumberField_paints_at_every_step_position()
    {
        StaRunner.Run(() =>
        {
            foreach (var value in new long[] { 0, 1, 250, 1_000, 1_048_576 })
            {
                using var field = new NumberField
                {
                    Minimum = 0,
                    Maximum = 2_000_000,
                    Increment = 100,
                    Value = value,
                    Suffix = "MB",
                };

                // At the maximum the up stepper is drawn dimmed rather than omitted.
                Paint(field);
            }
        });
    }

    [Fact]
    public void CheckRow_toggles_when_clicked()
    {
        StaRunner.Run(() =>
        {
            using var row = new CheckRow { Text = "Notify me", Checked = false };

            Click(row, new Point(row.Width / 2, row.Height / 2));
            Assert.True(row.Checked);

            Click(row, new Point(row.Width / 2, row.Height / 2));
            Assert.False(row.Checked);
        });
    }

    [Fact]
    public void CheckRow_toggles_with_the_space_bar()
    {
        StaRunner.Run(() =>
        {
            using var row = new CheckRow { Checked = false };

            Key(row, Keys.Space);
            Assert.True(row.Checked);
        });
    }

    [Fact]
    public void CheckRow_reports_each_change_once()
    {
        StaRunner.Run(() =>
        {
            using var row = new CheckRow { Checked = false };

            var changes = 0;
            row.CheckedChanged += (_, _) => changes++;

            row.Checked = true;
            row.Checked = true;
            row.Checked = false;

            // Setting the same value twice must not look like two edits, or the startup
            // checkbox would rewrite the registry entry for nothing.
            Assert.Equal(2, changes);
        });
    }

    [Fact]
    public void CheckRow_paints_with_and_without_a_tick()
    {
        StaRunner.Run(() =>
        {
            using var row = new CheckRow { Text = "Start when Windows starts" };

            Paint(row);

            row.Checked = true;
            Paint(row);
        });
    }

    [Fact]
    public void The_settings_dialog_uses_no_stock_input_controls()
    {
        // The whole point of the rebuild. A NumericUpDown or CheckBox here renders with
        // Windows' own chrome and cannot be themed, so its presence means the dark surface
        // is broken again in a way no amount of BackColor will fix.
        StaRunner.Run(() =>
        {
            using var form = new Forms.SettingsForm(new Core.Settings.NetMeterSettings());

            foreach (var control in Descendants(form))
            {
                Assert.False(
                    control is NumericUpDown or CheckBox or TextBoxBase or ComboBox or DateTimePicker,
                    $"{control.Name} is a stock '{control.GetType().Name}', which cannot be themed.");
            }
        });
    }

    [Fact]
    public void The_settings_dialog_has_no_scrollbar_when_the_rows_all_fit()
    {
        // AutoScroll stays on as a safety net for extreme font settings, but the dialog is
        // sized for its content, so at ordinary sizes it must not actually scroll.
        StaRunner.Run(() =>
        {
            using var form = new Forms.SettingsForm(new Core.Settings.NetMeterSettings());
            form.CreateControl();
            form.PerformLayout();

            foreach (Panel panel in Descendants(form).OfType<Panel>())
            {
                var needsScroll = panel.Controls.Cast<Control>()
                    .Any(child => child.Bottom > panel.ClientSize.Height + 1);

                Assert.False(
                    needsScroll && panel.AutoScroll,
                    $"{panel.Name} scrolls because its rows do not fit in {panel.ClientSize}.");
            }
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
}