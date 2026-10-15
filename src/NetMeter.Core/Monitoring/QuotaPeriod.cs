namespace NetMeter.Core.Monitoring;

/// <summary>Which period a quota alert applies to.</summary>
public enum QuotaPeriod
{
    /// <summary>Midnight-to-midnight local day.</summary>
    Daily,

    /// <summary>Calendar month.</summary>
    Monthly,
}
