using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Obsidian.Desktop.Windows;
using Obsidian.WindowHosting;

namespace Obsidian.Desktop.Presentation;

internal sealed class NativeAppHost : HwndHost
{
    private const int SizeMessage = 0x0005;
    private const uint ChildHostStyles = 0x46000000; // Child window, clipping both children and siblings.
    private EmbeddedWindow? embedded;

    internal bool HasWindow => embedded is { IsAlive: true };
    internal bool IsAttached => embedded is { IsAttached: true };
    internal bool DialogIsOpen => embedded is { IsAttached: true } window && ModalWindow.IsBlocked(window.Handle);
    internal event Action<string>? ResizeError;

    internal void Attach(WindowIdentity target)
    {
        var window = new EmbeddedWindow(target, Handle);
        embedded = window;
        try
        {
            window.Attach();
        }
        catch (Exception attachError) when (attachError is Win32Exception or InvalidOperationException)
        {
            try { Detach(); }
            catch (Exception restoreError) when (restoreError is Win32Exception or InvalidOperationException)
            {
                throw new InvalidOperationException($"Attachment failed and the window still needs to be detached. {restoreError.Message}", attachError);
            }

            throw;
        }
    }

    internal void Detach()
    {
        if (DialogIsOpen) throw new InvalidOperationException("Finish the app’s dialog before detaching it.");
        embedded?.Restore();
        embedded = null;
    }

    internal bool RequestClose() => embedded is { IsAttached: true } window && !DialogIsOpen && ModalWindow.RequestClose(window.Handle);

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        nint hwnd = CreateWindowEx(0, "STATIC", null, ChildHostStyles, 0, 0, 0, 0, hwndParent.Handle, 0, 0, 0);
        if (hwnd == 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return new HandleRef(this, hwnd);
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        // Normal close detaches all tabs before WPF removes their host windows.
        Detach();
        DestroyWindow(hwnd.Handle);
    }

    protected override nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == SizeMessage && embedded is { IsAttached: true } window)
        {
            Fit(window);
        }

        return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.InvokeAsync(() =>
        {
            if (embedded is { IsAttached: true } window) Fit(window);
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void Fit(EmbeddedWindow window)
    {
        try { window.Fit(); }
        catch (Win32Exception error) { ResizeError?.Invoke(error.Message); }
    }

    protected override bool TabIntoCore(TraversalRequest request)
    {
        if (embedded is not { IsAttached: true } window) return false;
        SetFocus(window.Handle);
        nint focus = GetFocus();
        return focus == window.Handle || IsChild(window.Handle, focus);
    }

    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint CreateWindowEx(uint extendedStyle, string className, string? title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(nint hwnd);

    [DllImport("user32.dll")]
    private static extern nint SetFocus(nint hwnd);

    [DllImport("user32.dll")]
    private static extern nint GetFocus();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsChild(nint parent, nint child);
}
