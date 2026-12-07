using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace NetMeter.App.Infrastructure;

/// <summary>The handful of Win32 calls the shell-ish UI depends on.</summary>
internal static partial class NativeMethods
{
    public const int WmNcLButtonDown = 0x00A1;
    public const int HtCaption = 0x0002;
    public const int WmShowWindow = 0x0018;

    /// <summary>
    /// Frees an icon handle created by <see cref="System.Drawing.Bitmap.GetHicon"/>.
    /// Needed because <c>Icon.FromHandle</c> does not take ownership of it.
    /// </summary>
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyIcon(nint hIcon);

    [LibraryImport("user32.dll")]
    public static partial nint ReleaseCapture();

    /// <summary>The class style flags of a window, read back from the window class.</summary>
    public const int GclStyle = -26;

    [LibraryImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
    private static partial nint GetClassLongPtr(nint hWnd, int nIndex);

    /// <summary>
    /// Returns the window class's style flags, so a test can confirm the class a form
    /// actually created carries a requested style (the drop shadow) rather than trusting
    /// the property that asked for it.
    /// </summary>
    public static int GetClassStyle(nint hWnd) =>
        unchecked((int)GetClassLongPtr(hWnd, GclStyle));

    /// <summary>
    /// user32 exports the wide and narrow forms as SendMessageW and SendMessageA, and no
    /// plain "SendMessage" entry point exists. Naming the wide one explicitly is what the
    /// LibraryImport generator emits when an EntryPoint is given.
    /// </summary>
    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    public static partial nint SendMessage(nint hWnd, int message, nint wParam, nint lParam);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(nint hWnd);

    public const int SwpNoSize = 0x0001;
    public const int SwpNoMove = 0x0002;

    /// <summary>
    /// Leaves the window's activation state alone. Re-asserting topmost must never steal
    /// focus from whatever the user is actually typing into.
    /// </summary>
    public const int SwpNoActivate = 0x0010;

    /// <summary>The HWND_TOPMOST z-order band.</summary>
    private static readonly nint HwndTopmost = -1;

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, int uFlags);

