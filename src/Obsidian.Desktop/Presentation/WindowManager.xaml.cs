using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Obsidian.Desktop.Windows;

namespace Obsidian.Desktop.Presentation;

public partial class WindowManager : UserControl
{
    private sealed record WindowItem(RunningWindow Window)
    {
        public string Title => Window.Title;
        public string State => Window.Minimized ? "Minimized" : Window.Maximized ? "Maximized" : "Open";
        public override string ToString() => $"{Title}, {State}";
    }

    private IReadOnlyList<RunningWindow> current = [];
    private bool updating;
    private bool busy;
    internal event Action? Finished;
    internal event Action? ActionCompleted;

    public WindowManager()
    {
        InitializeComponent();
        foreach (var field in new[] { XBox, YBox, WidthBox, HeightBox })
        {
            field.Background = (System.Windows.Media.Brush)FindResource("SurfaceBrush");
            field.Foreground = (System.Windows.Media.Brush)FindResource("TextBrush");
            field.BorderBrush = (System.Windows.Media.Brush)FindResource("BorderBrush");
            field.VerticalContentAlignment = VerticalAlignment.Center;
            field.Padding = new Thickness(5, 1, 5, 1);
        }

        UpdateControls(fillFields: true);
    }

    private RunningWindow? Selected => (WindowList.SelectedItem as WindowItem)?.Window;

    internal void SetWindows(IReadOnlyList<RunningWindow> windows, RunningWindow? select = null)
    {
        var previous = Selected;
        if (select is null && current.SequenceEqual(windows))
        {
            UpdateControls(fillFields: false);
            return;
        }
        current = windows;
        var wanted = select ?? previous;
        var items = windows.Select(window => new WindowItem(window)).ToArray();
        updating = true;
        try
        {
            bool hadFocus = WindowList.IsKeyboardFocusWithin;
            WindowList.ItemsSource = items;
            WindowList.SelectedItem = wanted is null ? items.FirstOrDefault() :
                items.FirstOrDefault(item => item.Window.SameWindow(wanted)) ?? items.FirstOrDefault();
            UpdateControls(fillFields: previous is null || Selected is null || !Selected.SameWindow(previous) ||
                Selected.Minimized != previous.Minimized || Selected.Maximized != previous.Maximized);
            if (hadFocus) FocusSelection();
        }
        finally { updating = false; }
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => FocusSelection();

    private void FocusSelection()
    {
        if (WindowList.SelectedItem is { } item)
        {
            WindowList.ScrollIntoView(item);
            WindowList.UpdateLayout();
            if (WindowList.ItemContainerGenerator.ContainerFromItem(item) is ListBoxItem row && row.Focus()) return;
        }

        WindowList.Focus();
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (updating) return;
        Status.Text = null;
        UpdateControls(fillFields: true);
    }

    private void UpdateControls(bool fillFields)
    {
        var window = Selected;
        var bounds = default(WindowBounds);
        bool canPlace = window is not null && WindowOperations.TryGetBounds(window, out bounds);
        StateActions.IsEnabled = window is not null && !busy;
        PlacementActions.IsEnabled = canPlace && !busy;
        GeometryHint.Text = window is null ? "No standalone windows are available." : canPlace
            ? $"Bounds in pixels  ·  X {bounds.Left}, Y {bounds.Top}, {bounds.Width} × {bounds.Height}"
            : "Restore the window to move, resize, or snap it.";

        if (!fillFields) return;
        XBox.Text = canPlace ? bounds.Left.ToString(CultureInfo.CurrentCulture) : string.Empty;
        YBox.Text = canPlace ? bounds.Top.ToString(CultureInfo.CurrentCulture) : string.Empty;
        WidthBox.Text = canPlace ? bounds.Width.ToString(CultureInfo.CurrentCulture) : string.Empty;
        HeightBox.Text = canPlace ? bounds.Height.ToString(CultureInfo.CurrentCulture) : string.Empty;
    }

    private async Task Run(Func<RunningWindow, Task<string?>> request, bool finishOnSuccess = false)
    {
        if (busy || Selected is not { } window) return;
        busy = true;
        UpdateControls(fillFields: false);
        try
        {
            string? result = await request(window);
            Status.Text = result;
            if (result is null && finishOnSuccess && IsVisible) Finished?.Invoke();
        }
        finally
        {
            busy = false;
            ActionCompleted?.Invoke();
            UpdateControls(fillFields: true);
        }
    }

    private async Task ChangeState(WindowCommand command) => await Run(async window => await WindowOperations.RunAsync(window, command));
    private async void OnSwitch(object sender, RoutedEventArgs e) => await Run(RunningWindows.ActivateAsync, finishOnSuccess: true);
    private async void OnMinimize(object sender, RoutedEventArgs e) => await ChangeState(WindowCommand.Minimize);
    private async void OnMaximize(object sender, RoutedEventArgs e) => await ChangeState(WindowCommand.Maximize);
    private async void OnRestore(object sender, RoutedEventArgs e) => await ChangeState(WindowCommand.Restore);
    private async void OnCloseWindow(object sender, RoutedEventArgs e) => await ChangeState(WindowCommand.Close);
    private async void OnSnapLeft(object sender, RoutedEventArgs e) => await Run(async window => await WindowOperations.SnapAsync(window, right: false));
    private async void OnSnapRight(object sender, RoutedEventArgs e) => await Run(async window => await WindowOperations.SnapAsync(window, right: true));

    private async void OnMove(object sender, RoutedEventArgs e)
    {
        if (int.TryParse(XBox.Text, out int x) && int.TryParse(YBox.Text, out int y))
            await Run(async window => await WindowOperations.MoveAsync(window, x, y));
        else Status.Text = "Enter whole numbers for X and Y.";
    }

    private async void OnResize(object sender, RoutedEventArgs e)
    {
        if (int.TryParse(WidthBox.Text, out int width) && int.TryParse(HeightBox.Text, out int height) && width > 0 && height > 0)
            await Run(async window => await WindowOperations.ResizeAsync(window, width, height));
        else Status.Text = "Enter positive whole numbers for width and height.";
    }

    private async void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Finished?.Invoke();
        }
        else if (e.Key == Key.Enter && WindowList.IsKeyboardFocusWithin)
        {
            e.Handled = true;
            await Run(RunningWindows.ActivateAsync, finishOnSuccess: true);
        }
    }

    private void OnDone(object sender, RoutedEventArgs e) => Finished?.Invoke();
}
