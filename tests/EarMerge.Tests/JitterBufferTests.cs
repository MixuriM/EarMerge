using System.Buffers.Binary;
using System.Diagnostics;
using EarMerge.Core;

namespace EarMerge.Tests;

/// <summary>Apoio dos testes do jitter buffer: pacotes de áudio sintético e leitura de quadros.</summary>
internal static class JitterTestSupport
{
    public const int Block = PcmBlockFragmenter.FramesPerBlock;
    public const int Fade = JitterBuffer.FadeFrames;

    public static byte[] Payload(int frames, Func<int, short> value)
    {
        var bytes = new byte[frames * 4];
        for (var j = 0; j < frames; j++)
        {
            var v = value(j);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(j * 4), v);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(j * 4 + 2), v);
        }
        return bytes;
    }

    public static byte[] Constant(short value, int frames = Block) => Payload(frames, _ => value);

    public static PacketHeader Header(uint sequence, uint timestamp, int payloadBytes) =>
        new(PacketChannel.System, sequence, timestamp, PacketHeader.SupportedSampleRate, PacketHeader.SupportedChannels, PacketHeader.FormatPcm16, (ushort)payloadBytes);

    /// <summary>Empurra um bloco constante de 240 quadros: pacote <paramref name="index"/> na sequência e no tempo, com um salto opcional.</summary>
    public static void PushBlock(JitterBuffer buffer, int index, short value, int sequenceSkip = 0, int timestampSkipBlocks = 0, uint firstSequence = 0, uint firstTimestamp = 0)
    {
        var payload = Constant(value);
        var sequence = unchecked(firstSequence + (uint)(index + sequenceSkip));
        var timestamp = unchecked(firstTimestamp + (uint)((index + timestampSkipBlocks) * Block));
        buffer.Push(Header(sequence, timestamp, payload.Length), payload, 0);
    }

    /// <summary>Lê <paramref name="frames"/> quadros e devolve o canal esquerdo.</summary>
    public static short[] ReadLeft(JitterBuffer buffer, int frames)
    {
        var bytes = new byte[frames * 4];
        buffer.Read(bytes, 0);
        var left = new short[frames];
        for (var i = 0; i < frames; i++) left[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(i * 4));
        return left;
    }

    public static void AssertAll(short[] samples, int from, int to, short expected)
    {
        for (var i = from; i < to; i++)
            Assert.True(samples[i] == expected, $"quadro {i}: esperado {expected}, veio {samples[i]}");
    }
}

public class JitterBufferTests
{
    private const int Block = JitterTestSupport.Block;
    private const int Fade = JitterTestSupport.Fade;

    // Alvo de 30 ms = 1440 quadros = 6 pacotes de 240.
    private static JitterBuffer Novo() => new(30);

    private static void Encher(JitterBuffer buffer, int blocks, short value = 1000)
    {
        for (var i = 0; i < blocks; i++) JitterTestSupport.PushBlock(buffer, i, value);
    }

    [Fact]
    public void Antes_do_alvo_devolve_silencio_sem_contar_esvaziamento_e_depois_toca()
    {
        var buffer = Novo();
        Encher(buffer, 5); // 1200 quadros, abaixo dos 1440 do alvo

        var antes = JitterTestSupport.ReadLeft(buffer, 480);
        JitterTestSupport.AssertAll(antes, 0, 480, 0);
        Assert.Equal(0, buffer.Underruns);
        Assert.Equal(1200, buffer.BufferedFrames); // a leitura em pré-enchimento não consome

        JitterTestSupport.PushBlock(buffer, 5, 1000); // chega ao alvo
        var depois = JitterTestSupport.ReadLeft(buffer, 1440);
        Assert.True(depois[0] < 1000);
        JitterTestSupport.AssertAll(depois, Fade, 1440, 1000);
        Assert.Equal(0, buffer.Underruns);
    }

