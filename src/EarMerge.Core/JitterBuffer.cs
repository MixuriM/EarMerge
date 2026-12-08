using System.Buffers.Binary;
using System.Diagnostics;

namespace EarMerge.Core;

/// <summary>
/// Jitter buffer de um emissor: PCM 16 bits, 48000 Hz, 2 canais. Um produtor (<see cref="Push"/>, thread de recepção)
/// e um consumidor (<see cref="Read"/>, thread do WASAPI).
/// <para>
/// Desenho (D4): anel endereçado pelo timestamp. Cada pacote é gravado na posição do seu timestamp e o leitor avança no ritmo da saída.
/// Posição não gravada na hora de ler vira silêncio, então perda (salto de sequência) e silêncio intencional do emissor
/// (salto só de timestamp) têm exatamente o tamanho certo sem contabilidade extra, e a reordenação é só gravar na posição certa.
/// Um <c>lock</c> curto protege tudo: cada seção copia no máximo 1400 bytes, o que custa microssegundos. Um desenho sem lock
/// precisaria de versão por posição para não rasgar quadros e não compensa neste tamanho.
/// </para>
/// Sem alocação nem E/S depois do construtor. Nenhum valor recebido lança exceção.
/// </summary>
public sealed class JitterBuffer
{
    public const int FramesPerMs = PcmBlockFragmenter.SampleRate / 1000;
    public const int BytesPerFrame = PacketHeader.SupportedChannels * sizeof(short);

    public const int DefaultTargetMs = 30;
    public const int MinTargetMs = 5;

    /// <summary>O Wi-Fi 5 GHz da Etapa 2 entregou em rajadas maiores que 100 ms. O valor para Wi-Fi sai de medição (Etapa 3, parte 3).</summary>
    public const int MaxTargetMs = 200;

    public const int MinCapacityMs = 500;

    /// <summary>Potência de 2, para o índice do anel ser uma máscara. 32768 quadros = 682 ms, acima dos 500 ms mínimos.</summary>
    public const int RingFrames = 32768;

    /// <summary>Fade de 1,5 ms nas bordas entre áudio e silêncio (faixa pedida de 1 a 2 ms).</summary>
    public const int FadeFrames = 72;

    /// <summary>Pacote mais de 1 s atrás do leitor não é atraso de rede: é emissor reiniciado ou pacote forjado.</summary>
    public const int MaxLateFrames = PcmBlockFragmenter.SampleRate;

    /// <summary>Pacote mais de 5 s à frente do leitor: o silêncio intencional do emissor dura menos que isso até ele ficar ocioso.</summary>
    public const int MaxAheadFrames = 5 * PcmBlockFragmenter.SampleRate;

    /// <summary>Salto de sequência acima de 2000 pacotes (10 s) não é perda de rede, é recomeço do emissor.</summary>
    public const int MaxSequenceJump = 2000;

    /// <summary>Janela da média móvel do nível: 1 s. Longa o bastante para o jitter de rede não parecer deriva.</summary>
    public const int DriftAverageFrames = PcmBlockFragmenter.SampleRate;

    /// <summary>A correção começa quando a média passa de 6 ms (mais de um pacote) do alvo e só para abaixo de 3 ms: a faixa evita vai e vem.</summary>
    public const int DriftStartFrames = 6 * FramesPerMs;

    public const int DriftStopFrames = 3 * FramesPerMs;

    /// <summary>No máximo uma correção a cada 10 ms (100 por segundo, cerca de 2000 ppm), para a correção nunca virar um zumbido.</summary>
    public const int DriftMinIntervalFrames = 10 * FramesPerMs;

    private const int Mask = RingFrames - 1;
    private const int MaxPayloadFrames = PacketHeader.MaxPayload / BytesPerFrame;

    private readonly Lock _gate = new();
    private readonly short[] _ring = new short[RingFrames * PacketHeader.SupportedChannels];
    private readonly bool[] _present = new bool[RingFrames];
    private readonly PacketReceiveStats _stats = new();
    private readonly int _targetFrames;
    private readonly SenderStateMachine _machine;
    private readonly LossWindow _loss;

    // Linha do tempo: o leitor está em _read, o dado mais à frente termina em _write (posições em quadros, uint32 com volta).
    private bool _anchored;
    private bool _prefilling = true;
    private uint _read;
    private uint _write;

    private bool _hasSequence;
    private uint _highestSequence;

