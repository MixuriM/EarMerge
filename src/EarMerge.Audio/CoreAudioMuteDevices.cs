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
        using var device = OpenActive(enumerator, deviceId);
        return device.AudioEndpointVolume.Mute;
    }

    public void SetMute(string deviceId, bool muted)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = OpenActive(enumerator, deviceId);
        var volume = device.AudioEndpointVolume;
        volume.Mute = muted;
        // No T6/T7 (07/12/2026) um fone Bluetooth desligado aceitou a restauração sem erro e voltou mudo ao reconectar: confere a leitura.
        if (volume.Mute != muted) throw new InvalidOperationException("o Windows não guardou o novo estado do mudo");
    }

    // Dispositivo desligado (Unplugged/NotPresent) não é mexido: aceita a escrita sem efeito durável. A entrada fica pendente até ele voltar.
    private static MMDevice OpenActive(MMDeviceEnumerator enumerator, string deviceId)
    {
        var device = enumerator.GetDevice(deviceId);
        if (device.State == DeviceState.Active) return device;
        var state = device.State;
        device.Dispose();
        throw new InvalidOperationException($"dispositivo não está ativo ({state})");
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
