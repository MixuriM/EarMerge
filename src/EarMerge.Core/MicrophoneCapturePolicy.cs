namespace EarMerge.Core;

public enum MicrophoneAction
{
    None,
    Open,
    Close,
}

/// <param name="WaitMs">Em quantos ms reavaliar sozinho (a espera de um intervalo mínimo), ou <see cref="Timeout.Infinite"/> se só um sinal pode mudar a decisão.</param>
public readonly record struct MicrophoneDecision(MicrophoneAction Action, int WaitMs);

/// <summary>
/// Quando abrir, fechar e reabrir a captura do microfone (Etapa 4, D3 e D4). Lógica pura: o tempo entra em ticks e quem abre o dispositivo é o controlador.
/// <para>
/// Abre só com chave ligada e fecha na hora quando a última desliga (o indicador de microfone do Windows apaga). Falha de abertura não tenta de novo
/// por temporizador: só o aviso do Windows (<see cref="Signal"/>) ou desligar e ligar a chave liberam outra tentativa, e nunca antes de
/// <see cref="MinRetryMs"/> da falha. Uma captura que para sozinha depois de <see cref="StableMs"/> reabre depois do intervalo mínimo, sem esperar aviso;
/// uma que para antes disso conta como falha, para não virar laço de abre e cai.
/// </para>
/// Uma thread só (a do controlador): <see cref="Signal"/> também é chamado por ela, depois de ler o aviso que veio de outra.
/// </summary>
public sealed class MicrophoneCapturePolicy
{
    public const int MinRetryMs = 500;
    public const int StableMs = 2000;

    private readonly long _ticksPerSecond;
    private readonly long _minRetryTicks;
    private readonly long _stableTicks;
    private bool _retryAllowed = true;
    private long _notBefore = long.MinValue;
    private long _openedAt = long.MinValue / 2;

    public MicrophoneCapturePolicy(long ticksPerSecond)
    {
        _ticksPerSecond = ticksPerSecond;
        _minRetryTicks = MinRetryMs * ticksPerSecond / 1000;
        _stableTicks = StableMs * ticksPerSecond / 1000;
    }

    /// <summary>Falhas seguidas de abertura (ou paradas logo depois de abrir). Volta a zero quando uma abertura dá certo.</summary>
    public int Failures { get; private set; }

    /// <param name="wanted"><c>registry.AnyMicrophoneEnabled</c> lido agora.</param>
    /// <param name="isOpen">A captura está aberta.</param>
    public MicrophoneDecision Decide(bool wanted, bool isOpen, long nowTicks)
    {
        if (!wanted)
        {
            _retryAllowed = true; // desligar a chave é a tentativa nova do usuário
            return new MicrophoneDecision(isOpen ? MicrophoneAction.Close : MicrophoneAction.None, Timeout.Infinite);
        }

        if (isOpen || !_retryAllowed) return new MicrophoneDecision(MicrophoneAction.None, Timeout.Infinite);
        if (nowTicks < _notBefore)
            return new MicrophoneDecision(MicrophoneAction.None, (int)Math.Ceiling((_notBefore - nowTicks) * 1000.0 / _ticksPerSecond));
        return new MicrophoneDecision(MicrophoneAction.Open, Timeout.Infinite);
    }

    /// <summary>O Windows avisou de mudança de dispositivo. Libera uma tentativa, ainda sujeita ao intervalo mínimo.</summary>
    public void Signal() => _retryAllowed = true;

    public void Opened(long nowTicks)
    {
        Failures = 0;
        _openedAt = nowTicks;
        _retryAllowed = true;
    }

    public void Failed(long nowTicks)
    {
        Failures++;
        _retryAllowed = false;
        _notBefore = nowTicks + _minRetryTicks;
    }

    /// <summary>A captura aberta parou sozinha (microfone removido, trocado ou negado).</summary>
    public void Stopped(long nowTicks)
    {
        if (nowTicks - _openedAt < _stableTicks)
        {
            Failed(nowTicks);
            return;
        }

        _retryAllowed = true;
        _notBefore = nowTicks + _minRetryTicks;
    }
}
