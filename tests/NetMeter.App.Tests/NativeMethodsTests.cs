using NetMeter.App.Infrastructure;

namespace NetMeter.App.Tests;

/// <summary>
/// Covers the Win32 P/Invoke declarations the chrome and window dragging depend on.
/// </summary>
/// <remarks>
/// These are guarded by tests because a bad declaration only fails when the interaction is
/// used. A wrong entry-point name throws <see cref="EntryPointNotFoundException"/> at the
/// first click, which is exactly how the SendMessage defect was found: the app ran fine
/// until a window was dragged.
/// </remarks>
[Collection(UiCollection.Name)]
public class NativeMethodsTests
{
    [Fact]
    public void SendMessage_resolves_and_reports_back_from_a_real_window()
    {
        StaRunner.Run(() =>
        {
            using var form = new NetMeter.App.Forms.MainForm();

            var handle = form.Handle;

            // WM_NULL is the canonical no-op: it proves the entry point exists and is
            // callable, and returns 0 for a handle that is not being destroyed.
            const int WmNull = 0x0000;

            var result = NativeMethods.SendMessage(handle, WmNull, 0, 0);

            Assert.Equal(0, result);
        });
    }

    [Fact]
    public void ReleaseCapture_resolves_without_throwing()
    {
        StaRunner.Run(() =>
        {
            // Returns the previous capture state, which is uninteresting here; the point
            // is that the entry point is found and callable.
            _ = NativeMethods.ReleaseCapture();
        });
    }

    [Fact]
    public void SetForegroundWindow_resolves_and_does_not_throw()
    {
        StaRunner.Run(() =>
        {
            using var form = new NetMeter.App.Forms.MainForm();

            // The entry point resolving is what matters. Whether it returns true depends
            // on the foreground lock, which refuses a background process the right to
            // raise a window — so the return value is not asserted here.
            _ = NativeMethods.SetForegroundWindow(form.Handle);
        });
    }

    [Fact]
    public void DestroyIcon_survives_an_invalid_handle()
    {
        // The tray icon updater destroys handles it created itself, so this call must be
        // safe rather than crashing when handed anything unexpected.
        var destroyed = NativeMethods.DestroyIcon(0);

        Assert.False(destroyed);
    }

    [Fact]
    public void DragWindow_does_not_throw_from_a_real_message_loop()
    {
        StaRunner.Run(() =>
        {
            using var form = new NetMeter.App.Forms.MainForm();

            // Pump one message before dragging so the window is a normal, active top-level
            // window rather than a freshly created handle.
            form.Show();
            Application.DoEvents();

            NativeMethods.DragWindow(form);

            Application.DoEvents();

            Assert.True(form.IsHandleCreated);
        });
    }
}
