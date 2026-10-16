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

    private readonly SemaphoreSlim _pollGate = new(1, 1);
    private readonly object _stateLock = new();
    private readonly Dictionary<string, InterfaceTraffic> _latest = new(StringComparer.OrdinalIgnoreCase);

    // A minute bucket is accumulated in memory and flushed to the store once it closes,
    // which is one write a minute per scope rather than one per second.
    private readonly Dictionary<string, BucketBuilder> _openBuckets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string Scope, QuotaPeriod Period, DateTimeOffset PeriodStart), long> _quotaNotified = new();

    private CancellationTokenSource? _loopCancellation;
    private Task? _loopTask;
    private bool _disposed;

    public TrafficMonitor(
        INetworkInterfaceProbe probe,
        ISettingsStore settingsStore,
        ITrafficHistoryStore historyStore,
        IClock? clock = null,
        NetMeterSettings? settings = null)
    {
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _historyStore = historyStore ?? throw new ArgumentNullException(nameof(historyStore));
        _clock = clock ?? SystemClock.Instance;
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
    public IReadOnlyList<InterfaceTraffic> GetLatest() =>
        _latest.Values
            .Where(IsRealTraffic)
            .OrderByDescending(static traffic => traffic.Interface.IsUp)
            .ThenByDescending(static traffic => traffic.Interface.Kind == NetworkInterfaceKind.Ethernet)
            .ThenByDescending(static traffic => traffic.Interface.Kind == NetworkInterfaceKind.Wireless)
            .ThenBy(static traffic => traffic.Interface.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Returns the latest reading for one interface, or null if it is not present.</summary>
    public InterfaceTraffic? GetLatest(string interfaceId) =>
        _latest.TryGetValue(interfaceId, out var traffic) ? traffic : null;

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

                await SampleOnceAsync(cancellationToken).ConfigureAwait(false);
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

        foreach (var traffic in measured)
        {
            _latest[traffic.Interface.Id] = traffic;
        }

        var selected = ResolveSelectedScope(measured);
        var completedAt = _clock.UtcNow;

        Record(selected, measured, completedAt);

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

        if (!_openBuckets.TryGetValue(scopeId, out var builder))
        {
            builder = new BucketBuilder(minute);
            _openBuckets[scopeId] = builder;
        }

        // A gap in sampling long enough to cross a minute boundary is closed out and a new
        // bucket started, so a bucket never spans an hour of traffic.
        if (minute > builder.MinuteUtc)
        {
            _ = FlushBucketAsync(scopeId, builder, CancellationToken.None);
            builder = new BucketBuilder(minute);
            _openBuckets[scopeId] = builder;
        }

        builder.Add(now, rates);
    }

    private async Task FlushBucketsAsync(CancellationToken cancellationToken)
    {
        foreach (var (scopeId, builder) in _openBuckets.ToList())
        {
            await FlushBucketAsync(scopeId, builder, cancellationToken).ConfigureAwait(false);
        }

        _openBuckets.Clear();
    }

    private async Task FlushBucketAsync(string scopeId, BucketBuilder builder, CancellationToken cancellationToken)
    {
        try
        {
            await _historyStore.UpsertBucketAsync(scopeId, builder.Build(), cancellationToken).ConfigureAwait(false);
            _openBuckets.Remove(scopeId);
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
        var cutoff = _clock.UtcNow.AddDays(-Settings.HistoryRetentionDays);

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

    private static DateTimeOffset StartOfDay(DateTimeOffset value) =>
        new(value.UtcDateTime.Date, TimeSpan.Zero);

    private static DateTimeOffset StartOfMonth(DateTimeOffset value) =>
        new DateTimeOffset(new DateTime(value.UtcDateTime.Year, value.UtcDateTime.Month, 1), TimeSpan.Zero);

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
        _latest.Clear();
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

        public BucketBuilder(DateTimeOffset minuteUtc)
        {
            MinuteUtc = minuteUtc;
        }

        public DateTimeOffset MinuteUtc { get; }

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

        public TrafficBucket Build() => new(
            MinuteUtc,
            (long)Math.Round(_receivedBytes),
            (long)Math.Round(_sentBytes),
            _maxReceivedBps,
            _maxSentBps,
            _samples == 0 ? 0d : _receivedSum / _samples,
            _samples == 0 ? 0d : _sentSum / _samples);
    }
}
