using NetMeter.Core.Settings;

namespace NetMeter.Core.Tests;

public class NetMeterSettingsTests
{
    [Fact]
    public void Defaults_are_sane()
    {
        var settings = new NetMeterSettings();

        Assert.Equal(NetMeterSettings.DefaultPollMs, settings.PollIntervalMs);
        Assert.Equal(NetMeterSettings.DefaultGraphSeconds, settings.GraphWindowSeconds);
        Assert.True(settings.NotifyOnQuotaExceeded);
        Assert.Equal(90, settings.HistoryRetentionDays);
        Assert.Empty(settings.MonitoredInterfaceIds);
        Assert.Null(settings.SelectedInterfaceId);
    }

    [Fact]
    public void Normalize_clamps_the_poll_interval()
    {
        Assert.Equal(
            NetMeterSettings.MinPollMs,
            new NetMeterSettings { PollIntervalMs = 1 }.Normalize().PollIntervalMs);

        Assert.Equal(
            NetMeterSettings.MaxPollMs,
            new NetMeterSettings { PollIntervalMs = 99_999 }.Normalize().PollIntervalMs);
    }

    [Fact]
    public void Normalize_clamps_the_graph_window()
    {
        Assert.Equal(
            NetMeterSettings.MinGraphSeconds,
            new NetMeterSettings { GraphWindowSeconds = 0 }.Normalize().GraphWindowSeconds);

        Assert.Equal(
            NetMeterSettings.MaxGraphSeconds,
            new NetMeterSettings { GraphWindowSeconds = 10_000 }.Normalize().GraphWindowSeconds);
    }

    [Fact]
    public void Normalize_clamps_the_quotas()
    {
        var settings = new NetMeterSettings
        {
            DailyQuotaBytes = -5,
            MonthlyQuotaBytes = long.MaxValue,
        };

        settings.Normalize();

        Assert.Equal(0, settings.DailyQuotaBytes);
        Assert.Equal(NetMeterSettings.MaxQuotaBytes, settings.MonthlyQuotaBytes);
    }

    [Fact]
    public void Normalize_keeps_a_quota_of_zero_meaning_off()
    {
        var settings = new NetMeterSettings { DailyQuotaBytes = 0 };

        settings.Normalize();

        Assert.Equal(0, settings.DailyQuotaBytes);
    }

    [Fact]
    public void Normalize_drops_blank_interface_ids()
    {
        var settings = new NetMeterSettings { MonitoredInterfaceIds = ["", "  ", null!] };

        settings.Normalize();

        Assert.Empty(settings.MonitoredInterfaceIds);
    }

    [Fact]
    public void Normalize_de_duplicates_interface_ids_case_insensitively()
    {
        var settings = new NetMeterSettings { MonitoredInterfaceIds = ["abc", "ABC", " abc "] };

        settings.Normalize();

        Assert.Single(settings.MonitoredInterfaceIds);
        Assert.Equal("abc", settings.MonitoredInterfaceIds[0]);
    }

    [Fact]
    public void Normalize_clears_a_blank_selection_to_null()
    {
        var settings = new NetMeterSettings { SelectedInterfaceId = "   " };

        settings.Normalize();

        Assert.Null(settings.SelectedInterfaceId);
    }

    [Fact]
    public void Normalize_is_idempotent()
    {
        var settings = new NetMeterSettings
        {
            PollIntervalMs = 0,
            GraphWindowSeconds = 10_000,
            DailyQuotaBytes = -1,
            MonitoredInterfaceIds = ["abc", "ABC"],
        };

        settings.Normalize();
        var once = settings.Clone();
        settings.Normalize();

        Assert.Equal(once.PollIntervalMs, settings.PollIntervalMs);
        Assert.Equal(once.GraphWindowSeconds, settings.GraphWindowSeconds);
        Assert.Equal(once.DailyQuotaBytes, settings.DailyQuotaBytes);
        Assert.Equal(once.MonitoredInterfaceIds, settings.MonitoredInterfaceIds);
    }

    [Fact]
    public void Clone_is_a_deep_copy()
    {
        var original = new NetMeterSettings
        {
            PollIntervalMs = 500,
            MonitoredInterfaceIds = ["abc"],
            DailyQuotaBytes = 1024,
            SelectedInterfaceId = "abc",
        };

        var copy = original.Clone();

        copy.PollIntervalMs = 9_000;
        copy.MonitoredInterfaceIds.Add("def");
        copy.DailyQuotaBytes = 2048;

        Assert.Equal(500, original.PollIntervalMs);
        Assert.Equal(1024, original.DailyQuotaBytes);
        Assert.Equal(["abc"], original.MonitoredInterfaceIds);
    }

    [Fact]
    public void CopyFrom_transfers_every_value()
    {
        var source = new NetMeterSettings
        {
            PollIntervalMs = 750,
            GraphWindowSeconds = 45,
            MonitoredInterfaceIds = ["x"],
            SelectedInterfaceId = "x",
            DailyQuotaBytes = 3,
            MonthlyQuotaBytes = 4,
            NotifyOnQuotaExceeded = false,
            MinimizeToTrayOnClose = false,
            HistoryRetentionDays = 7,
        };

        var target = new NetMeterSettings();
        target.CopyFrom(source);

        Assert.Equal(750, target.PollIntervalMs);
        Assert.Equal(45, target.GraphWindowSeconds);
        Assert.Equal(["x"], target.MonitoredInterfaceIds);
        Assert.Equal("x", target.SelectedInterfaceId);
        Assert.Equal(3L, target.DailyQuotaBytes);
        Assert.Equal(4L, target.MonthlyQuotaBytes);
        Assert.False(target.NotifyOnQuotaExceeded);
        Assert.False(target.MinimizeToTrayOnClose);
        Assert.Equal(7, target.HistoryRetentionDays);
    }
}