    [Fact]
    public void Reordenado_dentro_da_janela_vai_para_a_posicao_certa()
    {
        var buffer = Novo();
        foreach (var i in new[] { 0, 2, 1, 3, 4, 5 })
            JitterTestSupport.PushBlock(buffer, i, (short)(1000 * (i + 1)));

        var saida = JitterTestSupport.ReadLeft(buffer, 6 * Block);

        for (var p = 0; p < 6; p++)
            Assert.Equal((short)(1000 * (p + 1)), saida[p * Block + Fade + 10]);
        Assert.Equal(1, buffer.OutOfOrder);
        Assert.Equal(0, buffer.Lost);
        Assert.Equal(0, buffer.LateDiscarded);
    }

    [Fact]
    public void Atrasado_demais_e_descartado_e_contado()
    {
        var buffer = Novo();
        foreach (var i in new[] { 0, 1, 3, 4, 5, 6 }) JitterTestSupport.PushBlock(buffer, i, 1000);
        JitterTestSupport.ReadLeft(buffer, 5 * Block); // o leitor passa da posição do pacote 2

        JitterTestSupport.PushBlock(buffer, 2, 7777);

        Assert.Equal(1, buffer.LateDiscarded);
        Assert.Equal(0, buffer.Underruns);
        var resto = JitterTestSupport.ReadLeft(buffer, 2 * Block);
        Assert.DoesNotContain((short)7777, resto);
    }

    [Fact]
    public void Duplicado_e_descartado_e_contado()
    {
        var buffer = Novo();
        JitterTestSupport.PushBlock(buffer, 0, 1000);
        JitterTestSupport.PushBlock(buffer, 0, 1000);

        Assert.Equal(1, buffer.Duplicates);
        Assert.Equal(1, buffer.Received);
        Assert.Equal(Block, buffer.BufferedFrames);
    }

    [Fact]
    public void Perda_por_salto_de_sequencia_vira_silencio_do_tamanho_exato_e_conta_perda()
    {
        var buffer = Novo();
        // O pacote 2 se perdeu: a sequência salta junto com o tempo.
        foreach (var i in new[] { 0, 1, 2, 3, 4, 5 })
            JitterTestSupport.PushBlock(buffer, i, 1000, sequenceSkip: i >= 2 ? 1 : 0, timestampSkipBlocks: i >= 2 ? 1 : 0);

        var saida = JitterTestSupport.ReadLeft(buffer, 8 * Block);

        AssertBuracoDeUmBloco(saida);
        Assert.Equal(1, buffer.Lost);
    }

    [Fact]
    public void Salto_so_de_timestamp_e_silencio_intencional_e_nao_conta_perda()
    {
        var buffer = Novo();
        // O emissor pulou um bloco silencioso (SkipBlock): a sequência segue contínua, só o tempo salta.
        foreach (var i in new[] { 0, 1, 2, 3, 4, 5 })
            JitterTestSupport.PushBlock(buffer, i, 1000, timestampSkipBlocks: i >= 2 ? 1 : 0);

        var saida = JitterTestSupport.ReadLeft(buffer, 8 * Block);

        AssertBuracoDeUmBloco(saida);
        Assert.Equal(0, buffer.Lost);
        Assert.Equal(0, buffer.OutOfOrder);
    }

    // Blocos 0 e 1 tocam, o bloco 2 (quadros 480 a 719) é silêncio, os blocos 3 a 6 tocam.
    private static void AssertBuracoDeUmBloco(short[] saida)
    {
        JitterTestSupport.AssertAll(saida, Fade, 2 * Block, 1000);
        Assert.NotEqual(1000, saida[2 * Block]); // o silêncio começa exatamente no quadro 480 (com fade-out)
        JitterTestSupport.AssertAll(saida, 2 * Block + Fade, 3 * Block, 0);
        Assert.Equal(0, saida[3 * Block - 1]);
        Assert.NotEqual(1000, saida[3 * Block]); // o áudio volta exatamente no quadro 720 (com fade-in)
        JitterTestSupport.AssertAll(saida, 3 * Block + Fade, 7 * Block, 1000);
    }

