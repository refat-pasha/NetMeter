using NetMeter.Core.Settings;

namespace NetMeter.Core.Tests;

public class JsonSettingsStoreTests : IDisposable
{
    private readonly string _filePath;
    private readonly JsonSettingsStore _store;

    public JsonSettingsStoreTests()
    {
        _filePath = Path.Combine(Path.GetTempPath(), $"netmeter-tests-{Guid.NewGuid():N}.json");
        _store = new JsonSettingsStore(_filePath);
    }

    [Fact]
    public void Load_returns_defaults_when_the_file_is_absent()
    {
        var settings = _store.Load();

        Assert.Equal(NetMeterSettings.DefaultPollMs, settings.PollIntervalMs);
        Assert.Equal(NetMeterSettings.DefaultGraphSeconds, settings.GraphWindowSeconds);
    }

    [Fact]
    public void Load_creates_no_file_of_its_own()
    {
        _ = _store.Load();

        Assert.False(File.Exists(_filePath));
    }

    [Fact]
    public void Load_returns_defaults_for_an_empty_file()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        File.WriteAllText(_filePath, string.Empty);

        var settings = _store.Load();

        Assert.Equal(NetMeterSettings.DefaultPollMs, settings.PollIntervalMs);
    }

    [Fact]
    public void Load_returns_defaults_for_garbage_json()
    {
        // A hand-edited or truncated file must not stop the app from starting.
        File.WriteAllText(_filePath, "{ not json at all");

        var settings = _store.Load();

        Assert.Equal(NetMeterSettings.DefaultPollMs, settings.PollIntervalMs);
    }

    [Fact]
    public void Load_returns_defaults_for_a_json_array()
    {
        File.WriteAllText(_filePath, "[1, 2, 3]");

        var settings = _store.Load();

        Assert.Equal(NetMeterSettings.DefaultPollMs, settings.PollIntervalMs);
    }

    [Fact]
    public void Save_then_Load_round_trips_every_value()
    {
        var original = new NetMeterSettings
        {
            PollIntervalMs = 750,
            GraphWindowSeconds = 45,
            NotifyOnQuotaExceeded = false,
            MinimizeToTrayOnClose = false,
            HistoryRetentionDays = 30,
            SelectedInterfaceId = "eth0",
            DailyQuotaBytes = 100_000,
            MonthlyQuotaBytes = 2_000_000,
            MonitoredInterfaceIds = ["eth0", "wifi0"],
        };

        _store.Save(original);

        var loaded = _store.Load();

        Assert.Equal(750, loaded.PollIntervalMs);
        Assert.Equal(45, loaded.GraphWindowSeconds);
        Assert.False(loaded.NotifyOnQuotaExceeded);
        Assert.False(loaded.MinimizeToTrayOnClose);
        Assert.Equal(30, loaded.HistoryRetentionDays);
        Assert.Equal("eth0", loaded.SelectedInterfaceId);
        Assert.Equal(100_000L, loaded.DailyQuotaBytes);
        Assert.Equal(2_000_000L, loaded.MonthlyQuotaBytes);
        Assert.Equal(["eth0", "wifi0"], loaded.MonitoredInterfaceIds);
    }

    [Fact]
    public void Load_normalises_out_of_range_values()
    {
        File.WriteAllText(
            _filePath,
            """
            { "PollIntervalMs": 1, "GraphWindowSeconds": 99999 }
            """);

        var loaded = _store.Load();

        Assert.True(loaded.PollIntervalMs >= NetMeterSettings.MinPollMs);
        Assert.True(loaded.GraphWindowSeconds <= NetMeterSettings.MaxGraphSeconds);
    }

    [Fact]
    public void Load_ignores_unknown_properties()
    {
        // Forward compatibility: a settings file written by a newer build still loads.
        File.WriteAllText(
            _filePath,
            """
            { "PollIntervalMs": 750, "SomethingNewInV2": true }
            """);

        var loaded = _store.Load();

        Assert.Equal(750, loaded.PollIntervalMs);
    }

    [Fact]
    public void Save_creates_the_containing_folder()
    {
        var nested = Path.Combine(Path.GetTempPath(), $"netmeter-{Guid.NewGuid():N}", "settings.json");

        try
        {
            new JsonSettingsStore(nested).Save(new NetMeterSettings());

            Assert.True(File.Exists(nested));
        }
        finally
        {
            var folder = Path.GetDirectoryName(nested)!;
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void Save_leaves_no_temporary_file_behind()
    {
        _store.Save(new NetMeterSettings());

        Assert.False(File.Exists(_filePath + ".tmp"));
    }

    [Fact]
    public void Save_replaces_the_previous_contents()
    {
        _store.Save(new NetMeterSettings { PollIntervalMs = 250 });
        _store.Save(new NetMeterSettings { PollIntervalMs = 5_000 });

        Assert.Equal(5_000, _store.Load().PollIntervalMs);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_rejects_a_blank_path(string? path)
    {
        // ThrowsAny: ArgumentNullException derives from ArgumentException.
        Assert.ThrowsAny<ArgumentException>(() => new JsonSettingsStore(path!));
    }

    [Fact]
    public void Save_rejects_a_null_settings_argument()
    {
        Assert.Throws<ArgumentNullException>(() => _store.Save(null!));
    }

    public void Dispose()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                File.Delete(_filePath);
            }

            var temporary = _filePath + ".tmp";
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
        catch (IOException)
        {
            // Test cleanup failure must not hide an assertion failure.
        }

        GC.SuppressFinalize(this);
    }
}
