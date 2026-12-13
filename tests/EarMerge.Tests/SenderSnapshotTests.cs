using EarMerge.Core;

namespace EarMerge.Tests;

public class SenderSnapshotTests
{
    [Fact]
    public void Latencia_estimada_soma_atraso_do_buffer_saida_e_metade_do_RTT()
    {
        Assert.Equal(30 + 20 + 5, SenderSnapshot.EstimateLatencyMs(30, 20, 10), 6);
    }

    [Fact]
    public void Latencia_estimada_sem_RTT_medido_deixa_a_metade_do_RTT_de_fora()
    {
        Assert.Equal(30 + 20, SenderSnapshot.EstimateLatencyMs(30, 20, null), 6);
    }

    [Fact]
    public void RTT_zero_e_diferente_de_nao_medido_so_no_campo_nao_na_conta()
    {
        Assert.Equal(SenderSnapshot.EstimateLatencyMs(30, 20, null), SenderSnapshot.EstimateLatencyMs(30, 20, 0), 6);
    }
}

/// <summary>Estados e snapshot do jitter buffer com relógio virtual de 1000 ticks por segundo (1 tick = 1 ms).</summary>
public class JitterBufferStateTests
{
    private const int Block = JitterTestSupport.Block;
    private static readonly byte[] Silence = new byte[Block * 4];
    private static readonly byte[] Audio = JitterTestSupport.Constant(1000);

    private static JitterBuffer Novo() => new(30, 1000);

    private static void Push(JitterBuffer b, int index, long now, int timestampSkipBlocks = 0, int sequenceSkip = 0) =>
        b.Push(JitterTestSupport.Header((uint)(index + sequenceSkip), (uint)((index + timestampSkipBlocks) * Block), Audio.Length), Audio, now);

    private static SenderState StateAt(JitterBuffer b, long now) => b.GetSnapshot(now, 0, null).State;

    [Fact]
    public void Sem_pacote_o_estado_e_Disconnected()
    {
        Assert.Equal(SenderState.Disconnected, StateAt(Novo(), 0));
    }

    [Fact]
    public void Primeiro_pacote_e_Connecting_e_o_fim_do_pre_enchimento_e_Active()
    {
        var b = Novo();
        for (var i = 0; i < 5; i++) Push(b, i, i * 5);
        Assert.Equal(SenderState.Connecting, StateAt(b, 25));

        Push(b, 5, 25);

        Assert.Equal(SenderState.Active, StateAt(b, 25));
    }

    [Fact]
    public void Sem_pacotes_vira_Idle_aos_2_s_e_Disconnected_aos_10_s_e_volta_por_Connecting_refazendo_o_pre_enchimento()
    {
        var b = Novo();
        for (var i = 0; i < 6; i++) Push(b, i, i * 5); // último pacote em 25 ms
        var bytes = new byte[Block * 4];

        Assert.Equal(SenderState.Active, StateAt(b, 25 + 1999));
        Assert.Equal(SenderState.Idle, StateAt(b, 25 + 2000));
        Assert.Equal(SenderState.Disconnected, StateAt(b, 25 + 10_000));

        // O emissor volta: o tempo do emissor andou (silêncio intencional), a sequência segue contínua.
        Push(b, 6, 20_000, timestampSkipBlocks: 400);
        Assert.Equal(SenderState.Connecting, StateAt(b, 20_000));
        b.Read(bytes, 20_000);
        Assert.Equal(0, bytes.Count(x => x != 0)); // pré-enchimento refeito: silêncio até o alvo
        Assert.Equal(0, b.Resyncs); // voltar do ocioso é normal, não é ressincronização
        Assert.Equal(0, b.Lost);

        for (var i = 7; i < 12; i++) Push(b, i, 20_000 + (i - 6) * 5, timestampSkipBlocks: 400);
        Assert.Equal(SenderState.Active, StateAt(b, 20_030));
    }

    [Fact]
    public void Silencio_intencional_do_emissor_nao_fica_contado_como_esvaziamento()
    {
        var b = Novo();
        for (var i = 0; i < 6; i++) Push(b, i, i * 5);
        var bytes = new byte[8 * Block * 4];
        b.Read(bytes, 100); // lê tudo e mais: o buffer secou
        Assert.Equal(1, b.Underruns);

        // O emissor ficou em silêncio digital e volta: sequência contínua, só o tempo salta.
        Push(b, 6, 800, timestampSkipBlocks: 100);

        Assert.Equal(0, b.Underruns);
        Assert.Equal(0, b.Lost);
    }

    [Fact]
    public void Travada_de_rede_continua_contada_como_esvaziamento()
    {
        var b = Novo();
        for (var i = 0; i < 6; i++) Push(b, i, i * 5);
        b.Read(new byte[8 * Block * 4], 100);

        Push(b, 6, 800); // o pacote seguinte do mesmo tempo, só atrasado

        Assert.Equal(1, b.Underruns);
    }

