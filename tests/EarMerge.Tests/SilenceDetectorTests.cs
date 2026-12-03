using EarMerge.Core;

namespace EarMerge.Tests;

public class SilenceDetectorTests
{
    private const int Limite = 5;
    private static readonly byte[] Silencio = new byte[PcmBlockFragmenter.BlockBytes];

    private static byte[] ComSom(int posicao = PcmBlockFragmenter.BlockBytes - 1)
    {
        var bloco = new byte[PcmBlockFragmenter.BlockBytes];
        bloco[posicao] = 1; // um único byte diferente de zero já é som
        return bloco;
    }

    [Fact]
    public void Padrao_e_100_blocos_de_5_ms()
    {
        Assert.Equal(100, SilenceDetector.DefaultSilentBlocksToIdle);
    }

    [Fact]
    public void Comeca_ativo()
    {
        Assert.False(new SilenceDetector(Limite).IsIdle);
    }

    [Fact]
    public void Fica_ativo_antes_do_limite()
    {
        var d = new SilenceDetector(Limite);

        for (int i = 0; i < Limite - 1; i++)
            Assert.False(d.Process(Silencio));
        Assert.False(d.IsIdle);
    }

    [Fact]
    public void Vira_ocioso_no_limite_exato()
    {
        var d = new SilenceDetector(Limite);
        for (int i = 0; i < Limite - 1; i++) d.Process(Silencio);

        Assert.True(d.Process(Silencio));
        Assert.True(d.IsIdle);
        Assert.True(d.Process(Silencio)); // continua ocioso
    }

    [Fact]
    public void Volta_ao_ativo_no_primeiro_bloco_com_som()
    {
        var d = new SilenceDetector(Limite);
        for (int i = 0; i < Limite + 3; i++) d.Process(Silencio);

        Assert.False(d.Process(ComSom()));
        Assert.False(d.IsIdle);
    }

    [Fact]
    public void Silencio_intercalado_zera_a_contagem()
    {
        var d = new SilenceDetector(Limite);
        for (int i = 0; i < Limite - 1; i++) d.Process(Silencio);
        d.Process(ComSom(0));

        for (int i = 0; i < Limite - 1; i++)
            Assert.False(d.Process(Silencio));
        Assert.True(d.Process(Silencio));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Limite_invalido_e_recusado(int limite)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SilenceDetector(limite));
    }
}