    // A contagem da sequência recomeça a cada ressincronização: o que já foi contado fica aqui, para os totais não voltarem a zero.
    private long _carryReceived, _carryLost, _carryOutOfOrder, _carryDuplicates;
    private long _late, _underruns, _overflows, _resyncs, _truncated;

    // Esvaziamento recém-contado que ainda pode ser silêncio intencional do emissor (ver Push) ou emissor ocioso.
    private bool _underrunPending;
    private Level _level;

    // Drift: média móvel do nível e histerese. Direção 1 = nível alto demais (descarta quadros), -1 = baixo demais (repete quadros).
    private double _averageLevel, _driftReference;
    private bool _averageStarted;
    private int _driftDirection;
    private int _framesSinceCorrection = DriftMinIntervalFrames;
    private long _driftDrops, _driftRepeats;

    // Estado do fade na saída.
    private bool _lastWasAudio;
    private int _audioRun = FadeFrames;
    private int _silentRun = FadeFrames;
    private int _lastLeft, _lastRight, _baseLeft, _baseRight;

    public JitterBuffer(int targetMs = DefaultTargetMs)
        : this(targetMs, Stopwatch.Frequency)
    {
    }

    /// <param name="targetMs">Atraso alvo do buffer, de 5 a 200 ms (o plano usa 20 a 40). Precisa cobrir uma leitura inteira da saída mais uma folga.</param>
    /// <param name="ticksPerSecond">Frequência dos ticks passados a <see cref="Push"/> e <see cref="Read"/>; <c>Stopwatch.Frequency</c> no uso real.</param>
    public JitterBuffer(int targetMs, long ticksPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(targetMs, MinTargetMs);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(targetMs, MaxTargetMs);
        _targetFrames = targetMs * FramesPerMs;
        _machine = new SenderStateMachine(ticksPerSecond);
        _loss = new LossWindow(ticksPerSecond);
    }

    public long Received => Locked(() => _carryReceived + _stats.Received);
    public long Lost => Locked(() => _carryLost + _stats.Lost);
    public long OutOfOrder => Locked(() => _carryOutOfOrder + _stats.OutOfOrder);
    public long Duplicates => Locked(() => _carryDuplicates + _stats.Duplicates);

    /// <summary>Pacotes que chegaram depois de o leitor passar da posição deles (descartados).</summary>
    public long LateDiscarded => Locked(() => _late);

    /// <summary>Episódios em que o leitor pediu e não havia dados com o emissor tocando.</summary>
    public long Underruns => Locked(() => _underruns);

    /// <summary>Pacotes que não cabiam no anel (descartados).</summary>
    public long Overflows => Locked(() => _overflows);

    public long Resyncs => Locked(() => _resyncs);

    /// <summary>Pacotes cujo payload não era múltiplo de 4 bytes ou passava de 1400: o quadro incompleto foi descartado.</summary>
    public long TruncatedPayloads => Locked(() => _truncated);

    /// <summary>Quadros descartados pela correção de deriva (o emissor está mais rápido que a saída).</summary>
    public long DriftDrops => Locked(() => _driftDrops);

    /// <summary>Quadros repetidos pela correção de deriva (o emissor está mais lento que a saída).</summary>
    public long DriftRepeats => Locked(() => _driftRepeats);

    /// <summary>Média móvel do nível, em quadros, que a correção de deriva usa.</summary>
    public double AverageLevelFrames => Locked(() => _averageLevel);

    /// <summary>Quadros entre o leitor e o fim do último dado recebido (inclui buracos de perda).</summary>
    public int BufferedFrames => Locked(() => _anchored ? (int)(_write - _read) : 0);

    private T Locked<T>(Func<T> read)
    {
        lock (_gate) return read();
    }

