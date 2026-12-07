namespace EarMerge.Core;

/// <summary>
/// Perda em porcentagem numa janela deslizante de cerca de 10 s (baldes de 1 s), com o tempo em ticks recebido por parâmetro.
/// A janela cobre de 9 a 10 s: o balde mais antigo sai inteiro de uma vez. Não é thread-safe.
/// </summary>
public sealed class LossWindow
{
    public const int Seconds = 10;

    private readonly long _ticksPerSecond;
    private readonly long[] _received = new long[Seconds];
    private readonly long[] _lost = new long[Seconds];
    private bool _started;
    private long _current;

    public LossWindow(long ticksPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ticksPerSecond, 1);
        _ticksPerSecond = ticksPerSecond;
    }

    /// <summary>
    /// Soma ao balde do instante. <paramref name="lost"/> pode ser negativo: um pacote atrasado que chega desfaz uma perda já contada.
    /// </summary>
    public void Record(long now, long received, long lost)
    {
        Advance(now);
        var bucket = (int)(_current % Seconds);
        _received[bucket] += received;
        _lost[bucket] += lost;
    }

    /// <summary>Perdidos sobre esperados (recebidos mais perdidos) na janela, de 0 a 100.</summary>
    public double Percent(long now)
    {
        Advance(now);
        long received = 0, lost = 0;
        for (var i = 0; i < Seconds; i++)
        {
            received += _received[i];
            lost += _lost[i];
        }

        received = Math.Max(received, 0);
        lost = Math.Max(lost, 0);
        var expected = received + lost;
        return expected == 0 ? 0 : lost * 100.0 / expected;
    }

    // Relógio que anda para trás fica no balde atual: a janela nunca volta no tempo.
    private void Advance(long now)
    {
        var second = Math.Max(now, 0) / _ticksPerSecond;
        if (!_started)
        {
            _started = true;
            _current = second;
            return;
        }

        if (second <= _current) return;
        var steps = Math.Min(second - _current, Seconds);
        for (var k = 1; k <= steps; k++)
        {
            var bucket = (int)((_current + k) % Seconds);
            _received[bucket] = 0;
            _lost[bucket] = 0;
        }
        _current = second;
    }
}
