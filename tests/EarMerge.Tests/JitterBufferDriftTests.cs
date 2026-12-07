using EarMerge.Core;
using Xunit.Abstractions;

namespace EarMerge.Tests;

/// <summary>
/// Drift de clock com tempo virtual: nada dorme. O consumidor lê 480 quadros (10 ms) a cada 10 ms do relógio dele
/// e o produtor envia um pacote de 5 ms a cada 5 ms do relógio dele, mais rápido ou mais lento por <c>ppm</c>.
/// </summary>
public class JitterBufferDriftTests(ITestOutputHelper output)
{
    private const long TicksPerSecond = 1_000_000;
    private const int Block = JitterTestSupport.Block;
    private const int ReadFrames = 480;
    private const double ReadPeriod = 0.010;
    private const double PacketPeriod = 0.005;
    private const int TargetFrames = JitterBuffer.DefaultTargetMs * JitterBuffer.FramesPerMs;

    private sealed record Result(JitterBuffer Buffer, long UnderrunsAfterSettle, long OverflowsAfterSettle, int MinLevel, int MaxLevel, long CorrectionsAtSettle);

    private static Result Simulate(double ppm, double seconds, double jitterMs, int seed = 1, double settleSeconds = 60, double stallSecond = -1, double stallSeconds = 0, int readFrames = ReadFrames)
    {
        var buffer = new JitterBuffer(JitterBuffer.DefaultTargetMs, TicksPerSecond);
        var rng = new Random(seed);
        var period = PacketPeriod / (1 + ppm * 1e-6);
        var payload = JitterTestSupport.Constant(1000);
        var bytes = new byte[readFrames * 4];
        var readPeriod = readFrames / 48000.0;
        var arrivals = new PriorityQueue<uint, double>();
        long nextSend = 0;
        long underruns = 0, overflows = 0, corrections = 0;
        int min = int.MaxValue, max = int.MinValue;

        var reads = (long)(seconds / readPeriod);
        var settleRead = (long)(settleSeconds / readPeriod);
        for (long k = 0; k < reads; k++)
        {
            var t = k * readPeriod;
            while (nextSend * period <= t + 0.02)
            {
                var jitter = (rng.NextDouble() * 2 - 1) * jitterMs / 1000;
                arrivals.Enqueue((uint)nextSend, nextSend * period + 0.003 + jitter);
                nextSend++;
            }

            while (arrivals.TryPeek(out var sequence, out var at) && at <= t)
            {
                arrivals.Dequeue();
                buffer.Push(JitterTestSupport.Header(sequence, unchecked(sequence * (uint)Block), payload.Length), payload, (long)(at * TicksPerSecond));
            }

            if (k == settleRead)
            {
                underruns = buffer.Underruns;
                overflows = buffer.Overflows;
                corrections = buffer.DriftDrops + buffer.DriftRepeats;
            }
            if (k > settleRead)
            {
                var level = buffer.BufferedFrames;
                min = Math.Min(min, level);
                max = Math.Max(max, level);
            }

            // Consumidor parado por um tempo (stall): o nível sobe de uma vez.
            if (t >= stallSecond && t < stallSecond + stallSeconds) continue;
            buffer.Read(bytes, (long)(t * TicksPerSecond));
        }

        return new Result(buffer, buffer.Underruns - underruns, buffer.Overflows - overflows, min, max, corrections);
    }

    // Faixa do nível ao redor do alvo: a correção só age depois de a média passar de DriftStartFrames, e o nível instantâneo
    // ainda oscila por um pacote (a serra entre chegadas) e por uma leitura de 480 quadros.
    private const int Band = JitterBuffer.DriftStartFrames + Block + ReadFrames;

