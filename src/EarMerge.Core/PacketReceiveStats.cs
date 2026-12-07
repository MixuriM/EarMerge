namespace EarMerge.Core;

/// <summary>Resultado de <see cref="PacketReceiveStats.Accept"/>.</summary>
public enum PacketVerdict
{
    /// <summary>Descartado: não é um pacote do protocolo (D3). Só foi contado.</summary>
    Invalid,

    /// <summary>Sequência nova, a mais alta até agora.</summary>
    InOrder,

    /// <summary>Atrasado: chegou depois de um pacote de sequência maior.</summary>
    OutOfOrder,

    /// <summary>Já tinha chegado.</summary>
    Duplicate,
}

/// <summary>
/// Valida os datagramas recebidos e conta recebidos, perdidos, fora de ordem, duplicados e inválidos pela sequência (aritmética de uint32 com volta).
/// Um salto na sequência conta como perdido; se o pacote atrasado chegar depois, deixa de ser perdido.
/// Só uma thread chama <see cref="Accept"/> e <see cref="Reset"/>; qualquer thread pode ler os contadores. Sem alocação.
/// </summary>
public sealed class PacketReceiveStats
{
    // shortcut: janela de 64 pacotes (320 ms) para atrasados e duplicados, aumentar se a Etapa 3 medir atrasos maiores.
    private const int WindowSize = 64;

    private long _received, _lost, _outOfOrder, _duplicates, _invalid;
    private bool _started;
    private uint _highest;
    private ulong _window; // bit n = pacote (_highest - n) já chegou

    /// <summary>Pacotes válidos distintos que chegaram (sem duplicados).</summary>
    public long Received => Volatile.Read(ref _received);

    /// <summary>Pacotes que faltam na sequência e ainda não chegaram.</summary>
    public long Lost => Volatile.Read(ref _lost);

    public long OutOfOrder => Volatile.Read(ref _outOfOrder);
    public long Duplicates => Volatile.Read(ref _duplicates);
    public long Invalid => Volatile.Read(ref _invalid);

    /// <summary>Perdidos sobre esperados (recebidos mais perdidos), de 0 a 100.</summary>
    public double LossPercent
    {
        get
        {
            var lost = Lost;
            var expected = Received + lost;
            return expected == 0 ? 0 : lost * 100.0 / expected;
        }
    }

    /// <summary>Valida o datagrama inteiro, atualiza os contadores e devolve o veredito. Nunca lança por conteúdo recebido.</summary>
    public PacketVerdict Accept(ReadOnlySpan<byte> datagram, out PacketHeader header)
    {
        if (!PacketHeader.TryParse(datagram, out header))
        {
            Add(ref _invalid, 1);
            return PacketVerdict.Invalid;
        }

        return Accept(header);
    }

    /// <summary>Conta um cabeçalho já validado por <see cref="PacketHeader.TryParse"/> (o jitter buffer lê o cabeçalho uma vez só).</summary>
    public PacketVerdict Accept(in PacketHeader header)
    {
        var sequence = header.Sequence;
        if (!_started)
        {
            _started = true;
            _highest = sequence;
            // Pacotes anteriores ao primeiro visto contam como já vistos (duplicados): nunca foram dados como perdidos.
            _window = ulong.MaxValue;
            Add(ref _received, 1);
            return PacketVerdict.InOrder;
        }

        var diff = unchecked((int)(sequence - _highest));
        if (diff > 0)
        {
            if (diff > 1) Add(ref _lost, diff - 1);
            _window = diff >= WindowSize ? 1UL : (_window << diff) | 1UL;
            _highest = sequence;
            Add(ref _received, 1);
            return PacketVerdict.InOrder;
        }

        var age = -(long)diff;
        if (age >= WindowSize)
        {
            // shortcut: além da janela não dá para saber se é atrasado ou repetido: conta só como fora de ordem.
            Add(ref _outOfOrder, 1);
            return PacketVerdict.OutOfOrder;
        }

        var bit = 1UL << (int)age;
        if ((_window & bit) != 0)
        {
            Add(ref _duplicates, 1);
            return PacketVerdict.Duplicate;
        }

        _window |= bit;
        Add(ref _lost, -1);
        Add(ref _outOfOrder, 1);
        Add(ref _received, 1);
        return PacketVerdict.OutOfOrder;
    }

    /// <summary>Zera tudo. O próximo pacote vira o primeiro (emissor reiniciado, D8).</summary>
    public void Reset()
    {
        _started = false;
        _highest = 0;
        _window = 0;
        Volatile.Write(ref _received, 0);
        Volatile.Write(ref _lost, 0);
        Volatile.Write(ref _outOfOrder, 0);
        Volatile.Write(ref _duplicates, 0);
        Volatile.Write(ref _invalid, 0);
    }

    // Um só escritor: leitura e escrita voláteis bastam, sem lock nem Interlocked.
    private static void Add(ref long field, long amount) => Volatile.Write(ref field, Volatile.Read(ref field) + amount);
}
