using NetMeter.App.Controls;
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
            Assert.Equal(Theme.Px(446), form.ClientSize.Height);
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
            using var historyForm = new Forms.HistoryForm(
                new HistoryTests.FakeHistoryStore(),
                () => "all",
                static () => new DateTimeOffset(2026, 10, 30, 0, 0, 0, TimeSpan.Zero),
                static () => 90, TimeZoneInfo.Utc);

            foreach (var form in new Form[] { mainForm, settingsForm, historyForm })
            {
                form.CreateControl();
                form.PerformLayout();

                AssertNoControlEscapes(form);
            }
        });
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void The_history_window_is_scaled_for_the_display(float scale)
    {
        DisplayScale.At(scale, () =>
        {
            using var form = new Forms.HistoryForm(
                new HistoryTests.FakeHistoryStore(),
                () => "all",
                static () => new DateTimeOffset(2026, 10, 30, 0, 0, 0, TimeSpan.Zero),
                static () => 90, TimeZoneInfo.Utc);

            form.CreateControl();

            Assert.Equal(Theme.Px(560), form.ClientSize.Width);
            Assert.Equal(Theme.Px(430), form.ClientSize.Height);
        });
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void The_header_buttons_do_not_overlap_each_other(float scale)
    {
        // The history button was added to a header that already held three others, laid out
        // from fixed offsets. Nothing would complain if it landed on top of the gear; the
        // two would just both claim the same click.
        DisplayScale.At(scale, () =>
        {
            using var form = new Forms.MainForm();

            form.CreateControl();
            form.PerformLayout();

            var buttons = new List<Control>();

            foreach (Control child in AllDescendants(form))
            {
                if (child.Name.EndsWith("Button", StringComparison.Ordinal))
                {
                    buttons.Add(child);
                }
            }

            var buttonsInTheHeader = buttons
                .Where(button => button.Parent?.Name == "headerBar")
                .OrderBy(button => button.Left)
                .ToList();

            foreach (var expected in new[] { "historyButton", "settingsButton", "minimizeButton", "closeButton" })
            {
                Assert.Contains(buttonsInTheHeader, button => button.Name == expected);
            }

            // Only siblings are compared. Left and Right are relative to the parent, so a
            // button in the status strip carries no relationship to one in the header bar,
            // and checking them against each other would report collisions that are not
            // there while missing the ones that are.
            foreach (var row in buttons.GroupBy(button => button.Parent?.Name ?? string.Empty))
            {
                var ordered = row.OrderBy(button => button.Left).ToList();

                for (var i = 1; i < ordered.Count; i++)
                {
                    var left = ordered[i - 1];
                    var right = ordered[i];

                    Assert.True(
                        left.Right <= right.Left,
                        $"{left.Name} ends at {left.Right} but {right.Name} starts at {right.Left} in {row.Key}.");
                }
            }
        });
    }

    [Theory]
    [InlineData(1.00f)]
    [InlineData(1.25f)]
    [InlineData(1.50f)]
    [InlineData(2.00f)]
    public void The_summary_cards_are_pitched_by_the_scaled_width(float scale)
    {
        // The cards were positioned as "a scaled base plus an unscaled step per column",
        // which is right for the first card and wrong for the rest: at 125% the step was
        // still 134px against cards 155px wide, so every card after the first sat back on
        // top of its neighbour and, because siblings paint in reverse order, the card
        // underneath swallowed the first letter of the caption beside it.
        DisplayScale.At(scale, () =>
        {
            using var form = new Forms.HistoryForm(
                new HistoryTests.FakeHistoryStore(),
                () => "all",
                static () => new DateTimeOffset(2026, 10, 30, 0, 0, 0, TimeSpan.Zero),
                static () => 90, TimeZoneInfo.Utc);

            form.Show();
            form.PerformLayout();

            var summary = (Panel)form.Controls["summaryBar"]!;

            var cards = summary.Controls
                .OfType<StatBlock>()
                .OrderBy(card => card.Left)
                .ToList();

            Assert.Equal(4, cards.Count);

            for (var i = 1; i < cards.Count; i++)
            {
                var left = cards[i - 1];
                var right = cards[i];

                Assert.True(
                    left.Right <= right.Left,
                    $"{left.Name} ends at {left.Right} but {right.Name} starts at {right.Left} at {scale:P0}.");
            }

            form.Hide();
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