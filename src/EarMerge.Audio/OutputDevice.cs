using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace EarMerge.Audio;

/// <summary>Saída de áudio identificada ao iniciar. Só leitura: não muda dispositivo padrão, volume nem mudo.</summary>
public sealed record OutputDeviceInfo(string Id, string Name, string MixFormat)
{
    /// <summary>Saída padrão (Multimedia) quando <paramref name="id"/> é nulo, ou o dispositivo de saída com esse identificador.</summary>
    public static OutputDeviceInfo Resolve(string? id = null)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = id is null
            ? enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
            : enumerator.GetDevice(id);
        if (device.DataFlow != DataFlow.Render)
            throw new ArgumentException("O identificador não é de um dispositivo de saída.", nameof(id));

        using var client = device.CreateAudioClient();
        var mix = client.MixFormat;
        var encoding = mix is WaveFormatExtensible extensible ? extensible.ToStandardWaveFormat().Encoding : mix.Encoding;
        return new OutputDeviceInfo(device.ID, device.FriendlyName, $"{mix.SampleRate} Hz, {mix.Channels} canais, {mix.BitsPerSample} bits {encoding}");
    }

    /// <summary>Identificadores das saídas ativas, para o usuário escolher. Só leitura.</summary>
    public static IReadOnlyList<OutputDeviceInfo> ListActive()
    {
        using var enumerator = new MMDeviceEnumerator();
        var ids = new List<string>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            ids.Add(device.ID);
            device.Dispose();
        }

        return ids.Select(id => Resolve(id)).ToList();
    }
}
