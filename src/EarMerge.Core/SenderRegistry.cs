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
/// e pelos 10 s de expiração. Risco que continua: pacote forjado com cabeçalho válido (áudio ou ping, este desde a Etapa 4) e portas diferentes
/// ocupa os 8 lugares até expirar (10 s), porque não há pareamento. Quem manda um ping aparece na lista e, se o usuário ligar a chave dele, recebe o microfone.
/// </summary>
public sealed class SenderRegistry
{
    public const int MaxSenders = 8;

    private readonly Lock _gate = new();
    private readonly int _targetMs;
    private readonly long _ticksPerSecond;
    private SenderEntry[] _entries = [];
    private long _lastSweep;
    private long _created, _expired, _rejected, _ignoredChannel, _controlPings, _controlUnknown, _controlInvalid, _nameUpdates, _nameRejected;
    private bool _anyMicrophone;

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

    /// <summary>Emissores removidos: Disconnected pelo áudio (10 s sem pacote) e também sem ping há 10 s.</summary>
    public long Expired => Interlocked.Read(ref _expired);

    /// <summary>Pacotes de emissor novo recusados porque os <see cref="MaxSenders"/> lugares estavam ocupados.</summary>
    public long Rejected => Interlocked.Read(ref _rejected);

    /// <summary>Pacotes válidos do canal 2 (microfone, que é da Etapa 4). O controle tem contadores próprios.</summary>
    public long IgnoredChannel => Interlocked.Read(ref _ignoredChannel);

    /// <summary>Pings válidos de emissor já registrado (renovaram a vida dele e o RTT informado).</summary>
    public long ControlPings => Interlocked.Read(ref _controlPings);

    /// <summary>
    /// Pings válidos de chave que não estava no registro (Etapa 4, D1): cada um cria a entrada, que aparece como Idle, ou conta também em <see cref="Rejected"/>
    /// se os <see cref="MaxSenders"/> lugares estavam ocupados. O eco sai do receptor de qualquer forma.
    /// </summary>
    public long ControlUnknownSender => Interlocked.Read(ref _controlUnknown);

    /// <summary>Payloads de controle que não eram ping válido (tamanho errado, tipo desconhecido, eco no lugar de ping).</summary>
    public long ControlInvalid => Interlocked.Read(ref _controlInvalid);

    /// <summary>Nomes de emissor aceitos (primeiro nome ou troca). Repetir o mesmo nome não conta.</summary>
    public long NameUpdates => Interlocked.Read(ref _nameUpdates);

    /// <summary>Mensagens de nome recusadas: inválidas, trocas rápidas demais ou de chave que não está no registro (o nome nunca cria entrada).</summary>
    public long NameRejected => Interlocked.Read(ref _nameRejected);

