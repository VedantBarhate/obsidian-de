using System.Runtime.InteropServices;

namespace Obsidian.Desktop.Windows;

internal sealed record FolderLocation(string Name, string Path);

internal static class FolderLocations
{
    internal const string ThisPc = "shell:MyComputerFolder";
    internal const string ComputerParsingName = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
    private const uint DontVerify = 0x4000;
    private static readonly (string Name, Guid Id)[] KnownFolders =
    [
        ("Home folder", new("5E6C858F-0E22-4760-9AFE-EA3317B67173")),
        ("Desktop", new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641")),
        ("Documents", new("FDD39AD0-238F-46AF-ADB4-6C85480369C7")),
        ("Downloads", new("374DE290-123F-4565-9164-39C4925E467B")),
        ("Pictures", new("33E28130-4E1E-4676-835A-98395C3BC3BB"))
    ];

    internal static IReadOnlyList<FolderLocation> List()
    {
        var places = new List<FolderLocation> { new("This PC", ThisPc) };
        foreach (var (name, id) in KnownFolders)
        {
            int result = SHGetKnownFolderPath(in id, DontVerify, 0, out nint value);
            try
            {
                if (result >= 0 && Marshal.PtrToStringUni(value) is { Length: > 0 } path) places.Add(new(name, path));
            }
            finally { Marshal.FreeCoTaskMem(value); }
        }
        return places;
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(in Guid folder, uint flags, nint token, out nint path);
}
