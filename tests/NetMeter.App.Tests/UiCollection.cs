namespace NetMeter.App.Tests;

/// <summary>
/// Groups the UI tests so they never run at the same time as one another.
/// </summary>
/// <remarks>
/// xUnit runs test <em>classes</em> in parallel by default, and these tests cannot safely
/// overlap. <see cref="DisplayScale"/> mutates the static <c>Theme.Scale</c> while a layout
/// test is running, so a class painting controls at that moment sees a scale it was not
/// built for — the exact bug those tests exist to catch, produced by the tests themselves.
/// WinForms also wants a single UI thread story, and an STA test block running
/// concurrently with another is at best luck.
/// <para>
/// This was not hypothetical: the compact-mode tests passed on their own and failed in a
/// full run, purely from this race.
/// </para>
/// </remarks>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class UiCollection
{
    public const string Name = "UI";
}