namespace EarMerge.Core;

/// <summary>
/// Balde de fichas com o tempo por parâmetro (ticks de <c>Stopwatch.GetTimestamp()</c>). Começa cheio e o teto é a taxa de um segundo:
/// uma rajada de até <c>ratePerSecond</c> passa, e depois só a taxa. Relógio que anda para trás não gera fichas e só move a referência.
/// Sem alocação. Não é thread-safe: um só chamador (a thread de recepção).
/// </summary>
public sealed class TokenBucket
{
    private readonly long _costTicks;
    private readonly long _capacityTicks;
    private long _credit;
    private long _last;
    private bool _started;

    public TokenBucket(int ratePerSecond, long ticksPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ratePerSecond, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(ticksPerSecond, ratePerSecond);
        _costTicks = ticksPerSecond / ratePerSecond; // o crédito é guardado em ticks: reabastecer é somar o tempo decorrido, sem ponto flutuante
        _capacityTicks = _costTicks * ratePerSecond;
        _credit = _capacityTicks;
    }

    /// <summary>Tira uma ficha. Falso se não há.</summary>
    public bool TryTake(long nowTicks)
    {
        if (!_started)
        {
            _started = true;
            _last = nowTicks;
        }

        if (nowTicks > _last)
        {
            var elapsed = unchecked(nowTicks - _last);
            _credit = elapsed < 0 || elapsed >= _capacityTicks ? _capacityTicks : Math.Min(_capacityTicks, _credit + elapsed); // negativo: estouro, ou seja, tempo enorme
        }

        _last = nowTicks; // relógio para trás: só move a referência, sem ficha nova
        if (_credit < _costTicks) return false;

        _credit -= _costTicks;
        return true;
    }
}
