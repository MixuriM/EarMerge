using EarMerge.App.Services;

namespace EarMerge.Tests;

public sealed class WindowFitTests
{
    // Área útil em pixels físicos (1920 por 1032, como no print do P7) e a escala do monitor.
    [Theory]
    [InlineData(1.0, 1000, 720)]
    [InlineData(1.25, 1000, 720)]
    public void Cabe_inteira_quando_a_area_comporta_o_padrao(double escala, double largura, double altura)
    {
        var (w, h) = WindowFit.Fit(1000, 720, 1920, 1032, escala);

        Assert.Equal(largura, w);
        Assert.Equal(altura, h);
    }

    [Fact]
    public void A_150_porcento_a_altura_vira_90_por_cento_da_area_em_unidades_do_WPF()
    {
        // 1032 px a 150% são 688 unidades; 90% disso é 619,2. Antes o código usava os 1032 como unidades e deixava 720.
        var (w, h) = WindowFit.Fit(1000, 720, 1920, 1032, 1.5);

        Assert.Equal(1000, w);
        Assert.Equal(619.2, h, 3);
    }

    [Fact]
    public void Nunca_passa_de_90_por_cento_da_area_nas_duas_direcoes()
    {
        var (w, h) = WindowFit.Fit(1000, 720, 800, 600, 1.0);

        Assert.Equal(720, w, 3);
        Assert.Equal(540, h, 3);
    }
}
