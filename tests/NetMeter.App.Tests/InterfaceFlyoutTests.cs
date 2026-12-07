using System.Reflection;
using NetMeter.App.Controls;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Models;

namespace NetMeter.App.Tests;

/// <summary>
/// The connection dropdown: where it opens, what it offers, and what choosing or
/// dismissing it does.
/// </summary>
/// <remarks>
/// The list this pins used to be a hidden native combo box stretched to 220 px inside
/// the 56 px card, so Windows dropped its unthemeable list wherever that rectangle
/// ended — over the gauges, unshaped, unshadowed. The flyout now owns its own window:
/// these tests hold it to the anchor, the app chrome, and the picker's event contract.
/// </remarks>
[Collection(UiCollection.Name)]
public class InterfaceFlyoutTests
{
    private static InterfaceReading Adapter(string id, string name) => new()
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

    private static void Click(Control target) =>
        typeof(Control)
            .GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(target, [EventArgs.Empty]);

    private static void Press(Control target, Keys key) =>
        typeof(Control)
            .GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(target, [new KeyEventArgs(key)]);

    private static void Pump(int rounds = 8)
    {
        for (var round = 0; round < rounds; round++)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
    }

    /// <summary>A shown form carrying a fed picker, so screen coordinates mean something.</summary>
    private static Form ShownPicker(
        IReadOnlyList<InterfaceReading> adapters,
        string? selectedId,
        out InterfacePickerControl picker)
    {
        // A screen that certainly exists: the one the origin sits on.
        var screen = Screen.FromPoint(Point.Empty);

        var form = new Form
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(screen.WorkingArea.Left + 100, screen.WorkingArea.Top + 100),
            ClientSize = new Size(460, 200),
        };

        picker = new InterfacePickerControl { Location = new Point(20, 20) };

        form.Controls.Add(picker);
        form.Show();
        form.PerformLayout();

        picker.SetInterfaces(adapters, selectedId);
        picker.PerformLayout();