    /// <summary>
    /// Entrega um pacote já validado por <see cref="PacketHeader.TryParse"/>. Chamar só da thread de recepção.
    /// <paramref name="nowTicks"/> é o instante da chegada, em ticks de <c>Stopwatch.GetTimestamp()</c>.
    /// </summary>
    public void Push(in PacketHeader header, ReadOnlySpan<byte> payload, long nowTicks)
    {
        lock (_gate)
        {
            if (Settle(nowTicks)) ResetTimeline(); // o emissor volta de Idle ou Disconnected: o pré-enchimento recomeça, sem contar como ressincronização

            var frames = payload.Length / BytesPerFrame;
            if (payload.Length % BytesPerFrame != 0 || frames > MaxPayloadFrames)
            {
                _truncated++;
                frames = Math.Min(frames, MaxPayloadFrames);
            }

            var sequenceDelta = unchecked((int)(header.Sequence - _highestSequence));
            var sequenceJump = _hasSequence && Math.Abs((long)sequenceDelta) > MaxSequenceJump;
            var timestampJump = frames > 0 && _anchored && IsTimestampJump(unchecked((int)(header.Timestamp - _read)));
            if (sequenceJump || timestampJump) Resync();
            _machine.OnPacket(nowTicks);

            var receivedBefore = _stats.Received;
            var lostBefore = _stats.Lost;
            var verdict = _stats.Accept(header);
            _loss.Record(nowTicks, _stats.Received - receivedBefore, _stats.Lost - lostBefore);
            if (!_hasSequence || unchecked((int)(header.Sequence - _highestSequence)) > 0)
            {
                _highestSequence = header.Sequence;
                _hasSequence = true;
            }

            if (verdict == PacketVerdict.Duplicate || frames == 0) return;

            var timestamp = header.Timestamp;
            if (!_anchored)
            {
                _read = _write = timestamp;
                _anchored = true;
                _prefilling = true;
            }

            var offset = unchecked((int)(timestamp - _read));
            var pending = _underrunPending;
            if (offset + frames <= 0)
            {
                _late++; // descartado: não consome o perdão, o esvaziamento só se desfaz com um pacote que entra
                return;
            }

            _underrunPending = false;

            var skip = 0;
            if (offset < 0)
            {
                // shortcut: pacote que o leitor já atravessou pela metade: toca só o que ainda não foi lido. Evoluir se a Etapa 3 medir isso na rede.
                skip = -offset;
                timestamp = _read;
                offset = 0;
            }
            else if (offset > 0 && _prefilling && (_read == _write || offset + frames > RingFrames))
            {
                // Esperando o pré-enchimento com o buraco à frente: é silêncio e não vale esperar por ele. Também vale se o buraco não cabe no anel,
                // senão o leitor parado (o pré-enchimento nunca consome) faria todo pacote seguinte estourar até o salto de 5 s ressincronizar.
                // Se a sequência é contínua, o emissor só ficou em silêncio digital: o esvaziamento contado ali foi falso alarme.
                if (pending && sequenceDelta == 1) _underruns--;
                if (_read != _write) Array.Clear(_present); // o que havia era menos que o alvo e nunca foi lido: sai junto com o rebase
                _read = _write = timestamp;
                offset = 0;
            }

            var count = frames - skip;
            if (offset + count > RingFrames)
            {
                _overflows++;
                return;
            }

            var source = payload[(skip * BytesPerFrame)..];
            for (var j = 0; j < count; j++)
            {
                var slot = (int)((timestamp + (uint)j) & Mask);
                _ring[slot * 2] = BinaryPrimitives.ReadInt16LittleEndian(source[(j * BytesPerFrame)..]);
                _ring[slot * 2 + 1] = BinaryPrimitives.ReadInt16LittleEndian(source[(j * BytesPerFrame + 2)..]);
                _present[slot] = true;
            }

            var end = timestamp + (uint)count;
            if (unchecked((int)(end - _write)) > 0) _write = end;
            if (_prefilling && unchecked((int)(_write - _read)) >= _targetFrames)
            {
                _prefilling = false;
                _machine.OnPlaybackStarted();
                // O pré-enchimento terminou com mais que o alvo (rajada ou pacote que chegou antes do anterior): descarta o excesso do começo,
                // que de qualquer forma sobe em fade-in, para a latência já começar no alvo e a correção de deriva não gaste segundos nisso.
                var excess = unchecked((int)(_write - _read)) - _targetFrames;
                for (var j = 0; j < excess; j++) _present[(int)((_read + (uint)j) & Mask)] = false;
                _read += (uint)excess;
            }
        }
    }

