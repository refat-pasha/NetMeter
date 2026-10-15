using NetMeter.App.Infrastructure;

namespace NetMeter.App.Tests;

/// <summary>
/// Applies a display scale for the duration of a test, then restores the previous one.
/// </summary>
/// <remarks>
/// <see cref="Theme.Scale"/> is normally set once at startup from the real display DPI. In a
/// test run it stays at its default of 1, which means any assertion of the form
/// <c>Assert.Equal(Theme.Px(440), form.ClientSize.Width)</c> compares 440 with 440 and passes
/// whether or not scaling works at all. Overriding the scale is what gives those assertions
/// teeth — and it is the only way to exercise a layout that differs from the developer's.
/// </remarks>
internal static class DisplayScale
{
    /// <summary>Runs a body with <see cref="Theme.Scale"/> set to <paramref name="scale"/>.</summary>
    public static void At(float scale, Action body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var previous = Theme.Scale;

        try
        {
            Theme.Scale = scale;
            StaRunner.Run(body);
        }
        finally
        {
            Theme.Scale = previous;
        }
    }
}