using System.Runtime.InteropServices;

namespace Obsidian.Desktop.Windows;

internal static class ModalWindow
{
    private const uint EnabledPopup = 6;
    private const uint CloseMessage = 0x0010;

    internal static bool IsBlocked(nint window) => window != 0 && !IsWindowEnabled(window);

    internal static nint GetVisiblePopup(nint window)
    {
        if (!IsBlocked(window)) return 0;
        nint popup = GetLastActivePopup(window);
        if (popup != window && IsWindowVisible(popup)) return popup;
        popup = GetWindow(window, EnabledPopup);
        return popup != window && IsWindowVisible(popup) ? popup : 0;
    }

    internal static bool RequestClose(nint window) => PostMessage(window, CloseMessage, 0, 0);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    private static extern nint GetLastActivePopup(nint hwnd);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hwnd, uint command);

    [DllImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(nint hwnd, uint message, nint wParam, nint lParam);
}
