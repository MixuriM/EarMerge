using EarMerge.Core;

namespace EarMerge.Tests;

// Motivo da falha do microfone (Etapa 6, parte 2a, D8). Só os códigos confirmados na documentação ou vistos nos testes M5 da Etapa 4.
public class MicrophoneFailuresTests
{
    [Fact]
    public void E_ACCESSDENIED_e_acesso_negado() =>
        Assert.Equal(MicrophoneFailureReason.AccessDenied, MicrophoneFailures.FromHResult(unchecked((int)0x80070005)));

    [Fact]
    public void ERROR_NOT_FOUND_e_dispositivo_indisponivel() =>
        Assert.Equal(MicrophoneFailureReason.DeviceUnavailable, MicrophoneFailures.FromHResult(unchecked((int)0x80070490)));

    [Theory]
    [InlineData(0)]
    [InlineData(unchecked((int)0x80004005))] // E_FAIL
    [InlineData(unchecked((int)0x88890004))] // valor não confirmado na documentação lida: cai em Other
    [InlineData(-1)]
    public void Codigo_sem_confirmacao_cai_em_Other(int hresult) =>
        Assert.Equal(MicrophoneFailureReason.Other, MicrophoneFailures.FromHResult(hresult));
}

// Do lado do Audio: a exceção que o NAudio e o Windows deram nos testes M5 vira o motivo estruturado.
public class MicrophoneFailureFromExceptionTests
{
    [Fact]
    public void COMException_de_acesso_negado_embrulhada_pelo_Create_e_acesso_negado()
    {
        var erro = new InvalidOperationException("Não consegui abrir o microfone", new System.Runtime.InteropServices.COMException("Core Audio error 0x80070005", unchecked((int)0x80070005)));

        Assert.Equal(MicrophoneFailureReason.AccessDenied, EarMerge.Audio.MicrophoneFailure.From(erro));
    }

    [Fact]
    public void Dispositivo_desconectado_do_NAudio_e_indisponivel() =>
        Assert.Equal(MicrophoneFailureReason.DeviceUnavailable, EarMerge.Audio.MicrophoneFailure.From(new NAudio.CoreAudioApi.AudioDeviceDisconnectedException(unchecked((int)0x80070490))));

    [Fact]
    public void Elemento_nao_encontrado_e_indisponivel() =>
        Assert.Equal(MicrophoneFailureReason.DeviceUnavailable, EarMerge.Audio.MicrophoneFailure.From(new System.Runtime.InteropServices.COMException("x", unchecked((int)0x80070490))));

    [Fact]
    public void Erro_desconhecido_e_Other()
    {
        Assert.Equal(MicrophoneFailureReason.Other, EarMerge.Audio.MicrophoneFailure.From(new InvalidOperationException("x")));
        Assert.Equal(MicrophoneFailureReason.Other, EarMerge.Audio.MicrophoneFailure.From(new System.Runtime.InteropServices.COMException("x", unchecked((int)0x80004005))));
    }
}
