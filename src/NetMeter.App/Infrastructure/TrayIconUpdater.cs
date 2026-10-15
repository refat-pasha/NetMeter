using NetMeter.App.Controls;
using NetMeter.Core.Models;

namespace NetMeter.App.Infrastructure;

/// <summary>
/// Keeps the notification-area icon showing live download and upload activity, refreshing
/// it only when the rates change enough to be worth a repaint.
/// </summary>
/// <remarks>
/// <c>Icon.FromHandle</c> does not take ownership of the handle it wraps, so each replaced
/// icon is destroyed explicitly through <see cref="NativeMethods.DestroyIcon"/>.
/// Skipping that leaks a GDI object on every refresh.
/// </remarks>
internal sealed class TrayIconUpdater : IDisposable
{
    private readonly NotifyIcon _target;
    private readonly int _size;
    private Icon? _current;
    private (int DownBucket, int UpBucket) _lastKey;
    private bool _disposed;

    public TrayIconUpdater(NotifyIcon target, int size = 32)
    {
        ArgumentNullException.ThrowIfNull(target);

        _target = target;
        _size = size;
    }

    /// <summary>
    /// Repaints the tray icon if the rates changed. Safe to call on every tick: the rates
    /// are bucketed so the icon handle is not rebuilt every second forever.
    /// </summary>
    public void Update(TrafficRates rates)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // Bucket to ~16 KB/s steps: finer than the eye can see in a 32px icon, and coarse
        // enough that a steady download does not rebuild the icon every sample.
        var downBucket = Bucket(rates.BytesReceivedPerSecond);
        var upBucket = Bucket(rates.BytesSentPerSecond);
        var key = (downBucket, upBucket);

        if (_current is not null && key == _lastKey)
        {
            return;
        }

        var next = CreateIcon(rates);
        var previous = _current;

        _target.Icon = next;
        _current = next;
        _lastKey = key;

        if (previous is not null)
        {
            NativeMethods.DestroyIcon(previous.Handle);
        }
    }

    private static int Bucket(double bytesPerSecond)
    {
        if (bytesPerSecond <= 0)
        {
            return 0;
        }

        return (int)Math.Ceiling(bytesPerSecond / (16 * 1024));
    }

    private Icon CreateIcon(TrafficRates rates)
    {
        using var bitmap = TrayIconPainter.Draw(rates, _size);

        // The handle is ours to free, which is what makes Dispose below necessary.
        return Icon.FromHandle(bitmap.GetHicon());
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_current is not null)
        {
            NativeMethods.DestroyIcon(_current.Handle);
            _current = null;
        }

        GC.SuppressFinalize(this);
    }
}
