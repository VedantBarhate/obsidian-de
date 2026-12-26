using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Obsidian.Desktop.Core;
using Obsidian.Desktop.Windows;

namespace Obsidian.Desktop.Presentation;

public partial class ShellWindow : Window
{
    private const double PanelHeight = 48;
    private readonly DesktopSession session;
    private readonly Applications apps;
    private readonly DispatcherTimer clockTimer = new(DispatcherPriority.Background);
    private readonly DispatcherTimer dockTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
    private ShellPlatform? platform;
    private BackdropWindow? backdrop;
    private AppearanceWindow? appearance;
    private DesktopMode? appliedMode;
    private bool displayUpdateQueued;
    private bool closing;
    private bool loaded;
    private bool placementFailed;
    private bool desktopVisible = true;

    internal ShellWindow(DesktopSession session)
    {
        this.session = session;
        apps = new Applications(session);
        InitializeComponent();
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
        platform.DisplayChanged += QueueDesktopPlacement;
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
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
            CloseApps();
            SetDesktopVisible(true);
            e.Cancel = true;
            return;
        }

        closing = true;
        clockTimer.Stop();
        dockTimer.Stop();
        session.Changed -= OnSettingsChanged;
        apps.CatalogChanged -= Dock.Refresh;
        Workspace.Changed -= Dock.Refresh;
        Application.Current.Activated -= OnApplicationActivated;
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
        apps.CatalogChanged += Dock.Refresh;
        Workspace.Changed += Dock.Refresh;
        Application.Current.Activated += OnApplicationActivated;
        clockTimer.Tick += (_, _) => UpdateClock();
        UpdateClock();
        clockTimer.Start();
        ApplyLayout();
        dockTimer.Tick += (_, _) =>
        {
            Workspace.Poll();
            if (Dock.IsVisible) Dock.Refresh();
            else apps.ObserveForeground(new WindowInteropHelper(this).Handle);
        };
        dockTimer.Start();
        _ = apps.RefreshAsync();
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        Clock.Text = $"{now.ToString("ddd, MMM d", CultureInfo.CurrentCulture)}  ·  {now.ToString("t", CultureInfo.CurrentCulture)}";
        clockTimer.Interval = TimeSpan.FromMilliseconds(60_000 - now.Second * 1000 - now.Millisecond);
    }

    private void OnEmergencyExit() => Dispatcher.InvokeAsync(() =>
    {
        if (!closing)
        {
            Close();
        }
    });

    private void OnSettingsChanged()
    {
        if (session.Mode != appliedMode)
        {
            ApplyLayout();
        }

        Dock.Refresh();
    }

    private void OnApplicationActivated(object? sender, EventArgs e) => SetDesktopVisible(true);

    private void ToggleDesktop(object sender, RoutedEventArgs e) => SetDesktopVisible(!desktopVisible);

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

    private void ExitDesktop(object sender, RoutedEventArgs e) => Close();

    private void OpenApps(object sender, RoutedEventArgs e)
    {
        SetDesktopVisible(true);
        if (LauncherHost.Content is not null)
        {
            CloseApps();
            return;
        }

        var launcher = new AppLauncher(apps);
        launcher.Finished += () =>
        {
            CloseApps();
            if (launcher.RequestedApp is { } app) OpenInstalledApp(app);
            else if (launcher.RequestedFile is { } file) Dock.Report(AppCatalog.OpenFile(file));
        };
        // Native child windows sit above WPF overlays. Hide their viewport while Apps is open.
        WorkspaceLayer.Visibility = Visibility.Hidden;
        LauncherLayer.Visibility = Visibility.Visible;
        LauncherHost.Content = launcher;
    }

    private void CloseApps()
    {
        LauncherHost.Content = null;
        LauncherLayer.Visibility = Visibility.Collapsed;
        WorkspaceLayer.Visibility = Visibility.Visible;
        AppsButton.Focus();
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
