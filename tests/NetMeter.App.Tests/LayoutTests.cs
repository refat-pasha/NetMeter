using NetMeter.App.Infrastructure;
using NetMeter.Core.Settings;

namespace NetMeter.App.Tests;

/// <summary>
/// Checks that both windows are laid out correctly at every display scale.
/// </summary>
/// <remarks>
/// Layout faults do not throw. A form whose fixed geometry was never scaled still builds,
/// still passes a smoke test, and still shows every control — it just looks wrong, which no
/// assertion on "did it construct" will ever notice. These compare realised geometry
/// against the scale that produced it.
/// </remarks>
[Collection(UiCollection.Name)]
public class LayoutTests
{
    [Theory]
    [InlineData(1.00f)]  // 96 DPI
    [InlineData(1.25f)]  // 120 DPI, a 125%-scaled display
    [InlineData(1.50f)]  // 144 DPI, a 150%-scaled display
    [InlineData(2.00f)]  // 192 DPI
    public void Main_form_is_scaled_for_the_display(float scale)
    {
        DisplayScale.At(scale, () =>
        {
            using var form = new Forms.MainForm();

            // Meaningless at scale 1, where Px() is the identity. At 1.25 the window must
            // be 575 x 730, not 460 x 584.
            Assert.Equal(Theme.Px(460), form.ClientSize.Width);
            Assert.Equal(Theme.Px(584), form.ClientSize.Height);
        });
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void Settings_form_is_scaled_for_the_display(float scale)
    {
        DisplayScale.At(scale, () =>
        {
            using var form = new Forms.SettingsForm(new NetMeterSettings());

            Assert.Equal(Theme.Px(440), form.ClientSize.Width);
            Assert.Equal(Theme.Px(402), form.ClientSize.Height);
        });
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void No_control_escapes_its_window_at_any_display_scale(float scale)
    {
        // Scaled geometry is exactly the sort of thing that is right at 100% and quietly
        // wrong at 150%, where a panel sized in unscaled pixels no longer fits.
        DisplayScale.At(scale, () =>
        {
            using var mainForm = new Forms.MainForm();
            using var settingsForm = new Forms.SettingsForm(new NetMeterSettings());

            foreach (var form in new Form[] { mainForm, settingsForm })
            {
                form.CreateControl();
                form.PerformLayout();

                AssertNoControlEscapes(form);
            }
        });
    }

    private static void AssertNoControlEscapes(Form form)
    {
        var area = form.ClientRectangle;
        var path = form.GetType().Name;

        foreach (Control control in AllDescendants(form))
        {
            if (!control.Visible || control is ComboBox)
            {
                continue;
            }

            Assert.True(
                control.Width > 0 && control.Height > 0,
                $"{path} > {control.Name} has no size.");

            // One pixel of slack: a control flush with an edge is correct.
            var withinBounds =
                control.Left >= -1
                && control.Top >= -1
                && control.Right <= area.Right + 1
                && control.Bottom <= area.Bottom + 1;

            Assert.True(
                withinBounds,
                $"{path} > {control.Name} sits at {control.Bounds} outside the client area {area}.");
        }
    }

    private static IEnumerable<Control> AllDescendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;

            foreach (var grandchild in AllDescendants(child))
            {
                yield return grandchild;
            }
        }
    }
}