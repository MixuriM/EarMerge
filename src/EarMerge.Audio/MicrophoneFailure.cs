using System.Runtime.InteropServices;
using EarMerge.Core;
using NAudio.CoreAudioApi;

namespace EarMerge.Audio;

/// <summary>
/// Traduz a exceção de abrir ou de capturar o microfone no motivo estruturado (Etapa 6, parte 2a, D8). Percorre a cadeia de <c>InnerException</c>, porque
/// <c>MicrophoneCapture.Create</c> embrulha o erro num <c>InvalidOperationException</c>. O <c>AudioDeviceDisconnectedException</c> do NAudio (visto nos testes M5 da Etapa 4, com a mensagem
/// "The audio device has been disconnected or the audio hardware has been reconfigured") vale como dispositivo indisponível; um <see cref="COMException"/>
/// passa por <see cref="MicrophoneFailures.FromHResult"/>. Nada além disso é reconhecido: o resto é <see cref="MicrophoneFailureReason.Other"/>.
/// </summary>
public static class MicrophoneFailure
{
    public static MicrophoneFailureReason From(Exception error)
    {
        for (var current = error; current is not null; current = current.InnerException)
        {
            if (current is AudioDeviceDisconnectedException) return MicrophoneFailureReason.DeviceUnavailable;
            if (current is COMException com && MicrophoneFailures.FromHResult(com.HResult) is var reason and not MicrophoneFailureReason.Other) return reason;
        }

        return MicrophoneFailureReason.Other;
    }
}
