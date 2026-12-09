using System.Runtime.InteropServices;
using EarMerge.Core;
using NAudio.CoreAudioApi;

namespace EarMerge.Audio;

/// <summary>Enumeração de dispositivos para a lógica do Core (VB-Cable, anti-laço). Só leitura: não muda dispositivo padrão, volume nem mudo.</summary>
public static class AudioEndpoints
{
    /// <summary>Dispositivos ativos do fluxo (saídas ou entradas), com identificador e nome amigável.</summary>
    public static IReadOnlyList<AudioEndpoint> ListActive(DataFlow flow)
    {
        using var enumerator = new MMDeviceEnumerator();
        var list = new List<AudioEndpoint>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active))
        {
            list.Add(new AudioEndpoint(device.ID, device.FriendlyName));
            device.Dispose();
        }

        return list;
    }

    /// <summary>Identificador do dispositivo padrão do fluxo e do papel, ou nulo se o Windows não tem nenhum (elemento não encontrado). Outro erro sobe.</summary>
    public static string? DefaultId(DataFlow flow, Role role)
    {
        using var enumerator = new MMDeviceEnumerator();
        try
        {
            using var device = enumerator.GetDefaultAudioEndpoint(flow, role);
            return device.ID;
        }
        catch (COMException e) when (e.HResult == unchecked((int)0x80070490))
        {
            return null; // ERROR_NOT_FOUND: sem dispositivo padrão neste papel agora
        }
    }

    /// <summary>As saídas padrão nos três papéis. Uma falha de leitura sobe: quem decide o anti-laço deve tratá-la como "não sei", nunca como "sem padrão".</summary>
    public static DefaultRenderIds DefaultRenders() => new(
        DefaultId(DataFlow.Render, Role.Console),
        DefaultId(DataFlow.Render, Role.Multimedia),
        DefaultId(DataFlow.Render, Role.Communications));
}
