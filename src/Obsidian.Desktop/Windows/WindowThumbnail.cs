using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Obsidian.Desktop.Windows;

internal sealed class WindowThumbnail : IDisposable
{
    private const uint DestinationBounds = 0x0001;
    private const uint Visible = 0x0008;
    private const int SmallClassIcon = -34;
    private const int ClassIcon = -14;
    private nint handle;
    private WindowBounds? previous;

    private WindowThumbnail(nint handle) => this.handle = handle;

    internal static WindowThumbnail? Register(nint destination, RunningWindow source)
    {
        if (destination == 0 || source.Minimized || !RunningWindows.IsCurrent(source)) return null;
        return DwmRegisterThumbnail(destination, source.Handle, out nint thumbnail) >= 0 && thumbnail != 0
            ? new WindowThumbnail(thumbnail) : null;
    }

    internal bool Place(WindowBounds slot)
    {
        if (handle == 0 || slot.Width <= 0 || slot.Height <= 0 ||
            DwmQueryThumbnailSourceSize(handle, out var size) < 0 || size.Width <= 0 || size.Height <= 0) return false;

        double scale = Math.Min(1, Math.Min((double)slot.Width / size.Width, (double)slot.Height / size.Height));
        int width = Math.Max(1, (int)(size.Width * scale));
        int height = Math.Max(1, (int)(size.Height * scale));
        int left = slot.Left + (slot.Width - width) / 2;
        int top = slot.Top + (slot.Height - height) / 2;
        var bounds = new WindowBounds(left, top, left + width, top + height);
        if (previous is { } last && last.Left == bounds.Left && last.Top == bounds.Top && last.Right == bounds.Right && last.Bottom == bounds.Bottom)
            return true;

        var properties = new ThumbnailProperties { Flags = DestinationBounds | Visible, Destination = bounds, Visible = true };
        if (DwmUpdateThumbnailProperties(handle, in properties) < 0) return false;
        previous = bounds;
        return true;
    }

    internal static ImageSource? ReadClassIcon(RunningWindow window)
    {
        if (!RunningWindows.IsCurrent(window)) return null;
        nint icon = GetClassLongPtr(window.Handle, SmallClassIcon);
        if (icon == 0) icon = GetClassLongPtr(window.Handle, ClassIcon);
        if (icon == 0) return null;

        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
            image.Freeze();
            return image;
        }
        catch (ArgumentException) { return null; }
        catch (ExternalException) { return null; }
    }

    public void Dispose()
    {
        if (handle == 0) return;
        DwmUnregisterThumbnail(handle);
        handle = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Size
    {
        internal int Width;
        internal int Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ThumbnailProperties
    {
        internal uint Flags;
        internal WindowBounds Destination;
        internal WindowBounds Source;
        internal byte Opacity;
        [MarshalAs(UnmanagedType.Bool)] internal bool Visible;
        [MarshalAs(UnmanagedType.Bool)] internal bool SourceClientAreaOnly;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumbnail);

    [DllImport("dwmapi.dll")]
    private static extern int DwmQueryThumbnailSourceSize(nint thumbnail, out Size size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmUpdateThumbnailProperties(nint thumbnail, in ThumbnailProperties properties);

    [DllImport("dwmapi.dll")]
    private static extern int DwmUnregisterThumbnail(nint thumbnail);

    [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
    private static extern nint GetClassLongPtr(nint window, int index);
}
