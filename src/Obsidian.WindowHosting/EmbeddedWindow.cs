using System.ComponentModel;
using System.Runtime.InteropServices;
using static Obsidian.WindowHosting.NativeWindow;

namespace Obsidian.WindowHosting;

internal sealed class EmbeddedWindow
{
    private readonly WindowIdentity target;
    private readonly nint host;
    private readonly int originalStyle;
    private readonly int originalExtendedStyle;
    private readonly Placement originalPlacement;
    private bool changed;

    internal EmbeddedWindow(WindowIdentity target, nint host)
    {
        this.target = target;
        this.host = host;
        if (!target.IsCurrent || GetParent(target.Handle) != 0)
        {
            throw new InvalidOperationException("The test window is no longer a standalone window.");
        }

        nint childDpi = GetWindowDpiAwarenessContext(target.Handle);
        nint hostDpi = GetWindowDpiAwarenessContext(host);
        if (childDpi == 0 || hostDpi == 0 || !AreDpiAwarenessContextsEqual(childDpi, hostDpi))
        {
            throw new InvalidOperationException("The window uses a different DPI awareness context. Windows can reset its process when reparenting it.");
        }

        originalStyle = ReadStyle(target.Handle, StyleIndex);
        originalExtendedStyle = ReadStyle(target.Handle, ExtendedStyleIndex);
        var placement = new Placement { Length = Marshal.SizeOf<Placement>() };
        if (!GetWindowPlacement(target.Handle, ref placement))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        originalPlacement = placement;
    }

    internal bool IsAlive => target.IsCurrent;
    internal bool IsAttached => IsAlive && GetParent(target.Handle) == host;
    internal nint Handle => target.Handle;

    internal void Attach()
    {
        if (!target.IsCurrent || GetParent(target.Handle) != 0)
        {
            throw new InvalidOperationException("The test window changed before it could be attached.");
        }

        const int frameStyles = PopupStyle | CaptionStyle | SizingFrameStyle | SystemMenuStyle |
            MinimizeBoxStyle | MaximizeBoxStyle | MinimizedStyle | MaximizedStyle;
        changed = true;
        WriteStyle(target.Handle, StyleIndex, (originalStyle & ~frameStyles) | ChildStyle);
        WriteStyle(target.Handle, ExtendedStyleIndex, originalExtendedStyle & ~(AppWindowStyle | TopmostStyle));
        Reparent(target.Handle, host);
        if (!IsAttached)
        {
            throw new InvalidOperationException("Windows did not report the test window as a child of the host.");
        }

        Fit(frameChanged: true);
    }

    internal void Fit(bool frameChanged = false)
    {
        if (!IsAttached || !GetClientRect(host, out var bounds) || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        uint flags = NoActivate | NoZOrder;
        if (frameChanged) flags |= FrameChanged | ShowWindow;
        if (!SetWindowPos(target.Handle, 0, 0, 0, bounds.Width, bounds.Height, flags))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    internal void Restore()
    {
        if (!changed || !IsAlive)
        {
            return;
        }

        nint parent = GetParent(target.Handle);
        if (parent == host)
        {
            Reparent(target.Handle, 0);
        }
        else if (parent != 0)
        {
            throw new InvalidOperationException("The test window moved to a different host.");
        }

        WriteStyle(target.Handle, StyleIndex, originalStyle);
        WriteStyle(target.Handle, ExtendedStyleIndex, originalExtendedStyle);
        if (!SetWindowPos(target.Handle, 0, 0, 0, 0, 0, NoActivate | NoZOrder | NoMove | NoSize | FrameChanged) ||
            !SetWindowPlacement(target.Handle, in originalPlacement))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        if (GetParent(target.Handle) != 0 || (ReadStyle(target.Handle, StyleIndex) & ChildStyle) != 0)
        {
            throw new InvalidOperationException("Windows did not confirm that the test window returned to the desktop.");
        }

        changed = false;
    }
}
