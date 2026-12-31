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

internal enum DockPosition { Left, Center, Right }

internal enum WidgetSide { Left, Right }

internal sealed record WidgetSettings(bool Clock = false, bool Calendar = false, bool Resources = false)
{
    internal static WidgetSettings Default { get; } = new();
}

internal sealed record DesktopSettings(
    DesktopMode Mode = DesktopMode.WorkArea,
    AccentPreset Accent = AccentPreset.Violet,
    string? WallpaperPath = null,
    PinnedApp[]? PinnedApps = null,
    string? CustomAccent = null,
    WidgetSettings? Widgets = null,
    WidgetSide WidgetSide = WidgetSide.Right,
    DockPosition DockPosition = DockPosition.Center);

internal sealed record PinnedApp(string Id, string Name);
