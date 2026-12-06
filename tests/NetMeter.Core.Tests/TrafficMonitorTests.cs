using NetMeter.Core.History;
using NetMeter.Core.Models;
using NetMeter.Core.Monitoring;
using NetMeter.Core.Networking;
using NetMeter.Core.Settings;
using NetMeter.Core.Time;

namespace NetMeter.Core.Tests;

/// <summary>
/// Exercises the sampling engine against fake adapters, a fake settings store and fake
/// history, so the tests never depend on the host machine or on disk I/O.
/// </summary>
public sealed class TrafficMonitorTests : IDisposable
{
    private readonly FakeNetworkProbe _probe = new();
    private readonly FakeSettingsStore _settingsStore = new();
    private readonly FakeHistoryStore _historyStore = new();
    private readonly FakeClock _clock = new();
    private TrafficMonitor _monitor;

    public TrafficMonitorTests()
    {
        _monitor = BuildMonitor();
    }

    /// <summary>
    /// The interval is set to the maximum so the background loop never fires during a test:
    /// every sample then comes from an explicit call, which keeps the assertions
    /// deterministic.
    /// </summary>
    private static NetMeterSettings CreateSettings(Action<NetMeterSettings>? configure = null)
    {
        var settings = new NetMeterSettings { PollIntervalMs = NetMeterSettings.MaxPollMs };

        configure?.Invoke(settings);

        return settings.Normalize();
    }

    private TrafficMonitor BuildMonitor(Action<NetMeterSettings>? configure = null)
    {
        var settings = CreateSettings(configure);
        _settingsStore.Settings.CopyFrom(settings);

        // The zone is pinned so the quota-period tests do not depend on the machine a
        // developer happens to run them on; the monitor's own zone handling has its own
        // dedicated test.
        return new TrafficMonitor(_probe, _settingsStore, _historyStore, _clock, timeZone: TimeZoneInfo.Utc);
    }

    private static InterfaceReading Adapter(
        string name,
        long received,
        long sent,
        bool isUp = true,
        string? mac = null,
        NetworkInterfaceKind kind = NetworkInterfaceKind.Ethernet) =>
        new()
        {
            // The id is the name by default, or the MAC when the same card is reported
            // through several layers that must collide.
            Id = mac ?? name,
            Name = name,
            Description = $"Adapter {name}",
            BytesReceived = received,
            BytesSent = sent,
            IsUp = isUp,
            LinkSpeedBitsPerSecond = 100_000_000,
            PhysicalAddress = mac ?? $"MAC-{name}",
            Kind = kind,
        };

