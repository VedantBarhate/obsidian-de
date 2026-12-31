using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Obsidian.Desktop.Windows;

namespace Obsidian.Desktop.Presentation;

public partial class FilesPanel : UserControl
{
    private string currentLocation;
    private int navigationVersion;
    internal event Action? Finished;
    internal event Action<string>? FolderChanged;

    internal FilesPanel(string? initialLocation)
    {
        InitializeComponent();
        var places = FolderLocations.List();
        Places.ItemsSource = places;
        currentLocation = initialLocation ?? places.FirstOrDefault(place => place.Name == "Documents")?.Path ?? FolderLocations.ThisPc;
        FolderView.Navigated += OnNavigated;
        FolderView.NavigationFailed += () => Report("Windows could not browse to that folder.");
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        LocationBox.Text = DisplayLocation(currentLocation);
        LocationBox.Focus();
        TravelControls.IsEnabled = FolderView.IsReady;
        if (FolderView.IsReady) await Browse(currentLocation);
        else
        {
            FolderView.Visibility = Visibility.Hidden;
            Report(FolderView.StartupError ?? "The Windows folder view is unavailable. Use Open in Explorer to continue.");
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        navigationVersion++;
        FolderView.Dispose();
    }

    private async Task Browse(string path, bool openSeparately = false)
    {
        LocationBox.Text = DisplayLocation(path);
        bool useExplorer = openSeparately || !FolderView.IsReady;
        int request = ++navigationVersion;
        Report("Opening folder…");
        nint folder = 0;
        try
        {
            folder = await Task.Run(() => ExplorerBrowser.ResolveFolder(path));
            if (request != navigationVersion || !IsLoaded) return;
            if (useExplorer)
            {
                AppCatalog.OpenWithShell(IsThisPc(path) ? FolderLocations.ThisPc : path);
                Report(null);
            }
            else FolderView.Navigate(folder);
        }
        catch (Exception error) when (error is COMException or Win32Exception or UnauthorizedAccessException or
            ArgumentException or FileNotFoundException or DirectoryNotFoundException)
        {
            if (request == navigationVersion && IsLoaded) Report($"Could not open that folder. {error.Message}");
        }
        finally { Marshal.FreeCoTaskMem(folder); }
    }

    private void OnNavigated(string location)
    {
        currentLocation = location;
        LocationBox.Text = DisplayLocation(location);
        FolderChanged?.Invoke(location);
        Report(null);
    }

    private async void OnPlace(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: FolderLocation place }) await Browse(place.Path);
    }

    private void GoBack(object sender, RoutedEventArgs e) => Travel(FolderDirection.Back);
    private void GoForward(object sender, RoutedEventArgs e) => Travel(FolderDirection.Forward);
    private void GoUp(object sender, RoutedEventArgs e) => Travel(FolderDirection.Up);

    private void Travel(FolderDirection direction)
    {
        navigationVersion++;
        try { Report(null); FolderView.Navigate(direction); }
        catch (COMException) { Report("That folder is unavailable in this direction."); }
    }

    private async void OnAddressKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await BrowseAddress();
    }

    private async void GoToAddress(object sender, RoutedEventArgs e) => await BrowseAddress();

    private Task BrowseAddress()
    {
        string? path = AddressPath();
        if (path is not null) return Browse(path);
        Report("Enter a full folder path or choose a place.");
        return Task.CompletedTask;
    }

    private string? AddressPath()
    {
        string text = LocationBox.Text.Trim().Trim('"');
        if (text.Equals("This PC", StringComparison.OrdinalIgnoreCase) || IsThisPc(text)) return FolderLocations.ThisPc;
        if (text.Equals(DisplayLocation(currentLocation), StringComparison.OrdinalIgnoreCase)) return currentLocation;
        return Path.IsPathFullyQualified(text) ? text : null;
    }

    private async void ChooseFolder(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog { Title = "Choose a folder to browse" };
        if (Path.IsPathFullyQualified(currentLocation)) picker.InitialDirectory = currentLocation;
        if (picker.ShowDialog(Window.GetWindow(this)) == true) await Browse(picker.FolderName);
    }

    private void OpenFile(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Open a file with its Windows app", Filter = "All files (*.*)|*.*" };
        if (Path.IsPathFullyQualified(currentLocation)) picker.InitialDirectory = currentLocation;
        if (picker.ShowDialog(Window.GetWindow(this)) == true) Report(AppCatalog.OpenFile(picker.FileName));
    }

    private async void OpenInExplorer(object sender, RoutedEventArgs e) => await Browse(AddressPath() ?? currentLocation, openSeparately: true);

    private static string DisplayLocation(string path) => IsThisPc(path) ? "This PC" : path;

    private static bool IsThisPc(string path) => path.Equals(FolderLocations.ComputerParsingName, StringComparison.OrdinalIgnoreCase) ||
        path.Equals(FolderLocations.ThisPc, StringComparison.OrdinalIgnoreCase);

    private void Report(string? message)
    {
        FileStatus.Text = message;
        FileStatus.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnDone(object sender, RoutedEventArgs e) => Finished?.Invoke();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Finished?.Invoke();
        }
    }
}
