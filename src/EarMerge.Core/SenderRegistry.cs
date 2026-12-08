using System.Diagnostics;

namespace EarMerge.Core;

/// <summary>
/// Registro dos emissores do receptor: um <see cref="JitterBuffer"/> por <see cref="SenderKey"/>, até <see cref="MaxSenders"/>.
/// <para>
/// A lista é copy-on-write: a thread de áudio lê <see cref="Entries"/> (uma referência a um array imutável) sem lock nem alocação,
/// e quem cria ou remove emissores troca o array inteiro sob um lock. O lock só protege as escritas; o caminho de um pacote de emissor
/// já registrado não pega lock nenhum do registro.
/// </para>
/// Criar e remover emissor aloca (um anel de cerca de 160 KB por emissor, no heap de objetos grandes), mas o ritmo é limitado pelo teto de 8
/// e pelos 10 s de expiração. Risco que continua: pacote forjado com cabeçalho válido e portas diferentes ocupa os 8 lugares até expirar
/// (10 s), porque não há pareamento.
/// </summary>
public sealed class SenderRegistry
{
    public const int MaxSenders = 8;

    private readonly Lock _gate = new();
    private readonly int _targetMs;
    private readonly long _ticksPerSecond;
    private SenderEntry[] _entries = [];
    private long _lastSweep;
    private long _created, _expired, _rejected, _ignoredChannel;

    /// <param name="targetMs">Atraso alvo de cada jitter buffer (5 a 200).</param>
    /// <param name="ticksPerSecond">Frequência dos ticks recebidos; zero (padrão) usa <c>Stopwatch.Frequency</c>, que é o uso real.</param>
    public SenderRegistry(int targetMs = JitterBuffer.DefaultTargetMs, long ticksPerSecond = 0)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(targetMs, JitterBuffer.MinTargetMs); // falha já aqui, não só no primeiro emissor
        ArgumentOutOfRangeException.ThrowIfGreaterThan(targetMs, JitterBuffer.MaxTargetMs);
        _targetMs = targetMs;
        _ticksPerSecond = ticksPerSecond > 0 ? ticksPerSecond : Stopwatch.Frequency;
    }

    /// <summary>Lista atual, imutável. Para a thread de áudio: ler a referência uma vez por leitura. Não alterar o array.</summary>
    public SenderEntry[] Entries => Volatile.Read(ref _entries);

    public int Count => Entries.Length;

    public long Created => Interlocked.Read(ref _created);

    /// <summary>Emissores removidos por terem chegado a Disconnected (10 s sem pacote).</summary>
    public long Expired => Interlocked.Read(ref _expired);

    /// <summary>Pacotes de emissor novo recusados porque os <see cref="MaxSenders"/> lugares estavam ocupados.</summary>
    public long Rejected => Interlocked.Read(ref _rejected);

    /// <summary>Pacotes válidos de canal diferente do 1 (microfone é da Etapa 4, controle é da parte 3 da Etapa 3).</summary>
    public long IgnoredChannel => Interlocked.Read(ref _ignoredChannel);

    /// <summary>
    /// Entrega um pacote já validado por <see cref="PacketHeader.TryParse"/>. Só da thread de recepção. Devolve falso se o pacote foi ignorado
    /// (outro canal, ou emissor novo com o registro cheio). Cria o emissor no primeiro pacote válido de canal 1.
    /// </summary>
    public bool Push(SenderKey key, in PacketHeader header, ReadOnlySpan<byte> payload, long nowTicks)
    {
        if (header.Channel != PacketChannel.System)
        {
            Interlocked.Increment(ref _ignoredChannel);
            return false;
        }

        if (nowTicks - Volatile.Read(ref _lastSweep) >= _ticksPerSecond) Sweep(nowTicks);

        foreach (var entry in Entries)
        {
            if (entry.Key != key) continue;
            entry.Buffer.Push(header, payload, nowTicks);
            return true;
        }

        lock (_gate)
        {
            var current = _entries;
            foreach (var entry in current) // refaz a busca: só a thread de recepção chama Push hoje, mas o lock deixa de depender disso
            {
                if (entry.Key != key) continue;
                entry.Buffer.Push(header, payload, nowTicks);
                return true;
            }

            if (current.Length >= MaxSenders)
            {
                Interlocked.Increment(ref _rejected);
                return false;
            }

            var buffer = new JitterBuffer(_targetMs, _ticksPerSecond);
            buffer.Push(header, payload, nowTicks); // antes de publicar: uma varredura não vê o buffer ainda em Disconnected
            var next = new SenderEntry[current.Length + 1];
            current.CopyTo(next, 0);
            next[^1] = new SenderEntry(key, buffer);
            Volatile.Write(ref _entries, next);
            Interlocked.Increment(ref _created);
            return true;
        }
    }

    /// <summary>
    /// Remove os emissores em Disconnected e libera o lugar. Não pode rodar na thread de áudio: pega o lock de cada buffer e o das escritas.
    /// <see cref="Push"/> chama no máximo uma vez por segundo, e <see cref="GetSnapshots"/> também.
    /// </summary>
    public void Sweep(long nowTicks)
    {
        lock (_gate)
        {
            Volatile.Write(ref _lastSweep, nowTicks);
            var current = _entries;
            var keep = 0;
            Span<bool> alive = stackalloc bool[MaxSenders];
            for (var i = 0; i < current.Length; i++)
            {
                alive[i] = current[i].Buffer.GetSnapshot(nowTicks, 0, null).State != SenderState.Disconnected;
                if (alive[i]) keep++;
            }

            if (keep == current.Length) return;

            var next = new SenderEntry[keep];
            var j = 0;
            for (var i = 0; i < current.Length; i++)
                if (alive[i]) next[j++] = current[i];
            Volatile.Write(ref _entries, next);
            Interlocked.Add(ref _expired, current.Length - keep);
        }
    }

    /// <summary>Chave e fotografia consistente de cada emissor (use isto, não as propriedades soltas dos buffers). Faz a varredura antes.</summary>
    public SenderStatus[] GetSnapshots(long nowTicks, double outputLatencyMs, double? rttMs)
    {
        Sweep(nowTicks);
        var current = Entries;
        var result = new SenderStatus[current.Length];
        for (var i = 0; i < current.Length; i++)
            result[i] = new SenderStatus(current[i].Key, current[i].Buffer.GetSnapshot(nowTicks, outputLatencyMs, rttMs));
        return result;
    }

    /// <summary>Refaz o pré-enchimento de todos (<see cref="JitterBuffer.Restart"/>): antes de reabrir a saída depois de uma parada.</summary>
    public void RestartAll()
    {
        foreach (var entry in Entries) entry.Buffer.Restart();
    }
}
