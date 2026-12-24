namespace Obsidian.Desktop.Core;

internal enum DesktopMode
{
    WorkArea,
    Fullscreen,
    Windowed
}

internal enum AccentPreset
{
    Violet,
    ElectricBlue,
    Cyan,
    Emerald,
    Amber,
    Crimson,
    Rose,
    Silver
}

internal sealed record DesktopSettings(
    DesktopMode Mode = DesktopMode.WorkArea,
    AccentPreset Accent = AccentPreset.Violet,
    string? WallpaperPath = null,
    PinnedApp[]? PinnedApps = null);

internal sealed record PinnedApp(string Id, string Name);
