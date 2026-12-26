using Obsidian.WindowHosting;

namespace Obsidian.Desktop.Presentation;

internal readonly record struct ActivityWindowId(WindowIdentity Window = default, long TabId = 0);

internal sealed class WindowGroups
{
    private readonly List<string> names = [];
    private readonly Dictionary<ActivityWindowId, string> assignments = [];

    internal IReadOnlyList<string> Names => names;
    internal string? Selected { get; set; }
    internal string? GroupFor(ActivityWindowId window) => assignments.GetValueOrDefault(window);

    internal void RemoveClosedWindows(IReadOnlyList<HostedDockApp> tabs)
    {
        if (assignments.Count == 0) return;
        var tabIds = tabs.Select(tab => tab.TabId).ToHashSet();
        foreach (var id in assignments.Keys.Where(id => id.TabId != 0 ? !tabIds.Contains(id.TabId) : !id.Window.IsCurrent).ToArray())
            assignments.Remove(id);
    }

    internal void Assign(ActivityWindowId window, string? group)
    {
        if (group is null) assignments.Remove(window);
        else if (names.Contains(group)) assignments[window] = group;
    }

    internal string? SaveName(string name, string? original)
    {
        name = name.Trim();
        if (name.Length is 0 or > 32) return "Enter a group name of 1 to 32 characters.";
        if (name.Equals("All windows", StringComparison.OrdinalIgnoreCase) || name.Equals("Ungrouped", StringComparison.OrdinalIgnoreCase) ||
            names.Any(item => item != original && item.Equals(name, StringComparison.OrdinalIgnoreCase)))
            return "Choose a different group name.";

        if (original is null) names.Add(name);
        else
        {
            int index = names.IndexOf(original);
            if (index < 0) return "That group is no longer available.";
            names[index] = name;
            if (Selected == original) Selected = name;
            foreach (var id in assignments.Where(entry => entry.Value == original).Select(entry => entry.Key).ToArray())
                assignments[id] = name;
        }
        return null;
    }

    internal void Delete(string name)
    {
        names.Remove(name);
        if (Selected == name) Selected = null;
        foreach (var id in assignments.Where(entry => entry.Value == name).Select(entry => entry.Key).ToArray())
            assignments.Remove(id);
    }
}
