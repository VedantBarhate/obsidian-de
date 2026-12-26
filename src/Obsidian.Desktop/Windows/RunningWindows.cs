using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using Obsidian.WindowHosting;

namespace Obsidian.Desktop.Windows;

internal sealed record RunningWindow(nint Handle, uint ProcessId, uint ThreadId, string Title,
    string? Executable, string? AppUserModelId, bool Minimized, bool Maximized)
{
    internal WindowIdentity Identity => new(Handle, ProcessId, ThreadId);
    internal bool SameWindow(RunningWindow other) => Identity == other.Identity;
}

internal static class RunningWindows
{
    private const int ExtendedStyle = -20;
    private const int ToolWindow = 0x00000080;
    private const int AppWindow = 0x00040000;
    private const int NoActivate = 0x08000000;
    private const uint Owner = 4;
    private const uint Root = 2;
    private const int Cloaked = 14;
    private const uint QueryLimitedInformation = 0x1000;
    private const int Restore = 9;
    private const int InsufficientBuffer = 122;

    internal static nint Foreground => GetForegroundWindow();

    internal static IReadOnlyList<RunningWindow> List()
    {
        var windows = new List<RunningWindow>();
        var processInfo = new Dictionary<uint, (string? Executable, string? AppId)>();
        nint desktop = GetShellWindow();
        EnumWindows((handle, _) =>
        {
            uint threadId = GetWindowThreadProcessId(handle, out uint pid);
            if (threadId == 0 || pid == Environment.ProcessId || handle == desktop || !IsEligible(handle))
            {
                return true;
            }

            var title = new StringBuilder(512);
            GetWindowText(handle, title, title.Capacity);
            string name = title.ToString().Trim();
            if (name.Length == 0)
            {
                return true;
            }

            if (!processInfo.TryGetValue(pid, out var process))
            {
                process = ReadProcessIdentity(pid);
                processInfo.Add(pid, process);
            }

            windows.Add(new RunningWindow(handle, pid, threadId, name, process.Executable, process.AppId, IsIconic(handle), IsZoomed(handle)));
            return true;
        }, 0);
        return windows;
    }

    internal static async Task<string?> ActivateAsync(RunningWindow window)
    {
        if (!IsCurrent(window))
        {
            return "That window has closed or is no longer available.";
        }

        if (IsIconic(window.Handle))
        {
            if (!ShowWindowAsync(window.Handle, Restore) || !await WaitForAsync(window, () => !IsIconic(window.Handle)))
            {
                return "Windows could not restore that window.";
            }
        }

        if (!IsCurrent(window))
        {
            return "That window is no longer available.";
        }

        nint destination = ModalWindow.GetVisiblePopup(window.Handle);
        if (destination == 0) destination = window.Handle;
        SetForegroundWindow(destination);
        return await WaitForAsync(window, () => GetForegroundWindow() == destination)
            ? null : "Windows did not bring this window forward. Select it from the Windows taskbar or try again.";
    }

    internal static async Task<bool> WaitForAsync(RunningWindow window, Func<bool> completed)
    {
        for (int attempt = 0; attempt < 10 && IsCurrent(window); attempt++)
        {
            if (completed()) return true;
            await Task.Delay(40);
        }

        return IsCurrent(window) && completed();
    }

    internal static bool IsCurrent(RunningWindow window) =>
        GetWindowThreadProcessId(window.Handle, out uint pid) == window.ThreadId && pid == window.ProcessId && IsEligible(window.Handle);

    private static bool IsEligible(nint handle)
    {
        if (!IsWindowVisible(handle) || GetAncestor(handle, Root) != handle) return false;
        int style = GetWindowLong(handle, ExtendedStyle);
        return (style & (ToolWindow | NoActivate)) == 0 &&
            ((style & AppWindow) != 0 || GetWindow(handle, Owner) == 0) &&
            (DwmGetWindowAttribute(handle, Cloaked, out int cloaked, sizeof(int)) < 0 || cloaked == 0);
    }

    private static (string? Executable, string? AppId) ReadProcessIdentity(uint pid)
    {
        using var process = OpenProcess(QueryLimitedInformation, false, pid);
        if (process.IsInvalid) return (null, null);

        var path = new StringBuilder(1024);
        uint size = (uint)path.Capacity;
        string? executable = QueryFullProcessImageName(process, 0, path, ref size) ? path.ToString() : null;
        uint appIdSize = 0;
        if (GetApplicationUserModelId(process, ref appIdSize, null) != InsufficientBuffer || appIdSize == 0)
        {
            return (executable, null);
        }

        var appId = new StringBuilder((int)appIdSize);
        return (executable, GetApplicationUserModelId(process, ref appIdSize, appId) == 0 ? appId.ToString() : null);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool WindowCallback(nint handle, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(WindowCallback callback, nint parameter);

    [DllImport("user32.dll")]
    private static extern nint GetShellWindow();

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint handle, uint command);

    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint handle, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint handle, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowText(nint handle, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint handle, out uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsIconic(nint handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsZoomed(nint handle);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool ShowWindowAsync(nint handle, int command);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint handle, int attribute, out int value, int size);

    [DllImport("kernel32.dll")]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder path, ref uint size);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetApplicationUserModelId(SafeProcessHandle process, ref uint length, StringBuilder? appId);
}
