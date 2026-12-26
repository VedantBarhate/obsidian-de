using System.Globalization;
using System.IO;
using Obsidian.Desktop.Core;
using Obsidian.Desktop.Windows;

namespace Obsidian.Desktop.Presentation;

internal sealed class Applications(DesktopSession session)
{
    private Task? discovery;
    private RunningWindow? lastActive;
    private IReadOnlyList<RunningWindow> windows = [];
    private RunningWindow? foreground;
    private ILookup<string, InstalledApp> appsByIdentity = Array.Empty<InstalledApp>().ToLookup(app => app.Id);
    private ILookup<string, InstalledApp> appsByPath = Array.Empty<InstalledApp>().ToLookup(app => app.Id);

    internal IReadOnlyList<InstalledApp> Catalog { get; private set; } = [];
    internal string? DiscoveryError { get; private set; }
    internal bool IsLoading { get; private set; }
    internal bool HasLoaded { get; private set; }
    internal event Action? CatalogChanged;
    internal event Action<string>? PinChanged;

    internal Task RefreshAsync() => discovery is { IsCompleted: false } ? discovery : discovery = LoadAsync();

    private async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            Catalog = await AppCatalog.DiscoverAsync();
            appsByIdentity = Catalog.Where(app => app.AppUserModelId is not null)
                .ToLookup(app => app.AppUserModelId!, StringComparer.OrdinalIgnoreCase);
            appsByPath = Catalog.Where(app => app.ExecutablePath is not null)
                .ToLookup(app => app.ExecutablePath!, StringComparer.OrdinalIgnoreCase);
            DiscoveryError = Catalog.Count == 0 ? "Windows did not return any installed apps." : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            DiscoveryError = "The Windows app list could not be loaded. Try refreshing it.";
        }
        finally
        {
            IsLoading = false;
            HasLoaded = true;
            CatalogChanged?.Invoke();
        }
    }

    internal bool IsPinned(string id) => session.IsPinned(id);

    internal string? TogglePin(string id, string name)
    {
        if (!session.TogglePin(new PinnedApp(id, name))) return session.Notice;
        PinChanged?.Invoke(session.IsPinned(id) ? $"Pinned {name} to the dock." : $"Unpinned {name} from the dock.");
        return null;
    }

    internal void UpdateWindows(IReadOnlyList<RunningWindow> current)
    {
        windows = current;
        nint activeHandle = RunningWindows.Foreground;
        foreground = windows.FirstOrDefault(window => window.Handle == activeHandle);
        lastActive = foreground ?? lastActive;
    }

    internal InstalledApp? FindInstalledApp(RunningWindow window)
    {
        var app = appsByIdentity[window.AppUserModelId ?? string.Empty].FirstOrDefault();
        if (app is not null) return app;

        var matches = appsByPath[window.Executable ?? string.Empty];
        return matches.FirstOrDefault(candidate => session.IsPinned(candidate.Id)) ?? matches.FirstOrDefault();
    }

    internal IReadOnlyList<DockEntry> GetDockEntries(IReadOnlyList<HostedDockApp> hostedApps)
    {
        var appsById = Catalog.ToDictionary(app => app.Id, StringComparer.OrdinalIgnoreCase);
        var groups = windows.GroupBy(window => FindInstalledApp(window)?.Id ?? GetUnlistedWindowId(window), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.OrdinalIgnoreCase);

        var entries = new List<DockEntry>();
        foreach (var pin in session.Pins)
        {
            if (string.IsNullOrWhiteSpace(pin.Id) || entries.Any(entry => string.Equals(entry.Id, pin.Id, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            groups.Remove(pin.Id, out var running);
            var hosted = hostedApps.FirstOrDefault(item => string.Equals(item.App.Id, pin.Id, StringComparison.OrdinalIgnoreCase));
            entries.Add(new DockEntry(pin.Id, pin.Name, hosted?.App ?? appsById.GetValueOrDefault(pin.Id), true,
                running ?? [], foreground, lastActive, HasLoaded, hosted));
        }

        foreach (var hosted in hostedApps)
        {
            if (entries.Any(entry => string.Equals(entry.Id, hosted.App.Id, StringComparison.OrdinalIgnoreCase))) continue;
            groups.Remove(hosted.App.Id, out var running);
            entries.Add(new DockEntry(hosted.App.Id, hosted.App.Name, hosted.App, false, running ?? [], foreground, lastActive, HasLoaded, hosted));
        }

        foreach (var (id, running) in groups)
        {
            var app = appsById.GetValueOrDefault(id);
            string? executable = running[0].Executable;
            string name = app?.Name ?? (executable is null || id.StartsWith("window:", StringComparison.Ordinal)
                ? running[0].Title : Path.GetFileNameWithoutExtension(executable));
            entries.Add(new DockEntry(id, name, app, false, running, foreground, lastActive, HasLoaded));
        }

        return entries;
    }

    private static string GetUnlistedWindowId(RunningWindow window)
    {
        if (window.AppUserModelId is { } id) return "app:" + id;
        if (window.Executable is { } path && !Path.GetFileName(path).Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
        {
            return "process:" + path;
        }

        return $"window:{window.Handle}";
    }
}

internal sealed class DockEntry(string id, string name, InstalledApp? app, bool pinned, RunningWindow[] windows,
    RunningWindow? foreground, RunningWindow? lastActive, bool catalogLoaded, HostedDockApp? hosted = null)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public string Initial => StringInfo.GetNextTextElement(Name);
    public bool Pinned { get; } = pinned;
    public string Description => $"{Name}, {State}";
    public bool Highlighted { get; } = hosted?.Selected == true || windows.Any(window => SameWindow(window, foreground ?? lastActive));
    public string State { get; } = hosted is not null ? hosted.Attached ? "Inside OBSIDIAN" : "Workspace tab" : windows.Length switch
    {
        0 => app is not null ? "Pinned" : catalogLoaded ? "Unavailable" : "Loading",
        1 when SameWindow(windows[0], foreground) => "Active",
        1 when windows[0].Minimized => "Minimized",
        1 when SameWindow(windows[0], lastActive) => "Last active",
        1 => "Running",
        _ when windows.All(window => window.Minimized) => $"{windows.Length} minimized",
        _ => $"{windows.Length} windows"
    };

    public InstalledApp? App { get; } = app;
    internal IReadOnlyList<RunningWindow> Windows { get; } = windows;

    private static bool SameWindow(RunningWindow candidate, RunningWindow? expected) => expected is not null && candidate.SameWindow(expected);
}
