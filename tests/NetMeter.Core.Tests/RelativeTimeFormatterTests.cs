using NetMeter.Core.Formatting;

namespace NetMeter.Core.Tests;

public class RelativeTimeFormatterTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 15, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-5, "just now")]
    [InlineData(0, "0s ago")]
    [InlineData(30, "30s ago")]
    [InlineData(59, "59s ago")]
    [InlineData(60, "1m ago")]
    [InlineData(90, "1m ago")]
    [InlineData(3599, "59m ago")]
    [InlineData(3600, "1h ago")]
    [InlineData(7200, "2h ago")]
    [InlineData(86_399, "23h ago")]
    [InlineData(86_400, "1d ago")]
    [InlineData(172_800, "2d ago")]
    public void From_describes_the_elapsed_time_using_coarse_units(int seconds, string expected)
    {
        Assert.Equal(expected, RelativeTimeFormatter.From(Now.AddSeconds(-seconds), Now));
    }

    [Fact]
    public void From_treats_a_future_timestamp_as_now()
    {
        // A drifting NTP clock or a snapshot taken on another machine can be "in the future";
        // showing "-5s ago" would look like a rendering bug.
        Assert.Equal("just now", RelativeTimeFormatter.From(Now.AddMinutes(5), Now));
    }
}
