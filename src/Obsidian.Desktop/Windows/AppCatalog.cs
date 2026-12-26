using System.ComponentModel;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Obsidian.Desktop.Windows;

internal enum AppLaunchKind { Shortcut, ShellEntry, Packaged }

internal sealed class InstalledApp(string id, string name, string target, AppLaunchKind kind,
    string? Executable = null, string? appUserModelId = null) : INotifyPropertyChanged
{
    private bool iconRequested;
    private ImageSource? icon;

    public string Id { get; } = id;
    public string Name { get; } = name;
    public string Initial => StringInfo.GetNextTextElement(Name);
    internal string Target { get; } = target;
    internal AppLaunchKind Kind { get; } = kind;
    internal string? ExecutablePath { get; } = Executable;
    internal string? AppUserModelId { get; } = appUserModelId;
    public event PropertyChangedEventHandler? PropertyChanged;

    public ImageSource? Icon
    {
        get
        {
            if (!iconRequested)
            {
                iconRequested = true;
                _ = LoadIconAsync();
            }

            return icon;
        }
    }

    private async Task LoadIconAsync()
    {
        icon = await AppCatalog.LoadIconAsync(this);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Icon)));
    }

    public override string ToString() => Name;
}

internal static class AppCatalog
{
    private const string AppsFolder = "shell:AppsFolder";
    private static readonly ConcurrentDictionary<string, Lazy<Task<ImageSource?>>> IconCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Lazy<BlockingCollection<Action>> IconQueue = new(StartIconWorker);

