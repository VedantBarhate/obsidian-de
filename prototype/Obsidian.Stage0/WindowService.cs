using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using static Obsidian.Stage0.NativeDesktop;

namespace Obsidian.Stage0;

internal sealed record WindowEntry(nint Handle, uint ProcessId, uint ThreadId, string Title, string State, string Layer)
{
    public string Label => $"{Title} · {State} · {Layer}";

    public override string ToString() => Label;

    public bool HasSameIdentity(WindowEntry other) =>
        Handle == other.Handle && ProcessId == other.ProcessId && ThreadId == other.ThreadId;
}

internal static class WindowService
{
    private const string WindowUnavailable = "The selected window is no longer available.";

    internal static IReadOnlyList<WindowEntry> ListWindows(nint backdrop)
    {
        var windows = new List<WindowEntry>();
        nint shell = GetShellWindow();
        var aboveBackdrop = new HashSet<nint>();
        bool backdropVisible = backdrop != 0 && IsWindowVisible(backdrop);
        if (backdropVisible)
        {
            for (nint handle = GetWindow(backdrop, PreviousInZOrder); handle != 0 && aboveBackdrop.Add(handle);
                 handle = GetWindow(handle, PreviousInZOrder))
            {
            }
        }

        bool listed = EnumWindows((handle, _) =>
        {
            uint threadId = GetWindowThreadProcessId(handle, out uint processId);
            if (threadId == 0 || processId == Environment.ProcessId || handle == shell || !IsEligible(handle))
            {
                return true;
            }

            var title = new StringBuilder(512);
            GetWindowText(handle, title, title.Capacity);
            string name = title.ToString().Trim();
            if (name.Length != 0)
            {
                string layer = !backdropVisible ? "Backdrop hidden" : aboveBackdrop.Contains(handle) ? "Above backdrop" : "Below backdrop";
                windows.Add(new WindowEntry(handle, processId, threadId, name, ReadState(handle), layer));
            }

            return true;
        }, 0);

        if (!listed)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        return windows.OrderBy(window => window.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    internal static async Task<string> ActivateAsync(WindowEntry window)
    {
        if (!IsCurrent(window))
        {
            return WindowUnavailable;
        }

        nint handle = window.Handle;
        if (IsIconic(handle))
        {
            if (!ShowWindowAsync(handle, ShowCommand.Restore) || !await WaitForAsync(window, () => !IsIconic(handle)))
            {
                return "Windows did not confirm that the selected window was restored.";
            }
        }

        if (!IsCurrent(window))
        {
            return WindowUnavailable;
        }

        SetForegroundWindow(handle);
        bool activated = await WaitForAsync(window, () => GetForegroundWindow() == handle);
        return activated ? $"Activated {window.Title}." : "Windows did not bring the selected window to the foreground.";
    }

    internal static async Task<string> ChangeStateAsync(WindowEntry window, ShowCommand command)
    {
        if (!IsCurrent(window))
        {
            return WindowUnavailable;
        }

        nint handle = window.Handle;
        bool wasMinimized = IsIconic(handle);
        if (!ShowWindowAsync(handle, command))
        {
            return "Windows rejected the window state request.";
        }

        bool changed = await WaitForAsync(window, () => command switch
        {
            ShowCommand.Minimize => IsIconic(handle),
            ShowCommand.Maximize => IsZoomed(handle) && !IsIconic(handle),
            ShowCommand.Restore => !IsIconic(handle) && (wasMinimized || !IsZoomed(handle)),
            _ => false
        });
        return changed ? $"{window.Title} is {ReadState(handle).ToLowerInvariant()}." : "Windows did not confirm the requested state.";
    }

    internal static async Task<string> ArrangeAsync(WindowEntry window, bool resize)
    {
        if (!IsCurrent(window))
        {
            return WindowUnavailable;
        }

        nint handle = window.Handle;
        if (IsIconic(handle) || IsZoomed(handle))
        {
            return "Restore the window before moving or resizing it.";
        }

        nint monitor = MonitorFromWindow(handle, DefaultToNearest);
        if (!TryGetMonitorInfo(monitor, out var monitorInfo) || !GetWindowRect(handle, out var previous))
        {
            return "Windows did not provide the window and monitor bounds.";
        }

        var workArea = monitorInfo.WorkArea;
        int width = workArea.Width / 2;
        int height = workArea.Height / 2;
        uint flags = NoActivate | NoZOrder | AsyncWindowPosition | (resize ? NoMove : NoSize);
        if (!IsCurrent(window))
        {
            return WindowUnavailable;
        }

        if (!SetWindowPos(handle, 0, workArea.Left, workArea.Top, width, height, flags))
        {
            return "Windows rejected the window placement request.";
        }

        bool AtRequestedBounds() => GetWindowRect(handle, out var bounds) && (resize
            ? bounds.Width == width && bounds.Height == height
            : bounds.Left == workArea.Left && bounds.Top == workArea.Top);

        if (await WaitForAsync(window, AtRequestedBounds))
        {
            return resize ? $"Resized {window.Title} to half the work area." : $"Moved {window.Title} to the top-left of its work area.";
        }

        if (IsCurrent(window) && GetWindowRect(handle, out var actual) &&
            (resize ? actual.Width != previous.Width || actual.Height != previous.Height : actual.Left != previous.Left || actual.Top != previous.Top))
        {
            return resize ? "The window resized to a different size than requested." : "The window moved to a different position than requested.";
        }

        return "The requested change could not be confirmed.";
    }

    private static bool IsCurrent(WindowEntry window) =>
        GetWindowThreadProcessId(window.Handle, out uint processId) == window.ThreadId &&
        processId == window.ProcessId && IsEligible(window.Handle);

    private static bool IsEligible(nint handle)
    {
        if (!IsWindowVisible(handle))
        {
            return false;
        }

        int style = GetWindowLong(handle, ExtendedStyleIndex);
        bool taskWindow = (style & AppWindowStyle) != 0;
        return (style & (ToolWindowStyle | NoActivateStyle)) == 0 &&
            (taskWindow || GetWindow(handle, Owner) == 0) &&
            (DwmGetWindowAttribute(handle, CloakedAttribute, out int cloaked, sizeof(int)) < 0 || cloaked == 0);
    }

    private static string ReadState(nint handle) => IsIconic(handle) ? "Minimized" : IsZoomed(handle) ? "Maximized" : "Normal";

    private static async Task<bool> WaitForAsync(WindowEntry window, Func<bool> reached)
    {
        for (int attempt = 0; attempt < 10 && IsCurrent(window); attempt++)
        {
            if (reached())
            {
                return true;
            }

            await Task.Delay(50);
        }

        return IsCurrent(window) && reached();
    }
}
