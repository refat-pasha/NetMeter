using System.Globalization;

namespace NetMeter.Core.Formatting;

/// <summary>
/// Formats byte counts and transfer rates into the short strings the UI shows everywhere.
/// </summary>
/// <remarks>
/// Values are reported in binary units (1&nbsp;KB = 1024 bytes) with the decimal-style
/// KB/MB/GB labels that Windows and DU Meter both use, so 1&nbsp;MB here matches 1&nbsp;MB
/// in Explorer and in Task Manager.
/// </remarks>
public static class ByteFormatter
{
    private const double Divisor = 1024d;

    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB", "PB"];

    /// <summary>
    /// Formats a byte count, e.g. <c>16127327232</c> → <c>15.0 GB</c>.
    /// </summary>
    /// <param name="bytes">The value to format. Negative values are formatted with a leading minus.</param>
    /// <param name="decimals">Decimal places to show for every unit except plain bytes.</param>
    public static string Format(double bytes, int decimals = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(decimals);

        if (double.IsNaN(bytes) || double.IsInfinity(bytes))
        {
            return "n/a";
        }

        if (bytes < 0)
        {
            return "-" + Format(-bytes, decimals);
        }

        if (bytes < 1)
        {
            return "0 B";
        }

        var unitIndex = Math.Clamp((int)Math.Floor(Math.Log(bytes, Divisor)), 0, Units.Length - 1);
        var value = bytes / Math.Pow(Divisor, unitIndex);

        // Rounding can push a value to the next unit ("1023.95 KB" → "1024.0 KB").
        // Compare the rounded value, and step up a unit until the number reads naturally.
        var rounded = decimals <= 0 ? Math.Round(value) : Math.Round(value, decimals);

        while (unitIndex < Units.Length - 1 && rounded >= Divisor)
        {
            unitIndex++;
            value /= Divisor;
            rounded = decimals <= 0 ? Math.Round(value) : Math.Round(value, decimals);
        }

        // The unit list runs out at the largest prefix, so a corrupt or absurd counter leaves
        // the value still far larger than its unit can express. Rendering that as an
        // integer prints every digit - a 300-character number, which no layout can hold
        // and which says nothing - so past a certain size it is written in exponent form.
        if (rounded >= 1e6)
        {
            return rounded.ToString("0.###E+0", CultureInfo.InvariantCulture)
                + " " + Units[unitIndex];
        }

        return unitIndex == 0
            ? $"{value.ToString("0", CultureInfo.InvariantCulture)} {Units[unitIndex]}"
            : $"{rounded.ToString("F" + decimals, CultureInfo.InvariantCulture)} {Units[unitIndex]}";
    }

    /// <summary>Formats a byte count as an integral amount, e.g. <c>512 MB</c>.</summary>
    public static string FormatFloor(long bytes) => Format(bytes, 0);

    /// <summary>
    /// Formats a transfer rate, e.g. <c>1258291</c> → <c>1.2 MB/s</c>.
    /// </summary>
    /// <remarks>
    /// A zero or negative rate reports as "0 B/s" rather than an error: idle is the normal
    /// state for a line that is only carrying browsing.
    /// </remarks>
    public static string FormatRate(double bytesPerSecond, int decimals = 1)
    {
        if (!double.IsFinite(bytesPerSecond) || bytesPerSecond <= 0)
        {
            return "0 B/s";
        }

        return $"{Format(bytesPerSecond, decimals)}/s";
    }

    /// <summary>
    /// Formats a rate for a compact readout, showing two decimals above 100 KB/s
    /// where the extra digit is what separates "11.9 MB/s" from "11.90-something".
    /// </summary>
    /// <remarks>
    /// Still bytes per second at every size: the compact readout matches the main
    /// window's units rather than switching to bits, so the two never disagree.
    /// </remarks>
    public static string FormatSpeed(double bytesPerSecond)
    {
        if (!double.IsFinite(bytesPerSecond) || bytesPerSecond <= 0)
        {
            return "0 B/s";
        }

        // Below ~100 KB/s one decimal reads more naturally; above it the extra digit is
        // worth its width, since "11.9 MB/s" and "11.98 MB/s" are different experiences.
        return bytesPerSecond < 100 * 1024
            ? FormatRate(bytesPerSecond)
            : FormatRate(bytesPerSecond, 2);
    }

    /// <summary>Formats a percentage, e.g. <c>87.5</c> → <c>87.5%</c>.</summary>
    public static string FormatPercent(double percent, int decimals = 1) =>
        double.IsFinite(percent)
            ? $"{Math.Round(percent, decimals).ToString("F" + decimals, CultureInfo.InvariantCulture)}%"
            : "n/a";
}
