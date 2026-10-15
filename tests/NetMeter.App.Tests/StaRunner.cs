using NetMeter.App.Controls;

namespace NetMeter.App.Tests;

/// <summary>
/// Runs a body of work on a dedicated single-threaded apartment thread.
/// </summary>
/// <remarks>
/// WinForms controls must be created and painted on an STA thread with the right
/// apartment state, and xUnit runs its tests on MTA threads. Creating a control on an
/// MTA thread happens to work for construction but fails (or silently misbehaves) as
/// soon as anything paints. This keeps every UI test on a proper STA thread.
/// </remarks>
internal static class StaRunner
{
    public static T Run<T>(Func<T> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        T result = default!;
        Exception? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                result = action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        if (!thread.Join(TimeSpan.FromSeconds(30)))
        {
            throw new TimeoutException("The UI test body did not finish within 30 seconds.");
        }

        if (failure is not null)
        {
            throw failure;
        }

        return result;
    }

    public static void Run(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        _ = Run(() =>
        {
            action();
            return true;
        });
    }
}
