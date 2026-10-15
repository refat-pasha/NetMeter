using NetMeter.App.Forms;

namespace NetMeter.App.Tests;

/// <summary>
/// Ensures the app's forms can be built and painted without throwing.
/// </summary>
/// <remarks>
/// These catch the class of mistake that only shows up when the process actually starts:
/// a control given a backcolor it cannot support, a bad font name, or a designer stub
/// referencing something that no longer exists.
/// </remarks>
[Collection(UiCollection.Name)]
public class FormsBuildTests
{
    [Fact]
    public void MainForm_can_be_constructed_and_painted()
    {
        StaRunner.Run(() =>
        {
            using var form = new MainForm();

            // Touching the handle and forcing a synchronous paint surfaces any Paint
            // handler that throws here, rather than on a user's machine.
            _ = form.Handle;
            form.PerformLayout();
            form.Invalidate(true);
            form.Update();

            Assert.True(form.IsHandleCreated);
        });
    }

    [Fact]
    public void MainForm_survives_being_hidden_then_shown_again()
    {
        StaRunner.Run(() =>
        {
            using var form = new MainForm();

            _ = form.Handle;
            form.Show();

            // Hiding to the tray and bringing the window back is the path a user takes
            // constantly; the repaint after it must not fail.
            form.Hide();
            form.Show();
            form.PerformLayout();
            form.Invalidate(true);
            form.Update();

            Assert.True(form.IsHandleCreated);

            form.Close();
        });
    }

    [Fact]
    public void SettingsForm_can_be_constructed_and_painted()
    {
        StaRunner.Run(() =>
        {
            using var form = new SettingsForm(new NetMeter.Core.Settings.NetMeterSettings());

            _ = form.Handle;
            form.PerformLayout();
            form.Invalidate(true);
            form.Update();

            Assert.True(form.IsHandleCreated);
        });
    }

    [Fact]
    public void SettingsForm_starts_from_the_settings_it_was_handed()
    {
        StaRunner.Run(() =>
        {
            var original = new NetMeter.Core.Settings.NetMeterSettings
            {
                PollIntervalMs = 750,
                GraphWindowSeconds = 45,
                DailyQuotaBytes = 1024,
                NotifyOnQuotaExceeded = false,
            };

            using var form = new SettingsForm(original);

            form.PerformLayout();

            // An unedited save must keep exactly the values the form was built from.
            Assert.Equal(750, form.Result.PollIntervalMs);
            Assert.Equal(45, form.Result.GraphWindowSeconds);
            Assert.Equal(1024L, form.Result.DailyQuotaBytes);
            Assert.False(form.Result.NotifyOnQuotaExceeded);
        });
    }

    [Fact]
    public void Controls_do_not_use_a_transparent_backcolour()
    {
        // Regression guard. Setting BackColor to Color.Transparent on a plain Control
        // throws from the setter, which took the app down at startup before this was
        // covered by a test.
        StaRunner.Run(() =>
        {
            static void AssertFullyOpaque(Control control, string path)
            {
                Assert.False(
                    control.BackColor.A < 255,
                    $"{path} ({control.GetType().Name}) has a see-through BackColor.");

                foreach (Control child in control.Controls)
                {
                    AssertFullyOpaque(child, $"{path} > {child.Name}");
                }
            }

            using var mainForm = new MainForm();
            AssertFullyOpaque(mainForm, nameof(MainForm));

            using var settingsForm = new SettingsForm(new NetMeter.Core.Settings.NetMeterSettings());
            AssertFullyOpaque(settingsForm, nameof(SettingsForm));

            foreach (var control in new Control[]
                     {
                         new Controls.SpeedDialControl(),
                         new Controls.TrafficGraphControl(),
                         new Controls.StatBlock(),
                         new Controls.FlatButton(),
                         new Controls.InterfacePickerControl(),
                     })
            {
                control.Dispose();
                AssertFullyOpaque(control, control.GetType().Name);
            }
        });
    }
}