    [Fact]
    public void Perda_real_durante_o_esvaziamento_continua_contada()
    {
        var b = Novo();
        for (var i = 0; i < 6; i++) Push(b, i, i * 5);
        b.Read(new byte[8 * Block * 4], 100);

        Push(b, 6, 800, timestampSkipBlocks: 3, sequenceSkip: 3);

        Assert.Equal(1, b.Underruns);
        Assert.Equal(3, b.Lost);
    }

    [Fact]
    public void Esvaziamento_que_vira_Idle_e_perdoado()
    {
        var b = Novo();
        for (var i = 0; i < 6; i++) Push(b, i, i * 5);
        b.Read(new byte[8 * Block * 4], 100);
        Assert.Equal(1, b.Underruns);

        b.Read(new byte[Block * 4], 100 + 2500); // o emissor ficou 2 s sem falar: ocioso, não falha

        Assert.Equal(0, b.Underruns);
    }

    [Fact]
    public void Snapshot_traz_contadores_nivel_perda_em_janela_e_latencia_estimada()
    {
        var b = Novo();
        // 20 pacotes em 100 ms de relógio, um perdido (sequência salta).
        var bytes = new byte[Block * 4];
        for (var i = 0; i < 20; i++)
        {
            Push(b, i, i * 5, sequenceSkip: i >= 10 ? 1 : 0, timestampSkipBlocks: i >= 10 ? 1 : 0);
            b.Read(bytes, i * 5); // a saída consome no ritmo do emissor
        }

        var s = b.GetSnapshot(100, outputLatencyMs: 20, rttMs: 8);

        Assert.Equal(SenderState.Active, s.State);
        Assert.Equal(20, s.Received);
        Assert.Equal(1, s.Lost);
        Assert.Equal(1.0 / 21 * 100, s.LossPercent, 6);
        Assert.True(s.Level.Peak > 0.02f, "nível da última leitura");
        Assert.Equal(20, s.OutputLatencyMs);
        Assert.Equal(8, s.RttMs);
        Assert.Equal(s.BufferDelayMs + 20 + 4, s.EstimatedLatencyMs, 6);
        Assert.InRange(s.BufferDelayMs, 25, 45);
    }

    [Fact]
    public void Snapshot_sem_RTT_usa_so_buffer_e_saida()
    {
        var b = Novo();
        for (var i = 0; i < 6; i++) Push(b, i, i * 5);
        b.Read(new byte[Block * 4], 30);

        var s = b.GetSnapshot(30, 20, null);

        Assert.Null(s.RttMs);
        Assert.Equal(s.BufferDelayMs + 20, s.EstimatedLatencyMs, 6);
    }

    [Fact]
    public void Snapshot_e_consistente_com_produtor_e_consumidor_rodando()
    {
        var b = new JitterBuffer(30);
        var stop = new ManualResetEventSlim();
        var producer = new Thread(() =>
        {
            uint n = 0;
            while (!stop.IsSet)
            {
                b.Push(JitterTestSupport.Header(n, n * Block, Audio.Length), Audio, System.Diagnostics.Stopwatch.GetTimestamp());
                n++;
                Thread.SpinWait(2000);
            }
        });
        var consumer = new Thread(() =>
        {
            var bytes = new byte[480 * 4];
            while (!stop.IsSet) { b.Read(bytes, System.Diagnostics.Stopwatch.GetTimestamp()); Thread.SpinWait(4000); }
        });
        producer.Start();
        consumer.Start();

        var inconsistent = 0;
        long lastReceived = 0, lastLost = 0, lastOutOfOrder = 0, lastResyncs = 0;
        for (var i = 0; i < 20_000; i++)
        {
            var s = b.GetSnapshot(System.Diagnostics.Stopwatch.GetTimestamp(), 20, null);
            // Os contadores são lidos no mesmo instante e só crescem; o tamanho do buffer fica dentro do anel. Não exige perda, troca ou ressincronização zero: no CI (poucos núcleos,
            // quatro threads disputando) o consumidor pode ficar para trás e o anel estourar, o que é válido e fez este teste falhar uma vez em 13/12/2026 com todas as 20000 leituras marcadas.
            if (s.Received < lastReceived || s.Lost < lastLost || s.OutOfOrder < lastOutOfOrder || s.Resyncs < lastResyncs || s.Underruns < 0 || s.BufferedFrames is < 0 or > JitterBuffer.RingFrames) inconsistent++;
            (lastReceived, lastLost, lastOutOfOrder, lastResyncs) = (s.Received, s.Lost, s.OutOfOrder, s.Resyncs);
        }

        stop.Set();
        producer.Join();
        consumer.Join();

        Assert.Equal(0, inconsistent);
    }
}
