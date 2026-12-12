using System.Diagnostics;
using EarMerge.App.ViewModels;

namespace EarMerge.Tests;

// Suavização do medidor (Etapa 5, parte 3, tabela de movimento; escolha do projeto, sem fonte): sobe na hora, desce em cerca de 150 ms; o pico segura 1 s e cai em 500 ms.
public class LevelSmootherTests
{
    private static readonly long Ms = Stopwatch.Frequency / 1000;

    [Fact]
    public void Sobe_imediatamente()
    {
        var s = new LevelSmoother();
        var (rms, peak) = s.Update(0.8, 0.9, 0, reduceMotion: false);
        Assert.Equal(0.8, rms, 6);
        Assert.Equal(0.9, peak, 6);
    }

    [Fact]
    public void Desce_suavizado_e_chega_perto_do_valor_em_cerca_de_150_ms()
    {
        var s = new LevelSmoother();
        s.Update(1, 1, 0, false);
        var (rms33, _) = s.Update(0, 0, 33 * Ms, false);
        Assert.InRange(rms33, 0.05, 0.95);

        var (rms300, _) = s.Update(0, 0, 300 * Ms, false);
        Assert.True(rms300 < 0.2);
    }

    [Fact]
    public void Com_reduzir_movimento_mostra_cada_leitura_sem_suavizar()
    {
        var s = new LevelSmoother();
        s.Update(1, 1, 0, true);
        var (rms, peak) = s.Update(0.1, 0.2, 33 * Ms, true);
        Assert.Equal(0.1, rms, 6);
        Assert.Equal(0.2, peak, 6);
    }

    [Fact]
    public void Pico_segura_1_s_e_cai_em_500_ms()
    {
        var s = new LevelSmoother();
        s.Update(0.5, 1, 0, false);
        Assert.Equal(1, s.Update(0, 0, 900 * Ms, false).Peak, 6);
        var meio = s.Update(0, 0, 1250 * Ms, false).Peak;
        Assert.InRange(meio, 0.3, 0.7);
        Assert.Equal(0, s.Update(0, 0, 1600 * Ms, false).Peak, 6);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(-3.0)]
    [InlineData(7.0)]
    public void Valor_fora_da_faixa_nao_quebra(double entrada)
    {
        var s = new LevelSmoother();
        var (rms, peak) = s.Update(entrada, entrada, 0, false);
        Assert.InRange(rms, 0, 1);
        Assert.InRange(peak, 0, 1);
    }
}
