using System.IO;
using Obsidian.WindowHosting;

namespace Obsidian.Desktop.Windows;

internal static class EmbeddedAppSupport
{
    private static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    internal static EmbeddableApp? Identify(InstalledApp app)
    {
        if (Matches(app.AppUserModelId, "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App") ||
            Matches(app.ExecutablePath, Path.Combine(Windows, "notepad.exe")) ||
            Matches(app.ExecutablePath, Path.Combine(Windows, "System32", "notepad.exe")))
        {
            return EmbeddableApp.Notepad;
        }

        if (Matches(app.AppUserModelId, "Microsoft.Windows.Explorer") ||
            (Matches(app.Name, "File Explorer") && Matches(app.ExecutablePath, Path.Combine(Windows, "explorer.exe"))))
        {
            return EmbeddableApp.FileExplorer;
        }

        return null;
    }

    private static bool Matches(string? value, string expected) => string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
}
