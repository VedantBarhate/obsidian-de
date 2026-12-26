using System.Runtime.InteropServices;

namespace Obsidian.Desktop.Windows;

internal sealed record AudioOutputState(string DeviceId, int Volume, bool Muted);

internal sealed record AudioOutputResult(AudioOutputState? State, string? Message = null);

internal static class AudioOutput
{
    private const int NoEndpoint = unchecked((int)0x80070490);
    private const int Render = 0;
    private const int Multimedia = 1;
    private const uint AllClassContexts = 23;
    private static readonly Guid EndpointVolumeId = typeof(IAudioEndpointVolume).GUID;
    private static readonly Type EnumeratorType = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!;

    internal static AudioOutputResult Read() => Access();

    internal static AudioOutputResult SetVolume(string deviceId, int volume) =>
        Access(deviceId, volume: Math.Clamp(volume, 0, 100));

    internal static AudioOutputResult SetMute(string deviceId, bool muted) => Access(deviceId, muted: muted);

    private static AudioOutputResult Access(string? expectedDevice = null, int? volume = null, bool? muted = null)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        IAudioEndpointVolume? endpoint = null;
        string? notice = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(EnumeratorType)!;
            device = enumerator.GetDefaultAudioEndpoint(Render, Multimedia);
            string id = device.GetId();
            endpoint = (IAudioEndpointVolume)device.Activate(in EndpointVolumeId, AllClassContexts, 0);

            if (expectedDevice is not null)
            {
                if (!string.Equals(id, expectedDevice, StringComparison.OrdinalIgnoreCase))
                    notice = "The default audio output changed. Try again on the new output.";
                else
                {
                    try
                    {
                        if (volume is { } level) endpoint.SetMasterVolumeLevelScalar(level / 100f, 0);
                        else if (muted is { } mute) endpoint.SetMute(mute, 0);
                    }
                    catch (Exception error) when (error is COMException or UnauthorizedAccessException)
                    {
                        notice = volume is null ? "Windows could not change the default output mute state." :
                            "Windows could not change the default output volume.";
                    }
                }
            }

            int actualVolume = Math.Clamp((int)Math.Round(endpoint.GetMasterVolumeLevelScalar() * 100), 0, 100);
            bool actualMute = endpoint.GetMute();
            if (notice is null && muted is { } requestedMute && actualMute != requestedMute)
                notice = "Windows did not confirm the requested mute state.";
            return new(new AudioOutputState(id, actualVolume, actualMute), notice);
        }
        catch (COMException error) when (error.HResult == NoEndpoint)
        {
            return new(null, "No default audio output.");
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or InvalidCastException)
        {
            return new(null, expectedDevice is null ? "Audio status unavailable." : "Windows could not change the audio output level.");
        }
        finally
        {
            if (endpoint is not null) Marshal.ReleaseComObject(endpoint);
            if (device is not null) Marshal.ReleaseComObject(device);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [return: MarshalAs(UnmanagedType.Interface)] object EnumAudioEndpoints(int flow, uint states);
        IMMDevice GetDefaultAudioEndpoint(int flow, int role);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [return: MarshalAs(UnmanagedType.IUnknown)] object Activate(in Guid interfaceId, uint classContext, nint activation);
        [return: MarshalAs(UnmanagedType.Interface)] object OpenPropertyStore(uint mode);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetId();
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(nint callback);
        void UnregisterControlChangeNotify(nint callback);
        uint GetChannelCount();
        void SetMasterVolumeLevel(float decibels, nint context);
        void SetMasterVolumeLevelScalar(float volume, nint context);
        float GetMasterVolumeLevel();
        float GetMasterVolumeLevelScalar();
        void SetChannelVolumeLevel(uint channel, float decibels, nint context);
        void SetChannelVolumeLevelScalar(uint channel, float volume, nint context);
        float GetChannelVolumeLevel(uint channel);
        float GetChannelVolumeLevelScalar(uint channel);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, nint context);
        [return: MarshalAs(UnmanagedType.Bool)] bool GetMute();
    }
}