    [Fact]
    public void Sequencia_e_timestamp_dao_a_volta_em_uint32_inclusive_com_reordenacao_na_volta()
    {
        var buffer = Novo();
        const uint firstSequence = uint.MaxValue - 2;
        var firstTimestamp = unchecked((uint)(0 - 3 * Block)); // o bloco 3 cai exatamente no timestamp 0

        // A ordem de chegada troca o bloco 2 (último antes da volta) com o 3 (primeiro depois dela).
        foreach (var i in new[] { 0, 1, 3, 2, 4, 5, 6 })
            JitterTestSupport.PushBlock(buffer, i, (short)(1000 * (i + 1)), firstSequence: firstSequence, firstTimestamp: firstTimestamp);

        var saida = JitterTestSupport.ReadLeft(buffer, 7 * Block);

        for (var p = 0; p < 7; p++)
            Assert.Equal((short)(1000 * (p + 1)), saida[p * Block + Fade + 10]);
        Assert.Equal(0, buffer.Lost);
        Assert.Equal(1, buffer.OutOfOrder);
        Assert.Equal(7, buffer.Received);
        Assert.Equal(0, buffer.Resyncs);
    }

    [Fact]
    public void Fade_nas_bordas_nao_deixa_degrau_acima_do_limiar()
    {
        var buffer = Novo();
        const short amplitude = 20000;
        // Sinal contínuo de 20000 com um buraco de um pacote: o pior caso para degrau, sem fade seria de 20000.
        foreach (var i in new[] { 0, 1, 2, 3, 4, 5 })
            JitterTestSupport.PushBlock(buffer, i, amplitude, sequenceSkip: i >= 2 ? 1 : 0, timestampSkipBlocks: i >= 2 ? 1 : 0);

        var saida = JitterTestSupport.ReadLeft(buffer, 12 * Block); // lê além do fim: termina em esvaziamento

        // O fade sobe ou desce no máximo amplitude/Fade por quadro; na junção de uma descida com uma subida somam duas rampas.
        var limiar = 2 * amplitude / Fade + 1;
        var maior = 0;
        var anterior = 0;
        foreach (var s in saida)
        {
            maior = Math.Max(maior, Math.Abs(s - anterior));
            anterior = s;
        }
        Assert.True(maior <= limiar, $"degrau de {maior} acima do limiar de {limiar}");
        Assert.True(maior > amplitude / Fade / 2, "o teste não exerceu o fade");
        Assert.Equal(0, saida[^1]); // termina em silêncio, sem ficar preso no último valor
    }

    [Fact]
    public void Esvaziamento_e_transbordamento_sao_contados_separadamente()
    {
        var vazio = Novo();
        Encher(vazio, 6);
        JitterTestSupport.ReadLeft(vazio, 6 * Block);
        Assert.Equal(0, vazio.Underruns); // consumiu tudo, mas ainda não pediu o que não existe
        JitterTestSupport.ReadLeft(vazio, 10);
        Assert.Equal(1, vazio.Underruns);
        JitterTestSupport.ReadLeft(vazio, 10);
        Assert.Equal(1, vazio.Underruns); // um esvaziamento é um episódio, não uma leitura
        Assert.Equal(0, vazio.Overflows);

        var cheio = Novo();
        var cabem = JitterBuffer.RingFrames / Block;
        var enviados = cabem + 14;
        Encher(cheio, enviados);
        Assert.Equal(14, cheio.Overflows);
        Assert.Equal(0, cheio.Underruns);
        Assert.Equal(cabem * Block, cheio.BufferedFrames);
    }

    [Fact]
    public void A_capacidade_do_anel_e_de_pelo_menos_500_ms()
    {
        Assert.True(JitterBuffer.RingFrames >= JitterBuffer.MinCapacityMs * JitterBuffer.FramesPerMs);
        Assert.Equal(0, JitterBuffer.RingFrames & (JitterBuffer.RingFrames - 1)); // potência de 2: o índice é uma máscara
    }

