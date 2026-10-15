namespace NetMeter.Core.Time;

/// <summary>The source of "now", so time-dependent code stays testable.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

/// <summary><see cref="IClock"/> backed by the system clock.</summary>
public sealed class SystemClock : IClock
{
    public static readonly SystemClock Instance = new();

    private SystemClock()
    {
    }

    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