    /// <summary>
    /// Preenche <paramref name="destination"/> inteiro com PCM 16 bits estéreo: áudio, ou silêncio quando faltar. Aceita qualquer tamanho.
    /// Bytes que não completam um quadro ficam zerados. Chamar só da thread de saída. <paramref name="nowTicks"/> é o instante da leitura.
    /// </summary>
    public void Read(Span<byte> destination, long nowTicks)
    {
        lock (_gate)
        {
            Settle(nowTicks);
            var frames = destination.Length / BytesPerFrame;
            var first = 0;
            if (frames > 0 && _anchored && !_prefilling)
            {
                var correction = DriftCorrection(frames);
                if (correction > 0 && unchecked((int)(_write - _read)) > 1)
                {
                    _present[(int)(_read & Mask)] = false;
                    _read++;
                    _driftDrops++;
                }
                else if (correction < 0)
                {
                    // shortcut: repete o último quadro de saída, o que é audível como um estalo fraco se a taxa passar de poucas por segundo (acima de cerca de 2000 ppm); trocar por reamostragem adaptativa, pós-1.0.
                    BinaryPrimitives.WriteInt16LittleEndian(destination, (short)_lastLeft);
                    BinaryPrimitives.WriteInt16LittleEndian(destination[2..], (short)_lastRight);
                    _driftRepeats++;
                    first = 1;
                }
            }

            for (var i = first; i < frames; i++)
            {
                var playing = _anchored && !_prefilling;
                if (playing && _read == _write)
                {
                    _prefilling = true;
                    _averageStarted = false;
                    _driftDirection = 0;
                    _underruns++;
                    _underrunPending = true;
                    playing = false;
                }

                var audio = false;
                short left = 0, right = 0;
                if (playing)
                {
                    var slot = (int)(_read & Mask);
                    audio = _present[slot];
                    if (audio)
                    {
                        left = _ring[slot * 2];
                        right = _ring[slot * 2 + 1];
                        _present[slot] = false;
                    }
                    _read++;
                }

                WriteFrame(destination[(i * BytesPerFrame)..], audio, left, right);
            }

            destination[(frames * BytesPerFrame)..].Clear();
            if (frames > 0) _level = LevelMeter.Measure(destination[..(frames * BytesPerFrame)]);
        }
    }

    /// <summary>
    /// Esquece a linha do tempo e refaz o pré-enchimento no próximo pacote, mantendo os contadores. Usado quando a saída ficou parada
    /// (troca de dispositivo): ninguém leu nesse tempo, e o buffer ficaria com a latência da pausa, que a deriva de um quadro por 10 ms não alcança.
    /// </summary>
    public void Restart()
    {
        lock (_gate)
        {
            ResetTimeline();
            _machine.Restart();
        }
    }

    /// <summary>
    /// Fotografia consistente de tudo o que a interface mostra (ver <see cref="SenderSnapshot"/>). O nível é o da última leitura.
    /// O atraso do buffer é o nível médio real quando está tocando e o alvo antes disso.
    /// </summary>
    public SenderSnapshot GetSnapshot(long nowTicks, double outputLatencyMs, double? rttMs)
    {
        lock (_gate)
        {
            Settle(nowTicks);
            var playing = !_prefilling && _averageStarted;
            var bufferDelayMs = (playing ? _averageLevel : _targetFrames) / FramesPerMs;
            return new SenderSnapshot(
                _machine.State,
                _carryReceived + _stats.Received,
                _carryLost + _stats.Lost,
                _carryOutOfOrder + _stats.OutOfOrder,
                _carryDuplicates + _stats.Duplicates,
                _late, _underruns, _overflows, _resyncs, _truncated, _driftDrops, _driftRepeats,
                _anchored ? unchecked((int)(_write - _read)) : 0,
                _averageLevel,
                _level,
                _loss.Percent(nowTicks),
                bufferDelayMs,
                outputLatencyMs,
                rttMs,
                SenderSnapshot.EstimateLatencyMs(bufferDelayMs, outputLatencyMs, rttMs));
        }
    }

    /// <summary>
    /// Aplica o tempo à máquina de estados. Devolve verdadeiro se o emissor está ocioso ou desconectado, e então um esvaziamento
    /// recém-contado era só o emissor calado e é desfeito.
    /// </summary>
    private bool Settle(long nowTicks)
    {
        if (_machine.Update(nowTicks) is not (SenderState.Idle or SenderState.Disconnected)) return false;
        if (_underrunPending)
        {
            _underruns--;
            _underrunPending = false;
        }
        return true;
    }

