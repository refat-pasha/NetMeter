using NetMeter.Core.History;
using NetMeter.Core.Models;
using NetMeter.Core.Networking;
using NetMeter.Core.Settings;
using NetMeter.Core.Time;

namespace NetMeter.Core.Monitoring;

/// <summary>
/// Samples the network on a timer, computes live speeds, records history and watches quotas.
/// </summary>
/// <remarks>
/// The monitor owns a background loop and never touches UI types, so it can be unit tested
/// and reused by any host.
/// </remarks>
public sealed class TrafficMonitor : IAsyncDisposable
{
    private static readonly TimeSpan BucketDuration = TimeSpan.FromMinutes(1);

    private readonly INetworkInterfaceProbe _probe;
    private readonly TrafficCalculator _calculator;
    private readonly ISettingsStore _settingsStore;
    private readonly ITrafficHistoryStore _historyStore;
    private readonly IClock _clock;
    private readonly TimeZoneInfo _timeZone;

    private readonly SemaphoreSlim _pollGate = new(1, 1);
    private readonly object _stateLock = new();
    private readonly object _latestLock = new();
    private readonly object _bucketLock = new();
    private readonly Dictionary<string, InterfaceTraffic> _latest = new(StringComparer.OrdinalIgnoreCase);

    // A minute bucket is accumulated in memory and flushed to the store once it closes,
    // which is one write a minute per scope rather than one per second.
    private readonly Dictionary<string, BucketBuilder> _openBuckets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string Scope, QuotaPeriod Period, DateTimeOffset PeriodStart), long> _quotaNotified = new();

    private CancellationTokenSource? _loopCancellation;
    private Task? _loopTask;
    private DateTimeOffset _lastPrunedUtc;
    private bool _disposed;

    public TrafficMonitor(
        INetworkInterfaceProbe probe,
        ISettingsStore settingsStore,
        ITrafficHistoryStore historyStore,
        IClock? clock = null,
        NetMeterSettings? settings = null,
        TimeZoneInfo? timeZone = null)
    {
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _historyStore = historyStore ?? throw new ArgumentNullException(nameof(historyStore));
        _clock = clock ?? SystemClock.Instance;
        // Quota periods are the user's calendar day and month: a "daily" allowance that
        // ran 06:00 to 06:00 in UTC+6 quietly moved the evening's downloads into the
        // previous quota day. Injectable so tests are not tied to the machine's zone.
        _timeZone = timeZone ?? TimeZoneInfo.Local;
        _calculator = new TrafficCalculator(_clock);

        Settings = settings ?? settingsStore.Load();
        Settings.Normalize();
    }

    /// <summary>The settings currently in force. Replaced by <see cref="UpdateSettingsAsync"/>.</summary>
    /// <remarks>
    /// A caller that already holds a settings object should pass it to the constructor
    /// rather than let the monitor load a second copy. Two copies means two sources of
    /// truth: a change made through one is invisible to the other, and whichever is stale
    /// is the one that gets written back to disk on the way out.
    /// </remarks>
    public NetMeterSettings Settings { get; private set; }

    /// <summary>Whether the sampling loop is running.</summary>
    public bool IsRunning
    {
        get
        {
            lock (_stateLock)
            {
                return _loopTask is not null;
            }
        }
    }

    /// <summary>Raised after each sample completes.</summary>
    public event EventHandler<TrafficTick>? Sampled;

    /// <summary>Raised when a daily or monthly download allowance is passed.</summary>
    public event EventHandler<QuotaAlert>? QuotaExceeded;

    /// <summary>Raised when part of a sample fails, so the UI can surface it without crashing.</summary>
    public event EventHandler<MonitorFault>? Faulted;

    /// <summary>
    /// Seeds the baseline, prunes old history and starts the sampling loop.
    /// </summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (IsRunning)
        {
            return;
        }

        try
        {
            await _historyStore.InitializeAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            // A broken history store should not stop the user from seeing their speed.
            RaiseFault("Initialize history", failure);
        }

        await PruneAsync(cancellationToken).ConfigureAwait(false);

        // Seed the counter baseline so the very first sample reads as idle rather than
        // reporting the adapter's whole lifetime traffic as one enormous burst. A failure
        // here (a network stack that is not yet up) must not stop the monitor starting.
        try
        {
            _calculator.Seed(_probe.ReadDistinct());
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            RaiseFault("Seed baseline", failure);
        }

        // Take one reading immediately so the window is never blank on launch.
        await SampleOnceAsync(cancellationToken).ConfigureAwait(false);

        var loopCancellation = new CancellationTokenSource();

        lock (_stateLock)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(TrafficMonitor));
            }

            if (_loopTask is not null)
            {
                // Started concurrently; nothing to do.
                return;
            }

            _loopCancellation = loopCancellation;
            _loopTask = Task.Run(() => RunAsync(loopCancellation.Token), CancellationToken.None);
        }
    }

    /// <summary>Stops the sampling loop. Safe to call when not running.</summary>
    public async Task StopAsync()
    {
        CancellationTokenSource? cancellation;

        lock (_stateLock)
        {
            cancellation = _loopCancellation;
            _loopCancellation = null;
        }

        if (cancellation is not null)
        {
            try
            {
                await cancellation.CancelAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                // Already released between the lock and here.
            }
        }

        Task? inFlight;
        lock (_stateLock)
        {
            inFlight = _loopTask;
            _loopTask = null;
        }

        if (inFlight is not null)
        {
            try
            {
                await inFlight.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected on shutdown.
            }
            catch (Exception failure)
            {
                // A faulted loop must not turn the shutdown path into a crash; it is
                // reported like every other monitor fault and the stop continues.
                RaiseFault("Sampling loop", failure);
            }
        }

        cancellation?.Dispose();

        // Flush whatever the current minute holds so the last few seconds are not lost.
        await FlushBucketsAsync(CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Takes a single reading right away instead of waiting for the next tick.</summary>
    public async Task SampleOnceAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _pollGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await SampleInnardsAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _pollGate.Release();
        }
    }

    /// <summary>Returns the latest per-interface readings, online ones first.</summary>
    public IReadOnlyList<InterfaceTraffic> GetLatest()
    {
        List<InterfaceTraffic> snapshot;

        lock (_latestLock)
        {
            snapshot = _latest.Values.ToList();
        }

        return snapshot
            .Where(IsRealTraffic)
            .OrderByDescending(static traffic => traffic.Interface.IsUp)
            .ThenByDescending(static traffic => traffic.Interface.Kind == NetworkInterfaceKind.Ethernet)
            .ThenByDescending(static traffic => traffic.Interface.Kind == NetworkInterfaceKind.Wireless)
            .ThenBy(static traffic => traffic.Interface.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Returns the latest reading for one interface, or null if it is not present.</summary>
    public InterfaceTraffic? GetLatest(string interfaceId)
    {
        lock (_latestLock)
        {
            return _latest.TryGetValue(interfaceId, out var traffic) ? traffic : null;
        }
    }

    /// <summary>Returns the adapters the machine has, deduplicated to one per physical card.</summary>
    public IReadOnlyList<InterfaceReading> GetKnownInterfaces() => _probe.ReadDistinct();

    /// <summary>
    /// Applies new settings and persists them. A changed poll interval restarts the loop.
    /// </summary>
    public async Task UpdateSettingsAsync(NetMeterSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        settings.Normalize();

        var previousInterval = Settings.PollIntervalMs;

        try
        {
            _settingsStore.Save(settings);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            RaiseFault("Save settings", failure);
            return;
        }

        var previousScope = Settings.MonitoredInterfaceIds;
        Settings = settings;

        if (IsRunning && (previousInterval != settings.PollIntervalMs
            || !previousScope.OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                .SequenceEqual(settings.MonitoredInterfaceIds.OrderBy(id => id, StringComparer.OrdinalIgnoreCase))))
        {
            await RestartLoopAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Records accumulated traffic into the history store immediately.</summary>
    public async Task FlushAsync(CancellationToken cancellationToken = default) =>
        await FlushBucketsAsync(cancellationToken).ConfigureAwait(false);

    private async Task RestartLoopAsync(CancellationToken cancellationToken)
    {
        await StopAsync().ConfigureAwait(false);
        await StartAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var delay = TimeSpan.FromMilliseconds(Settings.PollIntervalMs);

                try
                {
                    await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                try
                {
                    await SampleOnceAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception failure)
                {
                    // One bad tick must not kill the loop silently: a subscriber that
                    // throws (or an edge the defensive catches miss) would otherwise
                    // leave the app frozen on its last reading with no sign of life.
                    // The delay above paces the retry, so this cannot spin.
                    RaiseFault("Sample", failure);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected at shutdown.
        }
    }

    private async Task SampleInnardsAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<InterfaceTraffic> measured;
        try
        {
            var readings = await Task.Run(() => _probe.ReadDistinct(), cancellationToken).ConfigureAwait(false);
            measured = _calculator.Measure(readings);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            RaiseFault("Read network", failure);
            return;
        }

        // Written on the sampling thread and read from the UI thread (the tray text, the
        // picker), so the dictionary is guarded: a resize during a read can otherwise miss
        // an entry or throw.
        lock (_latestLock)
        {
            foreach (var traffic in measured)
            {
                _latest[traffic.Interface.Id] = traffic;
            }
        }

        var selected = ResolveSelectedScope(measured);
        var completedAt = _clock.UtcNow;

        Record(selected, measured, completedAt);

        // Retention is enforced while the app runs, not only at launch: a machine that
        // stays up for weeks would otherwise grow the history table forever.
        MaybePrune(completedAt);

        Sampled?.Invoke(this, new TrafficTick(
            completedAt,
            selected.ScopeId,
            selected.ScopeName,
            selected.Rates,
            measured));

        await CheckQuotaAsync(selected.ScopeId, completedAt, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Filters out the adapters that report counters but carry no real internet traffic.
    /// </summary>
    /// <remarks>
    /// WAN Miniport, tunnel, loopback and debug adapters all count bytes on paper but never
    /// move a byte of your actual traffic. Left in, they clutter the picker with a dozen
    /// "Local Area Connection" entries that are always idle.
    /// </remarks>
    private static bool IsRealTraffic(InterfaceTraffic traffic)
    {
        var reading = traffic.Interface;

        if (reading.Kind is NetworkInterfaceKind.Loopback
            or NetworkInterfaceKind.Tunnel
            or NetworkInterfaceKind.Ppp)
        {
            return false;
        }

        return !reading.Name.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase)
            && !reading.Name.Contains("Loopback", StringComparison.OrdinalIgnoreCase)
            && !reading.Name.Contains("Tunnel", StringComparison.OrdinalIgnoreCase)
            && !reading.Name.Contains("Debug", StringComparison.OrdinalIgnoreCase)
            && !reading.Name.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
            && !reading.Description.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase)
            && !reading.Description.Contains("Loopback", StringComparison.OrdinalIgnoreCase)
            && !reading.Description.Contains("Tunnel", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Works out what the window should be showing: the remembered interface if it is
    /// still present, otherwise the aggregate of every monitored interface.
    /// </summary>
    private (string ScopeId, string ScopeName, TrafficRates Rates) ResolveSelectedScope(
        IReadOnlyList<InterfaceTraffic> measured)
    {
        var wanted = Settings.SelectedInterfaceId;

        if (!string.IsNullOrEmpty(wanted))
        {
            var match = measured.FirstOrDefault(traffic =>
                string.Equals(traffic.Interface.Id, wanted, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
            {
                return (match.Interface.Id, match.Interface.DisplayName, match.Rates);
            }
        }

        var monitoredIds = Settings.MonitoredInterfaceIds
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var included = monitoredIds.Count > 0
            ? measured.Where(traffic => monitoredIds.Contains(traffic.Interface.Id)).ToList()
            : measured.Where(IsRealTraffic).ToList();

        // With nothing online there is nothing to average, so report idle rather than
        // dividing by zero.
        if (included.Count == 0)
        {
            return (TrafficSnapshot.TotalScopeId, TrafficSnapshot.TotalScopeName, TrafficRates.Idle);
        }

        var received = included.Sum(static traffic => traffic.Rates.BytesReceivedPerSecond);
        var sent = included.Sum(static traffic => traffic.Rates.BytesSentPerSecond);

        var name = included.Count == 1
            ? included[0].Interface.DisplayName
            : TrafficSnapshot.TotalScopeName;

        return (TrafficSnapshot.TotalScopeId, name, new TrafficRates(received, sent));
    }

    private void Record(
        (string ScopeId, string ScopeName, TrafficRates Rates) selected,
        IReadOnlyList<InterfaceTraffic> measured,
        DateTimeOffset occurredAtUtc)
    {
        RecordScope(selected.ScopeId, selected.Rates, occurredAtUtc);

        // Per-interface history is kept too, so switching the picker still has a graph.
        foreach (var traffic in measured)
        {
            if (string.Equals(traffic.Interface.Id, selected.ScopeId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            RecordScope(traffic.Interface.Id, traffic.Rates, occurredAtUtc);
        }
    }

    private void RecordScope(string scopeId, TrafficRates rates, DateTimeOffset now)
    {
        var minute = new DateTimeOffset(
            now.UtcDateTime.Ticks - (now.UtcDateTime.Ticks % BucketDuration.Ticks),
            TimeSpan.Zero);

        BucketBuilder builder;

        lock (_bucketLock)
        {
            _openBuckets.TryGetValue(scopeId, out var current);

            if (current is not null && minute <= current.MinuteUtc)
            {
                builder = current;
            }
            else
            {
                // The closed bucket leaves the dictionary here, before the flush is
                // fired. The flush used to remove it itself from a thread-pool
                // continuation, which ran after the replacement below was stored and so
                // deleted the live builder instead — silently losing the new minute's
                // opening samples on every rollover.
                if (current is not null)
                {
                    _openBuckets.Remove(scopeId);
                    _ = FlushBucketAsync(scopeId, current, CancellationToken.None);
                }

                // The new bucket inherits the previous sample time, so the interval
                // that straddles the minute boundary is credited with its real length
                // rather than a flat second — with a ten-second poll that flat second
                // otherwise threw away nine of every sixty.
                builder = new BucketBuilder(minute, current?.LastSampleUtc);
                _openBuckets[scopeId] = builder;
            }
        }

        builder.Add(now, rates);
    }

    private async Task FlushBucketsAsync(CancellationToken cancellationToken)
    {
        List<(string ScopeId, BucketBuilder Builder)> open;

        lock (_bucketLock)
        {
            open = _openBuckets.Select(static pair => (pair.Key, pair.Value)).ToList();
        }

        // A snapshot, not an eviction. The builders keep accumulating for their minute
        // and a later write replaces the snapshot, which is what makes flushing safe
        // while the loop runs: evicting here would make the next sample start the same
        // minute over from zero, and the replacing write would then erase the part of
        // the minute already stored — the exact loss this flush exists to prevent.
        foreach (var (scopeId, builder) in open)
        {
            await FlushBucketAsync(scopeId, builder, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task FlushBucketAsync(string scopeId, BucketBuilder builder, CancellationToken cancellationToken)
    {
        try
        {
            await _historyStore.UpsertBucketAsync(scopeId, builder.Build(), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            RaiseFault("Record history", failure);
        }
    }

    private async Task CheckQuotaAsync(string scopeId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!Settings.NotifyOnQuotaExceeded)
        {
            return;
        }

        await CheckPeriodAsync(scopeId, QuotaPeriod.Daily, Settings.DailyQuotaBytes, StartOfDay(now), now, cancellationToken)
            .ConfigureAwait(false);

        await CheckPeriodAsync(scopeId, QuotaPeriod.Monthly, Settings.MonthlyQuotaBytes, StartOfMonth(now), now, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task CheckPeriodAsync(
        string scopeId,
        QuotaPeriod period,
        long quotaBytes,
        DateTimeOffset periodStart,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (quotaBytes <= 0)
        {
            return;
        }

        // One notification per period, not one per second after the line is crossed.
        var key = (scopeId, period, periodStart);
        if (_quotaNotified.ContainsKey(key))
        {
            return;
        }

        // Keys from earlier periods of the same scope are dropped as the clock moves on:
        // an always-on tray app must not accumulate one entry per scope per day forever,
        // and scope ids churn as adapters and VPNs come and go.
        foreach (var stale in _quotaNotified.Keys
            .Where(existing => existing.Scope == scopeId
                && existing.Period == period
                && existing.PeriodStart < periodStart)
            .ToList())
        {
            _quotaNotified.Remove(stale);
        }

        long received;
        try
        {
            var totals = await _historyStore
                .GetTotalsAsync(scopeId, periodStart, now, cancellationToken)
                .ConfigureAwait(false);

            received = totals.BytesReceived;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            RaiseFault("Read quota total", failure);
            return;
        }

        if (received < quotaBytes)
        {
            return;
        }

        _quotaNotified[key] = received;

        QuotaExceeded?.Invoke(this, new QuotaAlert(period, periodStart, received, quotaBytes));
    }

    private async Task PruneAsync(CancellationToken cancellationToken)
    {
        _lastPrunedUtc = _clock.UtcNow;

        await PruneToAsync(_clock.UtcNow, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Re-prunes roughly hourly while the loop runs, so a machine that stays up for weeks
    /// still honours its retention window instead of growing the history forever.
    /// </summary>
    private void MaybePrune(DateTimeOffset now)
    {
        if (now - _lastPrunedUtc < TimeSpan.FromHours(1))
        {
            return;
        }

        _lastPrunedUtc = now;

        _ = PruneToAsync(now, CancellationToken.None);
    }

    private async Task PruneToAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var cutoff = now.AddDays(-Settings.HistoryRetentionDays);

        try
        {
            await _historyStore.PruneAsync(cutoff, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            RaiseFault("Prune history", failure);
        }
    }

    private void RaiseFault(string operation, Exception failure) =>
        Faulted?.Invoke(this, new MonitorFault(operation, failure));

    /// <summary>Midnight-to-midnight in the user's zone, expressed as a UTC instant.</summary>
    private DateTimeOffset StartOfDay(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTimeToUtc(TimeZoneInfo.ConvertTime(value, _timeZone).Date, _timeZone);

    /// <summary>The first of the month in the user's zone, expressed as a UTC instant.</summary>
    private DateTimeOffset StartOfMonth(DateTimeOffset value)
    {
        var local = TimeZoneInfo.ConvertTime(value, _timeZone);

        return TimeZoneInfo.ConvertTimeToUtc(new DateTime(local.Year, local.Month, 1), _timeZone);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        await StopAsync().ConfigureAwait(false);

        _pollGate.Dispose();

        lock (_latestLock)
        {
            _latest.Clear();
        }

        _openBuckets.Clear();
        _quotaNotified.Clear();

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Accumulates samples for one interface for one minute, then builds the bucket.
    /// </summary>
    private sealed class BucketBuilder
    {
        private readonly object _gate = new();

        private double _receivedBytes;
        private double _sentBytes;
        private double _receivedSum;
        private double _sentSum;
        private int _samples;
        private double _maxReceivedBps;
        private double _maxSentBps;
        private DateTimeOffset? _lastSampleUtc;

        public BucketBuilder(DateTimeOffset minuteUtc, DateTimeOffset? previousSampleUtc = null)
        {
            MinuteUtc = minuteUtc;
            _lastSampleUtc = previousSampleUtc;
        }

        public DateTimeOffset MinuteUtc { get; }

        /// <summary>
        /// When the previous sample landed, carried across a minute rollover so the
        /// boundary interval is credited with its real length rather than a flat second.
        /// </summary>
        public DateTimeOffset? LastSampleUtc
        {
            get
            {
                lock (_gate)
                {
                    return _lastSampleUtc;
                }
            }
        }

        public void Add(DateTimeOffset now, TrafficRates rates)
        {
            lock (_gate)
            {
                // Bytes for this sample are rate × the time since the previous one. The
                // first sample of a bucket has no predecessor to measure against, so it
                // is counted as a single interval to avoid losing the whole second.
                var seconds = _lastSampleUtc is null
                    ? 1d
                    : (now - _lastSampleUtc.Value).TotalSeconds;

                // A clock pulled backwards between samples must not produce negative
                // traffic or a divide-by-zero later.
                if (seconds < 0)
                {
                    seconds = 1d;
                }

                _receivedBytes += rates.BytesReceivedPerSecond * seconds;
                _sentBytes += rates.BytesSentPerSecond * seconds;
                _receivedSum += rates.BytesReceivedPerSecond;
                _sentSum += rates.BytesSentPerSecond;
                _maxReceivedBps = Math.Max(_maxReceivedBps, rates.BytesReceivedPerSecond);
                _maxSentBps = Math.Max(_maxSentBps, rates.BytesSentPerSecond);
                _samples += 1;
                _lastSampleUtc = now;
            }
        }

        public TrafficBucket Build()
        {
            // Locked like Add: a snapshot flush can build while the sampling thread adds,
            // and the accumulators must not be read mid-update.
            lock (_gate)
            {
                return new TrafficBucket(
                    MinuteUtc,
                    (long)Math.Round(_receivedBytes),
                    (long)Math.Round(_sentBytes),
                    _maxReceivedBps,
                    _maxSentBps,
                    _samples == 0 ? 0d : _receivedSum / _samples,
                    _samples == 0 ? 0d : _sentSum / _samples);
            }
        }
    }
}