        return form;
    }

    [Fact]
    public void A_single_adapter_is_a_statement_not_a_menu()
    {
        StaRunner.Run(() =>
        {
            using var form = ShownPicker(
                [Adapter("eth0", "Ethernet")],
                "eth0",
                out var picker);

            // One card is what the machine has; the dropdown exists to choose between
            // cards, so with one there is nothing to pick and the card must not
            // pretend otherwise — no hand cursor, and no one-row list on click.
            Assert.False(picker.CanPick);
            Assert.Equal(Cursors.Default, picker.Cursor);

            Click(picker);
            Pump();

            Assert.Null(picker.ActiveDropdown);
        });
    }

    [Fact]
    public void An_empty_adapter_list_never_reports_a_selection_change()
    {
        StaRunner.Run(() =>
        {
            using var form = ShownPicker([], "wifi0", out var picker);

            var selections = new List<string>();
            picker.SelectionChanged += (_, id) => selections.Add(id);

            // The shape that used to kill the app: an empty list with a remembered
            // selection reported a change on every refresh, and each report re-rendered
            // the picker, which reported again, until the stack ran out during
            // startup. An empty list has nothing to select, so it says nothing.
            picker.SetInterfaces([], "wifi0");
            picker.SetInterfaces([], "wifi0");
            picker.SetInterfaces([], "wifi0");

            Assert.Empty(selections);
            Assert.Null(picker.SelectedInterfaceId);

            // The list coming back still reports the recovery exactly once.
            picker.SetInterfaces([Adapter("wifi0", "Wi-Fi")], "wifi0");

            var recovery = Assert.Single(selections);
            Assert.Equal("wifi0", recovery);
            Assert.Equal("wifi0", picker.SelectedInterfaceId);
        });
    }

    [Fact]
    public void The_list_drops_directly_below_the_trigger()
    {
        StaRunner.Run(() =>
        {
            using var form = ShownPicker(
                [Adapter("eth0", "Ethernet"), Adapter("wifi0", "Wi-Fi")],
                "wifi0",
                out var picker);

            Click(picker);
            Pump();

            var flyout = picker.ActiveDropdown;

            Assert.NotNull(flyout);
            Assert.True(flyout.Visible, "The flyout never became visible.");

            var trigger = picker.RectangleToScreen(picker.ClientRectangle);

            // The list opens under the card it belongs to, not wherever a stretched
            // native combo happened to make Windows put it.
            Assert.Equal(trigger.Bottom + Theme.Px(2), flyout.DesktopBounds.Top);
            Assert.Equal(trigger.Left, flyout.DesktopBounds.Left);
            Assert.Equal(picker.Width, flyout.Width);

            // Two adapters plus the aggregate entry, one row each.
            Assert.Equal(3 * flyout.RowHeight, flyout.Height);

            // The same shadow the dialogs wear, read back from the window class.
            Assert.True(
                (NativeMethods.GetClassStyle(flyout.Handle) & DialogChrome.DropShadowClassStyle) != 0,
                "The flyout was created without the drop shadow class style.");
        });
    }

    [Fact]
    public void Choosing_a_connection_reports_it_and_closes_the_list()
    {
        StaRunner.Run(() =>
        {
            using var form = ShownPicker(
                [Adapter("eth0", "Ethernet"), Adapter("wifi0", "Wi-Fi")],
                "eth0",
                out var picker);

            var selections = new List<string>();
            picker.SelectionChanged += (_, id) => selections.Add(id);

            Click(picker);
            Pump();

            var flyout = picker.ActiveDropdown;

            Assert.NotNull(flyout);

            // Choices run: All connections, Ethernet, Wi-Fi. Picking Wi-Fi selects it.
            flyout.Pick(2);
            Pump();

            var selection = Assert.Single(selections);
            Assert.Equal("wifi0", selection);
            Assert.Equal("wifi0", picker.SelectedInterfaceId);
            Assert.Null(picker.ActiveDropdown);
        });
    }

    [Fact]
    public void The_aggregate_choice_is_offered_only_with_more_than_one_adapter()
    {
        StaRunner.Run(() =>
        {
            using var form = ShownPicker(
                [Adapter("eth0", "Ethernet")],
                "eth0",
                out var picker);

            var single = Assert.Single(picker.Choices);
            Assert.Equal("eth0", single.Id);

            picker.SetInterfaces(
                [Adapter("eth0", "Ethernet"), Adapter("wifi0", "Wi-Fi")],
                "eth0");

            Assert.Equal(3, picker.Choices.Count);
            Assert.Equal(TrafficSnapshot.TotalScopeId, picker.Choices[0].Id);
            Assert.Equal("All connections", picker.Choices[0].Name);
        });
    }

    [Fact]
    public void Escape_dismisses_without_reporting_a_change()
    {
        StaRunner.Run(() =>
        {
            using var form = ShownPicker(
                [Adapter("eth0", "Ethernet"), Adapter("wifi0", "Wi-Fi")],
                "wifi0",
                out var picker);

            var selections = new List<string>();
            picker.SelectionChanged += (_, id) => selections.Add(id);

            Click(picker);
            Pump();

            var flyout = picker.ActiveDropdown;

            Assert.NotNull(flyout);

            Press(flyout, Keys.Escape);
            Pump();

            Assert.Empty(selections);
            Assert.Equal("wifi0", picker.SelectedInterfaceId);
            Assert.Null(picker.ActiveDropdown);
        });
    }

    [Fact]
    public void Closing_the_list_returns_the_keyboard_to_the_card()
    {
        StaRunner.Run(() =>
        {
            using var form = ShownPicker(
                [Adapter("eth0", "Ethernet"), Adapter("wifi0", "Wi-Fi")],
                "eth0",
                out var picker);

            Click(picker);
            Pump();

            var flyout = picker.ActiveDropdown;

            Assert.NotNull(flyout);
            Assert.True(flyout.Focused, "The flyout did not take the keyboard focus.");

            flyout.Pick(1);
            Pump();

            Assert.True(picker.Focused, "The card did not get the keyboard focus back.");
        });
    }
}
