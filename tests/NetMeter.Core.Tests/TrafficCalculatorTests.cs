using NetMeter.Core.Models;
using NetMeter.Core.Networking;
using NetMeter.Core.Time;

namespace NetMeter.Core.Tests;

public class TrafficCalculatorTests
{
    private readonly FakeClock _clock = new();
    private readonly TrafficCalculator _calculator;

    public TrafficCalculatorTests()
    {
        // An injected clock is what makes the rate maths testable: two calls in the same
        // millisecond would otherwise divide by zero, and reading the real wall clock
        // makes the expected rate unknowable.
        _calculator = new TrafficCalculator(_clock);
    }

    private static InterfaceReading Reading(
        string id,
        long received,
        long sent,
        bool isUp = true,
        long linkSpeed = 100_000_000) =>
        new()
        {
            Id = id,
            Name = "Wi-Fi",
            Description = "Intel(R) Wi-Fi 6 AX201",
            BytesReceived = received,
            BytesSent = sent,
            IsUp = isUp,
            LinkSpeedBitsPerSecond = linkSpeed,
            Kind = NetworkInterfaceKind.Wireless,
        };

    [Fact]
    public void Seed_then_measure_reports_idle_rather_than_a_huge_burst()
    {
        // A fresh start must not report the adapter's whole lifetime counter as one
        // second of traffic, which would peg the dial on launch.
        _calculator.Seed([Reading("wifi", 123_456_789, 987_654_321)]);

        var measured = _calculator.Measure([Reading("wifi", 123_456_789, 987_654_321)]);

        var single = Assert.Single(measured);
        Assert.Equal(0d, single.Rates.BytesReceivedPerSecond);
        Assert.Equal(0d, single.Rates.BytesSentPerSecond);
    }

    [Fact]
    public void Measure_divides_the_byte_delta_by_the_elapsed_time()
    {
        _calculator.Seed([Reading("wifi", 1_000, 500)]);

        _clock.UtcNow = _clock.UtcNow.AddSeconds(10);

        // 10 seconds later, 10 000 more bytes down and 5 000 up.
        var first = _calculator.Measure([Reading("wifi", 11_000, 5_500)]);

        var single = Assert.Single(first);
        Assert.Equal(1_000d, single.Rates.BytesReceivedPerSecond);
        Assert.Equal(500d, single.Rates.BytesSentPerSecond);
    }

    [Fact]
    public void Measure_computes_the_rate_across_a_fraction_of_a_second()
    {
        _calculator.Seed([Reading("wifi", 0, 0)]);

        _clock.UtcNow = _clock.UtcNow.AddMilliseconds(250);

        // 250 ms of polling with 1 000 bytes transferred is 4 000 bytes/s.
        var measured = _calculator.Measure([Reading("wifi", 1_000, 0)]);

        Assert.Equal(4_000d, Assert.Single(measured).Rates.BytesReceivedPerSecond);
    }

    [Fact]
    public void Measure_reports_idle_when_no_time_has_passed()
    {
        // Two samples in the same instant must not divide by zero or invert the rate.
        _calculator.Seed([Reading("wifi", 1_000, 0)]);

        var measured = _calculator.Measure([Reading("wifi", 9_000, 0)]);

        Assert.Equal(0d, Assert.Single(measured).Rates.BytesReceivedPerSecond);
    }

    [Fact]
    public void Measure_reports_idle_when_the_counter_goes_backwards()
    {
        // The classic trap: a link drop resets the counter, and treating the difference
        // as a negative number would show a phantom multi-terabit download.
        _calculator.Seed([Reading("wifi", 10_000_000, 5_000_000)]);

        _clock.UtcNow = _clock.UtcNow.AddSeconds(1);

        // Same adapter, now counting from zero after a reconnect.
        var measured = _calculator.Measure([Reading("wifi", 10, 5)]);

        var single = Assert.Single(measured);
        Assert.Equal(0d, single.Rates.BytesReceivedPerSecond);
        Assert.Equal(0d, single.Rates.BytesSentPerSecond);
    }

