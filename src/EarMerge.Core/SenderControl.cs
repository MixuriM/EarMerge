namespace EarMerge.Core;

/// <summary>
/// Vida e RTT de um emissor pelo canal de controle, separados do <see cref="JitterBuffer"/> de propósito: o ping não é áudio, então não entra no buffer,
/// não refaz pré-enchimento e não conta como recebido. Guarda quando o último ping chegou e o último RTT que o emissor informou nele.
/// O tempo é parâmetro (ticks de <c>Stopwatch.GetTimestamp()</c>). Escrito pela thread de recepção e lido pela varredura e pela interface: um lock curto
/// (1 ping por segundo por emissor), sem alocação.
/// </summary>
public sealed class SenderControl
{
    /// <summary>
    /// Idade máxima do último RTT informado. O ping leva a medida a cada segundo; 5 s sem ping com medida (ou com o valor "não medido")
    /// é rede ou emissor em apuros, e mostrar o número antigo como atual enganaria.
    /// </summary>
    public const int RttMaxAgeSeconds = 5;

    private readonly Lock _gate = new();
    private readonly long _recentTicks;
    private readonly long _rttMaxAgeTicks;
    private bool _hasPing;
    private long _lastPing;
    private bool _hasRtt;
    private uint _rttMicros;

    public SenderControl(long ticksPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ticksPerSecond, 1);
        _recentTicks = SenderStateMachine.DisconnectedAfterSeconds * ticksPerSecond; // as mesmas constantes do áudio: nenhum valor novo
        _rttMaxAgeTicks = RttMaxAgeSeconds * ticksPerSecond;
    }

    /// <summary>Chegou um ping deste emissor, com o último RTT que ele mediu (<see cref="ControlMessage.RttNotMeasured"/> se nenhum).</summary>
    public void OnPing(long nowTicks, uint rttMicros)
    {
        lock (_gate)
        {
            _hasPing = true;
            _lastPing = nowTicks;
            _hasRtt = rttMicros != ControlMessage.RttNotMeasured;
            _rttMicros = rttMicros;
        }
    }

    /// <summary>Houve ping há menos de <see cref="SenderStateMachine.DisconnectedAfterSeconds"/>: o app do emissor está vivo mesmo sem áudio.</summary>
    public bool IsRecent(long nowTicks)
    {
        lock (_gate) return _hasPing && nowTicks - _lastPing < _recentTicks;
    }

    /// <summary>Último RTT informado em ms, ou <c>null</c> se nunca houve, se o ping disse "não medido" ou se o ping tem mais de <see cref="RttMaxAgeSeconds"/> s.</summary>
    public double? RttMs(long nowTicks)
    {
        lock (_gate) return _hasRtt && nowTicks - _lastPing <= _rttMaxAgeTicks ? _rttMicros / 1000.0 : null;
    }
}
