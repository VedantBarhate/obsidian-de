using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Obsidian.Desktop.Core;

internal sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    internal (DesktopSettings Settings, string? Notice) Load()
    {
        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<DesktopSettings>(stream, JsonOptions) is { } settings
                ? (settings, null)
                : (new DesktopSettings(), "Appearance settings were empty. Defaults are in use.");
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return (new DesktopSettings(), null);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return (new DesktopSettings(), "Appearance settings could not be read. Defaults are in use.");
        }
    }

    internal void Save(DesktopSettings settings)
    {
        string directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        string pending = Path.Combine(directory, $"settings-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(pending, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(pending, path, overwrite: true);
        }
        finally
        {
            try
            {
                File.Delete(pending);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Preserve the result of the save if temporary-file cleanup fails.
            }
        }
    }
}
