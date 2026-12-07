namespace EarMerge.Core;

/// <summary>Estado de um emissor no receptor (D8).</summary>
public enum SenderState
{
    /// <summary>Primeiro pacote visto e pré-enchimento incompleto.</summary>
    Connecting,

    /// <summary>Tocando.</summary>
    Active,

    /// <summary>Sem pacote por <see cref="SenderStateMachine.IdleAfterSeconds"/>. Situação normal com o PC do emissor em silêncio: ele para de enviar depois de 500 ms de silêncio digital.</summary>
    Idle,

    /// <summary>Sem pacote por <see cref="SenderStateMachine.DisconnectedAfterSeconds"/>, ou nunca houve pacote. Só um estado: remover a entrada é decisão de quem guarda os emissores.</summary>
    Disconnected,
}

/// <summary>
/// Máquina de estados do emissor (D8). O tempo entra como parâmetro, em ticks de <c>Stopwatch.GetTimestamp()</c>, sem relógio próprio.
/// Não é thread-safe: quem usa (o <see cref="JitterBuffer"/>) serializa.
/// </summary>
public sealed class SenderStateMachine
{
    /// <summary>Valor inicial a calibrar com teste real na parte 3 da Etapa 3.</summary>
    public const int IdleAfterSeconds = 2;

    /// <summary>Valor inicial a calibrar com teste real na parte 3 da Etapa 3.</summary>
    public const int DisconnectedAfterSeconds = 10;

    private readonly long _idleTicks;
    private readonly long _disconnectedTicks;
    private long _lastPacket;

    public SenderStateMachine(long ticksPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ticksPerSecond, 1);
        _idleTicks = IdleAfterSeconds * ticksPerSecond;
        _disconnectedTicks = DisconnectedAfterSeconds * ticksPerSecond;
    }

    public SenderState State { get; private set; } = SenderState.Disconnected;

    /// <summary>Chegou um pacote. Volta de Idle e de Disconnected é sempre por Connecting, para o pré-enchimento ser refeito.</summary>
    public void OnPacket(long now)
    {
        Update(now);
        if (State is SenderState.Idle or SenderState.Disconnected) State = SenderState.Connecting;
        _lastPacket = now;
    }

    /// <summary>O pré-enchimento terminou: Connecting vira Active. Nos outros estados não faz nada.</summary>
    public void OnPlaybackStarted()
    {
        if (State == SenderState.Connecting) State = SenderState.Active;
    }

    /// <summary>O buffer recomeçou (ressincronização): o pré-enchimento será refeito.</summary>
    public void Restart()
    {
        if (State == SenderState.Active) State = SenderState.Connecting;
    }

    /// <summary>Aplica os limiares ao tempo decorrido desde o último pacote e devolve o estado. Limiar atingido (maior ou igual) já conta.</summary>
    public SenderState Update(long now)
    {
        if (State == SenderState.Disconnected) return State;

        var elapsed = now - _lastPacket;
        if (elapsed >= _disconnectedTicks) State = SenderState.Disconnected;
        else if (elapsed >= _idleTicks) State = SenderState.Idle;
        return State;
    }
}
