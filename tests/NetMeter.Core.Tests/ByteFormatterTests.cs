using NetMeter.Core.Formatting;

namespace NetMeter.Core.Tests;

public class ByteFormatterTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(2048, "2.0 KB")]
    [InlineData(1048576, "1.0 MB")]
    // 16127327232 bytes is 15.01 GiB, i.e. 15.0 GB at one decimal place.
    [InlineData(16127327232, "15.0 GB")]
    [InlineData(1099511627776, "1.0 TB")]
    [InlineData(2199023255552, "2.0 TB")]
    public void Format_uses_binary_units(double bytes, string expected)
    {
        Assert.Equal(expected, ByteFormatter.Format(bytes));
    }

    [Fact]
    public void Format_steps_up_a_unit_when_rounding_reaches_the_next_one()
    {
        // 1023.95 KB rounds to "1024.0 KB", which is worse than stepping up to 1.0 MB.
        var justUnder = 1024 * 1023.95;
        Assert.Equal("1.0 MB", ByteFormatter.Format(justUnder));

        // A value that only rounds to 1023.9 KB stays put.
        Assert.Equal("1023.9 KB", ByteFormatter.Format(1024 * 1023.9));
    }

    [Fact]
    public void Format_with_zero_decimals_drops_the_fraction()
    {
        Assert.Equal("15 GB", ByteFormatter.Format(16127327232, 0));
    }

    [Fact]
    public void Format_reports_negative_values_with_a_leading_sign()
    {
        // Honest rendering beats hiding the anomaly that produced it.
        Assert.Equal("-1 B", ByteFormatter.Format(-1));
        Assert.Equal("-1.0 KB", ByteFormatter.Format(-1024));
    }

    [Fact]
    public void Format_reports_non_finite_values_as_unavailable()
    {
        Assert.Equal("n/a", ByteFormatter.Format(double.NaN));
        Assert.Equal("n/a", ByteFormatter.Format(double.PositiveInfinity));
        Assert.Equal("n/a", ByteFormatter.Format(double.NegativeInfinity));
    }

    [Theory]
    [InlineData(0, "0 B/s")]
    [InlineData(-5, "0 B/s")]
    [InlineData(double.NaN, "0 B/s")]
    public void FormatRate_reports_zero_or_invalid_rates_as_idle(double rate, string expected)
    {
        Assert.Equal(expected, ByteFormatter.FormatRate(rate));
    }

    [Fact]
    public void FormatRate_appends_a_per_second_suffix()
    {
        Assert.Equal("1.2 MB/s", ByteFormatter.FormatRate(1258291));
    }

    [Theory]
    [InlineData(0, "0.0%")]
    [InlineData(87.456, "87.5%")]
    [InlineData(100, "100.0%")]
    [InlineData(12, "12.0%")]
    public void FormatPercent_renders_with_one_decimal(double percent, string expected)
    {
        Assert.Equal(expected, ByteFormatter.FormatPercent(percent));
    }

    [Fact]
    public void FormatPercent_reports_non_finite_values_as_unavailable()
    {
        Assert.Equal("n/a", ByteFormatter.FormatPercent(double.NaN));
    }

    [Theory]
    [InlineData(1e18)]
    [InlineData(1e24)]
    [InlineData(1e30)]
    [InlineData(double.MaxValue / 4d)]
    public void Format_never_produces_a_number_too_long_to_display(double bytes)
    {
        // The unit list runs out at the largest prefix, so a corrupt counter leaves the
        // value still astronomically larger than its unit. Rendering it as an integer
        // printed every digit - a 300-character number that no layout can hold and that
        // tells nobody anything.
        var text = ByteFormatter.Format(bytes, 1);

        Assert.True(
            text.Length <= 16,
            $"Format({bytes:G4}) produced a {text.Length}-character string: '{text}'");
    }

    [Theory]
    [InlineData(1e24)]
    [InlineData(1e30)]
    [InlineData(double.MaxValue / 4d)]
    public void Format_writes_an_unrepresentable_magnitude_in_exponent_form(double bytes)
    {
        // Only once the largest unit cannot express the value in a readable handful of
        // digits. A terabyte per second still reads perfectly well as "888.2 PB".
        Assert.Contains("E+", ByteFormatter.Format(bytes, 1), StringComparison.Ordinal);
    }

    [Fact]
    public void Format_keeps_ordinary_values_exactly_as_before()
    {
        // The exponent form is only for values no unit can express; anything a real
        // connection reports must be unaffected.
        Assert.Equal("1.5 KB", ByteFormatter.Format(1536d, 1));
        Assert.Equal("1.0 MB/s", ByteFormatter.FormatRate(1_048_576d, 1));
        Assert.Equal("0 B/s", ByteFormatter.FormatRate(0d, 1));
    }
}