    /// <summary>
    /// Entrega um pacote já validado por <see cref="PacketHeader.TryParse"/>. Só da thread de recepção. Devolve falso se o pacote foi ignorado
    /// (microfone, controle inválido, ou emissor novo com o registro cheio). O primeiro pacote válido de canal 1 (áudio) ou de canal 3 (ping) cria o emissor.
    /// O canal 3 renova a vida e o RTT, e uma entrada criada por ping nasce com o <see cref="JitterBuffer"/> sem nunca ter recebido áudio: lê como silêncio exato,
    /// sem esvaziamento, e o primeiro áudio faz o pré-enchimento normal. O ping nunca toca no <see cref="JitterBuffer"/> depois disso.
    /// </summary>
    public bool Push(SenderKey key, in PacketHeader header, ReadOnlySpan<byte> payload, long nowTicks)
    {
        if (header.Channel == PacketChannel.Microphone)
        {
            Interlocked.Increment(ref _ignoredChannel);
            return false;
        }

        if (nowTicks - Volatile.Read(ref _lastSweep) >= _ticksPerSecond) Sweep(nowTicks);
        if (header.Channel == PacketChannel.Control) return PushControl(key, payload, nowTicks);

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
            Publish(key, buffer, new SenderControl(_ticksPerSecond));
            return true;
        }
    }

    /// <summary>Acrescenta a entrada à lista (copy-on-write). Só com o lock das escritas e com lugar livre. A chave do microfone nasce desligada.</summary>
    private void Publish(SenderKey key, JitterBuffer buffer, SenderControl control)
    {
        var current = _entries;
        var next = new SenderEntry[current.Length + 1];
        current.CopyTo(next, 0);
        next[^1] = new SenderEntry(key, buffer, control, new MicrophoneRoute());
        Volatile.Write(ref _entries, next);
        Interlocked.Increment(ref _created);
    }

    private bool PushControl(SenderKey key, ReadOnlySpan<byte> payload, long nowTicks)
    {
        if (SenderName.IsNameMessage(payload)) return PushName(key, payload, nowTicks);

        if (!ControlMessage.TryParse(payload, out var message) || message.Type != ControlType.Ping)
        {
            Interlocked.Increment(ref _controlInvalid);
            return false;
        }

        foreach (var entry in Entries)
        {
            if (entry.Key != key) continue;
            entry.Control.OnPing(nowTicks, message.RttMicros);
            Interlocked.Increment(ref _controlPings);
            return true;
        }

        lock (_gate)
        {
            foreach (var entry in _entries) // refaz a busca: o emissor pode ter sido criado entre a leitura sem lock e este lock
            {
                if (entry.Key != key) continue;
                entry.Control.OnPing(nowTicks, message.RttMicros);
                Interlocked.Increment(ref _controlPings);
                return true;
            }

            Interlocked.Increment(ref _controlUnknown);
            if (_entries.Length >= MaxSenders)
            {
                Interlocked.Increment(ref _rejected);
                return false;
            }

            var control = new SenderControl(_ticksPerSecond);
            control.OnPing(nowTicks, message.RttMicros); // antes de publicar: uma varredura vê o ping recente e não remove a entrada
            Publish(key, new JitterBuffer(_targetMs, _ticksPerSecond), control);
            return true;
        }
    }

    // O nome só vale para quem já está no registro (o ping cria a entrada): um nome forjado não ocupa lugar. Não renova a vida e não responde.
    private bool PushName(SenderKey key, ReadOnlySpan<byte> payload, long nowTicks)
    {
        foreach (var entry in Entries)
        {
            if (entry.Key != key) continue;
            var result = entry.Control.TrySetName(payload, nowTicks);
            if (result == NameUpdate.Updated) Interlocked.Increment(ref _nameUpdates);
            else if (result is NameUpdate.Rejected or NameUpdate.TooFast) Interlocked.Increment(ref _nameRejected);
            return result is NameUpdate.Unchanged or NameUpdate.Updated;
        }

        Interlocked.Increment(ref _nameRejected);
        return false;
    }

    /// <summary>Há algum emissor com a chave do microfone ligada. A parte 2 só abre o microfone quando isto é verdadeiro.</summary>
    public bool AnyMicrophoneEnabled => Volatile.Read(ref _anyMicrophone);

    /// <summary>
    /// <see cref="AnyMicrophoneEnabled"/> mudou: por <see cref="SetMicrophone"/> ou porque a última entrada ligada expirou. Roda na thread que causou a mudança, fora do lock.
    /// Mudanças de threads diferentes podem chegar fora de ordem: o tratador deve reler a propriedade, não confiar na ordem dos avisos.
    /// O tratador não pode lançar nem bloquear (pode rodar na thread de recepção, e uma exceção ali derruba o processo): só sinalizar outra thread.
    /// </summary>
    public event Action? AnyMicrophoneEnabledChanged;

    /// <summary>Liga ou desliga a chave do microfone de um emissor. Falso se ele não está na lista. Depois de voltar, nenhum bloco novo sai para ele (ver <see cref="MicrophoneReturn"/>).</summary>
    public bool SetMicrophone(SenderKey key, bool enabled)
    {
        var found = false;
        var changed = false;
        lock (_gate)
        {
            foreach (var entry in _entries)
            {
                if (entry.Key != key) continue;
                entry.Microphone.Set(enabled);
                found = true;
                break;
            }

            if (found) changed = RefreshAnyMicrophone();
        }

        if (changed) AnyMicrophoneEnabledChanged?.Invoke();
        return found;
    }

    public bool IsMicrophoneEnabled(SenderKey key)
    {
        foreach (var entry in Entries)
            if (entry.Key == key) return entry.Microphone.Enabled;
        return false;
    }

    /// <summary>Recalcula <see cref="AnyMicrophoneEnabled"/>. Só com o lock das escritas. Verdadeiro se mudou.</summary>
    private bool RefreshAnyMicrophone()
    {
        var any = false;
        foreach (var entry in _entries)
        {
            if (!entry.Microphone.Enabled) continue;
            any = true;
            break;
        }

        if (any == _anyMicrophone) return false;
        Volatile.Write(ref _anyMicrophone, any);
        return true;
    }

    /// <summary>
    /// Remove os emissores em Disconnected pelo áudio e também sem ping há <see cref="SenderStateMachine.DisconnectedAfterSeconds"/> s, e libera o lugar.
    /// Risco que continua: quem conhece IP e porta de um emissor registrado o mantém vivo com ping forjado, como no áudio forjado (sem pareamento). Não pode rodar na thread de áudio: pega o lock de cada buffer e o das escritas.
    /// <see cref="Push"/> chama no máximo uma vez por segundo, e <see cref="GetSnapshots"/> também.
    /// </summary>
    public void Sweep(long nowTicks)
    {
        bool microphoneChanged;
        lock (_gate)
        {
            Volatile.Write(ref _lastSweep, nowTicks);
            var current = _entries;
            var keep = 0;
            Span<bool> alive = stackalloc bool[MaxSenders];
            for (var i = 0; i < current.Length; i++)
            {
                alive[i] = current[i].Buffer.GetSnapshot(nowTicks, 0, null).State != SenderState.Disconnected || current[i].Control.IsRecent(nowTicks);
                if (alive[i]) keep++;
            }

            if (keep == current.Length) return;

            var next = new SenderEntry[keep];
            var j = 0;
            for (var i = 0; i < current.Length; i++)
            {
                if (alive[i]) next[j++] = current[i];
                else current[i].Microphone.Set(false); // quem ainda segura a lista antiga não envia mais o microfone a uma entrada removida
            }

            Volatile.Write(ref _entries, next);
            Interlocked.Add(ref _expired, current.Length - keep);
            microphoneChanged = RefreshAnyMicrophone();
        }

        if (microphoneChanged) AnyMicrophoneEnabledChanged?.Invoke();
    }

    /// <summary>
    /// Chave e fotografia consistente de cada emissor (use isto, não as propriedades soltas dos buffers). Faz a varredura antes.
    /// O RTT de cada um é o último que ele informou no ping (<c>null</c> se não há ou se tem mais de <see cref="SenderControl.RttMaxAgeSeconds"/> s), e
    /// um emissor sem áudio que ainda manda ping aparece como Idle, não como Disconnected.
    /// </summary>
    public SenderStatus[] GetSnapshots(long nowTicks, double outputLatencyMs)
    {
        Sweep(nowTicks);
        var current = Entries;
        var result = new SenderStatus[current.Length];
        for (var i = 0; i < current.Length; i++)
        {
            var snapshot = current[i].Buffer.GetSnapshot(nowTicks, outputLatencyMs, current[i].Control.RttMs(nowTicks));
            if (snapshot.State == SenderState.Disconnected && current[i].Control.IsRecent(nowTicks)) snapshot = snapshot with { State = SenderState.Idle };
            result[i] = new SenderStatus(current[i].Key, snapshot, current[i].Control.Name);
        }
        return result;
    }

    /// <summary>Refaz o pré-enchimento de todos (<see cref="JitterBuffer.Restart"/>): antes de reabrir a saída depois de uma parada.</summary>
    public void RestartAll()
    {
        foreach (var entry in Entries) entry.Buffer.Restart();
    }
}