    /// <summary>Atualiza a média do nível e decide a correção desta leitura: 1 descarta um quadro, -1 repete um, 0 nada.</summary>
    private int DriftCorrection(int frames)
    {
        // O nível no começo da leitura é o pico da serra (os pacotes se acumulam até a leitura levar um bloco): a média do ciclo fica meia leitura abaixo.
        var level = unchecked((int)(_write - _read)) - frames / 2.0;
        if (!_averageStarted)
        {
            // Ponto de operação: o nível da primeira leitura, já sem o excesso do pré-enchimento. A deriva é medida contra ele, não contra o alvo:
            // o nível no meio de uma leitura fica abaixo do alvo por meia leitura, e isso depende do tamanho da leitura da saída.
            _averageLevel = _driftReference = level;
            _averageStarted = true;
            _framesSinceCorrection = 0; // nada de correção nos primeiros 10 ms depois de começar a tocar
        }
        _averageLevel += (level - _averageLevel) * Math.Min(1.0, frames / (double)DriftAverageFrames);

        var deviation = _averageLevel - _driftReference;
        if (_driftDirection == 0)
            _driftDirection = deviation > DriftStartFrames ? 1 : deviation < -DriftStartFrames ? -1 : 0;
        else if (_driftDirection * deviation <= DriftStopFrames)
            _driftDirection = 0;

        if (_driftDirection == 0 || _framesSinceCorrection < DriftMinIntervalFrames)
        {
            _framesSinceCorrection = (int)Math.Min(int.MaxValue / 2L, _framesSinceCorrection + (long)frames);
            return 0;
        }
        _framesSinceCorrection = frames; // esta leitura já conta para o intervalo da próxima
        _averageLevel -= _driftDirection; // a correção mexeu no nível em um quadro
        return _driftDirection;
    }

    private static bool IsTimestampJump(int offset) => offset < -MaxLateFrames || offset > MaxAheadFrames;

    /// <summary>Descarta o conteúdo e recomeça no próximo pacote, refazendo o pré-enchimento. Só este buffer é afetado.</summary>
    private void Resync()
    {
        _resyncs++;
        _carryReceived += _stats.Received;
        _carryLost += _stats.Lost;
        _carryOutOfOrder += _stats.OutOfOrder;
        _carryDuplicates += _stats.Duplicates;
        _stats.Reset();
        _hasSequence = false;
        _machine.Restart();
        ResetTimeline();
    }

    /// <summary>Esquece a linha do tempo (posições e correção de deriva) e espera o próximo pacote para refazer o pré-enchimento. Os contadores ficam.</summary>
    private void ResetTimeline()
    {
        _anchored = false;
        _prefilling = true;
        _averageStarted = false;
        _driftDirection = 0;
        _underrunPending = false;
        Array.Clear(_present);
    }

    /// <summary>
    /// Grava um quadro na saída. Áudio que começa depois de silêncio sobe em rampa de <see cref="FadeFrames"/> quadros (misturado com o resto da
    /// cauda anterior), e silêncio depois de áudio desce em rampa a partir do último valor: o sinal nunca dá degrau.
    /// </summary>
    private void WriteFrame(Span<byte> destination, bool audio, short left, short right)
    {
        int outLeft, outRight;
        if (audio)
        {
            if (!_lastWasAudio) _audioRun = 0;
            if (_audioRun >= FadeFrames)
            {
                outLeft = left;
                outRight = right;
            }
            else
            {
                _audioRun++;
                var tail = _silentRun < FadeFrames ? FadeFrames - _silentRun : 0;
                if (_silentRun < FadeFrames) _silentRun++;
                outLeft = (left * _audioRun + _baseLeft * tail / FadeFrames * (FadeFrames - _audioRun)) / FadeFrames;
                outRight = (right * _audioRun + _baseRight * tail / FadeFrames * (FadeFrames - _audioRun)) / FadeFrames;
            }
        }
        else
        {
            if (_lastWasAudio)
            {
                _baseLeft = _lastLeft;
                _baseRight = _lastRight;
                _silentRun = 0;
            }
            if (_silentRun < FadeFrames) _silentRun++;
            outLeft = _baseLeft * (FadeFrames - _silentRun) / FadeFrames;
            outRight = _baseRight * (FadeFrames - _silentRun) / FadeFrames;
        }

        _lastWasAudio = audio;
        _lastLeft = outLeft;
        _lastRight = outRight;
        BinaryPrimitives.WriteInt16LittleEndian(destination, (short)outLeft);
        BinaryPrimitives.WriteInt16LittleEndian(destination[2..], (short)outRight);
    }
}