    [Theory]
    [InlineData(133)]
    [InlineData(-133)]
    [InlineData(300)]
    public void Deriva_de_30_minutos_nao_acumula_atraso_e_nao_esvazia_nem_transborda(double ppm)
    {
        const double seconds = 1800;
        var r = Simulate(ppm, seconds, jitterMs: 0);
        var b = r.Buffer;
        var esperado = Math.Abs(ppm) * 1e-6 * JitterBuffer.FramesPerMs * 1000 * seconds; // quadros de diferença em 30 min
        var taxa = esperado / seconds;
        output.WriteLine($"ppm={ppm}: nível {r.MinLevel}..{r.MaxLevel}, média final {b.AverageLevelFrames:F0}, descartes {b.DriftDrops}, repetições {b.DriftRepeats}, esperado {esperado:F0} ({taxa:F2}/s)");

        Assert.Equal(0, r.UnderrunsAfterSettle);
        Assert.Equal(0, r.OverflowsAfterSettle);
        Assert.InRange(r.MinLevel, TargetFrames - Band, TargetFrames + Band);
        Assert.InRange(r.MaxLevel, TargetFrames - Band, TargetFrames + Band);
        // A média é a do nível no meio da leitura: o alvo menos meia leitura.
        var centro = TargetFrames - ReadFrames / 2;
        Assert.InRange(b.AverageLevelFrames, centro - JitterBuffer.DriftStartFrames, centro + JitterBuffer.DriftStartFrames);

        // Produtor mais rápido acumula dado: a correção descarta quadros. Mais lento esvazia: a correção repete.
        var corrigidos = ppm > 0 ? b.DriftDrops : b.DriftRepeats;
        var contrarios = ppm > 0 ? b.DriftRepeats : b.DriftDrops;
        Assert.Equal(0, contrarios);
        Assert.InRange(corrigidos, esperado - taxa * 90, esperado * 1.02); // os primeiros segundos a média ainda está se assentando
    }

    [Fact]
    public void Sem_deriva_o_relogio_igual_nao_dispara_correcao()
    {
        var r = Simulate(0, 1800, jitterMs: 0);

        Assert.Equal(0, r.Buffer.DriftDrops + r.Buffer.DriftRepeats);
        Assert.Equal(0, r.UnderrunsAfterSettle);
    }

    [Theory]
    [InlineData(240)]
    [InlineData(960)]
    [InlineData(1441)]
    public void Sem_deriva_a_leitura_de_qualquer_tamanho_nao_dispara_correcao(int readFrames)
    {
        var r = Simulate(0, 600, jitterMs: 0, settleSeconds: 30, readFrames: readFrames);

        Assert.Equal(0, r.Buffer.DriftDrops + r.Buffer.DriftRepeats);
        Assert.Equal(0, r.UnderrunsAfterSettle);
    }

    [Fact]
    public void Com_jitter_de_entrada_de_3_ms_e_sem_deriva_a_histerese_mantem_as_correcoes_perto_de_zero()
    {
        var r = Simulate(0, 1800, jitterMs: 3, seed: 20261207);
        output.WriteLine($"jitter: nível {r.MinLevel}..{r.MaxLevel}, média {r.Buffer.AverageLevelFrames:F0}, correções {r.Buffer.DriftDrops + r.Buffer.DriftRepeats}, até 60 s {r.CorrectionsAtSettle}");

        Assert.InRange(r.Buffer.DriftDrops + r.Buffer.DriftRepeats, 0, 2);
        Assert.Equal(0, r.UnderrunsAfterSettle);
        Assert.Equal(0, r.OverflowsAfterSettle);
    }

    [Fact]
    public void Excesso_pontual_e_drenado_ate_a_faixa_de_parada_e_depois_para()
    {
        // Consumidor parado por 40 ms aos 20 s: o nível sobe de uma vez e a média o segue devagar.
        var r = Simulate(0, 120, jitterMs: 0, settleSeconds: 30, stallSecond: 20, stallSeconds: 0.04);
        var b = r.Buffer;
        output.WriteLine($"stall: média {b.AverageLevelFrames:F0}, descartes {b.DriftDrops}, repetições {b.DriftRepeats}");

        Assert.True(b.DriftDrops > 0);
        Assert.Equal(0, b.DriftRepeats);
        var centro = TargetFrames - ReadFrames / 2;
        Assert.InRange(b.AverageLevelFrames, centro - JitterBuffer.DriftStopFrames, centro + JitterBuffer.DriftStopFrames + 48); // sem a histerese pararia em Start, 144 quadros acima
    }

    [Fact]
    public void As_faixas_da_histerese_sao_coerentes()
    {
        Assert.True(JitterBuffer.DriftStopFrames > 0);
        Assert.True(JitterBuffer.DriftStopFrames < JitterBuffer.DriftStartFrames);
    }
}
