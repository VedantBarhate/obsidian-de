using System.IO;
using System.Text.Json;
using Obsidian.WindowHosting;

namespace Obsidian.Desktop.Core;

internal sealed record WorkspaceRecoveryEntry(EmbeddableApp App, string Marker)
{
    internal bool IsValid => Enum.IsDefined(App) && Marker is { Length: 23 } &&
        Marker.StartsWith("Obsidian-Embed-", StringComparison.Ordinal) && Marker[15..].All(char.IsAsciiHexDigit);

    internal string DirectoryPath => Path.Combine(Path.GetTempPath(), Marker);
    internal string ScratchPath => App == EmbeddableApp.Notepad ? Path.Combine(DirectoryPath, Marker + ".txt") : DirectoryPath;
    internal string Name => App == EmbeddableApp.Notepad ? "Notepad" : "File Explorer";
}

internal sealed class WorkspaceRecovery(string path)
{
    private readonly List<WorkspaceRecoveryEntry> previous = Read(path);
    private readonly List<WorkspaceRecoveryEntry> active = [];
    internal IReadOnlyList<WorkspaceRecoveryEntry> Previous => previous;

    internal void Record(WorkspaceRecoveryEntry entry)
    {
        if (!entry.IsValid) throw new ArgumentException("Invalid scratch session marker.", nameof(entry));
        if (active.Contains(entry)) return;
        Write(previous.Concat(active).Append(entry));
        active.Add(entry);
    }

    internal void Complete(WorkspaceRecoveryEntry entry)
    {
        if (!active.Contains(entry)) return;
        Write(previous.Concat(active.Where(item => item != entry)));
        active.Remove(entry);
    }

    internal void DismissPrevious()
    {
        Write(active);
        previous.Clear();
    }

    private static List<WorkspaceRecoveryEntry> Read(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return (JsonSerializer.Deserialize<WorkspaceRecoveryEntry[]>(stream) ?? [])
                .Where(entry => entry is { IsValid: true }).Distinct().ToList();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }

    private void Write(IEnumerable<WorkspaceRecoveryEntry> entries)
    {
        string directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        string pending = Path.Combine(directory, $"workspace-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(pending, JsonSerializer.Serialize(entries));
            File.Move(pending, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(pending); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
