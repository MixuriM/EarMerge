using EarMerge.Core;
using NAudio.CoreAudioApi;

namespace EarMerge.Audio;

/// <summary>
/// Mudo real dos dispositivos de saída pelo Core Audio. Só mexe no mudo: nunca no volume nem no dispositivo padrão (D1).
/// Cada chamada abre e fecha o próprio enumerador, então não guarda COM entre threads.
/// </summary>
public sealed class CoreAudioMuteDevices : IMuteDevices
{
    public string? GetDefaultOutputId()
    {
        using var enumerator = new MMDeviceEnumerator();
        if (!enumerator.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var device) || device is null) return null;
        using (device) return device.ID;
    }

    public bool GetMute(string deviceId)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDevice(deviceId);
        return device.AudioEndpointVolume.Mute;
    }

    public void SetMute(string deviceId, bool muted)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDevice(deviceId);
        device.AudioEndpointVolume.Mute = muted;
    }

    public string DescribeDevice(string deviceId)
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDevice(deviceId);
            return device.FriendlyName;
        }
        catch (Exception)
        {
            return deviceId;
        }
    }
}