    /// <summary>
    /// Moves a window to the top of the topmost band without activating it.
    /// </summary>
    /// <remarks>
    /// <c>TopMost</c> on its own is not enough for an always-on-top widget. Windows stacks
    /// all topmost windows in one band, ordered by when each was most recently activated,
    /// so a video player that goes fullscreen — and therefore becomes topmost itself —
    /// ends up above a widget that set the flag minutes earlier. Re-inserting the window at
    /// the head of that band puts it back on top. <c>SWP_NOACTIVATE</c> matters: without it
    /// this would yank focus away from the app the user is watching or working in.
    /// </remarks>
    public static void RaiseWithinTopmost(IWin32Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        SetWindowPos(
            window.Handle,
            HwndTopmost,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    /// <summary>Starts dragging a borderless form by its caption area.</summary>
    public static void DragWindow(IWin32Window window)
    {
        ReleaseCapture();
        SendMessage(window.Handle, WmNcLButtonDown, HtCaption, 0);
    }

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint hWnd, out uint processId);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachThreadInput(uint idAttach, uint idAttachTo, [MarshalAs(UnmanagedType.Bool)] bool attach);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool BringWindowToTop(nint hWnd);

    private const int SwRestore = 9;

    /// <summary>The ordinary top of the z-order.</summary>
    private static readonly nint HwndTop = 0;

    /// <summary>
    /// Brings a window to the front and gives it focus, working around the foreground lock.
    /// </summary>
    /// <remarks>
    /// Windows will not let a process take the foreground unless it already owns it, or the
    /// user has just interacted with it. Clicking a notification-area icon counts as
    /// granting permission, but plain <c>SetForegroundWindow</c> still frequently does
    /// nothing: the app behind stays in front, and the obvious conclusion is that the tray
    /// icon is broken.
    /// <para>
    /// The way through is to borrow the foreground window's input queue for the length of
    /// one call. While attached, this thread is treated as part of the foreground
    /// application and may set the foreground freely. The handle is then raised directly,
    /// because <c>SetForegroundWindow</c> on an app-bar-like window can still be ignored.
    /// </para>
    /// </remarks>
    public static void ForceToForeground(IWin32Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        var target = window.Handle;

        if (target == 0)
        {
            return;
        }

        var foreground = GetForegroundWindow();

        if (foreground == target)
        {
            return;
        }

        var foregroundThread = foreground == 0 ? 0u : GetWindowThreadProcessId(foreground, out _);
        var ourThread = GetCurrentThreadId();

        // Only attach to a real thread in another process; attaching to our own is a no-op
        // that can deadlock, and a foreground handle of zero has no thread at all.
        var attached = foregroundThread != 0 && foregroundThread != ourThread;

        if (attached)
        {
            _ = AttachThreadInput(ourThread, foregroundThread, true);
        }

        try
        {
            _ = ShowWindow(target, SwRestore);
            _ = BringWindowToTop(target);
            _ = SetForegroundWindow(target);

            // Belt and braces: the handle is raised explicitly at the top of the order.
            _ = SetWindowPos(target, HwndTop, 0, 0, 0, 0, SwpNoMove | SwpNoSize);
        }
        finally
        {
            if (attached)
            {
                _ = AttachThreadInput(ourThread, foregroundThread, false);
            }
        }
    }

    private const int SwShowNoActivate = 4;

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint hWnd, out RectNative rect);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint hWnd, int nCmdShow);

    // The ANSI entry point with a byte buffer, rather than the wide one with a char buffer.
    // char is not blittable, and the LibraryImport source generator refuses to marshal it
    // without the whole assembly opting out of runtime marshalling — a poor trade for one
    // string. These window class names are plain ASCII.
    [LibraryImport("user32.dll", EntryPoint = "GetClassNameA")]
    private static partial int GetClassName(nint hWnd, byte[] buffer, int maxCount);

    [StructLayout(LayoutKind.Sequential)]
    private struct RectNative
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    /// <summary>
    /// Window classes that belong to the shell rather than to an application.
    /// </summary>
    /// <remarks>
    /// These can cover the whole screen without anyone presenting anything. With the taskbar
    /// set to auto-hide, a merely <em>maximised</em> window also reaches the full screen
    /// bounds, so the geometry test alone would hide the readout every time the user
    /// maximised anything.
    /// </remarks>
    private static readonly string[] ShellWindowClasses =
    [
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "Windows.UI.Core.CoreWindow",
        "ApplicationFrameWindow",
    ];

    private static bool IsShellWindow(nint hWnd)
    {
        var buffer = new byte[64];
        var length = GetClassName(hWnd, buffer, buffer.Length);

        if (length <= 0)
        {
            return true;
        }

        var name = Encoding.ASCII.GetString(buffer, 0, length);

        return ShellWindowClasses.Contains(name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether another application is presenting full-screen video right now.
    /// </summary>
    /// <remarks>
    /// Detected from the foreground window's size rather than from a list of player
    /// processes: the same thing then works for VLC, PotPlayer, a browser full-screen on
    /// YouTube, and whatever gets installed next. A window counts as full-screen only when
    /// it covers the whole monitor <em>including</em> the taskbar — a merely maximised
    /// window stops at the working area, so ordinary work is never mistaken for a video.
    /// <para>
    /// The alternative, repeatedly forcing topmost above the player, fights the user: the
    /// readout sits on top of the thing they are trying to watch. Hiding is the respectful
    /// behaviour, and the rates return when the video stops.
    /// </para>
    /// </remarks>
    public static bool IsFullScreenPresentationShowing(IWin32Window self)
    {
        var foreground = GetForegroundWindow();

        if (foreground == 0 || foreground == self.Handle)
        {
            return false;
        }

        if (IsShellWindow(foreground))
        {
            return false;
        }

        if (!GetWindowRect(foreground, out var rect))
        {
            return false;
        }

        var bounds = System.Windows.Forms.Screen.FromHandle(foreground).Bounds;

        // A tolerance, because players often report a window a pixel or two larger than the
        // monitor and an exact comparison would miss those.
        const int slack = 8;

        return rect.Left <= bounds.Left + slack
            && rect.Top <= bounds.Top + slack
            && rect.Right >= bounds.Right - slack
            && rect.Bottom >= bounds.Bottom - slack;
    }

    /// <summary>Shows a window without taking focus from whatever the user is in.</summary>
    public static void ShowWithoutActivating(IWin32Window window)
    {
        ShowWindow(window.Handle, SwShowNoActivate);
    }
}
