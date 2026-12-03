using System.Buffers.Binary;
using EarMerge.Core;

namespace EarMerge.Tests;

public class LevelMeterTests
{
    private const float ToleranciaDb = 0.01f;
    private const float ToleranciaLinear = 0.0001f;

    private static byte[] Bloco(Func<int, short> amostra)
    {
        var bytes = new byte[PcmBlockFragmenter.BlockBytes];
        for (int i = 0; i < PcmBlockFragmenter.SamplesPerBlock; i++)
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * 2), amostra(i));
        return bytes;
    }

    private static short Quadrada(int i, short amplitude) => i % 2 == 0 ? amplitude : (short)-amplitude;

    [Fact]
    public void Silencio_tem_pico_e_rms_zero_e_menos_infinito_dbfs()
    {
        var nivel = LevelMeter.Measure(Bloco(_ => 0));

        Assert.Equal(0f, nivel.Peak);
        Assert.Equal(0f, nivel.Rms);
        Assert.Equal(float.NegativeInfinity, LevelMeter.ToDbfs(nivel.Peak));
        Assert.Equal(0f, LevelMeter.ToUnit(LevelMeter.ToDbfs(nivel.Peak)));
    }

    [Fact]
    public void Bloco_vazio_e_silencio()
    {
        Assert.Equal(new Level(0f, 0f), LevelMeter.Measure([]));
    }

    [Fact]
    public void Quadrada_em_amplitude_maxima_fica_em_0_dbfs()
    {
        var nivel = LevelMeter.Measure(Bloco(i => Quadrada(i, short.MaxValue)));

        Assert.InRange(nivel.Peak, 1f - ToleranciaLinear, 1f);
        Assert.InRange(nivel.Rms, 1f - ToleranciaLinear, 1f);
        Assert.Equal(0f, LevelMeter.ToDbfs(nivel.Peak), ToleranciaDb);
        Assert.Equal(1f, LevelMeter.ToUnit(LevelMeter.ToDbfs(nivel.Peak)), 0.001f);
    }

    [Fact]
    public void Metade_da_amplitude_fica_em_cerca_de_menos_6_02_dbfs()
    {
        var nivel = LevelMeter.Measure(Bloco(i => Quadrada(i, 16384)));

        Assert.Equal(0.5f, nivel.Peak, ToleranciaLinear);
        Assert.Equal(0.5f, nivel.Rms, ToleranciaLinear);
        Assert.Equal(-6.02f, LevelMeter.ToDbfs(nivel.Peak), ToleranciaDb);
        Assert.Equal(0.8997f, LevelMeter.ToUnit(LevelMeter.ToDbfs(nivel.Rms)), 0.001f);
    }

    [Fact]
    public void Pico_e_rms_diferem_quando_so_metade_das_amostras_tem_som()
    {
        var nivel = LevelMeter.Measure(Bloco(i => i % 2 == 0 ? (short)16384 : (short)0));

        Assert.Equal(0.5f, nivel.Peak, ToleranciaLinear);
        Assert.Equal(0.5f / MathF.Sqrt(2f), nivel.Rms, ToleranciaLinear);
    }

    [Fact]
    public void Pico_considera_amostra_negativa()
    {
        var nivel = LevelMeter.Measure(Bloco(i => i == 7 ? (short)-16384 : (short)0));

        Assert.Equal(0.5f, nivel.Peak, ToleranciaLinear);
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(6f, 1f)]
    [InlineData(-30f, 0.5f)]
    [InlineData(-60f, 0f)]
    [InlineData(-90f, 0f)]
    [InlineData(float.NegativeInfinity, 0f)]
    public void ToUnit_usa_piso_de_menos_60_dbfs(float dbfs, float esperado)
    {
        Assert.Equal(esperado, LevelMeter.ToUnit(dbfs), 0.0001f);
    }
}