    [Fact]
    public void Leituras_de_tamanhos_variados_dao_o_mesmo_audio_que_uma_leitura_unica()
    {
        static JitterBuffer Preparado()
        {
            // Alvo de 60 ms = 12 blocos: o buffer começa no alvo e a correção de deriva não age no meio do teste.
            var b = new JitterBuffer(60);
            for (var i = 0; i < 12; i++)
            {
                var payload = JitterTestSupport.Payload(Block, j => (short)(500 + (i * Block + j) % 1000));
                b.Push(JitterTestSupport.Header((uint)i, (uint)(i * Block), payload.Length), payload, 0);
            }
            return b;
        }

        const int total = 12 * Block - 100; // deixa uma folga para nunca chegar ao esvaziamento
        var unica = new byte[total * 4];
        Preparado().Read(unica, 0);

        var variada = Preparado();
        var colada = new byte[total * 4];
        int[] tamanhos = [1, 7, 240, 1441];
        for (int lido = 0, k = 0; lido < total; k++)
        {
            var n = Math.Min(tamanhos[k % tamanhos.Length], total - lido);
            variada.Read(colada.AsSpan(lido * 4, n * 4), 0);
            lido += n;
        }

        Assert.Equal(unica, colada);
        Assert.Equal(0, variada.Underruns);
    }

    [Fact]
    public void Leitura_preenche_o_destino_inteiro_mesmo_com_bytes_sobrando()
    {
        var buffer = Novo();
        var destino = new byte[4 * 3 + 3];
        Array.Fill(destino, (byte)0xAB);

        buffer.Read(destino, 0);

        Assert.All(destino, b => Assert.Equal(0, b));
    }

    [Fact]
    public void Payload_incompleto_descarta_o_quadro_parcial_e_conta()
    {
        var buffer = Novo();
        var payload = new byte[Block * 4 + 3];
        buffer.Push(JitterTestSupport.Header(0, 0, payload.Length), payload, 0);

        Assert.Equal(Block, buffer.BufferedFrames);
        Assert.Equal(1, buffer.TruncatedPayloads);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(1400)]
    public void Payload_de_qualquer_tamanho_valido_nunca_lanca(int tamanho)
    {
        var buffer = Novo();
        buffer.Push(JitterTestSupport.Header(0, 0, tamanho), new byte[tamanho], 0);
        buffer.Push(JitterTestSupport.Header(1, (uint)(tamanho / 4), tamanho), new byte[tamanho], 0);

        Assert.Equal(2, buffer.Received);
        Assert.Equal(tamanho / 4 * 2, buffer.BufferedFrames);
    }

    [Fact]
    public void Pre_enchimento_parcial_seguido_de_lacuna_longa_recomeca_na_lacuna_sem_estourar_o_anel()
    {
        var buffer = Novo();
        Encher(buffer, 2); // pré-enchimento incompleto (480 de 1440 quadros)

        // Queda de rede de 1 s: o tempo anda 48000 quadros, mais que o anel, com a sequência contínua.
        JitterTestSupport.PushBlock(buffer, 2, 1000, timestampSkipBlocks: 200);
        JitterTestSupport.PushBlock(buffer, 3, 1000, timestampSkipBlocks: 200);

        Assert.Equal(0, buffer.Overflows);
        Assert.Equal(2 * Block, buffer.BufferedFrames);
        Assert.Equal(0, buffer.Lost);
    }

    [Fact]
    public void Salto_gigante_de_sequencia_ou_de_timestamp_ressincroniza_so_aquele_buffer_e_conta()
    {
        var buffer = Novo();
        Encher(buffer, 3);

        // Emissor reiniciado na mesma porta (sequência e tempo recomeçam) ou pacote forjado.
        var payload = JitterTestSupport.Constant(2000);
        buffer.Push(JitterTestSupport.Header(1_000_000_000, 2_000_000_000, payload.Length), payload, 0);
        Assert.Equal(1, buffer.Resyncs);
        Assert.Equal(Block, buffer.BufferedFrames); // recomeçou só com o pacote novo

        // Salto só de timestamp, com a sequência contínua.
        buffer.Push(JitterTestSupport.Header(1_000_000_001, 100, payload.Length), payload, 0);
        Assert.Equal(2, buffer.Resyncs);

        // Salto só de sequência, com o tempo contínuo.
        buffer.Push(JitterTestSupport.Header(5, 100 + Block, payload.Length), payload, 0);
        Assert.Equal(3, buffer.Resyncs);
        Assert.True(buffer.Lost < 1000, "o salto não pode virar 'perdidos' de bilhões");
    }

