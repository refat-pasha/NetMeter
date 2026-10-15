namespace NetMeter.App.Infrastructure;

/// <summary>
/// Makes sure only one copy of the app runs, and lets a second launch wake the first.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex? _mutex;
    private readonly EventWaitHandle? _activation;
    private Thread? _waiter;
    private volatile bool _stopping;

    private SingleInstance(Mutex? mutex, EventWaitHandle? activation, bool isOwner)
    {
        _mutex = mutex;
        _activation = activation;
        IsOwner = isOwner;
    }

    /// <summary>Whether this process is the one instance that is running the app.</summary>
    public bool IsOwner { get; }

    /// <summary>
    /// Takes the single-instance lock. When another copy is already running, asks it to
    /// show itself and returns a guard that is not the owner.
    /// </summary>
    public static SingleInstance Acquire()
    {
        var mutex = new Mutex(initiallyOwned: true, AppPaths.MutexName, out var isOwner);

        if (!isOwner)
        {
            // Ask the running copy to bring its window forward, then let this launch exit.
            try
            {
                using var running = EventWaitHandle.OpenExisting(AppPaths.ActivationEventName);
                running.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                // The other instance is still starting up; nothing useful to signal.
            }
            catch (UnauthorizedAccessException)
            {
                // A different session owns the handle. Rare, and not worth failing over.
            }

            mutex.Dispose();
            return new SingleInstance(null, null, isOwner: false);
        }

        var activation = new EventWaitHandle(false, EventResetMode.AutoReset, AppPaths.ActivationEventName);
        return new SingleInstance(mutex, activation, isOwner: true);
    }

    /// <summary>
    /// Starts listening for other launches asking this one to show its window.
    /// Must be called from the UI thread so the callback can post back to it.
    /// </summary>
    public void WatchForActivationRequests(Action onActivate)
    {
        ArgumentNullException.ThrowIfNull(onActivate);

        if (_activation is null || _waiter is not null)
        {
            return;
        }

        var uiContext = SynchronizationContext.Current;

        _waiter = new Thread(() =>
        {
            while (!_stopping)
            {
                bool signalled;

                try
                {
                    signalled = _activation!.WaitOne(TimeSpan.FromMilliseconds(500));
                }
                catch (ObjectDisposedException)
                {
                    break;
                }

                if (!signalled)
                {
                    continue;
                }

                if (uiContext is null)
                {
                    onActivate();
                }
                else
                {
                    uiContext.Post(_ => onActivate(), null);
                }
            }
        })
        {
            IsBackground = true,
            Name = "DiskMeter activation listener",
        };

        _waiter.Start();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _stopping = true;

        if (_mutex is not null)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Only reachable on a teardown race; the process is on its way out anyway.
            }

            _mutex.Dispose();
        }

        try
        {
            _activation?.Set();
        }
        catch (ObjectDisposedException)
        {
        }

        _activation?.Dispose();
        GC.SuppressFinalize(this);
    }
}
