using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Obsidian.Stage0;

internal sealed class BackdropWindow : Window
{
    public BackdropWindow()
    {
        Title = "OBSIDIAN backdrop";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
        ShowInTaskbar = false;
        Background = new SolidColorBrush(Color.FromRgb(11, 13, 16));
        Content = new TextBlock
        {
            Text = "OBSIDIAN",
            FontSize = 30,
            Foreground = Brushes.LightGray,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        nint handle = new WindowInteropHelper(this).Handle;
        int style = NativeDesktop.GetWindowLong(handle, NativeDesktop.ExtendedStyleIndex);
        NativeDesktop.SetWindowLong(handle, NativeDesktop.ExtendedStyleIndex,
            style | NativeDesktop.NoActivateStyle | NativeDesktop.ToolWindowStyle);
    }

    public bool Place(bool fullscreen)
    {
        nint monitor = NativeDesktop.MonitorFromPoint(default, NativeDesktop.DefaultToPrimary);
        if (!NativeDesktop.TryGetMonitorInfo(monitor, out var info))
        {
            return false;
        }

        var bounds = fullscreen ? info.Bounds : info.WorkArea;
        return NativeDesktop.SetWindowPos(Handle, NativeDesktop.Bottom, bounds.Left, bounds.Top,
            bounds.Width, bounds.Height, NativeDesktop.NoActivate);
    }

    public nint Handle => new WindowInteropHelper(this).Handle;

    public string Describe()
    {
        if (!NativeDesktop.GetWindowRect(Handle, out var bounds))
        {
            return "Backdrop bounds unavailable.";
        }

        uint dpi = NativeDesktop.GetDpiForWindow(Handle);
        return $"Backdrop {bounds.Width} × {bounds.Height} px · {dpi * 100.0 / 96:0}% scale";
    }
}