    internal static Task<IReadOnlyList<InstalledApp>> DiscoverAsync()
    {
        var result = new TaskCompletionSource<IReadOnlyList<InstalledApp>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { result.SetResult(Discover()); }
            catch (Exception error) { result.SetException(error); }
        }) { IsBackground = true, Name = "OBSIDIAN Start menu discovery" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return result.Task;
    }

    private static IReadOnlyList<InstalledApp> Discover()
    {
        var apps = new List<InstalledApp>();
        var names = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        object? shortcutReader = CreateAutomationObject("WScript.Shell");
        try
        {
            foreach (var root in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
            {
                string folder = Environment.GetFolderPath(root);
                if (!Directory.Exists(folder))
                {
                    continue;
                }

                var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System };
                foreach (string path in Directory.EnumerateFiles(folder, "*.lnk", options))
                {
                    string relative = Path.GetRelativePath(folder, path);
                    if (relative.StartsWith("Startup" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string name = Path.GetFileNameWithoutExtension(path);
                    string id = "shortcut:" + path;
                    if (ids.Add(id))
                    {
                        names.Add(name);
                        apps.Add(new InstalledApp(id, name, path, AppLaunchKind.Shortcut, ReadShortcutTarget(shortcutReader, path)));
                    }
                }
            }
        }
        finally { Release(shortcutReader); }

        object? shell = CreateAutomationObject("Shell.Application");
        object? folderObject = null;
        object? items = null;
        try
        {
            if (shell is not null)
            {
                folderObject = ((dynamic)shell).NameSpace(AppsFolder);
                if (folderObject is not null)
                {
                    items = ((dynamic)folderObject).Items();
                    int count = ((dynamic)items!).Count;
                    for (int index = 0; index < count; index++)
                    {
                        object? item = ((dynamic)items!).Item(index);
                        if (item is null) continue;
                        try
                        {
                            string name = ((dynamic)item).Name;
                            string identity = ((dynamic)item).Path;
                            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(identity))
                            {
                                continue;
                            }

                            bool packaged = identity.Contains('!');
                            string id = "app:" + identity;
                            if (identity.Equals("Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase))
                            {
                                string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                                int shortcutIndex = apps.FindIndex(app => app.Kind == AppLaunchKind.Shortcut &&
                                    app.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase) &&
                                    (app.ExecutablePath is null || app.ExecutablePath.Equals(explorer, StringComparison.OrdinalIgnoreCase)));
                                if (shortcutIndex >= 0)
                                {
                                    // Keep existing pins for the Explorer shortcut while attaching its Shell identity.
                                    var shortcut = apps[shortcutIndex];
                                    apps[shortcutIndex] = new InstalledApp(shortcut.Id, shortcut.Name, shortcut.Target,
                                        shortcut.Kind, explorer, identity);
                                    continue;
                                }

                                if (ids.Add(id)) apps.Add(new InstalledApp(id, name, identity, AppLaunchKind.ShellEntry, explorer, identity));
                                continue;
                            }

                            if ((!packaged && names.Contains(name)) || !ids.Add(id))
                            {
                                continue;
                            }

                            apps.Add(new InstalledApp(id, name, identity, packaged ? AppLaunchKind.Packaged : AppLaunchKind.ShellEntry,
                                appUserModelId: identity));
                        }
                        catch (COMException) { }
                        finally { Release(item); }
                    }
                }
            }
        }
        catch (COMException) when (apps.Count > 0) { }
        finally
        {
            Release(items);
            Release(folderObject);
            Release(shell);
        }

        return apps.OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    internal static string? Launch(InstalledApp app)
    {
        try
        {
            switch (app.Kind)
            {
                case AppLaunchKind.Shortcut:
                    if (!File.Exists(app.Target) || (app.ExecutablePath is { } exe && !File.Exists(exe)))
                    {
                        return $"{app.Name} is no longer available. Refresh the app list or unpin it.";
                    }

                    OpenWithShell(app.Target);
                    break;
                case AppLaunchKind.Packaged:
                    var manager = (IApplicationActivationManager)Activator.CreateInstance(Type.GetTypeFromCLSID(ActivationManagerClass)!)!;
                    try { Marshal.ThrowExceptionForHR(manager.ActivateApplication(app.Target, null, 2, out _)); }
                    finally { Release(manager); }
                    break;
                case AppLaunchKind.ShellEntry:
                    OpenWithShell(AppsFolder + "\\" + app.Target);
                    break;
            }

            return null;
        }
        catch (Exception error) when (error is Win32Exception or COMException or FileNotFoundException)
        {
            return $"Could not open {app.Name}. {error.Message}";
        }
    }

    internal static string? OpenFile(string path)
    {
        if (!File.Exists(path))
        {
            return "The selected file is no longer available.";
        }

        try { OpenWithShell(path); return null; }
        catch (Win32Exception error) { return $"Windows could not open the file. {error.Message}"; }
    }

    internal static void OpenWithShell(string target)
    {
        using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    }

    private static object? CreateAutomationObject(string name)
    {
        try { return Type.GetTypeFromProgID(name) is { } type ? Activator.CreateInstance(type) : null; }
        catch (COMException) { return null; }
    }

    private static string? ReadShortcutTarget(object? reader, string path)
    {
        if (reader is null)
        {
            return null;
        }

        object? shortcut = null;
        try
        {
            shortcut = ((dynamic)reader).CreateShortcut(path);
            string target = ((dynamic)shortcut).TargetPath;
            return Path.IsPathFullyQualified(target) && Path.GetExtension(target).Equals(".exe", StringComparison.OrdinalIgnoreCase)
                ? target : null;
        }
        catch (COMException) { return null; }
        finally { Release(shortcut); }
    }

    private static void Release(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            Marshal.ReleaseComObject(value);
        }
    }

    internal static Task<ImageSource?> LoadIconAsync(InstalledApp app)
    {
        string path = app.Kind == AppLaunchKind.Shortcut ? app.Target : AppsFolder + "\\" + app.Target;
        return IconCache.GetOrAdd(path, key => new Lazy<Task<ImageSource?>>(() =>
        {
            var result = new TaskCompletionSource<ImageSource?>(TaskCreationOptions.RunContinuationsAsynchronously);
            IconQueue.Value.Add(() =>
            {
                try { result.SetResult(ReadIcon(key)); }
                catch (Exception error) when (error is COMException or IOException or InvalidOperationException or ArgumentException)
                {
                    result.SetResult(null);
                }
            });
            return result.Task;
        })).Value;
    }

    private static BlockingCollection<Action> StartIconWorker()
    {
        var queue = new BlockingCollection<Action>();
        var thread = new Thread(() =>
        {
            foreach (var request in queue.GetConsumingEnumerable()) request();
        }) { IsBackground = true, Name = "OBSIDIAN app icons" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return queue;
    }

    private static ImageSource? ReadIcon(string path)
    {
        var factoryId = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(path, 0, in factoryId, out var factory) < 0 || factory is null)
        {
            return null;
        }

        nint bitmap = 0;
        try
        {
            if (factory.GetImage(new PixelSize(32, 32), 0x4, out bitmap) < 0 || bitmap == 0)
            {
                return null;
            }

            var image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, System.Windows.Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception error) when (error is COMException or ArgumentException) { return null; }
        finally
        {
            if (bitmap != 0) DeleteObject(bitmap);
            Release(factory);
        }
    }

    private static readonly Guid ActivationManagerClass = new("45BA127D-10A8-46EA-8AB7-56EA9078943C");

    [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IApplicationActivationManager
    {
        [PreserveSig]
        int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appId,
            [MarshalAs(UnmanagedType.LPWStr)] string? arguments, uint options, out uint processId);
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct PixelSize(int Width, int Height);

    [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(PixelSize size, uint flags, out nint bitmap);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateItemFromParsingName(string path, nint bindContext, in Guid interfaceId,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? factory);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(nint handle);
}