    [Fact]
    public void Measure_handles_an_interface_appearing_between_samples()
    {
        _calculator.Seed([Reading("wifi", 100, 100)]);

        _clock.UtcNow = _clock.UtcNow.AddSeconds(1);

        // A VPN comes up: the new interface has no previous reading, so it must read as
        // idle rather than reporting its lifetime total as one burst.
        var measured = _calculator.Measure(
            [
                Reading("wifi", 200, 200),
                Reading("vpn", 5_000_000, 2_500_000, isUp: true),
            ]);

        Assert.Equal(2, measured.Count);
        Assert.Equal(0d, measured.First(traffic => traffic.Interface.Id == "vpn").Rates.BytesReceivedPerSecond);
        Assert.Equal(100d, measured.First(traffic => traffic.Interface.Id == "wifi").Rates.BytesReceivedPerSecond);
    }

    [Fact]
    public void Measure_handles_an_interface_disappearing()
    {
        _calculator.Seed([Reading("wifi", 100, 100), Reading("vpn", 50, 50)]);

        _clock.UtcNow = _clock.UtcNow.AddSeconds(1);

        // The VPN goes away.
        var measured = _calculator.Measure([Reading("wifi", 300, 300)]);

        Assert.Single(measured);
        Assert.Equal(200d, measured[0].Rates.BytesReceivedPerSecond);
    }

    [Fact]
    public void Reset_forgets_a_saved_reading()
    {
        _calculator.Seed([Reading("wifi", 1_000, 0)]);

        _clock.UtcNow = _clock.UtcNow.AddSeconds(1);
        _calculator.Measure([Reading("wifi", 2_000, 0)]);

        // Forget it entirely: the next sample for this interface reads as new.
        _calculator.Reset("wifi");

        var measured = _calculator.Measure([Reading("wifi", 3_000, 0)]);

        Assert.Equal(0d, Assert.Single(measured).Rates.BytesReceivedPerSecond);
    }

    [Fact]
    public void Reset_without_an_id_clears_every_interface()
    {
        _calculator.Seed([Reading("wifi", 1_000, 0), Reading("vpn", 1_000, 0)]);

        _clock.UtcNow = _clock.UtcNow.AddSeconds(1);
        _calculator.Measure([Reading("wifi", 2_000, 0), Reading("vpn", 2_000, 0)]);

        _calculator.Reset();

        var measured = _calculator.Measure([Reading("wifi", 9_000, 0), Reading("vpn", 9_000, 0)]);

        Assert.All(measured, traffic => Assert.Equal(0d, traffic.Rates.BytesReceivedPerSecond));
    }

    [Fact]
    public void Link_utilisation_is_a_fraction_of_the_reported_link_speed()
    {
        // 100 Mbps link, 1.25 MB/s in each direction = 20 Mbps total = 20% utilisation.
        _calculator.Seed([Reading("wifi", 0, 0)]);

        _clock.UtcNow = _clock.UtcNow.AddSeconds(1);

        var measured = _calculator.Measure([Reading("wifi", 1_250_000, 1_250_000)]);

        Assert.Equal(0.20d, Assert.Single(measured).LinkUtilisation, precision: 6);
    }

    [Fact]
    public void Link_utilisation_is_zero_without_a_reported_speed()
    {
        _calculator.Seed([Reading("wifi", 0, 0, linkSpeed: 0)]);

        _clock.UtcNow = _clock.UtcNow.AddSeconds(1);

        var measured = _calculator.Measure([Reading("wifi", 5_000_000, 5_000_000, linkSpeed: 0)]);

        Assert.Equal(0d, Assert.Single(measured).LinkUtilisation);
    }

    [Fact]
    public void Link_utilisation_is_clamped_when_the_link_speed_is_understated()
    {
        // Some drivers report a nominal link speed below what the connection actually
        // carries, so the gauge must not overflow.
        _calculator.Seed([Reading("wifi", 0, 0, linkSpeed: 1_000)]);

        _clock.UtcNow = _clock.UtcNow.AddSeconds(1);

        var measured = _calculator.Measure([Reading("wifi", 100_000_000, 100_000_000)]);

        Assert.Equal(1d, Assert.Single(measured).LinkUtilisation);
    }

    [Fact]
    public void Constructor_rejects_a_null_reading_collection()
    {
        Assert.Throws<ArgumentNullException>(() => _calculator.Measure(null!));
        Assert.Throws<ArgumentNullException>(() => _calculator.Seed(null!));
    }

    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 10, 15, 12, 0, 0, TimeSpan.Zero);
    }
}
