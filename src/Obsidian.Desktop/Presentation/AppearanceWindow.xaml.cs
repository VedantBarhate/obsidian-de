using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Obsidian.Desktop.Core;
using AutomationProperties = System.Windows.Automation.AutomationProperties;

namespace Obsidian.Desktop.Presentation;

public partial class AppearanceWindow : Window
{
    private sealed record ModeOption(DesktopMode Mode, string Name)
    {
        public override string ToString() => Name;
    }

    private readonly DesktopSession session;
    private bool updating = true;
    private (AccentPreset Preset, string? Custom)? shownAccent;

    internal AppearanceWindow(DesktopSession session)
    {
        this.session = session;
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        MaxHeight = SystemParameters.WorkArea.Height;
        ModeList.ItemsSource = new ModeOption[]
        {
            new(DesktopMode.WorkArea, "Work area"),
            new(DesktopMode.Fullscreen, "Fullscreen"),
            new(DesktopMode.Windowed, "Windowed")
        };
        AccentList.ItemsSource = DesktopSession.Accents;
        DockPositions.ItemsSource = Enum.GetValues<DockPosition>();
        WidgetSides.ItemsSource = Enum.GetValues<WidgetSide>();
        session.Changed += UpdateSelections;
        UpdateSelections();
        ShowLayout(false);
    }

    protected override void OnClosed(EventArgs e)
    {
        session.Changed -= UpdateSelections;
        session.RestoreAccent();
        base.OnClosed(e);
    }

    internal void UpdateSessionStatus(bool placementFailed, bool shortcutAvailable)
    {
        string shortcut = shortcutAvailable
            ? "Emergency exit  Ctrl+Alt+Shift+F11"
            : "Emergency shortcut unavailable. Use Exit on the panel.";
        SessionStatus.Text = placementFailed ? $"Desktop placement failed. Windowed mode is active.\n{shortcut}" : shortcut;
    }

    private void UpdateSelections()
    {
        updating = true;
        ModeList.SelectedValue = session.Mode;
        var accent = (Preset: session.Settings.Accent, Custom: session.Settings.CustomAccent);
        if (shownAccent != accent)
        {
            shownAccent = accent;
            AccentList.SelectedValue = AccentColor.TryParse(accent.Custom, out _) ? null : accent.Preset;
            CustomHex.Text = accent.Custom ?? string.Empty;
            ShowAccentDraft();
        }

        DockPositions.SelectedItem = session.Settings.DockPosition;
        WidgetSides.SelectedItem = session.Settings.WidgetSide;
        ClockWidgetToggle.IsChecked = session.Widgets.Clock;
        CalendarWidgetToggle.IsChecked = session.Widgets.Calendar;
        ResourceWidgetToggle.IsChecked = session.Widgets.Resources;
        WallpaperName.Text = session.Wallpaper is null ? "Default gradient" : Path.GetFileName(session.Settings.WallpaperPath);
        WallpaperName.ToolTip = session.Settings.WallpaperPath;
        ResetWallpaper.IsEnabled = session.Settings.WallpaperPath is not null;
        SettingsNotice.Text = session.Notice;
        SettingsNotice.Visibility = session.Notice is null ? Visibility.Collapsed : Visibility.Visible;
        updating = false;
    }

    private void OnModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!updating && ModeList.SelectedValue is DesktopMode mode)
        {
            session.SetMode(mode);
        }
    }

    private void OnAccentChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!updating && AccentList.SelectedValue is AccentPreset accent)
        {
            session.SetAccent(accent);
        }
    }

    private void OnCustomChanged(object sender, TextChangedEventArgs e)
    {
        if (!updating) ShowAccentDraft();
    }

    private void ShowAccentDraft()
    {
        string text = CustomHex.Text.Trim();
        bool valid = AccentColor.TryParse(text, out int rgb);
        string? formatted = valid ? AccentColor.Format(rgb) : null;
        ApplyCustomButton.IsEnabled = valid && !string.Equals(formatted, session.Settings.CustomAccent, StringComparison.OrdinalIgnoreCase);
        DiscardPreviewButton.IsEnabled = !string.Equals(text, session.Settings.CustomAccent ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        if (!valid)
        {
            session.RestoreAccent();
            AccentHint.Text = text.Length == 0 ? "Enter a hex colour such as #79C4FF." : "Enter six hexadecimal digits, for example #79C4FF.";
            return;
        }

        int visibleColor = session.PreviewAccent(rgb);
        AccentHint.Text = visibleColor != rgb
            ? $"Shown as {AccentColor.Format(visibleColor)} for readable contrast."
            : ApplyCustomButton.IsEnabled ? "Previewing on the desktop. Apply to keep it." : "Custom colour applied.";
    }

    private void ApplyCustom(object sender, RoutedEventArgs e)
    {
        if (AccentColor.TryParse(CustomHex.Text, out int rgb)) session.SetCustomAccent(rgb);
    }

    private void DiscardPreview(object sender, RoutedEventArgs e)
    {
        CustomHex.Text = session.Settings.CustomAccent ?? string.Empty;
        ShowAccentDraft();
    }

    private void OpenTheme(object sender, RoutedEventArgs e) => ShowLayout(false);
    private void OpenWidgetLayout(object sender, RoutedEventArgs e) => ShowLayout(true);

    private void ShowLayout(bool show)
    {
        ThemeView.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        LayoutView.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ThemeTab.SetResourceReference(BorderBrushProperty, show ? "BorderBrush" : "AccentBrush");
        LayoutTab.SetResourceReference(BorderBrushProperty, show ? "AccentBrush" : "BorderBrush");
        AutomationProperties.SetItemStatus(ThemeTab, show ? string.Empty : "Selected");
        AutomationProperties.SetItemStatus(LayoutTab, show ? "Selected" : string.Empty);
    }

    private void OnDockPositionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!updating && DockPositions.SelectedItem is DockPosition position) session.SetDockPosition(position);
    }

    private void OnWidgetSideChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!updating && WidgetSides.SelectedItem is WidgetSide side) session.SetWidgetSide(side);
    }

    private void OnWidgetsChanged(object sender, RoutedEventArgs e)
    {
        if (!updating) session.SetWidgets(new(ClockWidgetToggle.IsChecked == true, CalendarWidgetToggle.IsChecked == true,
            ResourceWidgetToggle.IsChecked == true));
    }

    private void ChooseWallpaper(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a wallpaper",
            Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            session.SetWallpaper(dialog.FileName);
        }
    }

    private void ClearWallpaper(object sender, RoutedEventArgs e) => session.SetWallpaper(null);

    private void CloseAppearance(object sender, RoutedEventArgs e) => Close();

    private void DragTitle(object sender, MouseButtonEventArgs e) => DragMove();
}
