using System.IO;
using System.Windows;
using Obsidian.Desktop.Core;
using Obsidian.Desktop.Presentation;

namespace Obsidian.Desktop;

public partial class App : Application
{
    private Mutex? sessionLock;
    private bool ownsSession;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        sessionLock = new Mutex(initiallyOwned: true, @"Local\Obsidian.Desktop.Session", out ownsSession);
        if (!ownsSession)
        {
            Shutdown();
            return;
        }

        string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string settingsFile = Path.Combine(localData, "Obsidian", "settings.json");
        var session = new DesktopSession(new SettingsStore(settingsFile), e.Args.Contains("--windowed"));
        MainWindow = new ShellWindow(session, new WorkspaceRecovery(Path.Combine(localData, "Obsidian", "workspace-recovery.json")));
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (ownsSession)
        {
            sessionLock?.ReleaseMutex();
        }

        sessionLock?.Dispose();
        base.OnExit(e);
    }
}
