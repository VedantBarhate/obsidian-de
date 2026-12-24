using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Obsidian.Desktop.Core;

namespace Obsidian.Desktop.Presentation;

public partial class AppearanceWindow : Window
{
    private sealed record ModeOption(DesktopMode Mode, string Name)
    {
        public override string ToString() => Name;
    }

    private readonly DesktopSession session;
    private bool updating = true;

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
        session.Changed += UpdateSelections;
        UpdateSelections();
    }

    protected override void OnClosed(EventArgs e)
    {
        session.Changed -= UpdateSelections;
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
        AccentList.SelectedValue = session.Settings.Accent;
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
