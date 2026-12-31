using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using Obsidian.Desktop.Windows;

namespace Obsidian.Desktop.Presentation;

public sealed class ExplorerFileView : HwndHost
{
    private const uint ChildWindow = 0x56000000;
    private const int SizeMessage = 0x0005;
    private ExplorerBrowser? browser;

    internal bool IsReady => browser is not null;
    internal string? StartupError { get; private set; }
    internal event Action<string>? Navigated;
    internal event Action? NavigationFailed;

    internal void Navigate(nint folder) => browser?.Navigate(folder);
    internal void Navigate(FolderDirection direction) => browser?.Navigate(direction);

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        nint handle = CreateWindowEx(0, "STATIC", null, ChildWindow, 0, 0, 1, 1, hwndParent.Handle, 0, 0, 0);
        if (handle == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());

        ExplorerBrowser? created = null;
        try
        {
            created = new ExplorerBrowser();
            GetClientRect(handle, out var bounds);
            created.Initialize(handle, bounds);
            created.Navigated += path => Navigated?.Invoke(path);
            created.NavigationFailed += () => NavigationFailed?.Invoke();
            browser = created;
            StartupError = null;
        }
        catch (Exception error) when (error is COMException or InvalidCastException or UnauthorizedAccessException)
        {
            created?.Dispose();
            StartupError = "The Windows folder view could not start. Use Open in Explorer to continue.";
        }

        return new HandleRef(this, handle);
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        var owned = browser;
        browser = null;
        try { owned?.Dispose(); }
        finally { DestroyWindow(hwnd.Handle); }
    }

    protected override nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == SizeMessage && browser is { } view && GetClientRect(hwnd, out var bounds) && bounds.Width > 0 && bounds.Height > 0)
        {
            try { view.Resize(bounds); }
            catch (COMException) { NavigationFailed?.Invoke(); }
        }
        return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
    }

    protected override bool TabIntoCore(TraversalRequest request) => browser?.FocusView() == true;

    protected override bool TranslateAcceleratorCore(ref MSG msg, ModifierKeys modifiers) =>
        browser?.TranslateKey(ref msg) == true || base.TranslateAcceleratorCore(ref msg, modifiers);

    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint CreateWindowEx(uint extendedStyle, string className, string? title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(nint hwnd, out WindowBounds bounds);
}
