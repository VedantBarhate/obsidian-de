using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Obsidian.Desktop.Windows;

namespace Obsidian.Desktop.Presentation;

public partial class AppLauncher : UserControl
{
    private readonly Applications apps;
    private bool ready;

    internal AppLauncher(Applications apps, bool showGrid = false)
    {
        this.apps = apps;
        InitializeComponent();
        IsGrid = showGrid;
        if (showGrid)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
            MaxWidth = 940;
            CloseButton.Content = "_Back to Activities";
            Results.ItemsPanel = (ItemsPanelTemplate)FindResource("AppGridPanel");
            Results.ItemContainerStyle = (Style)FindResource("AppGridTile");
            Results.ItemTemplate = (DataTemplate)FindResource("AppGridEntry");
            Results.SetValue(ScrollViewer.CanContentScrollProperty, false);
        }
        Unloaded += (_, _) =>
        {
            ready = false;
            apps.CatalogChanged -= UpdateResults;
        };
    }

    internal bool IsGrid { get; }
    internal InstalledApp? RequestedApp { get; private set; }
    internal string? RequestedFile { get; private set; }
    internal event Action? Finished;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ready = true;
        apps.CatalogChanged += UpdateResults;
        if (!apps.HasLoaded) _ = apps.RefreshAsync();
        UpdateResults();
        SearchBox.Focus();
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (ready) UpdateResults();
    }

    private void UpdateResults()
    {
        string query = SearchBox.Text.Trim();
        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var results = apps.Catalog.Where(app => terms.All(term => app.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase)))
            .OrderByDescending(app => app.Name.Equals(query, StringComparison.CurrentCultureIgnoreCase))
            .ThenByDescending(app => app.Name.StartsWith(query, StringComparison.CurrentCultureIgnoreCase)).ToArray();
        Results.ItemsSource = results;
        Results.SelectedIndex = results.Length == 0 ? -1 : 0;
        if (Results.SelectedItem is { } selected) Results.ScrollIntoView(selected);
        Status.Text = apps.IsLoading ? "Loading installed apps…" : apps.DiscoveryError ??
            (results.Length == 0 ? "No installed apps match your search." : $"{results.Length} {(results.Length == 1 ? "app" : "apps")}");
        UpdateSelection();
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ready) UpdateSelection();
    }

    private void UpdateSelection()
    {
        var app = Results.SelectedItem as InstalledApp;
        PinButton.IsEnabled = LaunchButton.IsEnabled = app is not null;
        PinButton.Content = app is not null && apps.IsPinned(app.Id) ? "Un_pin from dock" : "_Pin to dock";
        LaunchButton.Content = app is not null && EmbeddedAppSupport.Identify(app) is not null
            ? "_Open inside OBSIDIAN" : "_Open in Windows";
    }

    private void PinSelected(object sender, RoutedEventArgs e)
    {
        if (Results.SelectedItem is not InstalledApp app) return;
        Status.Text = apps.TogglePin(app.Id, app.Name) ?? (apps.IsPinned(app.Id)
            ? $"Pinned {app.Name} to the dock." : $"Unpinned {app.Name}.");
        UpdateSelection();
    }

    private void RefreshCatalog(object sender, RoutedEventArgs e)
    {
        _ = apps.RefreshAsync();
        Status.Text = "Refreshing installed apps…";
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Finished?.Invoke();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && (SearchBox.IsKeyboardFocused || Results.IsKeyboardFocusWithin))
        {
            OpenSelection();
            e.Handled = true;
        }
        else if (SearchBox.IsKeyboardFocused && Results.Items.Count > 0 && e.Key is Key.Up or Key.Down)
        {
            int step = e.Key == Key.Up ? -1 : 1;
            Results.SelectedIndex = Math.Clamp(Results.SelectedIndex + step, 0, Results.Items.Count - 1);
            Results.ScrollIntoView(Results.SelectedItem);
            e.Handled = true;
        }
    }

    private void OpenSelected(object sender, RoutedEventArgs e) => OpenSelection();

    private void OnAppDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Results, source) is ListBoxItem)
        {
            OpenSelection();
        }
    }

    private void OpenSelection()
    {
        if (Results.SelectedItem is InstalledApp app)
        {
            RequestedApp = app;
            Finished?.Invoke();
        }
    }

    private void OpenFile(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Open a file with its Windows app", Filter = "All files (*.*)|*.*" };
        if (picker.ShowDialog(Window.GetWindow(this)) == true)
        {
            RequestedFile = picker.FileName;
            Finished?.Invoke();
        }
    }

    private void CloseLauncher(object sender, RoutedEventArgs e) => Finished?.Invoke();
}
