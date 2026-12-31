using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Obsidian.Desktop.Core;

namespace Obsidian.Desktop.Presentation;

internal sealed record AccentOption(AccentPreset Preset, string Name, SolidColorBrush Swatch)
{
    public override string ToString() => Name;
}

internal sealed class DesktopSession : INotifyPropertyChanged
{
    internal static IReadOnlyList<AccentOption> Accents { get; } =
    [
        Accent(AccentPreset.Violet, "Violet", 0x9B7CFA),
        Accent(AccentPreset.ElectricBlue, "Electric blue", 0x479BFF),
        Accent(AccentPreset.Cyan, "Cyan", 0x22D3EE),
        Accent(AccentPreset.Emerald, "Emerald", 0x34D399),
        Accent(AccentPreset.Amber, "Amber", 0xF5B942),
        Accent(AccentPreset.Crimson, "Crimson", 0xF05263),
        Accent(AccentPreset.Rose, "Rose", 0xF472B6),
        Accent(AccentPreset.Silver, "Silver", 0xC5CBD4)
    ];

    private readonly SettingsStore store;
    private bool forceWindowed;

    internal DesktopSession(SettingsStore store, bool forceWindowed)
    {
        this.store = store;
        this.forceWindowed = forceWindowed;
        (Settings, Notice) = store.Load();
        if (Settings.WallpaperPath is { } path)
        {
            if (TryReadWallpaper(path, out var image))
            {
                Wallpaper = image;
            }
            else
            {
                Notice = "The saved wallpaper is unavailable. The default backdrop is in use.";
            }
        }

        RestoreAccent();
    }

    internal DesktopSettings Settings { get; private set; }
    internal DesktopMode Mode => forceWindowed ? DesktopMode.Windowed : Settings.Mode;
    internal IReadOnlyList<PinnedApp> Pins => Settings.PinnedApps ?? [];
    internal WidgetSettings Widgets => Settings.Widgets ?? WidgetSettings.Default;
    internal string? Notice { get; private set; }
    public ImageSource? Wallpaper { get; private set; }

    internal event Action? Changed;
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void SetMode(DesktopMode mode) => Save(Settings with { Mode = mode }, Wallpaper, setMode: true);

    internal void SetAccent(AccentPreset preset) => Save(Settings with { Accent = preset, CustomAccent = null }, Wallpaper);

    internal bool SetCustomAccent(int rgb) => Save(Settings with { CustomAccent = AccentColor.Format(rgb) }, Wallpaper);

    internal void SetWidgets(WidgetSettings widgets) => Save(Settings with { Widgets = widgets }, Wallpaper);
    internal void SetWidgetSide(WidgetSide side) => Save(Settings with { WidgetSide = side }, Wallpaper);
    internal void SetDockPosition(DockPosition position) => Save(Settings with { DockPosition = position }, Wallpaper);

    internal int PreviewAccent(int rgb)
    {
        var surface = ((SolidColorBrush)Application.Current.FindResource("RaisedBrush")).Color;
        int accessible = AccentColor.ReadableOnDark(rgb, (surface.R << 16) | (surface.G << 8) | surface.B);
        Application.Current.Resources["AccentBrush"] = MakeAccentBrush(accessible);
        return accessible;
    }

    internal void RestoreAccent()
    {
        if (AccentColor.TryParse(Settings.CustomAccent, out int rgb)) PreviewAccent(rgb);
        else Application.Current.Resources["AccentBrush"] = Accents.Single(option => option.Preset == Settings.Accent).Swatch;
    }

    internal bool TogglePin(PinnedApp app)
    {
        bool pinned = IsPinned(app.Id);
        PinnedApp[] next = pinned
            ? Pins.Where(pin => !string.Equals(pin.Id, app.Id, StringComparison.OrdinalIgnoreCase)).ToArray()
            : [.. Pins, app];
        return Save(Settings with { PinnedApps = next }, Wallpaper);
    }

    internal bool IsPinned(string id) => Pins.Any(pin => string.Equals(pin.Id, id, StringComparison.OrdinalIgnoreCase));

    internal void SetWallpaper(string? path)
    {
        ImageSource? image = null;
        if (path is not null && !TryReadWallpaper(path, out image))
        {
            Notice = "The image could not be opened. Choose a readable PNG, JPEG or BMP.";
            Changed?.Invoke();
            return;
        }

        Save(Settings with { WallpaperPath = path }, image);
    }

    private bool Save(DesktopSettings next, ImageSource? image, bool setMode = false)
    {
        try
        {
            if (next != Settings)
            {
                store.Save(next);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Notice = "OBSIDIAN could not save your settings.";
            Changed?.Invoke();
            return false;
        }

        bool accentChanged = Settings.Accent != next.Accent || Settings.CustomAccent != next.CustomAccent;
        Settings = next;
        Notice = null;
        if (setMode)
        {
            forceWindowed = false;
        }

        if (accentChanged)
        {
            RestoreAccent();
        }

        if (Wallpaper != image)
        {
            Wallpaper = image;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Wallpaper)));
        }

        Changed?.Invoke();
        return true;
    }

    private static AccentOption Accent(AccentPreset preset, string name, int rgb) => new(preset, name, MakeAccentBrush(rgb));

    private static SolidColorBrush MakeAccentBrush(int rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }

    private static bool TryReadWallpaper(string path, out ImageSource? image)
    {
        image = null;
        if (!Path.IsPathFullyQualified(path))
        {
            return false;
        }

        try
        {
            using var stream = File.OpenRead(path);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            var frame = decoder.Frames[0];
            int width = frame.PixelWidth;
            int height = frame.PixelHeight;
            stream.Position = 0;

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            if (Math.Max(width, height) > 3840)
            {
                if (width >= height)
                {
                    bitmap.DecodePixelWidth = 3840;
                }
                else
                {
                    bitmap.DecodePixelHeight = 3840;
                }
            }

            bitmap.EndInit();
            bitmap.Freeze();
            image = bitmap;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or FileFormatException or InvalidOperationException)
        {
            return false;
        }
    }
}
