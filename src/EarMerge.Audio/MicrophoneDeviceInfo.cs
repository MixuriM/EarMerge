using NAudio.CoreAudioApi;

namespace EarMerge.Audio;

/// <summary>Microfone (entrada) identificado só para listar e escolher. Só leitura: não abre stream, não muda padrão, volume nem mudo.</summary>
public sealed record MicrophoneDeviceInfo(string Id, string Name, string MixFormat)
{
    /// <summary>Entrada padrão do sistema (papel Console), ou nulo se não há nenhuma.</summary>
    public static string? DefaultId() => AudioEndpoints.DefaultId(DataFlow.Capture, Role.Console);

    /// <summary>Microfones ativos. O formato do mix pode vir como indisponível (por exemplo, acesso negado pela privacidade do Windows).</summary>
    public static IReadOnlyList<MicrophoneDeviceInfo> ListActive()
    {
        var list = new List<MicrophoneDeviceInfo>();
        foreach (var endpoint in AudioEndpoints.ListActive(DataFlow.Capture))
            list.Add(new MicrophoneDeviceInfo(endpoint.Id, endpoint.Name, MixOf(endpoint.Id)));
        return list;
    }

    private static string MixOf(string id)
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDevice(id);
            using var client = device.CreateAudioClient();
            var mix = client.MixFormat;
            return $"{mix.SampleRate} Hz, {mix.Channels} canais, {mix.BitsPerSample} bits";
        }
        catch (Exception e)
        {
            return $"indisponível ({e.GetType().Name}: {e.Message})";
        }
    }
}
