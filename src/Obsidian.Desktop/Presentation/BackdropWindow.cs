using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Obsidian.Desktop.Core;
using Obsidian.Desktop.Windows;

namespace Obsidian.Desktop.Presentation;

internal sealed class BackdropWindow : Window
{
    internal BackdropWindow(DesktopSession session)
    {
        Title = "OBSIDIAN backdrop";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
        ShowInTaskbar = false;
        Content = new ContentControl
        {
            Content = session,
            ContentTemplate = (DataTemplate)FindResource("WallpaperTemplate"),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Focusable = false,
            IsTabStop = false
        };
    }

    private nint Handle => new WindowInteropHelper(this).Handle;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ShellPlatform.ConfigureBackdrop(Handle);
    }

    internal bool Place(DesktopMode mode) => ShellPlatform.PlaceBackdrop(Handle, mode);
}
