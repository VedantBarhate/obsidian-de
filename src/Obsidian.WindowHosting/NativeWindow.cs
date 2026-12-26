using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Obsidian.WindowHosting;

internal readonly record struct WindowIdentity(nint Handle, uint Process, uint Thread)
{
    internal bool IsCurrent => NativeWindow.GetWindowThreadProcessId(Handle, out uint process) == Thread &&
        Thread != 0 && Process == process;
}

internal static class NativeWindow
{
    internal const int StyleIndex = -16;
    internal const int ExtendedStyleIndex = -20;
    internal const int ChildStyle = 0x40000000;
    internal const int PopupStyle = unchecked((int)0x80000000);
    internal const int CaptionStyle = 0x00C00000;
    internal const int SizingFrameStyle = 0x00040000;
    internal const int SystemMenuStyle = 0x00080000;
    internal const int MinimizeBoxStyle = 0x00020000;
    internal const int MaximizeBoxStyle = 0x00010000;
    internal const int MinimizedStyle = 0x20000000;
    internal const int MaximizedStyle = 0x01000000;
    internal const int AppWindowStyle = 0x00040000;
    internal const int TopmostStyle = 0x00000008;
    internal const uint NoSize = 0x0001;
    internal const uint NoMove = 0x0002;
    internal const uint NoZOrder = 0x0004;
    internal const uint NoActivate = 0x0010;
    internal const uint FrameChanged = 0x0020;
    internal const uint ShowWindow = 0x0040;
    private const uint Owner = 4;

    internal static IReadOnlySet<nint> SnapshotTopLevelWindows()
    {
        var handles = new HashSet<nint>();
        if (!EnumWindows((handle, _) => { handles.Add(handle); return true; }, 0))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return handles;
    }

    internal static WindowIdentity? FindTestWindow(IReadOnlySet<nint> baseline, string marker, string processName, string windowClass)
    {
        WindowIdentity? found = null;
        bool ambiguous = false;
        EnumWindows((handle, _) =>
        {
            if (baseline.Contains(handle) || !IsWindowVisible(handle) || GetWindow(handle, Owner) != 0)
            {
                return true;
            }

            var text = new StringBuilder(512);
            GetWindowText(handle, text, text.Capacity);
            if (!text.ToString().Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var name = new StringBuilder(128);
            GetClassName(handle, name, name.Capacity);
            if (!name.ToString().Equals(windowClass, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            uint thread = GetWindowThreadProcessId(handle, out uint pid);
            if (thread == 0 || !IsExpectedProcess(pid, processName))
            {
                return true;
            }

            ambiguous |= found.HasValue;
            found = new WindowIdentity(handle, pid, thread);
            return true;
        }, 0);
        return ambiguous ? null : found;
    }

    private static bool IsExpectedProcess(uint pid, string name)
    {
        try
        {
            using var process = Process.GetProcessById(checked((int)pid));
            return process.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    internal static int ReadStyle(nint handle, int index)
    {
        int style = GetWindowLong(handle, index);
        int error = Marshal.GetLastPInvokeError();
        if (style == 0 && error != 0) throw new Win32Exception(error);
        return style;
    }

    internal static void WriteStyle(nint handle, int index, int style)
    {
        int previous = SetWindowLong(handle, index, style);
        int error = Marshal.GetLastPInvokeError();
        if (previous == 0 && error != 0) throw new Win32Exception(error);
    }

    internal static void Reparent(nint handle, nint parent)
    {
        nint previous = SetParent(handle, parent);
        int error = Marshal.GetLastPInvokeError();
        if (previous == 0 && error != 0) throw new Win32Exception(error);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Point
    {
        internal int X;
        internal int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Bounds
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;
        internal readonly int Width => Right - Left;
        internal readonly int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Placement
    {
        internal int Length;
        internal uint Flags;
        internal uint ShowCommand;
        internal Point MinPosition;
        internal Point MaxPosition;
        internal Bounds NormalPosition;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool EnumWindowCallback(nint handle, nint parameter);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowCallback callback, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint handle);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint handle, uint command);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowText(nint handle, StringBuilder text, int size);

    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetClassName(nint handle, StringBuilder text, int size);

    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(nint handle, out uint pid);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern int GetWindowLong(nint handle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static extern int SetWindowLong(nint handle, int index, int style);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetParent(nint child, nint parent);

    [DllImport("user32.dll")]
    internal static extern nint GetParent(nint handle);

    [DllImport("user32.dll")]
    internal static extern nint GetWindowDpiAwarenessContext(nint handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool AreDpiAwarenessContextsEqual(nint first, nint second);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetWindowPlacement(nint handle, ref Placement placement);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetWindowPlacement(nint handle, in Placement placement);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetClientRect(nint handle, out Bounds bounds);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetWindowPos(nint handle, nint after, int x, int y, int width, int height, uint flags);
}
