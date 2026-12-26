using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Obsidian.Desktop.Windows;

namespace Obsidian.Desktop.Presentation;

public partial class AppDock : UserControl
{
    private Applications? apps;
    private HostedWorkspace? workspace;
    private Func<InstalledApp, bool>? openInWorkspace;
    private IReadOnlyList<DockEntry> entries = [];
    private ContextMenu? openMenu;
    private bool activating;
    internal event Action<RunningWindow>? ManageWindowRequested;
    internal event Action<string>? NoticeReported;

    public AppDock()
    {
        InitializeComponent();
    }

    internal void Initialize(Applications applications, HostedWorkspace hostedWorkspace, Func<InstalledApp, bool> tryOpen)
    {
        apps = applications;
        workspace = hostedWorkspace;
        openInWorkspace = tryOpen;
    }

    internal void Refresh()
    {
        if (apps is null || !IsVisible || openMenu?.IsOpen == true)
        {
            return;
        }

        var next = apps.GetDockEntries(workspace?.DockApps ?? []);
        if (entries.Count == next.Count && entries.Zip(next).All(pair => SameEntry(pair.First, pair.Second)))
        {
            return;
        }

        entries = next;
        DockItems.ItemsSource = entries;
        DockFrame.Visibility = entries.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void Report(string? message)
    {
        StatusText.Text = message;
        StatusPanel.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        if (!string.IsNullOrEmpty(message)) NoticeReported?.Invoke(message);
    }

    private static bool SameEntry(DockEntry first, DockEntry second) => first.Id == second.Id && first.Name == second.Name &&
        first.State == second.State && first.App == second.App && first.Pinned == second.Pinned &&
        first.Highlighted == second.Highlighted && first.Windows.SequenceEqual(second.Windows);

    private async void OpenDockItem(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: DockEntry entry } button)
        {
            return;
        }

        if (entry.App is { } supported && openInWorkspace?.Invoke(supported) == true)
        {
            return;
        }

        if (entry.Windows.Count > 1)
        {
            ShowMenu(button, entry, includeActions: false);
        }
        else if (entry.Windows.Count == 1)
        {
            await Activate(entry.Windows[0]);
        }
        else
        {
            Report(entry.App is { } app ? AppCatalog.Launch(app) : $"{entry.Name} is unavailable. Refresh the Apps list or unpin it.");
        }
    }

    private void OpenDockOptions(object sender, ContextMenuEventArgs e)
    {
        if (sender is Button { DataContext: DockEntry entry } button)
        {
            e.Handled = true;
            ShowMenu(button, entry, includeActions: true);
        }
    }

    private void OnItemKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Apps && sender is Button { DataContext: DockEntry entry } button)
        {
            e.Handled = true;
            ShowMenu(button, entry, includeActions: true);
        }
    }

    private void ShowMenu(Button button, DockEntry entry, bool includeActions)
    {
        openMenu?.SetCurrentValue(ContextMenu.IsOpenProperty, false);
        var menu = new ContextMenu
        {
            PlacementTarget = button,
            Placement = PlacementMode.Top,
            Background = (System.Windows.Media.Brush)FindResource("SurfaceBrush"),
            Foreground = (System.Windows.Media.Brush)FindResource("TextBrush"),
            BorderBrush = (System.Windows.Media.Brush)FindResource("BorderBrush"),
            MaxWidth = 540,
            MaxHeight = Math.Min(460, SystemParameters.WorkArea.Height)
        };

        foreach (var window in entry.Windows)
        {
            var item = new MenuItem { Header = window.Minimized ? $"{window.Title} (minimized)" : window.Title };
            item.Click += async (_, _) =>
            {
                menu.IsOpen = false;
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Input);
                await Activate(window);
            };
            menu.Items.Add(item);
        }

        if (includeActions)
        {
            if (menu.Items.Count != 0 && (entry.App is not null || entry.Pinned)) menu.Items.Add(new Separator());
            if (entry.Windows.FirstOrDefault() is { } first)
            {
                var manage = new MenuItem { Header = "Window controls" };
                manage.Click += (_, _) =>
                {
                    menu.IsOpen = false;
                    Dispatcher.InvokeAsync(() => ManageWindowRequested?.Invoke(first));
                };
                menu.Items.Add(manage);
            }

            if (entry.App is { } app)
            {
                var launch = new MenuItem { Header = EmbeddedAppSupport.Identify(app) is not null ? "Open in Windows" : "Open new" };
                launch.Click += (_, _) => Report(AppCatalog.Launch(app));
                menu.Items.Add(launch);
            }

            if (entry.App is not null || entry.Pinned)
            {
                var pin = new MenuItem { Header = entry.Pinned ? "Unpin from dock" : "Pin to dock" };
                pin.Click += (_, _) => Report(apps?.TogglePin(entry.Id, entry.Name));
                menu.Items.Add(pin);
            }
        }

        menu.Closed += (_, _) =>
        {
            if (openMenu == menu) openMenu = null;
            Dispatcher.InvokeAsync(Refresh);
        };
        openMenu = menu;
        menu.IsOpen = true;
    }

    private async Task Activate(RunningWindow window)
    {
        if (activating) return;
        activating = true;
        try { Report(await RunningWindows.ActivateAsync(window)); }
        finally { activating = false; Refresh(); }
    }
}
