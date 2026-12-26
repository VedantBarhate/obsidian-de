using System.Diagnostics;
using System.IO;

namespace Obsidian.WindowHosting;

internal enum EmbeddableApp
{
    Notepad,
    FileExplorer
}

internal sealed class EmbeddedAppLaunch
{
    private readonly IReadOnlySet<nint> baseline;
    private readonly EmbeddableApp app;
    internal string Marker { get; }

    private EmbeddedAppLaunch(EmbeddableApp app, string marker, IReadOnlySet<nint> baseline)
    {
        this.app = app;
        this.baseline = baseline;
        Marker = marker;
    }

    internal static EmbeddedAppLaunch Start(EmbeddableApp app, bool sample = false)
    {
        string marker = "Obsidian-Embed-" + Guid.NewGuid().ToString("N")[..8];
        string directory = Path.Combine(Path.GetTempPath(), marker);
        Directory.CreateDirectory(directory);
        var request = new EmbeddedAppLaunch(app, marker, NativeWindow.SnapshotTopLevelWindows());
        ProcessStartInfo start;

        if (app == EmbeddableApp.FileExplorer)
        {
            if (sample) Directory.CreateDirectory(Path.Combine(directory, "Sample folder"));
            start = new ProcessStartInfo(directory) { UseShellExecute = true, Verb = "opennewprocess" };
        }
        else
        {
            string path = Path.Combine(directory, marker + ".txt");
            File.WriteAllText(path, sample ? "OBSIDIAN embedding test. This file is for typing and detach checks.\r\n" : string.Empty);
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            start = new ProcessStartInfo(Path.Combine(windows, "notepad.exe")) { UseShellExecute = true };
            start.ArgumentList.Add(path);
        }

        using var launched = Process.Start(start);
        return request;
    }

    internal WindowIdentity? FindWindow() => app == EmbeddableApp.FileExplorer
        ? NativeWindow.FindTestWindow(baseline, Marker, "explorer", "CabinetWClass")
        : NativeWindow.FindTestWindow(baseline, Marker, "notepad", "Notepad");
}
