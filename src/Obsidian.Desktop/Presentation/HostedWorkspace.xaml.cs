using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Obsidian.Desktop.Windows;
using Obsidian.WindowHosting;

namespace Obsidian.Desktop.Presentation;

internal sealed record HostedDockApp(InstalledApp App, bool Selected, bool Attached);

public partial class HostedWorkspace : UserControl
{
    private sealed class WorkspaceTab(InstalledApp app, EmbeddableApp kind, NativeAppHost host)
    {
        internal InstalledApp App { get; } = app;
        internal EmbeddableApp Kind { get; } = kind;
        internal NativeAppHost Host { get; } = host;
        internal EmbeddedAppLaunch? Launch { get; set; }
        internal long Deadline { get; set; }
        internal bool WasAttached { get; set; }
        internal string? Notice { get; set; }
    }

    private readonly List<WorkspaceTab> tabs = [];
    private WorkspaceTab? selected;
    internal event Action? Changed;

    public HostedWorkspace()
    {
        InitializeComponent();
    }

    internal IReadOnlyList<HostedDockApp> DockApps => tabs.Select(tab =>
        new HostedDockApp(tab.App, tab == selected, tab.Host.IsAttached)).ToArray();

    internal void Open(InstalledApp app, EmbeddableApp kind)
    {
        var existing = tabs.Find(tab => tab.Kind == kind);
        if (existing is not null)
        {
            SelectTab(existing);
            return;
        }

        var host = new NativeAppHost { Focusable = true, Visibility = Visibility.Hidden };
        System.Windows.Automation.AutomationProperties.SetName(host, app.Name + " embedded content");
        var tab = new WorkspaceTab(app, kind, host);
        host.ResizeError += message => SetNotice(tab, $"{app.Name} could not resize. {message}");
        tabs.Add(tab);
        HostSurface.Children.Add(host);
        SelectTab(tab);
        Start(tab);
    }

    internal void Poll()
    {
        foreach (var tab in tabs.ToArray())
        {
            if (tab.WasAttached && !tab.Host.IsAttached)
            {
                if (!Remove(tab)) tab.WasAttached = false;
                continue;
            }

            if (tab.Deadline == 0 || tab.Launch is not { } launch) continue;
            if (tab == selected && tab.Host.Handle != 0 && tab.Host.IsVisible && launch.FindWindow() is { } target)
            {
                Attach(tab, target);
            }
            else if (Environment.TickCount64 >= tab.Deadline)
            {
                tab.Deadline = 0;
                SetNotice(tab, $"A new {tab.App.Name} window could not be identified. Move the {launch.Marker} tab to a new window, then retry.");
            }
        }
    }

    internal bool DetachAll()
    {
        foreach (var tab in tabs.ToArray())
        {
            if (!Remove(tab))
            {
                SelectTab(tab);
                return false;
            }
        }

        return true;
    }

    private void Start(WorkspaceTab tab)
    {
        try
        {
            tab.Launch = EmbeddedAppLaunch.Start(tab.Kind);
            Watch(tab);
        }
        catch (Exception error) when (error is Win32Exception or IOException or UnauthorizedAccessException)
        {
            SetNotice(tab, $"Could not open {tab.App.Name} inside OBSIDIAN. {error.Message}");
        }
    }

    private void Watch(WorkspaceTab tab)
    {
        tab.Deadline = Environment.TickCount64 + 15_000;
        SetNotice(tab, $"Opening {tab.App.Name} inside OBSIDIAN…");
    }

    private void Attach(WorkspaceTab tab, WindowIdentity target)
    {
        tab.Deadline = 0;
        bool launchedWindowIsActive = RunningWindows.Foreground == target.Handle;
        try
        {
            tab.Host.Attach(target);
            tab.WasAttached = true;
            tab.Launch = null;
            SetNotice(tab, null);
            if (launchedWindowIsActive && tab == selected) Window.GetWindow(this)?.Activate();
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            SetNotice(tab, $"Could not embed {tab.App.Name}. {error.Message}");
        }
    }

    private void SelectTab(WorkspaceTab? tab)
    {
        selected = tab;
        Visibility = tabs.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        TabButtons.Children.Clear();
        foreach (var item in tabs)
        {
            item.Host.Visibility = item == selected ? Visibility.Visible : Visibility.Hidden;
            var button = new Button { Content = item.App.Name, Margin = new Thickness(0, 0, 8, 0) };
            if (item == selected) button.SetResourceReference(BorderBrushProperty, "AccentBrush");
            button.Click += (_, _) => SelectTab(item);
            TabButtons.Children.Add(button);
        }

        RefreshStatus();
        Changed?.Invoke();
    }

    private void SetNotice(WorkspaceTab tab, string? notice)
    {
        tab.Notice = notice;
        if (tab == selected) RefreshStatus();
        Changed?.Invoke();
    }

    private void RefreshStatus()
    {
        StatusText.Text = selected?.Notice;
        StatusText.Visibility = selected?.Notice is null ? Visibility.Collapsed : Visibility.Visible;
        DetachButton.Content = selected?.Host.HasWindow == true ? "_Detach app" : "_Close tab";
        RetryButton.Visibility = selected is { Deadline: 0, WasAttached: false } tab && !tab.Host.HasWindow
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RetrySelected(object sender, RoutedEventArgs e)
    {
        if (selected is not { } tab || tab.Host.HasWindow) return;
        if (tab.Launch is null) Start(tab);
        else Watch(tab);
    }

    private void RemoveSelected(object sender, RoutedEventArgs e)
    {
        if (selected is { } tab) Remove(tab);
    }

    private bool Remove(WorkspaceTab tab)
    {
        try { tab.Host.Detach(); }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            SetNotice(tab, $"{tab.App.Name} is still attached. {error.Message}");
            return false;
        }

        tabs.Remove(tab);
        HostSurface.Children.Remove(tab.Host);
        tab.Host.Dispose();
        SelectTab(selected == tab ? tabs.LastOrDefault() : selected);
        return true;
    }
}
