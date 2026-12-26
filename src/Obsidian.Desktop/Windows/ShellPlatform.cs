using System.Runtime.InteropServices;
using System.Windows.Interop;
using Obsidian.Desktop.Core;

namespace Obsidian.Desktop.Windows;

internal sealed class ShellPlatform : IDisposable
{
    private const int ExitHotKey = 1;
    private const int ActivitiesHotKey = 2;
    private const uint Alt = 0x0001;
    private const uint Control = 0x0002;
    private const uint Shift = 0x0004;
    private const uint NoRepeat = 0x4000;
    private const uint F11 = 0x7A;
    private const uint Space = 0x20;
    private const int HotKeyMessage = 0x0312;
    private const int DisplayChangeMessage = 0x007E;
    private const int DpiChangeMessage = 0x02E0;
    private const int SettingsChangeMessage = 0x001A;
    private const int PowerBroadcastMessage = 0x0218;
    private const int PowerStatusChange = 0x000A;
    private const int PowerSettingChange = 0x8013;
    private const int SetWorkArea = 0x002F;
    private const int ExtendedStyleIndex = -20;
    private const int TopmostStyle = 0x00000008;
    private const int ToolWindowStyle = 0x00000080;
    private const int NoActivateStyle = 0x08000000;
    private const int ImmersiveDarkFrame = 20;
    private const uint DefaultToPrimary = 1;
    private const uint PreviousInZOrder = 3;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;
    private static readonly nint Bottom = new(1);
    private static readonly Guid BatteryPercentageRemaining = new("A7AD8041-B45A-4CAE-87A3-EECBB468A9E1");

    private readonly HwndSource source;
    private readonly nint batteryNotification;
    private bool disposed;

    internal ShellPlatform(HwndSource source)
    {
        this.source = source;
        source.AddHook(HandleMessage);
        int enableDarkFrame = 1;
        DwmSetWindowAttribute(source.Handle, ImmersiveDarkFrame, in enableDarkFrame, sizeof(int));
        ShortcutAvailable = RegisterHotKey(source.Handle, ExitHotKey, Alt | Control | Shift | NoRepeat, F11);
        ActivitiesShortcutAvailable = RegisterHotKey(source.Handle, ActivitiesHotKey, Alt | Control | NoRepeat, Space);
        batteryNotification = RegisterPowerSettingNotification(source.Handle, in BatteryPercentageRemaining, 0);
    }

    internal bool ShortcutAvailable { get; }
    internal bool ActivitiesShortcutAvailable { get; }
    internal event Action? ExitRequested;
    internal event Action? ActivitiesRequested;
    internal event Action? DisplayChanged;
    internal event Action? PowerChanged;

    internal static void ConfigureBackdrop(nint handle)
    {
        int style = GetWindowLong(handle, ExtendedStyleIndex);
        SetWindowLong(handle, ExtendedStyleIndex, style | NoActivateStyle | ToolWindowStyle);
    }

    internal static bool PlaceBackdrop(nint handle, DesktopMode mode)
    {
        if (!TryGetBounds(mode, out var bounds))
        {
            return false;
        }

        nint desktop = GetShellWindow();
        nint preceding = desktop == 0 ? 0 : GetWindow(desktop, PreviousInZOrder);
        if (preceding == handle)
        {
            return Place(handle, bounds, bounds.Height, 0, NoActivate | NoZOrder);
        }

        // Place the backdrop just above the desktop when Windows exposes that position.
        if (preceding != 0 && (GetWindowLong(preceding, ExtendedStyleIndex) & TopmostStyle) == 0 &&
            Place(handle, bounds, bounds.Height, preceding, NoActivate))
        {
            return true;
        }

        return Place(handle, bounds, bounds.Height, Bottom, NoActivate);
    }

    internal static bool PlaceShell(nint handle, DesktopMode mode, int? panelHeight) =>
        TryGetBounds(mode, out var bounds) && Place(handle, bounds, panelHeight ?? bounds.Height, 0, NoActivate | NoZOrder);

    internal static (int Left, int Top, int Right, int Bottom) GetWorkAreaInsets()
    {
        if (!TryGetPrimaryMonitor(out var monitor))
        {
            return default;
        }

        return (Math.Max(0, monitor.WorkArea.Left - monitor.Bounds.Left),
            Math.Max(0, monitor.WorkArea.Top - monitor.Bounds.Top),
            Math.Max(0, monitor.Bounds.Right - monitor.WorkArea.Right),
            Math.Max(0, monitor.Bounds.Bottom - monitor.WorkArea.Bottom));
    }

    private static bool Place(nint handle, Bounds bounds, int height, nint preceding, uint flags) =>
        SetWindowPos(handle, preceding, bounds.Left, bounds.Top, bounds.Width, height, flags);

    private static bool TryGetBounds(DesktopMode mode, out Bounds bounds)
    {
        if (!TryGetPrimaryMonitor(out var info))
        {
            bounds = default;
            return false;
        }

        bounds = mode == DesktopMode.Fullscreen ? info.Bounds : info.WorkArea;
        return true;
    }

    private static bool TryGetPrimaryMonitor(out MonitorInfo info)
    {
        nint monitor = MonitorFromPoint(default, DefaultToPrimary);
        info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return monitor != 0 && GetMonitorInfo(monitor, ref info);
    }

    private nint HandleMessage(nint handle, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == HotKeyMessage && wParam == ExitHotKey)
        {
            handled = true;
            ExitRequested?.Invoke();
        }
        else if (message == HotKeyMessage && wParam == ActivitiesHotKey)
        {
            handled = true;
            ActivitiesRequested?.Invoke();
        }
        else if (message is DisplayChangeMessage or DpiChangeMessage ||
            (message == SettingsChangeMessage && wParam == SetWorkArea))
        {
            DisplayChanged?.Invoke();
        }
        else if (message == PowerBroadcastMessage && (wParam == PowerStatusChange ||
            (wParam == PowerSettingChange && batteryNotification != 0)))
        {
            PowerChanged?.Invoke();
        }

        return 0;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (ShortcutAvailable)
        {
            UnregisterHotKey(source.Handle, ExitHotKey);
        }
        if (ActivitiesShortcutAvailable) UnregisterHotKey(source.Handle, ActivitiesHotKey);
        if (batteryNotification != 0) UnregisterPowerSettingNotification(batteryNotification);

        source.RemoveHook(HandleMessage);
    }

    [DllImport("user32.dll")]
    private static extern nint RegisterPowerSettingNotification(nint window, in Guid setting, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterPowerSettingNotification(nint registration);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        internal int X;
        internal int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;

        internal readonly int Width => Right - Left;
        internal readonly int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        internal int Size;
        internal Bounds Bounds;
        internal Bounds WorkArea;
        internal uint Flags;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint handle, int index);

    [DllImport("user32.dll")]
    private static extern nint GetShellWindow();

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint handle, uint command);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(nint handle, int index, int value);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Point point, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint handle, nint insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint handle, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint handle, int id);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint handle, int attribute, in int value, int valueSize);
}
