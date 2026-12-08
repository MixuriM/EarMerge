namespace EarMerge.Core;

/// <summary>
/// Rastreador de RTT do emissor, com o tempo por parâmetro (ticks de <c>Stopwatch.GetTimestamp()</c>). O RTT é o instante de agora menos o instante
/// de envio devolvido no eco, os dois do relógio do próprio emissor: nada depende do relógio do receptor. Descarta (e conta) RTT negativo ou acima de
/// <see cref="MaxRttSeconds"/>, eco duplicado, fora de ordem ou de ping que não foi enviado. Sem alocação.
/// Thread-safe: <see cref="OnPingSent"/> roda na thread de ping e <see cref="OnEcho"/> na de recepção do emissor.
/// </summary>
public sealed class RttTracker
{
    /// <summary>RTT acima disto é lixo (eco velho, relógio errado): descartado. 10 s é muito além de qualquer rede local.</summary>
    public const int MaxRttSeconds = 10;

    /// <summary>Pings enviados desde o último eco válido para voltar a "não medido". Com 1 ping por segundo são 5 s sem resposta.</summary>
    public const int MissedPingsBeforeReset = 5;

    /// <summary>Média móvel exponencial: cada amostra nova pesa 1/8, como o RTT suavizado do TCP. Simples e sem janela para guardar.</summary>
    public const int SmoothingDivisor = 8;

    private readonly Lock _gate = new();
    private readonly long _ticksPerSecond;
    private readonly long _maxTicks;
    private uint _lastSentId;
    private uint _lastAcceptedId;
    private int _sinceEcho;
    private long _pings, _echoes, _discarded;
    private uint _lastMicros = ControlMessage.RttNotMeasured;
    private double _averageMicros = double.NaN;

    /// <param name="firstId">Só para teste da volta do identificador: o primeiro ping usa <c>firstId + 1</c>.</param>
    public RttTracker(long ticksPerSecond, uint firstId = 0)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ticksPerSecond, 1);
        _ticksPerSecond = ticksPerSecond;
        _maxTicks = MaxRttSeconds * ticksPerSecond;
        _lastSentId = firstId;
        _lastAcceptedId = firstId;
    }

    public long PingsSent => Interlocked.Read(ref _pings);

    public long EchoesReceived => Interlocked.Read(ref _echoes);

    /// <summary>Ecos descartados: RTT fora da faixa, duplicado, fora de ordem, de ping não enviado ou do tipo errado.</summary>
    public long Discarded => Interlocked.Read(ref _discarded);

    /// <summary>Último RTT em microssegundos, para o campo do ping; <see cref="ControlMessage.RttNotMeasured"/> se não medido.</summary>
    public uint LastRttMicros
    {
        get { lock (_gate) return _lastMicros; }
    }

    public double? LastRttMs
    {
        get { lock (_gate) return _lastMicros == ControlMessage.RttNotMeasured ? null : _lastMicros / 1000.0; }
    }

    public double? AverageRttMs
    {
        get { lock (_gate) return double.IsNaN(_averageMicros) ? null : _averageMicros / 1000.0; }
    }

    /// <summary>Registra um ping prestes a sair e devolve o identificador dele. Depois de <see cref="MissedPingsBeforeReset"/> pings sem eco o RTT volta a "não medido".</summary>
    public uint OnPingSent()
    {
        lock (_gate)
        {
            Interlocked.Increment(ref _pings);
            if (++_sinceEcho >= MissedPingsBeforeReset)
            {
                _lastMicros = ControlMessage.RttNotMeasured;
                _averageMicros = double.NaN;
            }

            unchecked { _lastSentId++; }
            return _lastSentId;
        }
    }

    /// <summary>Processa um eco recebido. Verdadeiro se virou uma medida; falso (e contado em <see cref="Discarded"/>) se foi descartado.</summary>
    public bool OnEcho(in ControlMessage echo, long nowTicks)
    {
        lock (_gate)
        {
            // Id novo (depois do último aceito, com volta) e já enviado (até o último enviado). Duplicado, atrasado e inventado ficam de fora.
            var isNew = unchecked((int)(echo.Id - _lastAcceptedId)) > 0 && unchecked((int)(_lastSentId - echo.Id)) >= 0;
            var elapsed = unchecked(nowTicks - echo.SentTicks);
            // Estouro do subtrair com SentTicks hostil dá negativo ou enorme: os dois caem fora da faixa. O limite é checado antes de multiplicar.
            var inRange = echo.SentTicks <= nowTicks && elapsed >= 0 && elapsed <= _maxTicks;
            if (echo.Type != ControlType.Echo || !isNew || !inRange)
            {
                Interlocked.Increment(ref _discarded);
                return false;
            }

            var micros = (uint)(elapsed * 1_000_000 / _ticksPerSecond);
            _lastAcceptedId = echo.Id;
            _sinceEcho = 0;
            _lastMicros = micros;
            _averageMicros = double.IsNaN(_averageMicros) ? micros : _averageMicros + (micros - _averageMicros) / SmoothingDivisor;
            Interlocked.Increment(ref _echoes);
            return true;
        }
    }
}
