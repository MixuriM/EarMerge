namespace EarMerge.Core;

/// <summary>Por que o microfone do PC não abriu (Etapa 6, parte 2a, D8). <see cref="None"/>: nenhuma falha no momento.</summary>
public enum MicrophoneFailureReason
{
    None,

    /// <summary>O Windows negou o acesso (privacidade do microfone).</summary>
    AccessDenied,

    /// <summary>O dispositivo foi desconectado, removido, reconfigurado ou não existe mais.</summary>
    DeviceUnavailable,

    /// <summary>Qualquer outra causa, ou código sem confirmação.</summary>
    Other,
}

/// <summary>
/// Mapeamento puro de HRESULT para o motivo da falha. Só entram códigos confirmados: 0x80070005 (E_ACCESSDENIED, documentação "Common HRESULT values" e visto no M5c
/// da Etapa 4) e 0x80070490 (ERROR_NOT_FOUND, visto no M5 da Etapa 4 e já tratado em <c>AudioEndpoints.DefaultId</c>). O resto cai em
/// <see cref="MicrophoneFailureReason.Other"/>: o valor numérico de AUDCLNT_E_DEVICE_INVALIDATED não foi confirmado na documentação lida, então o desconectado
/// é reconhecido no Audio pelo tipo da exceção do NAudio (<c>AudioDeviceDisconnectedException</c>), e não por número.
/// </summary>
public static class MicrophoneFailures
{
    public static MicrophoneFailureReason FromHResult(int hresult) => unchecked((uint)hresult) switch
    {
        0x80070005 => MicrophoneFailureReason.AccessDenied,
        0x80070490 => MicrophoneFailureReason.DeviceUnavailable,
        _ => MicrophoneFailureReason.Other,
    };
}
