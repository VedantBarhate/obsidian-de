using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;

namespace Obsidian.Stage0;

public partial class ControlWindow : Window
{
    private const int ExitHotKey = 1;
    private BackdropWindow? backdrop;
    private HwndSource? source;
    private bool hotKeyRegistered;
    private bool windowActionInProgress;
    private bool exiting;

    public ControlWindow()
    {
        InitializeComponent();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        nint handle = new WindowInteropHelper(this).Handle;
        source = HwndSource.FromHwnd(handle);
        source.AddHook(HandleWindowMessage);
        hotKeyRegistered = NativeDesktop.RegisterHotKey(handle, ExitHotKey, NativeDesktop.ExitHotKeyModifiers, NativeDesktop.F11);
        ShortcutStatus.Text = hotKeyRegistered
            ? "Emergency exit  Ctrl+Alt+Shift+F11"
            : "The emergency shortcut could not be registered. Use Exit OBSIDIAN.";
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel)
        {
            return;
        }

        exiting = true;
        if (source is not null)
        {
            if (hotKeyRegistered)
            {
                NativeDesktop.UnregisterHotKey(source.Handle, ExitHotKey);
            }

            source.RemoveHook(HandleWindowMessage);
        }
    }

    private nint HandleWindowMessage(nint handle, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeDesktop.HotKeyMessage && wParam == ExitHotKey)
        {
            handled = true;
            Dispatcher.InvokeAsync(Close);
        }

        return 0;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (backdrop is not null)
        {
            return;
        }

        backdrop = new BackdropWindow();
        backdrop.Show();
        UpdateBackdrop();
    }

    private void ChangeBackdrop(object sender, RoutedEventArgs e) => UpdateBackdrop();

    private void UpdateBackdrop()
    {
        if (backdrop is null)
        {
            return;
        }

        bool fullscreen = FullscreenBackdrop.IsChecked == true;
        bool placed = backdrop.Place(fullscreen);
        if (UpdateWindowList())
        {
            ActionStatus.Text = placed ? "Window layers refreshed." : "Windows could not position the backdrop.";
        }
    }

    private void LaunchNotepad(object sender, RoutedEventArgs e) => Launch("notepad.exe", "Notepad");

    private void LaunchExplorer(object sender, RoutedEventArgs e) => Launch("explorer.exe", "File Explorer");

    private void Launch(string executable, string name)
    {
        try
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            using var process = Process.Start(new ProcessStartInfo(Path.Combine(windows, executable))
            {
                UseShellExecute = true
            });
            ActionStatus.Text = $"Asked Windows to open {name}. Refresh the list once the window appears.";
        }
        catch (Win32Exception error)
        {
            ActionStatus.Text = $"Could not open {name}. {error.Message}";
        }
    }

    private void ExitPrototype(object sender, RoutedEventArgs e) => Close();

    private void RefreshWindows(object sender, RoutedEventArgs e)
    {
        if (UpdateWindowList())
        {
            ActionStatus.Text = $"Found {RunningWindows.Items.Count} eligible windows.";
        }
    }

    private bool UpdateWindowList()
    {
        var selected = RunningWindows.SelectedItem as WindowEntry;
        try
        {
            BackdropStatus.Text = backdrop?.Describe();
            var windows = WindowService.ListWindows(backdrop?.Handle ?? 0);
            RunningWindows.ItemsSource = windows;
            if (selected is not null)
            {
                RunningWindows.SelectedItem = windows.FirstOrDefault(window => window.HasSameIdentity(selected));
            }

            return true;
        }
        catch (Win32Exception error)
        {
            RunningWindows.ItemsSource = null;
            ActionStatus.Text = $"Could not list windows. {error.Message}";
            return false;
        }
    }

    private async void ActivateWindow(object sender, RoutedEventArgs e) => await RunWindowAction(WindowService.ActivateAsync);

    private async void MoveWindow(object sender, RoutedEventArgs e) => await RunWindowAction(window => WindowService.ArrangeAsync(window, resize: false));

    private async void ResizeWindow(object sender, RoutedEventArgs e) => await RunWindowAction(window => WindowService.ArrangeAsync(window, resize: true));

    private async void MinimizeWindow(object sender, RoutedEventArgs e) => await RunWindowAction(window => WindowService.ChangeStateAsync(window, NativeDesktop.ShowCommand.Minimize));

    private async void MaximizeWindow(object sender, RoutedEventArgs e) => await RunWindowAction(window => WindowService.ChangeStateAsync(window, NativeDesktop.ShowCommand.Maximize));

    private async void RestoreWindow(object sender, RoutedEventArgs e) => await RunWindowAction(window => WindowService.ChangeStateAsync(window, NativeDesktop.ShowCommand.Restore));

    private async Task RunWindowAction(Func<WindowEntry, Task<string>> action)
    {
        if (windowActionInProgress || RunningWindows.SelectedItem is not WindowEntry selected)
        {
            return;
        }

        windowActionInProgress = true;
        try
        {
            string result = await action(selected);
            if (!exiting && UpdateWindowList())
            {
                ActionStatus.Text = result;
            }
        }
        finally
        {
            windowActionInProgress = false;
        }
    }
}
