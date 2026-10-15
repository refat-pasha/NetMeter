namespace NetMeter.Core.Settings;

/// <summary>User-tunable monitor configuration.</summary>
/// <remarks>
/// Persisted as JSON, so keeping the shape simple and adding members (rather than
/// renaming or removing them) keeps older settings files loading cleanly.
/// </remarks>
public sealed class NetMeterSettings
{
    public const int MinPollMs = 250;
    public const int MaxPollMs = 10_000;
    public const int DefaultPollMs = 1_000;

    public const int MinGraphSeconds = 15;
    public const int MaxGraphSeconds = 600;
    public const int DefaultGraphSeconds = 120;

    public const long MinQuotaBytes = 1024 * 1024;
    public const long MaxQuotaBytes = 1024L * 1024 * 1024 * 1024;

    /// <summary>Milliseconds between traffic samples. 1 s gives a smooth live graph.</summary>
    public int PollIntervalMs { get; set; } = DefaultPollMs;

    /// <summary>Seconds of traffic shown on the live graph.</summary>
    public int GraphWindowSeconds { get; set; } = DefaultGraphSeconds;

    /// <summary>
    /// Interfaces to monitor by id. Empty means "every active connection", which is
    /// normally just the one adapter that is online.
    /// </summary>
    public List<string> MonitoredInterfaceIds { get; set; } = [];

    /// <summary>Interface the window last showed, or null for the aggregate view.</summary>
    public string? SelectedInterfaceId { get; set; }

    /// <summary>
    /// Screen position the compact readout was last left at, or null for the default.
    /// </summary>
    /// <remarks>
    /// Persisted because the widget is meant to be always-on: if it reappeared in the
    /// same spot every time it was minimised, dragging it somewhere clear would only last
    /// until the next launch.
    /// </remarks>
    public int? CompactLeft { get; set; }

    /// <summary>Screen position the compact readout was last left at. See <see cref="CompactLeft"/>.</summary>
    public int? CompactTop { get; set; }

    /// <summary>Download allowance for a calendar day. 0 disables the check.</summary>
    public long DailyQuotaBytes { get; set; }

    /// <summary>Download allowance for a calendar month. 0 disables the check.</summary>
    public long MonthlyQuotaBytes { get; set; }

    /// <summary>Show a balloon when a quota is exceeded.</summary>
    public bool NotifyOnQuotaExceeded { get; set; } = true;

    /// <summary>Launch the monitor at Windows sign-in.</summary>
    public bool StartWithWindows { get; set; } = true;

    /// <summary>Closing the window hides the app instead of exiting.</summary>
    public bool MinimizeToTrayOnClose { get; set; } = true;

    /// <summary>Days of traffic history to keep.</summary>
    public int HistoryRetentionDays { get; set; } = 90;

    /// <summary>
    /// Returns a copy with every value forced into legal range.
    /// </summary>
    /// <remarks>
    /// Deserialization hands us whatever is in the file, so a hand-edited (or stale)
    /// settings file must never be able to stop the monitor from starting.
    /// </remarks>
    public NetMeterSettings Normalize()
    {
        PollIntervalMs = Math.Clamp(PollIntervalMs, MinPollMs, MaxPollMs);
        GraphWindowSeconds = Math.Clamp(GraphWindowSeconds, MinGraphSeconds, MaxGraphSeconds);
        HistoryRetentionDays = Math.Clamp(HistoryRetentionDays, 1, 3650);

        DailyQuotaBytes = Math.Clamp(DailyQuotaBytes, 0, MaxQuotaBytes);
        MonthlyQuotaBytes = Math.Clamp(MonthlyQuotaBytes, 0, MaxQuotaBytes);

        MonitoredInterfaceIds = (MonitoredInterfaceIds ?? [])
            .Where(static id => !string.IsNullOrWhiteSpace(id))
            .Select(static id => id.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (string.IsNullOrWhiteSpace(SelectedInterfaceId))
        {
            SelectedInterfaceId = null;
        }

        return this;
    }

    /// <summary>Returns a deep copy, so a caller can edit a snapshot without touching the live settings.</summary>
    public NetMeterSettings Clone() => new()
    {
        PollIntervalMs = PollIntervalMs,
        GraphWindowSeconds = GraphWindowSeconds,
        MonitoredInterfaceIds = [.. MonitoredInterfaceIds],
        SelectedInterfaceId = SelectedInterfaceId,
        CompactLeft = CompactLeft,
        CompactTop = CompactTop,
        DailyQuotaBytes = DailyQuotaBytes,
        MonthlyQuotaBytes = MonthlyQuotaBytes,
        NotifyOnQuotaExceeded = NotifyOnQuotaExceeded,
        StartWithWindows = StartWithWindows,
        MinimizeToTrayOnClose = MinimizeToTrayOnClose,
        HistoryRetentionDays = HistoryRetentionDays,
    };

    /// <summary>
    /// Copies every value from <paramref name="source"/> into this instance, so a monitor
    /// (or a test) can hand over a full set of settings without replacing the reference.
    /// </summary>
    public void CopyFrom(NetMeterSettings source)
    {
        ArgumentNullException.ThrowIfNull(source);

        PollIntervalMs = source.PollIntervalMs;
        GraphWindowSeconds = source.GraphWindowSeconds;
        MonitoredInterfaceIds = [.. source.MonitoredInterfaceIds];
        SelectedInterfaceId = source.SelectedInterfaceId;
        CompactLeft = source.CompactLeft;
        CompactTop = source.CompactTop;
        DailyQuotaBytes = source.DailyQuotaBytes;
        MonthlyQuotaBytes = source.MonthlyQuotaBytes;
        NotifyOnQuotaExceeded = source.NotifyOnQuotaExceeded;
        StartWithWindows = source.StartWithWindows;
        MinimizeToTrayOnClose = source.MinimizeToTrayOnClose;
        HistoryRetentionDays = source.HistoryRetentionDays;
    }
}