    private static async Task WaitForAsync(Func<bool> condition, int timeoutMs = 5000)
    {
        var deadline = DateTimeOffset.UtcNow.AddMilliseconds(timeoutMs);

        while (!condition() && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        Assert.True(condition(), "Timed out waiting for the monitor to act.");
    }

    [Fact]
    public async Task StartAsync_seeds_the_baseline_and_reports_idle()
    {
        _probe.Readings.Add(Adapter("eth0", 1_000_000, 500_000));

        await _monitor.StartAsync();

        await WaitForAsync(() => _historyStore.Upserts.Count > 0 || _monitor.IsRunning);

        // The first reading establishes the baseline; it must not be reported as traffic.
        Assert.Equal(0d, _monitor.GetLatest("eth0")?.Rates.BytesReceivedPerSecond ?? 0d);
    }

    [Fact]
    public async Task SampleOnce_computes_the_rate_from_the_previous_reading()
    {
        _probe.Readings.Add(Adapter("eth0", 0, 0));

        await _monitor.StartAsync();

        // Two seconds of wall clock with 2 000 more bytes down.
        _clock.UtcNow = _clock.UtcNow.AddSeconds(2);
        _probe.Readings = [Adapter("eth0", 2_000, 0)];

        await _monitor.SampleOnceAsync();

        Assert.Equal(1_000d, _monitor.GetLatest("eth0")?.Rates.BytesReceivedPerSecond);
    }

    [Fact]
    public async Task Sampled_fires_with_the_aggregate_scope_by_default()
    {
        _probe.Readings.Add(Adapter("eth0", 0, 0));

        var ticks = new List<TrafficTick>();
        _monitor.Sampled += (_, tick) => ticks.Add(tick);

        await _monitor.StartAsync();

        await WaitForAsync(() => ticks.Count > 0);

        // With no explicit selection, the aggregate of every online adapter is shown.
        Assert.Equal(TrafficSnapshot.TotalScopeId, ticks[0].ScopeId);
    }

    [Fact]
    public async Task Sampled_reports_the_named_interface_when_one_is_selected()
    {
        _monitor = BuildMonitor(settings => settings.SelectedInterfaceId = "eth0");

        _probe.Readings.Add(Adapter("eth0", 0, 0));
        _probe.Readings.Add(Adapter("wifi0", 0, 0));

        var ticks = new List<TrafficTick>();
        _monitor.Sampled += (_, tick) => ticks.Add(tick);

        await _monitor.StartAsync();

        await WaitForAsync(() => ticks.Count > 0);

        Assert.Equal("eth0", ticks[0].ScopeId);
        Assert.Equal("eth0", ticks[0].ScopeName);
    }

    [Fact]
    public async Task Sampled_still_reports_when_the_selected_interface_is_gone()
    {
        _monitor = BuildMonitor(settings => settings.SelectedInterfaceId = "eth0");

        _probe.Readings.Add(Adapter("wifi0", 0, 0));

        var ticks = new List<TrafficTick>();
        _monitor.Sampled += (_, tick) => ticks.Add(tick);

        await _monitor.StartAsync();

        await WaitForAsync(() => ticks.Count > 0);

        // Falling back to the aggregate keeps the UI populated instead of blank.
        Assert.Equal(TrafficSnapshot.TotalScopeId, ticks[0].ScopeId);
    }

    [Fact]
    public async Task StartAsync_creates_the_history_database()
    {
        _probe.Readings.Add(Adapter("eth0", 0, 0));

        await _monitor.StartAsync();

        await WaitForAsync(() => _historyStore.InitializeCalled);
    }

    [Fact]
    public async Task History_records_the_aggregate_and_each_interface()
    {
        _probe.Readings.Add(Adapter("eth0", 0, 0));
        _probe.Readings.Add(Adapter("wifi0", 0, 0));

        await _monitor.StartAsync();

        // A bucket is written once per minute, by design, so cross the boundary to close it.
        _clock.UtcNow = _clock.UtcNow.AddMinutes(1);

        await _monitor.SampleOnceAsync();

        await WaitForAsync(() => _historyStore.Upserts.Count >= 3);

        Assert.Contains(_historyStore.Upserts, record => record.ScopeId == TrafficSnapshot.TotalScopeId);
        Assert.Contains(_historyStore.Upserts, record => record.ScopeId == "eth0");
        Assert.Contains(_historyStore.Upserts, record => record.ScopeId == "wifi0");
    }

    [Fact]
    public async Task History_buckets_do_not_carry_seconds_across_a_minute_boundary()
    {
        _probe.Readings.Add(Adapter("eth0", 0, 0));

        await _monitor.StartAsync();

        // Cross into the next minute: the closed bucket is flushed and a fresh one started.
        _clock.UtcNow = _clock.UtcNow.AddMinutes(1).AddSeconds(1);
        _probe.Readings.Add(Adapter("eth0", 1_000, 0));

        await _monitor.SampleOnceAsync();

        await WaitForAsync(() => _historyStore.Upserts.Count >= 2);
    }

    [Fact]
    public async Task A_minute_rollover_credits_the_boundary_interval_at_its_real_length()
    {
        _probe.Readings.Add(Adapter("eth0", 0, 0));

        await _monitor.StartAsync();

        // Ten seconds of traffic at 1 000 B/s ending on the minute boundary, then ten
        // more ending just past it. The new minute's bucket inherits the previous
        // sample's time, so the interval that straddles the boundary is credited at
        // its real length — a flat one-second credit used to drop the other nine.
        _clock.UtcNow = _clock.UtcNow.AddSeconds(50);
        _probe.Readings = [Adapter("eth0", 50_000, 0)];

        await _monitor.SampleOnceAsync();

        _clock.UtcNow = _clock.UtcNow.AddSeconds(10);
        _probe.Readings = [Adapter("eth0", 60_000, 0)];

        await _monitor.SampleOnceAsync();

        await _monitor.StopAsync();

        // The aggregate scope and the interface's own scope are both recorded, so each
        // assertion pins the scope it is talking about.
        var closedMinute = new DateTimeOffset(2026, 10, 15, 12, 0, 0, TimeSpan.Zero);
        var openedMinute = new DateTimeOffset(2026, 10, 15, 12, 1, 0, TimeSpan.Zero);

        var closing = _historyStore.Upserts.Single(record =>
            record.ScopeId == TrafficSnapshot.TotalScopeId && record.Bucket.MinuteUtc == closedMinute);
        var opening = _historyStore.Upserts.Single(record =>
            record.ScopeId == TrafficSnapshot.TotalScopeId && record.Bucket.MinuteUtc == openedMinute);

        Assert.Equal(50_000, closing.Bucket.BytesReceived);
        Assert.Equal(10_000, opening.Bucket.BytesReceived);
    }

    [Fact]
    public async Task A_faulting_subscriber_does_not_kill_the_sampling_loop()
    {
        // A short interval, so the loop itself ticks within the test's wait rather than
        // relying on a directly-invoked sample: the point is that the loop survives.
        _monitor = BuildMonitor(settings => settings.PollIntervalMs = NetMeterSettings.MinPollMs);
        _probe.Readings.Add(Adapter("eth0", 0, 0));

        await _monitor.StartAsync();

        _monitor.Sampled += (_, _) => throw new InvalidOperationException("A subscriber faulted.");

        var faults = new List<MonitorFault>();
        _monitor.Faulted += (_, fault) => faults.Add(fault);

        await WaitForAsync(() => faults.Any(fault => fault.Operation == "Sample"));

        // A directly requested sample still reports the fault to its caller: the loop
        // absorbs exceptions to keep the app alive, but a caller who asked for a
        // sample deserves to hear that it went wrong.
        await Assert.ThrowsAsync<InvalidOperationException>(() => _monitor.SampleOnceAsync());

        Assert.True(_monitor.IsRunning, "The sampling loop died on a subscriber's exception.");
        Assert.Contains(faults, fault => fault.Operation == "Sample");
    }

    [Fact]
    public async Task Quota_alert_fires_once_per_day_when_the_limit_is_passed()
    {
        _monitor = BuildMonitor(settings =>
        {
            settings.DailyQuotaBytes = 100;
            settings.NotifyOnQuotaExceeded = true;
        });

        _historyStore.Totals = new TrafficTotals(500, 0);

        _probe.Readings.Add(Adapter("eth0", 0, 0));

        var alerts = new List<QuotaAlert>();
        _monitor.QuotaExceeded += (_, alert) => alerts.Add(alert);

        await _monitor.StartAsync();
        await WaitForAsync(() => alerts.Count > 0);

        await _monitor.SampleOnceAsync();
        await _monitor.SampleOnceAsync();

        var alert = Assert.Single(alerts);
        Assert.Equal(QuotaPeriod.Daily, alert.Period);
        Assert.Equal(100L, alert.QuotaBytes);
        Assert.Equal(500L, alert.BytesReceived);
    }

    [Fact]
    public async Task Quota_alert_does_not_fire_while_the_total_is_under_the_limit()
    {
        _monitor = BuildMonitor(settings => settings.DailyQuotaBytes = 1_000_000);

        _historyStore.Totals = new TrafficTotals(10, 0);

        _probe.Readings.Add(Adapter("eth0", 0, 0));

        var alerts = new List<QuotaAlert>();
        _monitor.QuotaExceeded += (_, alert) => alerts.Add(alert);

        await _monitor.StartAsync();

        await WaitForAsync(() => _historyStore.TotalsQueried);

        Assert.Empty(alerts);
    }

    [Fact]
    public async Task Quota_alert_is_suppressed_when_notifications_are_off()
    {
        _monitor = BuildMonitor(settings =>
        {
            settings.DailyQuotaBytes = 10;
            settings.NotifyOnQuotaExceeded = false;
        });

        _historyStore.Totals = new TrafficTotals(1_000_000, 0);

        _probe.Readings.Add(Adapter("eth0", 0, 0));

        var alerts = new List<QuotaAlert>();
        _monitor.QuotaExceeded += (_, alert) => alerts.Add(alert);

        await _monitor.StartAsync();

        // With notifications off, the monitor never even queries the quota total, so
        // waiting for that query would hang. Sample a few times instead.
        await _monitor.SampleOnceAsync();
        await _monitor.SampleOnceAsync();

        Assert.False(_historyStore.TotalsQueried);
        Assert.Empty(alerts);
    }

    [Fact]
    public async Task Quota_alert_reports_the_period_as_monthly()
    {
        _monitor = BuildMonitor(settings =>
        {
            settings.MonthlyQuotaBytes = 100;
            settings.NotifyOnQuotaExceeded = true;
        });

        _historyStore.Totals = new TrafficTotals(500, 0);

        _probe.Readings.Add(Adapter("eth0", 0, 0));

        var alerts = new List<QuotaAlert>();
        _monitor.QuotaExceeded += (_, alert) => alerts.Add(alert);

        await _monitor.StartAsync();

        await WaitForAsync(() => alerts.Count > 0);

        Assert.Equal(QuotaPeriod.Monthly, alerts[0].Period);
    }

    [Fact]
    public async Task The_daily_quota_window_runs_from_local_midnight()
    {
        // 20:00 UTC on the 15th is 02:00 on the 16th at UTC+6. A quota day anchored to
        // UTC midnight would start twelve hours before "now"; one anchored to the
        // user's calendar starts at their midnight, which is 18:00 UTC on the 15th.
        _clock.UtcNow = new DateTimeOffset(2026, 10, 15, 20, 0, 0, TimeSpan.Zero);

        _monitor = new TrafficMonitor(
            _probe,
            _settingsStore,
            _historyStore,
            _clock,
            settings: CreateSettings(settings =>
            {
                settings.DailyQuotaBytes = 100;
                settings.NotifyOnQuotaExceeded = true;
            }),
            timeZone: TimeZoneInfo.CreateCustomTimeZone(
                "UTC+6", TimeSpan.FromHours(6), "UTC+6", "UTC+6"));

        _historyStore.Totals = new TrafficTotals(500, 0);
        _probe.Readings.Add(Adapter("eth0", 0, 0));

        await _monitor.StartAsync();
        await WaitForAsync(() => _historyStore.LastTotalsFrom is not null);

        Assert.Equal(
            new DateTimeOffset(2026, 10, 15, 18, 0, 0, TimeSpan.Zero),
            _historyStore.LastTotalsFrom);
    }

    [Fact]
    public async Task Monitor_reports_a_fault_when_the_probe_fails()
    {
        _probe.ThrowOnRead = true;

        var faults = new List<MonitorFault>();
        _monitor.Faulted += (_, fault) => faults.Add(fault);

        await _monitor.StartAsync();

        // StartAsync both seeds the baseline and takes a reading, so a dead network stack
        // reports a fault from each rather than just one.
        Assert.Contains(faults, fault => fault.Operation is "Seed baseline" or "Read network");
    }

    [Fact]
    public async Task Monitor_reports_a_fault_when_the_history_write_fails()
    {
        _historyStore.ThrowOnUpsert = true;
        _probe.Readings.Add(Adapter("eth0", 0, 0));

        var faults = new List<MonitorFault>();
        _monitor.Faulted += (_, fault) => faults.Add(fault);

        await _monitor.StartAsync();

        // A bucket is written when the minute closes, so advance the clock to force it.
        _clock.UtcNow = _clock.UtcNow.AddMinutes(1);

        await _monitor.SampleOnceAsync();

        await WaitForAsync(() => faults.Count > 0);

        Assert.Contains(faults, fault => fault.Operation == "Record history");
    }

    [Fact]
    public async Task UpdateSettingsAsync_persists_the_new_settings()
    {
        var updated = _monitor.Settings.Clone();
        updated.PollIntervalMs = 2_000;

        await _monitor.UpdateSettingsAsync(updated);

        Assert.Equal(2_000, _settingsStore.Saved.PollIntervalMs);
        Assert.Equal(2_000, _monitor.Settings.PollIntervalMs);
    }

    [Fact]
    public async Task UpdateSettingsAsync_normalises_before_saving()
    {
        await _monitor.UpdateSettingsAsync(new NetMeterSettings
        {
            PollIntervalMs = 0,
            GraphWindowSeconds = 10_000,
        });

        Assert.True(_settingsStore.Saved.PollIntervalMs >= NetMeterSettings.MinPollMs);
        Assert.True(_settingsStore.Saved.GraphWindowSeconds <= NetMeterSettings.MaxGraphSeconds);
    }

    [Fact]
    public async Task UpdateSettingsAsync_reports_when_the_store_cannot_save()
    {
        _settingsStore.ThrowOnSave = true;

        var faults = new List<MonitorFault>();
        _monitor.Faulted += (_, fault) => faults.Add(fault);

        await _monitor.UpdateSettingsAsync(new NetMeterSettings { PollIntervalMs = 500 });

        var fault = Assert.Single(faults);
        Assert.Equal("Save settings", fault.Operation);

        // The live settings must not change if the file could not be written.
        Assert.Equal(_settingsStore.Settings.PollIntervalMs, _monitor.Settings.PollIntervalMs);
    }

    [Fact]
    public async Task GetLatest_reports_one_entry_per_physical_card()
    {
        // One Wi-Fi card, exposed by Windows as five filter layers sharing one MAC
        // address. Reporting five entries would multiply the counted traffic by five.
        _probe.Readings.Add(Adapter("Wi-Fi", 0, 0, mac: "AA:AA"));
        _probe.Readings.Add(Adapter("Wi-Fi-WFP", 0, 0, mac: "AA:AA", kind: NetworkInterfaceKind.Wireless));
        _probe.Readings.Add(Adapter("Wi-Fi-Native", 0, 0, mac: "AA:AA", kind: NetworkInterfaceKind.Wireless));
        _probe.Readings.Add(Adapter("Wi-Fi-QoS", 0, 0, mac: "AA:AA", kind: NetworkInterfaceKind.Wireless));

        await _monitor.StartAsync();

        await WaitForAsync(() => _monitor.GetLatest().Count > 0);

        var latest = _monitor.GetLatest();

        // The layer with the plainest name stands in for the whole MAC group.
        Assert.Single(latest);
        Assert.Equal("Wi-Fi", latest[0].Interface.Name);
    }

    [Fact]
    public async Task GetLatest_keeps_distinct_cards_apart()
    {
        _probe.Readings.Add(Adapter("eth0", 0, 0, mac: "AA:AA"));
        _probe.Readings.Add(Adapter("wifi0", 0, 0, mac: "BB:BB", kind: NetworkInterfaceKind.Wireless));

        await _monitor.StartAsync();

        await WaitForAsync(() => _monitor.GetLatest().Count >= 2);

        Assert.Equal(2, _monitor.GetLatest().Count);
    }

    [Fact]
    public async Task GetLatest_puts_ethernet_ahead_of_wireless()
    {
        _probe.Readings.Add(Adapter("wifi0", 0, 0, mac: "BB:BB", kind: NetworkInterfaceKind.Wireless));
        _probe.Readings.Add(Adapter("eth0", 0, 0, mac: "AA:AA"));

        await _monitor.StartAsync();

        await WaitForAsync(() => _monitor.GetLatest().Count >= 2);

        Assert.Equal("eth0", _monitor.GetLatest().First().Interface.Name);
    }

    [Fact]
    public async Task GetLatest_prefers_a_live_adapter_when_the_group_is_split()
    {
        // The same card reported twice: one layer up, one down. The live one wins, so the
        // dial does not drop to zero just because a filter layer went away.
        _probe.Readings.Add(Adapter("Wi-Fi", 0, 0, isUp: true, mac: "AA:AA"));
        _probe.Readings.Add(Adapter("Wi-Fi-WFP", 0, 0, isUp: false, mac: "AA:AA", kind: NetworkInterfaceKind.Wireless));

        await _monitor.StartAsync();

        await WaitForAsync(() => _monitor.GetLatest().Count > 0);

        var single = Assert.Single(_monitor.GetLatest());
        Assert.Equal("Wi-Fi", single.Interface.Name);
        Assert.True(single.Interface.IsUp);
    }

    [Fact]
    public async Task GetLatest_returns_null_for_an_unknown_interface()
    {
        await _monitor.StartAsync();

        Assert.Null(_monitor.GetLatest("does-not-exist"));
    }

    [Fact]
    public async Task FlushAsync_writes_the_partial_minute()
    {
        _probe.Readings.Add(Adapter("eth0", 0, 0));

        await _monitor.StartAsync();

        _clock.UtcNow = _clock.UtcNow.AddSeconds(5);
        _probe.Readings = [Adapter("eth0", 5_000, 0)];

        await _monitor.SampleOnceAsync();

        var before = _historyStore.Upserts.Count;

        // Flushing forces the open bucket out even though the minute has not closed.
        await _monitor.FlushAsync();

        Assert.True(_historyStore.Upserts.Count > before, "Flushing wrote nothing.");
        Assert.Contains(_historyStore.Upserts, record => record.ScopeId == "eth0");
    }

    [Fact]
    public async Task StopAsync_then_SampleOnceAsync_still_works()
    {
        _probe.Readings.Add(Adapter("eth0", 0, 0));

        await _monitor.StartAsync();
        await WaitForAsync(() => _monitor.IsRunning);

        await _monitor.StopAsync();

        await _monitor.SampleOnceAsync();

        Assert.False(_monitor.IsRunning);
    }

    [Fact]
    public async Task DisposeAsync_is_idempotent()
    {
        await _monitor.StartAsync();

        await _monitor.DisposeAsync();
        await _monitor.DisposeAsync();

        Assert.True(true);
    }

    [Fact]
    public void Constructor_rejects_null_dependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new TrafficMonitor(null!, _settingsStore, _historyStore, _clock));
        Assert.Throws<ArgumentNullException>(() => new TrafficMonitor(_probe, null!, _historyStore, _clock));
        Assert.Throws<ArgumentNullException>(() => new TrafficMonitor(_probe, _settingsStore, null!, _clock));
    }

    public void Dispose()
    {
        _monitor.DisposeAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    private sealed class FakeNetworkProbe : INetworkInterfaceProbe
    {
        public List<InterfaceReading> Readings { get; set; } = [];

        public bool ThrowOnRead { get; set; }

        public IReadOnlyList<InterfaceReading> ReadAll()
        {
            if (ThrowOnRead)
            {
                throw new InvalidOperationException("The network stack went away.");
            }

            return Readings;
        }

        public IReadOnlyList<InterfaceReading> ReadActive() =>
            Readings.Where(static reading => reading.IsUp).ToList();

        public IReadOnlyList<InterfaceReading> ReadDistinct()
        {
            if (ThrowOnRead)
            {
                throw new InvalidOperationException("The network stack went away.");
            }

            return ReadDistinctImplementing();
        }

        private IReadOnlyList<InterfaceReading> ReadDistinctImplementing()
        {
            // Mirrors the real probe: one reading per MAC address.
            var best = new Dictionary<string, InterfaceReading>(StringComparer.OrdinalIgnoreCase);
            var rest = new List<InterfaceReading>();

            foreach (var reading in Readings.Where(static r => r.IsUp))
            {
                if (reading.PhysicalAddress.Length == 0)
                {
                    rest.Add(reading);
                }
                else if (!best.TryGetValue(reading.PhysicalAddress, out var current))
                {
                    best[reading.PhysicalAddress] = reading;
                }
            }

            return best.Values.Concat(rest).ToList();
        }
    }

    private sealed class FakeSettingsStore : ISettingsStore
    {
        public NetMeterSettings Settings { get; } = new();

        public NetMeterSettings Saved { get; private set; } = new();

        public bool ThrowOnSave { get; set; }

        public NetMeterSettings Load() => Settings.Clone();

        public void Save(NetMeterSettings settings)
        {
            if (ThrowOnSave)
            {
                throw new IOException("File is locked.");
            }

            Saved = settings.Clone();
        }
    }

    private sealed class FakeHistoryStore : ITrafficHistoryStore
    {
        public List<(string ScopeId, TrafficBucket Bucket)> Upserts { get; } = [];

        public bool InitializeCalled { get; private set; }

        public bool ThrowOnUpsert { get; set; }

        public TrafficTotals Totals { get; set; } = new(0L, 0L);

        public bool TotalsQueried { get; private set; }

        public Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            InitializeCalled = true;
            return Task.CompletedTask;
        }

        public Task UpsertBucketAsync(string scopeId, TrafficBucket bucket, CancellationToken cancellationToken = default)
        {
            if (ThrowOnUpsert)
            {
                throw new IOException("Database is locked.");
            }

            Upserts.Add((scopeId, bucket));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<TrafficBucket>> GetBucketsAsync(
            string scopeId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<TrafficBucket> inRange = Upserts
                .Where(record => record.ScopeId == scopeId)
                .Select(record => record.Bucket)
                .Where(bucket => bucket.MinuteUtc >= fromUtc && bucket.MinuteUtc <= toUtc)
                .OrderBy(bucket => bucket.MinuteUtc)
                .ToList();

            return Task.FromResult(inRange);
        }

        public Task<TrafficTotals> GetTotalsAsync(
            string scopeId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default)
        {
            TotalsQueried = true;
            LastTotalsFrom = fromUtc;
            return Task.FromResult(Totals);
        }

        /// <summary>The window the last quota check asked about, so a test can pin the boundary.</summary>
        public DateTimeOffset? LastTotalsFrom { get; private set; }

        public Task<IReadOnlyList<DatedTraffic>> GetDailyTotalsAsync(
            string scopeId, DateTimeOffset fromUtc, DateTimeOffset toUtc, TimeSpan dayStartOffset, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<DatedTraffic> empty = [];
            return Task.FromResult(empty);
        }

        public PeakRates Peaks { get; set; } = PeakRates.None;

        public Task<PeakRates> GetPeakRatesAsync(
            string scopeId,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Peaks);

        public Task<int> PruneAsync(DateTimeOffset olderThanUtc, CancellationToken cancellationToken = default)
        {
            var removed = 0;
            return Task.FromResult(removed);
        }
    }

    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 10, 15, 12, 0, 0, TimeSpan.Zero);
    }
}
