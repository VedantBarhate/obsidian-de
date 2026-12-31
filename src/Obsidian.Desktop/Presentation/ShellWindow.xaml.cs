using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Obsidian.Desktop.Core;
using Obsidian.Desktop.Windows;
using AutomationProperties = System.Windows.Automation.AutomationProperties;

namespace Obsidian.Desktop.Presentation;

public partial class ShellWindow : Window
{
    private const double PanelHeight = 48;
    private readonly DesktopSession session;
    private readonly WorkspaceRecovery recovery;
    private readonly Applications apps;
    private readonly WindowGroups windowGroups = new();
    private readonly DesktopNotifications notifications = new();
    private readonly DispatcherTimer clockTimer = new(DispatcherPriority.Background);
    private readonly DispatcherTimer workspaceTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
    private WindowTracker? windowTracker;
    private ShellPlatform? platform;
    private BackdropWindow? backdrop;
    private AppearanceWindow? appearance;
    private DesktopMode? appliedMode;
    private bool displayUpdateQueued;
    private bool closing;
    private bool loaded;
    private bool placementFailed;
    private bool desktopVisible = true;
    private bool lowBattery;
    private string? lastFolder;

    internal ShellWindow(DesktopSession session, WorkspaceRecovery recovery)
    {
        this.session = session;
        this.recovery = recovery;
        apps = new Applications(session);
        InitializeComponent();
        Workspace.InitializeRecovery(recovery);
        RecoveryButton.Visibility = recovery.Previous.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Dock.Initialize(apps, Workspace, TryOpenInWorkspace);
        DataContext = session;
        if (session.Mode == DesktopMode.Windowed)
        {
            ConfigureWindowed();
            appliedMode = DesktopMode.Windowed;
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        platform = new ShellPlatform(HwndSource.FromHwnd(new WindowInteropHelper(this).Handle));
        platform.ExitRequested += OnEmergencyExit;
        platform.ActivitiesRequested += OnActivitiesShortcut;
        platform.DisplayChanged += QueueDesktopPlacement;
        platform.PowerChanged += UpdatePowerNotice;
        if (platform.ActivitiesShortcutAvailable) ActivitiesButton.ToolTip = "Activities (Ctrl+Alt+Space)";
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (loaded) RefreshWidgets();
        if (loaded && WindowState == WindowState.Normal)
        {
            QueueDesktopPlacement();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel)
        {
            return;
        }

        if (!Workspace.DetachAll())
        {
            CloseOverlay();
            SetDesktopVisible(true);
            e.Cancel = true;
            return;
        }

        closing = true;
        CloseOverlay();
        clockTimer.Stop();
        workspaceTimer.Stop();
        session.Changed -= OnSettingsChanged;
        notifications.Changed -= UpdateSystemBadge;
        apps.CatalogChanged -= Dock.Refresh;
        apps.PinChanged -= OnPinChanged;
        Workspace.Changed -= OnWorkspaceChanged;
        Dock.ManageWindowRequested -= ShowWindowManager;
        Dock.NoticeReported -= OnDockNotice;
        Application.Current.Activated -= OnApplicationActivated;
        windowTracker?.Dispose();
        platform?.Dispose();
        CloseBackdrop();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (loaded)
        {
            return;
        }

        loaded = true;
        session.Changed += OnSettingsChanged;
        notifications.Changed += UpdateSystemBadge;
        apps.CatalogChanged += Dock.Refresh;
        apps.PinChanged += OnPinChanged;
        Workspace.Changed += OnWorkspaceChanged;
        Dock.ManageWindowRequested += ShowWindowManager;
        Dock.NoticeReported += OnDockNotice;
        Application.Current.Activated += OnApplicationActivated;
        windowTracker = new WindowTracker();
        windowTracker.Changed += OnWindowsChanged;
        clockTimer.Tick += (_, _) => UpdateClock();
        UpdateClock();
        clockTimer.Start();
        ApplyLayout();
        ApplyWidgetLayout();
        windowTracker.Refresh();
        workspaceTimer.Tick += (_, _) =>
        {
            Workspace.Poll();
            if (windowTracker.NeedsPolling) windowTracker.Refresh();
        };
        workspaceTimer.Start();
        UpdatePowerNotice();
        if (recovery.Previous.Count > 0)
            notifications.Publish("Workspace recovery", "An earlier workspace was interrupted. Open Recovery to see its saved scratch locations.");
        if (session.Notice is { } notice) notifications.Publish("Appearance", notice);
        _ = apps.RefreshAsync();
    }

    private void UpdatePowerNotice()
    {
        var power = SystemStatus.ReadPower();
        if (power.HasBattery is null) return;
        if (power.IsLow && !lowBattery)
            notifications.Publish("Low battery", $"{power.Charge}% remaining. Connect your charger.");
        lowBattery = power.IsLow;
    }

    private void OnPinChanged(string message) => notifications.Publish("Dock", message);
    private void OnDockNotice(string message) => notifications.Publish("Apps and windows", message);

    private void UpdateSystemBadge()
    {
        int count = notifications.Unread;
        SystemUnread.Text = count.ToString(CultureInfo.CurrentCulture);
        SystemUnread.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetItemStatus(SystemButton, count > 0 ? $"{count} unread" : string.Empty);
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        Clock.Text = $"{now.ToString("ddd, MMM d", CultureInfo.CurrentCulture)}  ·  {now.ToString("t", CultureInfo.CurrentCulture)}";
        Widgets.UpdateDate(now);
        clockTimer.Interval = TimeSpan.FromMilliseconds(60_000 - now.Second * 1000 - now.Millisecond);
    }

    private void OnPanelSizeChanged(object sender, SizeChangedEventArgs e) =>
        PanelBrand.Visibility = e.NewSize.Width < 810 ? Visibility.Collapsed : Visibility.Visible;

    private void OnEmergencyExit() => Dispatcher.InvokeAsync(() =>
    {
        if (!closing)
        {
            Close();
        }
    });

    private void OnActivitiesShortcut() => Dispatcher.InvokeAsync(() =>
    {
        if (closing || appearance is not null || !Workspace.CanHideSelected()) return;
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        if (Activate()) ToggleActivities();
    });

    private void OnSettingsChanged()
    {
        if (session.Mode != appliedMode)
        {
            ApplyLayout();
        }

        ApplyWidgetLayout();
        Dock.Refresh();
    }

    private void ApplyWidgetLayout()
    {
        Dock.HorizontalAlignment = session.Settings.DockPosition switch
        {
            DockPosition.Left => HorizontalAlignment.Left,
            DockPosition.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };
        Widgets.HorizontalAlignment = session.Settings.WidgetSide == WidgetSide.Left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        RefreshWidgets();
    }

    private void RefreshWidgets() => Widgets.Configure(session.Widgets, !closing && WindowState != WindowState.Minimized &&
        LauncherHost.Content is null && Workspace.Visibility != Visibility.Visible);

    private void OnWorkspaceChanged()
    {
        RefreshWidgets();
        RefreshWindowSnapshot();
    }

    private void OnApplicationActivated(object? sender, EventArgs e)
    {
        SetDesktopVisible(true);
        RefreshWindowSnapshot();
    }

    private void ToggleDesktop(object sender, RoutedEventArgs e)
    {
        if (!desktopVisible || Workspace.CanHideSelected()) SetDesktopVisible(!desktopVisible);
    }

    private void SetDesktopVisible(bool visible)
    {
        if (closing || desktopVisible == visible)
        {
            return;
        }

        desktopVisible = visible;
        if (session.Mode != DesktopMode.Windowed && WindowState == WindowState.Normal)
        {
            ApplyLayout();
        }
    }

    private void QueueDesktopPlacement()
    {
        if (!loaded || closing || displayUpdateQueued || session.Mode == DesktopMode.Windowed)
        {
            return;
        }

        displayUpdateQueued = true;
        Dispatcher.InvokeAsync(() =>
        {
            displayUpdateQueued = false;
            if (!closing && session.Mode != DesktopMode.Windowed && WindowState == WindowState.Normal)
            {
                ApplyLayout();
            }
        }, DispatcherPriority.Background);
    }

    private void ApplyLayout()
    {
        DesktopMode mode = session.Mode;
        placementFailed = false;
        if (mode == DesktopMode.Windowed)
        {
            CloseBackdrop();
            if (appliedMode != mode)
            {
                ConfigureWindowed();
            }
        }
        else
        {
            if (appliedMode != mode || backdrop is null)
            {
                WindowState = WindowState.Normal;
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                MinWidth = 0;
                MinHeight = 0;
                Width = double.NaN;
            }

            if (backdrop is null)
            {
                backdrop = new BackdropWindow(session);
                backdrop.Show();
            }

            WallpaperView.Visibility = desktopVisible ? Visibility.Visible : Visibility.Collapsed;
            Height = desktopVisible ? double.NaN : PanelHeight;
            int? height = desktopVisible ? null : (int)Math.Round(PanelHeight * VisualTreeHelper.GetDpi(this).DpiScaleY);
            nint handle = new WindowInteropHelper(this).Handle;
            DesktopMode shellMode = desktopVisible ? mode : DesktopMode.WorkArea;
            if (!backdrop.Place(mode) || !ShellPlatform.PlaceShell(handle, shellMode, height))
            {
                placementFailed = true;
                CloseBackdrop();
                ConfigureWindowed();
            }
        }

        appliedMode = mode;
        UpdateChromeMargins(mode == DesktopMode.Fullscreen && desktopVisible && !placementFailed);
        DesktopButton.Visibility = mode == DesktopMode.Windowed || placementFailed ? Visibility.Collapsed : Visibility.Visible;
        DesktopButton.Content = desktopVisible ? "_Hide desktop" : "_Show desktop";
        appearance?.UpdateSessionStatus(placementFailed, platform?.ShortcutAvailable == true);
        Dock.Refresh();
    }

    private void UpdateChromeMargins(bool coversMonitor)
    {
        var insets = coversMonitor ? ShellPlatform.GetWorkAreaInsets() : default;
        var dpi = VisualTreeHelper.GetDpi(this);
        var left = insets.Left / dpi.DpiScaleX;
        var right = insets.Right / dpi.DpiScaleX;
        var top = insets.Top / dpi.DpiScaleY;
        var bottom = insets.Bottom / dpi.DpiScaleY;
        TopPanel.Margin = new Thickness(left, top, right, 0);
        Dock.Margin = new Thickness(16 + left, 0, 16 + right, 20 + bottom);
        WorkspaceLayer.Margin = new Thickness(16 + left, 8, 16 + right, 8);
        Widgets.Margin = WorkspaceLayer.Margin;
        LauncherHost.Margin = new Thickness(left, 0, right, bottom);
    }

    private void ConfigureWindowed()
    {
        WindowStyle = WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.CanResize;
        WindowState = WindowState.Normal;
        WallpaperView.Visibility = Visibility.Visible;
        var work = SystemParameters.WorkArea;
        MinWidth = Math.Min(640, work.Width);
        MinHeight = Math.Min(300, work.Height);
        Width = Math.Min(920, work.Width);
        Height = Math.Min(565, work.Height);
        Left = work.Left + (work.Width - Width) / 2;
        Top = work.Top + (work.Height - Height) / 2;
    }

    private void CloseBackdrop()
    {
        backdrop?.Close();
        backdrop = null;
    }

    private void OpenAppearance(object sender, RoutedEventArgs e)
    {
        if (appearance is not null)
        {
            appearance.Activate();
            return;
        }

        SetDesktopVisible(true);
        appearance = new AppearanceWindow(session) { Owner = this };
        appearance.UpdateSessionStatus(placementFailed, platform?.ShortcutAvailable == true);
        appearance.Closed += (_, _) => appearance = null;
        appearance.ShowDialog();
    }

    private void OpenFiles(object sender, RoutedEventArgs e)
    {
        if (LauncherHost.Content is FilesPanel { IsVisible: true })
        {
            CloseOverlay();
            return;
        }

        SetDesktopVisible(true);
        var files = new FilesPanel(lastFolder);
        files.FolderChanged += folder => lastFolder = folder;
        files.Finished += CloseOverlay;
        ShowOverlay(files);
    }

    private void ExitDesktop(object sender, RoutedEventArgs e) => Close();

    private void OpenApps(object sender, RoutedEventArgs e)
    {
        SetDesktopVisible(true);
        if (LauncherHost.Content is AppLauncher)
        {
            CloseOverlay();
            return;
        }

        ShowAppLauncher();
    }

    private void ShowAppLauncher(ActivitiesOverview? overview = null)
    {
        var launcher = new AppLauncher(apps, showGrid: overview is not null);
        launcher.Finished += () =>
        {
            if (overview is not null && launcher.RequestedApp is null && launcher.RequestedFile is null)
            {
                overview.SetWindows(windowTracker?.Windows ?? [], Workspace.DockApps);
                ShowOverlay(overview);
                return;
            }

            CloseOverlay();
            if (launcher.RequestedApp is { } app) OpenInstalledApp(app);
            else if (launcher.RequestedFile is { } file) Dock.Report(AppCatalog.OpenFile(file));
        };
        ShowOverlay(launcher);
    }

    private void OpenActivities(object sender, RoutedEventArgs e) => ToggleActivities();

    private void ToggleActivities()
    {
        if (LauncherHost.Content is ActivitiesOverview { IsVisible: true })
        {
            CloseOverlay();
            return;
        }

        SetDesktopVisible(true);
        var overview = new ActivitiesOverview(apps, windowGroups, Workspace.TrySelectTab);
        overview.Finished += CloseOverlay;
        overview.ShowApps += () => ShowAppLauncher(overview);
        overview.ManageWindow += ShowWindowManager;
        overview.SetWindows(windowTracker?.Windows ?? [], Workspace.DockApps);
        ShowOverlay(overview);
    }

    private void OpenWindows(object sender, RoutedEventArgs e)
    {
        if (LauncherHost.Content is WindowManager) CloseOverlay();
        else ShowWindowManager();
    }

    private void OpenSystemPanel(object sender, RoutedEventArgs e)
    {
        if (LauncherHost.Content is SystemPanel { IsVisible: true })
        {
            CloseOverlay();
            return;
        }

        SetDesktopVisible(true);
        var panel = new SystemPanel(notifications);
        panel.Finished += CloseOverlay;
        ShowOverlay(panel);
    }

    private void OpenRecovery(object sender, RoutedEventArgs e)
    {
        if (recovery.Previous.Count == 0) return;
        SetDesktopVisible(true);
        var menu = new ContextMenu { PlacementTarget = RecoveryButton, Placement = PlacementMode.Bottom,
            Background = (Brush)FindResource("SurfaceBrush"), Foreground = (Brush)FindResource("TextBrush") };
        menu.Items.Add(new MenuItem { Header = "Saved files from the interrupted workspace", IsEnabled = false });
        foreach (var entry in recovery.Previous)
        {
            var item = new MenuItem { Header = $"Open {entry.Name} scratch location · {entry.Marker}" };
            item.Click += (_, _) => OpenRecoveredLocation(entry);
            menu.Items.Add(item);
        }

        menu.Items.Add(new Separator());
        var dismiss = new MenuItem { Header = "Clear recovery list" };
        dismiss.Click += (_, _) =>
        {
            try
            {
                recovery.DismissPrevious();
                RecoveryButton.Visibility = Visibility.Collapsed;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Dock.Report("The recovery list could not be cleared.");
            }
        };
        menu.Items.Add(dismiss);
        menu.IsOpen = true;
    }

    private void OpenRecoveredLocation(WorkspaceRecoveryEntry entry)
    {
        if (File.Exists(entry.ScratchPath))
        {
            Dock.Report(AppCatalog.OpenFile(entry.ScratchPath));
            return;
        }

        if (!Directory.Exists(entry.DirectoryPath))
        {
            Dock.Report("The scratch location is no longer available.");
            return;
        }

        try { using var process = Process.Start(new ProcessStartInfo(entry.DirectoryPath) { UseShellExecute = true }); }
        catch (Win32Exception error) { Dock.Report($"Could not open the scratch folder. {error.Message}"); }
    }

    private void ShowWindowManager(RunningWindow? selection = null)
    {
        SetDesktopVisible(true);
        var manager = new WindowManager();
        manager.Finished += CloseOverlay;
        manager.ActionCompleted += RefreshWindowSnapshot;
        manager.SetWindows(windowTracker?.Windows ?? [], selection);
        ShowOverlay(manager);
    }

    private void OnWindowsChanged()
    {
        if (closing || windowTracker is null) return;
        var tabs = Workspace.DockApps;
        apps.UpdateWindows(windowTracker.Windows);
        windowGroups.RemoveClosedWindows(tabs);
        if (LauncherHost.Content is WindowManager manager) manager.SetWindows(windowTracker.Windows);
        if (LauncherHost.Content is ActivitiesOverview overview) overview.SetWindows(windowTracker.Windows, tabs);
        Dock.Refresh();
    }

    private void RefreshWindowSnapshot() => windowTracker?.Refresh();

    private void ShowOverlay(FrameworkElement content)
    {
        if (!Workspace.CanHideSelected()) return;
        // Native child windows sit above WPF overlays.
        WorkspaceLayer.Visibility = Visibility.Hidden;
        LauncherLayer.Visibility = Visibility.Visible;
        LauncherHost.Content = content;
        RefreshWidgets();
    }

    private void CloseOverlay()
    {
        var returnFocus = LauncherHost.Content switch
        {
            WindowManager => WindowsButton,
            SystemPanel => SystemButton,
            FilesPanel => FilesButton,
            ActivitiesOverview or AppLauncher { IsGrid: true } => ActivitiesButton,
            _ => AppsButton
        };
        LauncherHost.Content = null;
        LauncherLayer.Visibility = Visibility.Collapsed;
        WorkspaceLayer.Visibility = Visibility.Visible;
        RefreshWidgets();
        if (!closing) returnFocus.Focus();
    }

    internal void OpenInstalledApp(InstalledApp app)
    {
        if (!TryOpenInWorkspace(app)) Dock.Report(AppCatalog.Launch(app));
    }

    private bool TryOpenInWorkspace(InstalledApp app)
    {
        if (EmbeddedAppSupport.Identify(app) is not { } kind) return false;
        SetDesktopVisible(true);
        Dock.Report(null);
        Workspace.Open(app, kind);
        return true;
    }
}
