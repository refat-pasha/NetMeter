namespace NetMeter.Core.Formatting;

/// <summary>
/// Formats how long ago something happened, for "updated 3m ago" style labels.
/// </summary>
public static class RelativeTimeFormatter
{
    /// <summary>
    /// Describes the gap between <paramref name="then"/> and <paramref name="now"/>.
    /// </summary>
    /// <remarks>
    /// The future reads as "just now" rather than throwing: clocks can drift, and a
    /// negative age would surface a confusing "-5s ago" in the UI.
    /// </remarks>
    public static string From(DateTimeOffset then, DateTimeOffset now)
    {
        var age = now - then;

        if (age < TimeSpan.Zero)
        {
            return "just now";
        }

        if (age < TimeSpan.FromSeconds(60))
        {
            return $"{age.Seconds}s ago";
        }

        if (age < TimeSpan.FromHours(1))
        {
            return $"{age.Minutes}m ago";
        }

        if (age < TimeSpan.FromDays(1))
        {
            return $"{age.Hours}h ago";
        }

        return $"{age.Days}d ago";
    }

    /// <summary>Convenience overload measured against the current moment.</summary>
    public static string From(DateTimeOffset then) => From(then, DateTimeOffset.UtcNow);
}
