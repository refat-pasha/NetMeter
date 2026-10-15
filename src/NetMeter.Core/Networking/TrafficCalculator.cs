using NetMeter.Core.Models;
using NetMeter.Core.Time;

namespace NetMeter.Core.Networking;

/// <summary>
/// Turns monotonic interface counters into per-second speeds.
/// </summary>
/// <remarks>
/// Speed is a difference between two readings, so the calculator has to hold the previous
/// one. The subtle case is a counter reset: when a link drops and comes back, or when
/// Windows rolls a counter over, the new reading is *smaller* than the old one. Treating
/// that as a negative byte count would show a huge phantom download burst, so it is read
/// as zero traffic for that interval instead.
/// </remarks>
public sealed class TrafficCalculator
{
    private readonly IClock _clock;

    private readonly Dictionary<string, (long Received, long Sent, DateTimeOffset At)> _previous = new(StringComparer.OrdinalIgnoreCase);

    public TrafficCalculator(IClock? clock = null)
    {
        _clock = clock ?? SystemClock.Instance;
    }

    /// <summary>
    /// Seeds the baseline. Called once at startup so the first sample reads as idle
    /// rather than reporting the adapter's whole lifetime counter as one burst.
    /// </summary>
    public void Seed(IEnumerable<InterfaceReading> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);

        var now = _clock.UtcNow;

        foreach (var reading in readings)
        {
            Remember(reading, now);
        }
    }

    /// <summary>
    /// Computes the rates for each interface since the last call.
    /// </summary>
    /// <remarks>
    /// An interface with no previous reading reports idle: a freshly discovered adapter
    /// would otherwise report its whole lifetime counter as one enormous burst.
    /// </remarks>
    public IReadOnlyList<InterfaceTraffic> Measure(IEnumerable<InterfaceReading> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);

        var now = _clock.UtcNow;
        var results = new List<InterfaceTraffic>();

        foreach (var reading in readings)
        {
            var rates = TrafficRates.Idle;

            if (_previous.TryGetValue(reading.Id, out var previous))
            {
                rates = Compute(previous, reading, now);
            }

            Remember(reading, now);

            results.Add(new InterfaceTraffic
            {
                Interface = reading,
                Rates = rates,
            });
        }

        return results;
    }

    private static TrafficRates Compute(
        (long Received, long Sent, DateTimeOffset At) previous,
        InterfaceReading reading,
        DateTimeOffset now)
    {
        var elapsed = (now - previous.At).TotalSeconds;

        // Two readings in the same tick, a clock adjustment, or a poll that lands early
        // all give zero or negative elapsed time, which must not divide by zero or
        // produce an inverted rate.
        if (elapsed <= 0)
        {
            return TrafficRates.Idle;
        }

        var receivedDelta = reading.BytesReceived - previous.Received;
        var sentDelta = reading.BytesSent - previous.Sent;

        // Counter reset or rollover: clamp to zero rather than reporting a spike.
        if (receivedDelta < 0)
        {
            receivedDelta = 0;
        }

        if (sentDelta < 0)
        {
            sentDelta = 0;
        }

        return new TrafficRates(receivedDelta / elapsed, sentDelta / elapsed);
    }

    private void Remember(InterfaceReading reading, DateTimeOffset now) =>
        _previous[reading.Id] = (reading.BytesReceived, reading.BytesSent, now);

    /// <summary>
    /// Forgets a saved reading, so the next sample for that interface is treated as new.
    /// </summary>
    public void Reset(string? interfaceId = null)
    {
        if (interfaceId is null)
        {
            _previous.Clear();
            return;
        }

        _previous.Remove(interfaceId);
    }
}