    [Fact]
    public void Entrada_hostil_aleatoria_nunca_lanca_e_nao_aloca()
    {
        var buffer = Novo();
        var rng = new Random(1234);
        var payload = new byte[PacketHeader.MaxPayload];
        var saida = new byte[2000];
        int[] tamanhos = [0, 1, 2, 3, 4, 1400, 1399, 960];

        void Ciclo(int i)
        {
            var tamanho = i % 3 == 0 ? rng.Next(0, PacketHeader.MaxPayload + 1) : tamanhos[i % tamanhos.Length];
            rng.NextBytes(payload.AsSpan(0, tamanho));
            buffer.Push(JitterTestSupport.Header((uint)rng.NextInt64(0, uint.MaxValue), (uint)rng.NextInt64(0, uint.MaxValue), tamanho), payload.AsSpan(0, tamanho), 0);
            buffer.Read(saida.AsSpan(0, rng.Next(0, saida.Length + 1)), 0);
        }

        for (var i = 0; i < 2000; i++) Ciclo(i); // aquecimento
        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 50_000; i++) Ciclo(i);
        var alocado = GC.GetAllocatedBytesForCurrentThread() - antes;

        Assert.Equal(0, alocado);
        Assert.True(buffer.Resyncs > 0);
        Assert.InRange(buffer.BufferedFrames, 0, JitterBuffer.RingFrames);
    }

    [Fact]
    public void Entrada_hostil_perto_da_linha_do_tempo_exercita_atrasado_e_estouro_sem_alocar()
    {
        // Timestamps perto da linha do tempo, sem salto gigante: o aleatório uniforme só ressincroniza, este alcança atrasado, parcial e estouro do anel.
        var buffer = new JitterBuffer(30, 1000);
        var rng = new Random(99);
        var payload = new byte[PacketHeader.MaxPayload];
        var saida = new byte[4000];
        uint timestamp = 0;
        uint sequence = 0;
        long agora = 0;

        void Ciclo()
        {
            var tamanho = rng.Next(0, 5) == 0 ? rng.Next(0, PacketHeader.MaxPayload + 1) : 960;
            rng.NextBytes(payload.AsSpan(0, tamanho));
            var sorteio = rng.Next(0, 100);
            var desvio = sorteio switch
            {
                < 70 => 0,
                < 85 => -rng.Next(1, 3000),
                < 97 => rng.Next(1, 6000),
                _ => rng.Next(30000, 40000), // não cabe no anel: transbordamento
            };
            unchecked
            {
                timestamp += (uint)(240 + desvio);
                sequence += (uint)(1 + (rng.Next(0, 10) == 0 ? rng.Next(0, 4) : 0));
            }
            agora += 5;
            buffer.Push(JitterTestSupport.Header(sequence, timestamp, tamanho), payload.AsSpan(0, tamanho), agora);
            buffer.Read(saida.AsSpan(0, rng.Next(0, saida.Length + 1)), agora);
        }

        for (var i = 0; i < 2000; i++) Ciclo(); // aquecimento
        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 50_000; i++) Ciclo();
        var alocado = GC.GetAllocatedBytesForCurrentThread() - antes;

        Assert.Equal(0, alocado);
        Assert.True(buffer.LateDiscarded > 0, "o caminho de atrasado não foi exercitado");
        Assert.True(buffer.Overflows > 0, "o caminho de transbordamento não foi exercitado");
        Assert.InRange(buffer.BufferedFrames, 0, JitterBuffer.RingFrames);
    }

    [Fact]
    public void Pacote_atrasado_descartado_nao_consome_o_perdao_do_esvaziamento_falso()
    {
        var buffer = Novo();
        var bloco = JitterTestSupport.Constant(1000);

        void Empurra(uint sequencia, uint timestamp) =>
            buffer.Push(JitterTestSupport.Header(sequencia, timestamp, bloco.Length), bloco, 0);

        // Falta o pacote 3 (timestamp 720): a leitura passa pelo buraco.
        foreach (var i in new uint[] { 0, 1, 2, 4, 5, 6 }) Empurra(i, i * Block);
        JitterTestSupport.ReadLeft(buffer, 7 * Block + 20); // seca no quadro 1680: um esvaziamento
        Assert.Equal(1, buffer.Underruns);

        Empurra(3, 3 * Block); // o 3 chega atrasado, depois de lido: descartado
        Assert.Equal(1, buffer.LateDiscarded);

        // O emissor ficou em silêncio digital: a sequência segue contínua (6 para 7), só o tempo salta. O esvaziamento era falso alarme.
        Empurra(7, 8 * Block);

        Assert.Equal(0, buffer.Underruns);
    }

    [Fact]
    public void Push_e_Read_nao_alocam_depois_do_aquecimento()
    {
        var buffer = Novo();
        var payload = JitterTestSupport.Constant(1000);
        var saida = new byte[Block * 4];
        uint n = 0;

        void Ciclo()
        {
            buffer.Push(JitterTestSupport.Header(n, n * Block, payload.Length), payload, 0);
            buffer.Read(saida, 0);
            n++;
        }

        for (var i = 0; i < 1000; i++) Ciclo();
        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10_000; i++) Ciclo();

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - antes);
    }

    [Fact]
    public void Produtor_e_consumidor_em_threads_nao_rasgam_quadros_e_mantem_a_ordem()
    {
        // Cada quadro carrega um contador: esquerdo igual ao direito. Quadro rasgado teria os dois lados diferentes.
        const int period = 30000;
        var buffer = new JitterBuffer(30);
        var stop = new ManualResetEventSlim();
        var clock = Stopwatch.StartNew();

        var producer = new Thread(() =>
        {
            uint n = 0;
            while (!stop.IsSet)
            {
                var first = (int)n * Block;
                var payload = JitterTestSupport.Payload(Block, j => (short)((first + j) % period + 1));
                buffer.Push(JitterTestSupport.Header(n, n * Block, payload.Length), payload, 0);
                n++;
                var due = n * 5.0; // um pacote a cada 5 ms de relógio real
                while (clock.Elapsed.TotalMilliseconds < due && !stop.IsSet) Thread.SpinWait(50);
            }
        });

        var torn = 0;
        var breaks = 0;
        var steadyFrames = 0;
        var consumer = new Thread(() =>
        {
            var bytes = new byte[480 * 4];
            var previous = 0;
            var run = 0;
            var next = 10.0;
            while (!stop.IsSet)
            {
                buffer.Read(bytes, 0);
                for (var i = 0; i < 480; i++)
                {
                    var l = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(i * 4));
                    var r = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(i * 4 + 2));
                    if (l != r) torn++;
                    if (l == 0) { run = 0; continue; }
                    run++;
                    if (run <= Fade + 1) { previous = l; continue; } // ainda dentro do fade-in, o valor é atenuado
                    var step = ((l - previous) % period + period) % period;
                    if (step > 2)
                    {
                        // Esvaziamento: a cauda do fade-out quebra a contagem uma vez. Ordem trocada também quebraria.
                        breaks++;
                        run = 0;
                        previous = l;
                        continue;
                    }
                    // Passos 0 e 2 cobrem um quadro duplicado ou descartado pela correção de deriva.
                    steadyFrames++;
                    previous = l;
                }
                next += 10;
                while (clock.Elapsed.TotalMilliseconds < next && !stop.IsSet) Thread.SpinWait(50);
            }
        });

        producer.Start();
        consumer.Start();
        Thread.Sleep(3000);
        stop.Set();
        producer.Join();
        consumer.Join();

        Assert.Equal(0, torn);
        Assert.True(breaks <= buffer.Underruns, $"{breaks} quebras de ordem para {buffer.Underruns} esvaziamentos");
        Assert.True(steadyFrames > 4800, $"só {steadyFrames} quadros estáveis: o teste não exerceu o buffer");
    }
}
