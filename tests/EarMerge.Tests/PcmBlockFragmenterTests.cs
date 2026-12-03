using System.Buffers.Binary;
using EarMerge.Core;

namespace EarMerge.Tests;

public class PcmBlockFragmenterTests
{
    private const int Samples = PcmBlockFragmenter.SamplesPerBlock;
    private readonly List<byte[]> _blocos = [];
    private readonly PcmBlockFragmenter _fragmentador;

    public PcmBlockFragmenterTests()
    {
        _fragmentador = new PcmBlockFragmenter(b => _blocos.Add(b.ToArray()));
    }

    // Rampa com valores distintos após a conversão para 16 bits.
    private static float[] Rampa(int quantidade) =>
        Enumerable.Range(0, quantidade).Select(i => i / 4000f).ToArray();

    private static byte[] Esperado(float[] amostras)
    {
        var bytes = new byte[amostras.Length * 2];
        for (int i = 0; i < amostras.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * 2), Pcm16.FromFloat(amostras[i]));
        return bytes;
    }

    [Fact]
    public void Constantes_do_bloco_de_5_ms()
    {
        Assert.Equal(240, PcmBlockFragmenter.FramesPerBlock);
        Assert.Equal(480, PcmBlockFragmenter.SamplesPerBlock);
        Assert.Equal(960, PcmBlockFragmenter.BlockBytes);
    }

    [Fact]
    public void Entrada_menor_que_um_bloco_nao_emite()
    {
        _fragmentador.Write(Rampa(Samples - 1));

        Assert.Empty(_blocos);
    }

    [Fact]
    public void Um_bloco_exato_emite_960_bytes_little_endian()
    {
        var entrada = Rampa(Samples);

        _fragmentador.Write(entrada);

        var bloco = Assert.Single(_blocos);
        Assert.Equal(Esperado(entrada), bloco);
    }

    [Fact]
    public void Entrada_que_cruza_varios_blocos_guarda_o_resto()
    {
        _fragmentador.Write(Rampa(Samples * 2 + Samples / 2));
        Assert.Equal(2, _blocos.Count);

        _fragmentador.Write(Rampa(Samples / 2));
        Assert.Equal(3, _blocos.Count);
    }

    [Fact]
    public void Chamadas_de_tamanhos_irregulares_preservam_ordem_e_amostras()
    {
        int[] tamanhos = [1, 7, 479, 480, 481, 3, 960, 2, 1];
        int total = tamanhos.Sum();
        var entrada = Rampa(total);

        int pos = 0;
        foreach (int t in tamanhos)
        {
            _fragmentador.Write(entrada.AsSpan(pos, t));
            pos += t;
        }

        int completos = total / Samples;
        Assert.Equal(completos, _blocos.Count);
        var esperado = Esperado(entrada.AsSpan(0, completos * Samples).ToArray());
        Assert.Equal(esperado, _blocos.SelectMany(b => b).ToArray());
    }

    [Fact]
    public void Nenhum_bloco_passa_de_1400_bytes()
    {
        _fragmentador.Write(Rampa(Samples * 5));

        Assert.All(_blocos, b => Assert.InRange(b.Length, 1, 1400));
    }

    [Fact]
    public void Em_regime_nao_aloca()
    {
        int emitidos = 0;
        var fragmentador = new PcmBlockFragmenter(_ => emitidos++);
        var entrada = Rampa(Samples * 2 + 77);

        for (int i = 0; i < 10; i++) fragmentador.Write(entrada); // aquecimento

        long antes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) fragmentador.Write(entrada);
        long depois = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, depois - antes);
        Assert.True(emitidos > 200);
    }
}
