using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Obsidian.Desktop.Windows;

internal enum FolderDirection : uint { Up = 0x2000, Back = 0x4000, Forward = 0x8000 }

internal sealed class ExplorerBrowser : IDisposable
{
    private const int DetailsView = 4;
    private const uint NoViewPersistenceOrBorder = 0xC0;
    private const uint FolderAttribute = 0x20000000;
    private const uint DesktopParsingName = 0x80028000;
    private const int ActivateWithFocus = 2;
    private static readonly Type BrowserType = Type.GetTypeFromCLSID(new("71F96385-DDD6-48D3-A0C1-AE06E8B055FB"))!;
    private static readonly Guid ViewId = typeof(IShellView).GUID;
    private readonly IExplorerBrowser browser = (IExplorerBrowser)Activator.CreateInstance(BrowserType)!;
    private uint? subscription;
    private bool initialized;
    private bool disposed;

    internal event Action<string>? Navigated;
    internal event Action? NavigationFailed;

    internal void Initialize(nint parent, WindowBounds bounds)
    {
        var settings = new FolderSettings { ViewMode = DetailsView };
        browser.Initialize(parent, in bounds, in settings);
        initialized = true;
        browser.SetOptions(NoViewPersistenceOrBorder);
        subscription = browser.Advise(new NavigationEvents(this));
    }

    internal void Resize(WindowBounds bounds) => browser.SetRect(0, bounds);
    internal void Navigate(nint folder) => browser.BrowseToIDList(folder, 0);
    internal void Navigate(FolderDirection direction) => browser.BrowseToIDList(0, (uint)direction);

    internal static nint ResolveFolder(string location)
    {
        int apartment = CoInitializeEx(0, 0);
        try
        {
            int result = SHParseDisplayName(location, 0, out nint folder, FolderAttribute, out uint attributes);
            if (result >= 0 && (attributes & FolderAttribute) != 0 && folder != 0) return folder;
            Marshal.FreeCoTaskMem(folder);
            Marshal.ThrowExceptionForHR(result);
            throw new ArgumentException("Choose a folder to browse.", nameof(location));
        }
        finally
        {
            if (apartment >= 0) CoUninitialize();
        }
    }

    internal bool FocusView()
    {
        IShellView? view = null;
        try
        {
            view = (IShellView)browser.GetCurrentView(in ViewId);
            view.UIActivate(ActivateWithFocus);
            return true;
        }
        catch (COMException) { return false; }
        finally { if (view is not null) Marshal.ReleaseComObject(view); }
    }

    internal bool TranslateKey(ref MSG message)
    {
        IShellView? view = null;
        try
        {
            view = (IShellView)browser.GetCurrentView(in ViewId);
            return view.TranslateAccelerator(ref message) == 0;
        }
        catch (COMException) { return false; }
        finally { if (view is not null) Marshal.ReleaseComObject(view); }
    }

    private void OnNavigated(nint folder)
    {
        int result = SHGetNameFromIDList(folder, DesktopParsingName, out nint name);
        try
        {
            if (result >= 0 && Marshal.PtrToStringUni(name) is { } location) Navigated?.Invoke(location);
        }
        finally { Marshal.FreeCoTaskMem(name); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (subscription is { } cookie) browser.Unadvise(cookie);
        if (initialized) browser.Destroy();
        Marshal.ReleaseComObject(browser);
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    private sealed class NavigationEvents(ExplorerBrowser owner) : IExplorerBrowserEvents
    {
        public int OnNavigationPending(nint folder) => 0;
        public int OnViewCreated(nint view) => 0;
        public int OnNavigationComplete(nint folder) { owner.OnNavigated(folder); return 0; }
        public int OnNavigationFailed(nint folder) { owner.NavigationFailed?.Invoke(); return 0; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FolderSettings
    {
        internal uint ViewMode;
        internal uint Flags;
    }

    [ComImport, Guid("DFD3B6B5-C10C-4BE9-85F6-A66969F402F6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IExplorerBrowser
    {
        void Initialize(nint parent, in WindowBounds bounds, in FolderSettings settings);
        [PreserveSig] int Destroy();
        void SetRect(nint deferredPosition, WindowBounds bounds);
        void SetPropertyBag([MarshalAs(UnmanagedType.LPWStr)] string name);
        void SetEmptyText([MarshalAs(UnmanagedType.LPWStr)] string text);
        void SetFolderSettings(in FolderSettings settings);
        uint Advise(IExplorerBrowserEvents events);
        [PreserveSig] int Unadvise(uint cookie);
        void SetOptions(uint flags);
        uint GetOptions();
        void BrowseToIDList(nint id, uint flags);
        void BrowseToObject(nint shellObject, uint flags);
        void FillFromObject(nint shellObject, uint flags);
        void RemoveAll();
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetCurrentView(in Guid interfaceId);
    }

    [ComImport, Guid("361BBDC7-E6EE-4E13-BE58-58E2240C810F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IExplorerBrowserEvents
    {
        [PreserveSig] int OnNavigationPending(nint folder);
        [PreserveSig] int OnViewCreated(nint view);
        [PreserveSig] int OnNavigationComplete(nint folder);
        [PreserveSig] int OnNavigationFailed(nint folder);
    }

    [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellView
    {
        nint GetWindow();
        void ContextSensitiveHelp([MarshalAs(UnmanagedType.Bool)] bool enable);
        [PreserveSig] int TranslateAccelerator(ref MSG message);
        void EnableModeless([MarshalAs(UnmanagedType.Bool)] bool enable);
        void UIActivate(uint state);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHParseDisplayName(string name, nint bindContext, out nint id, uint wantedAttributes, out uint attributes);

    [DllImport("shell32.dll")]
    private static extern int SHGetNameFromIDList(nint id, uint format, out nint name);

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(nint reserved, uint apartment);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();
}
