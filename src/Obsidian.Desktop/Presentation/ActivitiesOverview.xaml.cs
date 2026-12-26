using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Obsidian.Desktop.Windows;
using Obsidian.WindowHosting;

namespace Obsidian.Desktop.Presentation;

public partial class ActivitiesOverview : UserControl
{
    private sealed class ActivityItem(ActivityWindowId id, string title, string? state, string? group,
        InstalledApp? app, RunningWindow? window = null)
    {
        private ImageSource? windowIcon;
        private bool iconRead;
        internal ActivityWindowId Id { get; } = id;
        internal RunningWindow? Window { get; } = window;
        internal string? Group { get; } = group;
        internal string? AppName { get; } = app?.Name ?? Path.GetFileNameWithoutExtension(window?.Executable);
        public InstalledApp? App { get; } = app;
        public string Title { get; } = title;
        public string Initial => StringInfo.GetNextTextElement(Title);
        public string Detail => string.Join(" · ", new[] { AppName == Title ? null : AppName, state, Group }.OfType<string>());
        public override string ToString() => string.IsNullOrEmpty(Detail) ? Title : $"{Title}, {Detail}";

        public ImageSource? WindowIcon
        {
            get
            {
                if (!iconRead && App is null && Window is { } target)
                {
                    windowIcon = WindowThumbnail.ReadClassIcon(target);
                    iconRead = true;
                }
                return windowIcon;
            }
        }
    }

    private readonly Applications apps;
    private readonly WindowGroups groups;
    private readonly Func<long, bool> selectHostedTab;
    private IReadOnlyList<RunningWindow> windows = [];
    private IReadOnlyList<HostedDockApp> tabs = [];
    private WindowThumbnail? thumbnail;
    private WindowIdentity? thumbnailSource;
    private bool ready;
    private bool updating;
    private bool switching;
    private string? editingName;
    private string? notice;

    internal event Action? Finished;
    internal event Action? ShowApps;
    internal event Action<RunningWindow>? ManageWindow;

    internal ActivitiesOverview(Applications apps, WindowGroups groups, Func<long, bool> selectHostedTab)
    {
        this.apps = apps;
        this.groups = groups;
        this.selectHostedTab = selectHostedTab;
        InitializeComponent();
    }

    private ActivityItem? Selected => Results.SelectedItem as ActivityItem;

    internal void SetWindows(IReadOnlyList<RunningWindow> current, IReadOnlyList<HostedDockApp> hosted)
    {
        bool changed = !windows.SequenceEqual(current) || !tabs.SequenceEqual(hosted);
        windows = current;
        tabs = hosted;
        if (ready && changed) RefreshResults();
        else UpdatePreview();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (ready) return;
        ready = true;
        apps.CatalogChanged += RefreshResults;
        LayoutUpdated += OnPreviewLayout;
        IsVisibleChanged += OnVisibilityChanged;
        Unloaded += OnUnloaded;
        RefreshResults();
        SearchBox.Focus();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ready = false;
        apps.CatalogChanged -= RefreshResults;
        LayoutUpdated -= OnPreviewLayout;
        IsVisibleChanged -= OnVisibilityChanged;
        Unloaded -= OnUnloaded;
        ClearThumbnail();
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (!ready) return;
        notice = null;
        RefreshResults();
    }

