using System.Runtime.InteropServices;

namespace Obsidian.Desktop.Windows;

internal enum WindowCommand { Minimize, Maximize, Restore, Close }

[StructLayout(LayoutKind.Sequential)]
internal struct WindowBounds(int left, int top, int right, int bottom)
{
    internal int Left = left;
    internal int Top = top;
    internal int Right = right;
    internal int Bottom = bottom;
    internal readonly int Width => Right - Left;
    internal readonly int Height => Bottom - Top;

    internal static bool TryCreate(int left, int top, int width, int height, out WindowBounds bounds)
    {
        bounds = default;
        if (width <= 0 || height <= 0 || (long)left + width > int.MaxValue || (long)top + height > int.MaxValue) return false;
        bounds = new WindowBounds(left, top, left + width, top + height);
        return true;
    }
}

internal static class WindowOperations
{
    private const int ExtendedFrameBounds = 9;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;
    private const uint AsyncPosition = 0x4000;
    private const uint NoSize = 0x0001;
    private const uint NoMove = 0x0002;
    private const uint NearestMonitor = 2;
    private const string Unavailable = "That window closed or is no longer available.";
    private const string DialogPending = "Finish the window’s open dialog first.";

    internal static bool TryGetBounds(RunningWindow window, out WindowBounds bounds)
    {
        bounds = default;
        return RunningWindows.IsCurrent(window) && !RunningWindows.IsIconic(window.Handle) &&
            !RunningWindows.IsZoomed(window.Handle) && GetWindowRect(window.Handle, out bounds);
    }

    internal static async Task<string> RunAsync(RunningWindow window, WindowCommand command)
    {
        if (CheckTarget(window) is { } error) return error;
        nint handle = window.Handle;
        if (command == WindowCommand.Close)
        {
            return ModalWindow.RequestClose(handle)
                ? "Close requested. Respond to any prompt in the app."
                : "Windows declined to deliver the close request.";
        }

        bool wasMinimized = RunningWindows.IsIconic(handle);
        int show = command switch
        {
            WindowCommand.Minimize => 6,
            WindowCommand.Maximize => 3,
            WindowCommand.Restore => 9,
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

        if (!RunningWindows.ShowWindowAsync(handle, show)) return "Windows rejected the window state request.";
        bool confirmed = await RunningWindows.WaitForAsync(window, () => command switch
        {
            WindowCommand.Minimize => RunningWindows.IsIconic(handle),
            WindowCommand.Maximize => RunningWindows.IsZoomed(handle) && !RunningWindows.IsIconic(handle),
            _ => !RunningWindows.IsIconic(handle) && (wasMinimized || !RunningWindows.IsZoomed(handle))
        });

        return confirmed ? command switch
        {
            WindowCommand.Minimize => "Window minimized.",
            WindowCommand.Maximize => "Window maximized.",
            _ => "Window restored."
        } : "Windows did not confirm the requested state.";
    }

    internal static Task<string> MoveAsync(RunningWindow window, int left, int top)
    {
        if (!TryGetBounds(window, out var current)) return Task.FromResult(PlacementUnavailable(window));
        if (!WindowBounds.TryCreate(left, top, current.Width, current.Height, out var desired))
            return Task.FromResult("Enter a valid window position.");

        return ApplyBoundsAsync(window, desired, NoSize, "Window moved.");
    }

    internal static Task<string> ResizeAsync(RunningWindow window, int width, int height)
    {
        if (!TryGetBounds(window, out var current)) return Task.FromResult(PlacementUnavailable(window));
        if (!WindowBounds.TryCreate(current.Left, current.Top, width, height, out var desired))
            return Task.FromResult("Enter a positive width and height within the Windows coordinate range.");

        return ApplyBoundsAsync(window, desired, NoMove, "Window resized.");
    }

    internal static Task<string> SnapAsync(RunningWindow window, bool right)
    {
        if (!TryGetBounds(window, out var current)) return Task.FromResult(PlacementUnavailable(window));
        var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        nint handle = MonitorFromWindow(window.Handle, NearestMonitor);
        if (handle == 0 || !GetMonitorInfo(handle, ref monitor)) return Task.FromResult("The monitor work area could not be read.");

        var work = monitor.WorkArea;
        int center = work.Left + work.Width / 2;
        var desired = new WindowBounds(right ? center : work.Left, work.Top, right ? work.Right : center, work.Bottom);
        if (DwmGetWindowAttribute(window.Handle, ExtendedFrameBounds, out var frame, Marshal.SizeOf<WindowBounds>()) >= 0 &&
            frame.Width > 0 && frame.Height > 0)
        {
            desired = new WindowBounds(desired.Left + current.Left - frame.Left, desired.Top + current.Top - frame.Top,
                desired.Right + current.Right - frame.Right, desired.Bottom + current.Bottom - frame.Bottom);
        }

        return ApplyBoundsAsync(window, desired, 0, right ? "Snapped to the right half of the monitor." : "Snapped to the left half of the monitor.");
    }

    private static async Task<string> ApplyBoundsAsync(RunningWindow window, WindowBounds desired, uint preserve, string success)
    {
        if (CheckTarget(window) is { } error) return error;
        if (!TryGetBounds(window, out _)) return PlacementUnavailable(window);
        if (MonitorFromRect(in desired, 0) == 0) return "Keep part of the window on a connected display.";

        if (!SetWindowPos(window.Handle, 0, desired.Left, desired.Top, desired.Width, desired.Height,
            AsyncPosition | NoActivate | NoZOrder | preserve))
        {
            return "Windows rejected the window placement request.";
        }

        bool confirmed = await RunningWindows.WaitForAsync(window, () => GetWindowRect(window.Handle, out var actual) &&
            (preserve == NoMove || (actual.Left == desired.Left && actual.Top == desired.Top)) &&
            (preserve == NoSize || (actual.Width == desired.Width && actual.Height == desired.Height)));
        return confirmed ? success : "The app or Windows constrained the requested placement.";
    }

    private static string PlacementUnavailable(RunningWindow window) => CheckTarget(window) ??
        "Restore the window before moving, resizing, or snapping it.";

    private static string? CheckTarget(RunningWindow window) => !RunningWindows.IsCurrent(window) ? Unavailable :
        ModalWindow.IsBlocked(window.Handle) ? DialogPending : null;

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        internal int Size;
        internal WindowBounds Bounds;
        internal WindowBounds WorkArea;
        internal uint Flags;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out WindowBounds bounds);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromRect(in WindowBounds rect, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out WindowBounds bounds, int size);
}
