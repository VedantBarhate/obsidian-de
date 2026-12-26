using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Obsidian.Desktop.Windows;

internal sealed class WindowTracker : IDisposable
{
    private const uint SkipOwnProcess = 0x0002;
    private const uint ForegroundChanged = 0x0003;
    private const uint MoveSizeEnd = 0x000B;
    private const uint MinimizeStart = 0x0016;
    private const uint MinimizeEnd = 0x0017;
    private const uint ObjectCreate = 0x8000;
    private const uint ObjectDestroy = 0x8001;
    private const uint ObjectHide = 0x8003;
    private const uint LocationChange = 0x800B;
    private const uint NameChange = 0x800C;
    private const uint Cloaked = 0x8017;
    private const uint Uncloaked = 0x8018;
    private const uint Root = 2;

    private readonly WinEventCallback callback;
    private readonly List<nint> hooks = [];
    private readonly DispatcherTimer coalescer;
    private HashSet<nint> known = [];
    private bool disposed;

    internal WindowTracker()
    {
        callback = OnNativeEvent;
        coalescer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(85) };
        coalescer.Tick += OnTick;
        AddHook(ForegroundChanged, ForegroundChanged);
        AddHook(MoveSizeEnd, MoveSizeEnd);
        AddHook(MinimizeStart, MinimizeEnd);
        AddHook(ObjectCreate, ObjectHide);
        AddHook(LocationChange, NameChange);
        AddHook(Cloaked, Uncloaked);
    }

    internal bool NeedsPolling { get; private set; }
    internal IReadOnlyList<RunningWindow> Windows { get; private set; } = [];
    internal event Action? Changed;

    internal void Refresh()
    {
        if (disposed) return;
        Windows = RunningWindows.List();
        known = Windows.Select(window => window.Handle).ToHashSet();
        Changed?.Invoke();
    }

    private void AddHook(uint first, uint last)
    {
        nint hook = SetWinEventHook(first, last, 0, callback, 0, 0, SkipOwnProcess);
        if (hook != 0) hooks.Add(hook);
        else NeedsPolling = true;
    }

    private void OnNativeEvent(nint hook, uint eventType, nint window, int objectId, int childId, uint thread, uint time)
    {
        if (disposed || window == 0 || objectId != 0 || childId != 0) return;
        bool relevant = eventType < ObjectCreate || known.Contains(window) ||
            (eventType != ObjectDestroy && GetAncestor(window, Root) == window);
        // Start once per burst. Restarting on every location event would starve a live drag.
        if (relevant && !coalescer.IsEnabled) coalescer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        coalescer.Stop();
        Refresh();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        coalescer.Stop();
        coalescer.Tick -= OnTick;
        foreach (nint hook in hooks) UnhookWinEvent(hook);
        hooks.Clear();
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void WinEventCallback(nint hook, uint eventType, nint window, int objectId, int childId, uint thread, uint time);

    [DllImport("user32.dll")]
    private static extern nint SetWinEventHook(uint first, uint last, nint module, WinEventCallback callback, uint process, uint thread, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWinEvent(nint hook);

    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint window, uint flags);
}
