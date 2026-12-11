namespace EarMerge.Core;

/// <summary>
/// Lado do receptor do canal de controle: dado o payload de um pacote de canal 3, escreve o eco e devolve o tamanho, ou zero para não responder.
/// Só ping válido é respondido (eco, tipo desconhecido ou tamanho diferente do fixo são contados em <see cref="Invalid"/>), e o eco tem
/// exatamente o tamanho do ping. O limite global de <see cref="EchosPerSecond"/> ecos por segundo impede que o receptor sirva de refletor
/// de tráfego para quem forja a origem; o que passa do limite é descartado e contado em <see cref="Throttled"/>.
/// Não depende do registro de emissores: um emissor em silêncio, sem entrada no registro, também recebe eco. Sem alocação, sem exceção por conteúdo.
/// Roda só na thread de recepção; os contadores podem ser lidos de outra.
/// </summary>
public sealed class ControlEchoResponder
{
    /// <summary>
    /// Limite global de ecos por segundo. O uso normal é 1 por segundo por emissor (até 8 emissores): 50 dá folga de mais de 6 vezes
    /// sem deixar o receptor devolver mais que isso a um atacante. Um atacante em flood também esgota as fichas dos emissores legítimos
    /// (risco aceito: o áudio não depende do eco, só o RTT mostrado).
    /// </summary>
    public const int EchosPerSecond = 50;

    private readonly TokenBucket _bucket;
    private long _answered, _throttled, _invalid, _names;

    /// <param name="ticksPerSecond">Frequência dos ticks recebidos; zero (padrão) usa <c>Stopwatch.Frequency</c>, que é o uso real.</param>
    public ControlEchoResponder(long ticksPerSecond = 0) =>
        _bucket = new TokenBucket(EchosPerSecond, ticksPerSecond > 0 ? ticksPerSecond : System.Diagnostics.Stopwatch.Frequency);

    public long Answered => Interlocked.Read(ref _answered);

    /// <summary>Pings válidos descartados pelo limite de taxa.</summary>
    public long Throttled => Interlocked.Read(ref _throttled);

    /// <summary>Payloads de controle que não eram um ping válido (tamanho errado, tipo desconhecido, eco no lugar de ping).</summary>
    public long Invalid => Interlocked.Read(ref _invalid);

    /// <summary>Mensagens de nome do emissor (<see cref="SenderName"/>) vistas e deixadas sem resposta. Quem guarda o nome é o <see cref="SenderRegistry"/>.</summary>
    public long NamesIgnored => Interlocked.Read(ref _names);

    /// <summary>Devolve o tamanho do eco escrito em <paramref name="response"/>, ou 0. Lança só se <paramref name="response"/> for menor que o payload fixo (erro de quem chama).</summary>
    public int Respond(ReadOnlySpan<byte> payload, long nowTicks, Span<byte> response)
    {
        if (response.Length < ControlMessage.PayloadSize)
            throw new ArgumentException($"A resposta precisa de {ControlMessage.PayloadSize} bytes.", nameof(response));

        if (SenderName.IsNameMessage(payload))
        {
            Interlocked.Increment(ref _names); // o nome não é ping: sem eco e sem contar como inválido
            return 0;
        }


        if (!ControlMessage.TryParse(payload, out var message) || message.Type != ControlType.Ping)
        {
            Interlocked.Increment(ref _invalid);
            return 0;
        }

        if (!_bucket.TryTake(nowTicks))
        {
            Interlocked.Increment(ref _throttled);
            return 0;
        }

        message.ToEcho().Write(response);
        Interlocked.Increment(ref _answered);
        return ControlMessage.PayloadSize;
    }
}
