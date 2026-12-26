using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Obsidian.Desktop.Windows;

internal readonly record struct PowerReading(bool? HasBattery, bool? PluggedIn, bool Charging, int? Charge, bool Saver)
{
    internal bool IsLow => HasBattery == true && PluggedIn == false && Charge is <= 15;
}

internal enum Connectivity { Unavailable, Disconnected, LocalNetwork, Internet }

internal readonly record struct MemoryReading(int Percent, ulong UsedBytes, ulong TotalBytes);

internal sealed class SystemStatus
{
    private const byte Unknown = 255;
    private const int NoBattery = 128;
    private const int Charging = 8;
    private const int InternetFlags = 0x440;
    private const int LocalNetworkFlags = 0x330;
    private static readonly Type NetworkManagerType = Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"))!;
    private static readonly bool SingleProcessorGroup = GetActiveProcessorGroupCount() == 1;
    private (ulong Idle, ulong Kernel, ulong User)? previousCpu;

    internal static PowerReading ReadPower()
    {
        if (!GetSystemPowerStatus(out PowerStatus status)) return default;

        bool? pluggedIn = status.ACLineStatus switch { 0 => false, 1 => true, _ => null };
        if (status.BatteryFlag != Unknown && (status.BatteryFlag & NoBattery) != 0)
            return new(false, pluggedIn, false, null, false);

        int? charge = status.BatteryLifePercent <= 100 ? status.BatteryLifePercent : null;
        if (status.BatteryFlag == Unknown && charge is null) return new(null, pluggedIn, false, null, false);
        return new(true, pluggedIn, status.BatteryFlag != Unknown && (status.BatteryFlag & Charging) != 0,
            charge, status.SystemStatusFlag == 1);
    }

    internal static Connectivity ReadConnectivity()
    {
        INetworkListManager? manager = null;
        try
        {
            manager = (INetworkListManager)Activator.CreateInstance(NetworkManagerType)!;
            int flags = manager.GetConnectivity();
            if ((flags & InternetFlags) != 0) return Connectivity.Internet;
            return (flags & LocalNetworkFlags) != 0 ? Connectivity.LocalNetwork : Connectivity.Disconnected;
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or InvalidCastException)
        {
            return Connectivity.Unavailable;
        }
        finally
        {
            if (manager is not null) Marshal.ReleaseComObject(manager);
        }
    }

    internal int? ReadCpu()
    {
        if (!SingleProcessorGroup || !GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
        {
            previousCpu = null;
            return null;
        }

        var previous = previousCpu;
        previousCpu = (idle, kernel, user);
        if (previous is not { } last || idle < last.Idle || kernel < last.Kernel || user < last.User) return null;
        ulong elapsed = kernel - last.Kernel + user - last.User;
        return elapsed == 0 ? null : (int)Math.Round(100 * Math.Clamp(1 - (double)(idle - last.Idle) / elapsed, 0, 1));
    }

    internal static MemoryReading? ReadMemory()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status) || status.TotalPhysical == 0 || status.AvailablePhysical > status.TotalPhysical) return null;
        return new((int)status.MemoryLoad, status.TotalPhysical - status.AvailablePhysical, status.TotalPhysical);
    }

    internal static string? LockSession() => LockWorkStation() ? null :
        $"Could not lock this Windows session. {new Win32Exception(Marshal.GetLastWin32Error()).Message}";

    [ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkListManager
    {
        [return: MarshalAs(UnmanagedType.Interface)] object GetNetworks(int flags);
        [return: MarshalAs(UnmanagedType.Interface)] object GetNetwork(Guid id);
        [return: MarshalAs(UnmanagedType.Interface)] object GetNetworkConnections();
        [return: MarshalAs(UnmanagedType.Interface)] object GetNetworkConnection(Guid id);
        bool IsConnectedToInternet { get; }
        bool IsConnected { get; }
        int GetConnectivity();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        internal byte ACLineStatus;
        internal byte BatteryFlag;
        internal byte BatteryLifePercent;
        internal byte SystemStatusFlag;
        internal uint BatteryLifeTime;
        internal uint BatteryFullLifeTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        internal uint Length;
        internal uint MemoryLoad;
        internal ulong TotalPhysical;
        internal ulong AvailablePhysical;
        internal ulong TotalPageFile;
        internal ulong AvailablePageFile;
        internal ulong TotalVirtual;
        internal ulong AvailableVirtual;
        internal ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out PowerStatus status);

    [DllImport("kernel32.dll")]
    private static extern ushort GetActiveProcessorGroupCount();

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();
}
