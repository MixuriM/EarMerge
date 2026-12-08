using EarMerge.Core;

namespace EarMerge.Tests;

public class TokenBucketTests
{
    private const long Tps = 1000; // tempo virtual: 1000 ticks por segundo

    private static int Retirar(TokenBucket balde, long agora, int tentativas)
    {
        var tirou = 0;
        for (var i = 0; i < tentativas; i++)
            if (balde.TryTake(agora)) tirou++;
        return tirou;
    }

    [Fact]
    public void Comeca_cheio_e_respeita_o_limite_por_segundo()
    {
        var balde = new TokenBucket(50, Tps);

        Assert.Equal(50, Retirar(balde, 0, 200));
        Assert.Equal(0, Retirar(balde, 0, 10));
    }

    [Fact]
    public void Reabastece_com_o_tempo()
    {
        var balde = new TokenBucket(50, Tps);
        Retirar(balde, 0, 200);

        Assert.Equal(5, Retirar(balde, 100, 200)); // 100 ms a 50 por segundo
        Assert.Equal(50, Retirar(balde, 1100, 200)); // mais 1 s: volta ao teto
    }

    [Fact]
    public void Nao_acumula_alem_do_teto_depois_de_muito_tempo_parado()
    {
        var balde = new TokenBucket(50, Tps);

        Assert.Equal(50, Retirar(balde, 3_600_000, 500));
    }

    [Fact]
    public void Relogio_que_anda_para_tras_nao_quebra_nem_gera_fichas()
    {
        var balde = new TokenBucket(50, Tps);
        Retirar(balde, 10_000, 200);

        Assert.Equal(0, Retirar(balde, 5_000, 100)); // voltou 5 s: nada de ficha
        Assert.Equal(5, Retirar(balde, 5_100, 100)); // a referência passou a ser o novo instante
        Assert.Equal(0, Retirar(balde, long.MinValue, 10));
        Assert.Equal(50, Retirar(balde, long.MaxValue, 100)); // salto gigante para frente: só o teto, sem estouro
    }

    [Fact]
    public void Retirar_nao_aloca()
    {
        var balde = new TokenBucket(50, Tps);
        for (var i = 0; i < 100; i++) balde.TryTake(i);

        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10_000; i++) balde.TryTake(i * 7);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - antes);
    }
}
