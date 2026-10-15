using NetMeter.App.Forms;
using NetMeter.Core.Settings;

namespace NetMeter.App.Tests;

/// <summary>
/// Covers how the settings dialog reads and writes values.
/// </summary>
/// <remarks>
/// The dialog is the one place where a mistake is invisible until a user notices a setting
/// they changed did nothing — or a setting they never touched has changed anyway. These
/// pin down both directions.
/// </remarks>
[Collection(UiCollection.Name)]
public class SettingsFormTests
{
    [Fact]
    public void Opening_the_dialog_does_not_alter_the_live_settings()
    {
        StaRunner.Run(() =>
        {
            var live = new NetMeterSettings
            {
                PollIntervalMs = 1_000,
                GraphWindowSeconds = 120,
                HistoryRetentionDays = 90,
                SelectedInterfaceId = "wifi0",
                MonitoredInterfaceIds = ["wifi0"],
            };

            using var form = new SettingsForm(live);

            // Reading the dialog must not write through to the caller's instance.
            Assert.Equal(1_000, live.PollIntervalMs);
            Assert.Equal(120, live.GraphWindowSeconds);
            Assert.Equal(90, live.HistoryRetentionDays);
            Assert.Equal("wifi0", live.SelectedInterfaceId);
            Assert.Equal(["wifi0"], live.MonitoredInterfaceIds);
        });
    }

    [Fact]
    public void The_dialog_result_is_a_separate_instance()
    {
        StaRunner.Run(() =>
        {
            var live = new NetMeterSettings();

            using var form = new SettingsForm(live);

            // A clone is what makes Cancel meaningful: disposing the dialog without saving
            // must leave the caller holding exactly what it had.
            Assert.NotSame(live, form.Result);

            form.Result.PollIntervalMs = 4_000;
            form.Result.SelectedInterfaceId = "eth0";

            Assert.NotEqual(4_000, live.PollIntervalMs);
            Assert.NotEqual("eth0", live.SelectedInterfaceId);
        });
    }

    [Fact]
    public void The_result_carries_every_value_the_dialog_edited()
    {
        StaRunner.Run(() =>
        {
            var live = new NetMeterSettings();

            using var form = new SettingsForm(live);

            // Round-trip the values the dialog is responsible for.
            Assert.Equal(live.PollIntervalMs, form.Result.PollIntervalMs);
            Assert.Equal(live.GraphWindowSeconds, form.Result.GraphWindowSeconds);
            Assert.Equal(live.HistoryRetentionDays, form.Result.HistoryRetentionDays);
            Assert.Equal(live.DailyQuotaBytes, form.Result.DailyQuotaBytes);
            Assert.Equal(live.MonthlyQuotaBytes, form.Result.MonthlyQuotaBytes);
            Assert.Equal(live.NotifyOnQuotaExceeded, form.Result.NotifyOnQuotaExceeded);
            Assert.Equal(live.MinimizeToTrayOnClose, form.Result.MinimizeToTrayOnClose);
        });
    }

    [Fact]
    public void Clone_and_copy_from_transfer_every_field()
    {
        // The tray saves by cloning the live settings and copying the edited set over the
        // top. A field missing from either method is silently dropped on save, which is
        // exactly the "I changed it and nothing happened" bug.
        var original = new NetMeterSettings
        {
            PollIntervalMs = 2_500,
            GraphWindowSeconds = 300,
            HistoryRetentionDays = 30,
            DailyQuotaBytes = 5L * 1024 * 1024,
            MonthlyQuotaBytes = 50L * 1024 * 1024,
            NotifyOnQuotaExceeded = false,
            MinimizeToTrayOnClose = false,
            StartWithWindows = false,
            SelectedInterfaceId = "eth0",
            MonitoredInterfaceIds = ["eth0", "wifi0"],
        };

        var clone = original.Clone();
        var target = new NetMeterSettings();
        target.CopyFrom(clone);

        foreach (var property in typeof(NetMeterSettings).GetProperties())
        {
            object? expected;
            object? actual;

            if (property.PropertyType == typeof(List<string>))
            {
                expected = string.Join(",", (List<string>)property.GetValue(original)!);
                actual = string.Join(",", (List<string>)property.GetValue(target)!);
            }
            else
            {
                expected = property.GetValue(original);
                actual = property.GetValue(target);
            }

            Assert.True(
                Equals(expected, actual),
                $"{property.Name} did not survive clone + copy: expected {expected}, got {actual}.");
        }
    }
}