    private void RefreshResults()
    {
        string query = SearchBox.Text.Trim();
        string[] terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        GroupLabel.Text = groups.Selected ?? "All windows";
        AutomationProperties.SetName(GroupsButton, $"Window groups, {GroupLabel.Text}");

        var standalone = windows.Select(window =>
        {
            var id = new ActivityWindowId(window.Identity);
            return new ActivityItem(id, window.Title, window.Minimized ? "Minimized" : null,
                groups.GroupFor(id), apps.FindInstalledApp(window), window);
        });
        var embedded = tabs.Select(tab =>
        {
            var id = new ActivityWindowId(TabId: tab.TabId);
            return new ActivityItem(id, tab.App.Name, tab.Attached ? "Inside OBSIDIAN" : "Workspace tab", groups.GroupFor(id), tab.App);
        });

        var items = embedded.Concat(standalone)
            .Where(item => (groups.Selected is null || item.Group == groups.Selected) && terms.All(term =>
                item.Title.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
                item.AppName?.Contains(term, StringComparison.CurrentCultureIgnoreCase) == true))
            .OrderByDescending(item => item.Title.StartsWith(query, StringComparison.CurrentCultureIgnoreCase))
            .ThenBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
        var selection = Selected?.Id;
        bool listFocused = Results.IsKeyboardFocusWithin;
        updating = true;
        try
        {
            Results.ItemsSource = items;
            Results.SelectedItem = items.FirstOrDefault(item => item.Id == selection) ?? items.FirstOrDefault();
        }
        finally { updating = false; }

        if (Results.SelectedItem is { } selected)
        {
            Results.ScrollIntoView(selected);
            if (listFocused)
            {
                Results.UpdateLayout();
                if (Results.ItemContainerGenerator.ContainerFromItem(selected) is ListBoxItem row) row.Focus();
            }
        }
        else if (listFocused) SearchBox.Focus();

        UpdateSelection();
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready || updating) return;
        notice = null;
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        SwitchButton.IsEnabled = AssignButton.IsEnabled = Selected is not null && !switching;
        ManageButton.IsEnabled = Selected?.Window is not null && !switching;
        PreviewTitle.Text = Selected?.Title ?? "Preview";
        int count = Results.Items.Count;
        Status.Text = notice ?? (count == 0
            ? SearchBox.Text.Trim().Length > 0 ? "No windows match your search." : groups.Selected is null
                ? "No open windows." : "This group has no open windows."
            : count == 1 ? "1 window" : $"{count} windows");
        UpdatePreview();
    }

    private void OnPreviewLayout(object? sender, EventArgs e) => UpdatePreview();
    private void OnVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e) => UpdatePreview();

    private void UpdatePreview()
    {
        if (!ready || !IsVisible)
        {
            ClearThumbnail();
            return;
        }

        if (Selected?.Window is not { Minimized: false } window || !RunningWindows.IsCurrent(window))
        {
            ClearThumbnail();
            ShowPreviewHint(Selected switch
            {
                null => "Select a window to see its preview.",
                { Window: null } => "Switch to this workspace tab to view it.",
                { Window.Minimized: true } => "Preview unavailable while minimized.",
                _ => "Preview unavailable."
            });
            return;
        }

        if (thumbnailSource != window.Identity) ClearThumbnail();
        if (PreviewSlot.ActualWidth < 3 || PreviewSlot.ActualHeight < 3 ||
            PresentationSource.FromVisual(this) is not HwndSource { RootVisual: Visual root } source) return;

        if (thumbnailSource is null)
        {
            thumbnailSource = window.Identity;
            thumbnail = WindowThumbnail.Register(source.Handle, window);
        }

        var origin = root.PointToScreen(new Point());
        var start = PreviewSlot.PointToScreen(new Point(1, 1)) - origin;
        var end = PreviewSlot.PointToScreen(new Point(PreviewSlot.ActualWidth - 1, PreviewSlot.ActualHeight - 1)) - origin;
        var bounds = new WindowBounds((int)Math.Ceiling(start.X), (int)Math.Ceiling(start.Y), (int)Math.Floor(end.X), (int)Math.Floor(end.Y));
        if (thumbnail?.Place(bounds) == true) PreviewHint.Visibility = Visibility.Hidden;
        else
        {
            thumbnail?.Dispose();
            thumbnail = null;
            ShowPreviewHint("Preview unavailable.");
        }
    }

    private void ShowPreviewHint(string message)
    {
        PreviewHint.Text = message;
        PreviewHint.Visibility = Visibility.Visible;
    }

    private void ClearThumbnail()
    {
        thumbnail?.Dispose();
        thumbnail = null;
        thumbnailSource = null;
    }

    private void OnOpenGroups(object sender, RoutedEventArgs e)
    {
        var menu = MakeMenu(GroupsButton);
        AddMenuItem(menu, "All windows", () => ChooseGroup(null), isSelected: groups.Selected is null);
        foreach (string group in groups.Names)
            AddMenuItem(menu, group, () => ChooseGroup(group), isSelected: groups.Selected == group);

        menu.Items.Add(new Separator());
        AddMenuItem(menu, "New group…", () => EditName(null));
        if (groups.Selected is { } selected)
        {
            AddMenuItem(menu, "Rename group…", () => EditName(selected));
            AddMenuItem(menu, "Delete group", () =>
            {
                groups.Delete(selected);
                notice = $"Deleted {selected}. Its windows are now ungrouped.";
                RefreshResults();
            });
        }
        menu.IsOpen = true;
    }

    private void ChooseGroup(string? group)
    {
        groups.Selected = group;
        notice = null;
        RefreshResults();
    }

    private void OnAssignGroup(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item) return;
        var menu = MakeMenu(AssignButton);
        AddMenuItem(menu, "Ungrouped", () => Assign(item, null), isSelected: item.Group is null);
        foreach (string group in groups.Names)
            AddMenuItem(menu, group, () => Assign(item, group), isSelected: group == item.Group);
        if (groups.Names.Count == 0)
        {
            menu.Items.Add(new Separator());
            AddMenuItem(menu, "New group…", () => EditName(null));
        }
        menu.IsOpen = true;
    }

    private void Assign(ActivityItem item, string? group)
    {
        bool available = item.Window is { } window ? RunningWindows.IsCurrent(window) : tabs.Any(tab => tab.TabId == item.Id.TabId);
        if (!available)
        {
            notice = "That window is no longer available.";
            UpdateSelection();
            return;
        }

        groups.Assign(item.Id, group);
        notice = group is null ? $"Removed {item.Title} from its group." : $"Assigned {item.Title} to {group}.";
        RefreshResults();
    }

    private ContextMenu MakeMenu(Button button) => new()
    {
        PlacementTarget = button, Placement = PlacementMode.Bottom,
        Background = (Brush)FindResource("SurfaceBrush"), Foreground = (Brush)FindResource("TextBrush"),
        BorderBrush = (Brush)FindResource("BorderBrush"), MaxHeight = Math.Min(320, SystemParameters.WorkArea.Height)
    };

    private static void AddMenuItem(ContextMenu menu, string title, Action action, bool? isSelected = null)
    {
        var item = new MenuItem { Header = new TextBlock { Text = title }, IsCheckable = isSelected.HasValue, IsChecked = isSelected == true };
        AutomationProperties.SetName(item, title);
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    private void EditName(string? original)
    {
        editingName = original;
        NameEditor.Visibility = Visibility.Visible;
        NameBox.Text = original ?? string.Empty;
        Dispatcher.InvokeAsync(() => { NameBox.Focus(); NameBox.SelectAll(); }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void OnSaveName(object sender, RoutedEventArgs e) => SaveName();

    private void SaveName()
    {
        string? error = groups.SaveName(NameBox.Text, editingName);
        if (error is not null)
        {
            notice = error;
            UpdateSelection();
            NameBox.Focus();
            return;
        }
        notice = editingName is null ? $"Created {NameBox.Text.Trim()}." : $"Renamed the group to {NameBox.Text.Trim()}.";
        CloseNameEditor();
        RefreshResults();
    }

    private void OnCancelName(object sender, RoutedEventArgs e) => CloseNameEditor();

    private void CloseNameEditor()
    {
        NameEditor.Visibility = Visibility.Collapsed;
        editingName = null;
        GroupsButton.Focus();
    }

    private void OnOpenApps(object sender, RoutedEventArgs e) => ShowApps?.Invoke();
    private void OnDone(object sender, RoutedEventArgs e) => Finished?.Invoke();

    private void OnManage(object sender, RoutedEventArgs e)
    {
        if (Selected?.Window is { } window) ManageWindow?.Invoke(window);
    }

    private async void OnSwitch(object sender, RoutedEventArgs e) => await SwitchSelection();

    private async void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Results, source) is ListBoxItem)
            await SwitchSelection();
    }

    private async Task SwitchSelection()
    {
        if (switching || Selected is not { } item) return;
        switching = true;
        UpdateSelection();
        try
        {
            notice = item.Window is { } window ? await RunningWindows.ActivateAsync(window) :
                selectHostedTab(item.Id.TabId) ? null : "Could not switch to that workspace tab.";
            if (notice is null && IsVisible) Finished?.Invoke();
        }
        finally
        {
            switching = false;
            UpdateSelection();
        }
    }

    private async void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (NameEditor.IsVisible) CloseNameEditor();
            else Finished?.Invoke();
        }
        else if (e.Key == Key.Enter && NameBox.IsKeyboardFocused)
        {
            e.Handled = true;
            SaveName();
        }
        else if (e.Key == Key.Enter && (SearchBox.IsKeyboardFocused || Results.IsKeyboardFocusWithin))
        {
            e.Handled = true;
            await SwitchSelection();
        }
        else if (SearchBox.IsKeyboardFocused && Results.Items.Count > 0 && e.Key is Key.Up or Key.Down)
        {
            int step = e.Key == Key.Up ? -1 : 1;
            Results.SelectedIndex = Math.Clamp(Results.SelectedIndex + step, 0, Results.Items.Count - 1);
            Results.ScrollIntoView(Results.SelectedItem);
            e.Handled = true;
        }
    }
}
