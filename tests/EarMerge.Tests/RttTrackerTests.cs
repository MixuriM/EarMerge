using EarMerge.Core;

namespace EarMerge.Tests;

public class RttTrackerTests
{
    private const long Tps = 1000; // 1 tick = 1 ms

    private static ControlMessage Eco(uint id, long enviadoEm, uint rtt = ControlMessage.RttNotMeasured) =>
        new(ControlType.Echo, id, enviadoEm, rtt);

    [Fact]
    public void Comeca_sem_medida_e_o_ping_leva_o_valor_reservado()
    {
        var rastreador = new RttTracker(Tps);

        Assert.Null(rastreador.LastRttMs);
        Assert.Null(rastreador.AverageRttMs);
        Assert.Equal(ControlMessage.RttNotMeasured, rastreador.LastRttMicros);
    }

    [Fact]
    public void Eco_normal_mede_o_RTT_com_o_relogio_do_proprio_emissor()
    {
        var rastreador = new RttTracker(Tps);
        var id = rastreador.OnPingSent();

        Assert.True(rastreador.OnEcho(Eco(id, 1000), 1040));

        Assert.Equal(40, rastreador.LastRttMs);
        Assert.Equal(40_000u, rastreador.LastRttMicros);
        Assert.Equal(1, rastreador.EchoesReceived);
    }

    [Fact]
    public void RTT_negativo_e_acima_de_10_s_sao_descartados_e_contados_e_10_s_exatos_passa()
    {
        var rastreador = new RttTracker(Tps);

        var a = rastreador.OnPingSent();
        Assert.False(rastreador.OnEcho(Eco(a, 100), 50)); // eco "antes" do envio
        var b = rastreador.OnPingSent();
        Assert.False(rastreador.OnEcho(Eco(b, 0), 10_001));
        var c = rastreador.OnPingSent();
        Assert.False(rastreador.OnEcho(Eco(c, long.MinValue), 5)); // diferença estoura o long
        var d = rastreador.OnPingSent();
        Assert.False(rastreador.OnEcho(Eco(d, long.MaxValue), 5));
        var e = rastreador.OnPingSent();
        Assert.True(rastreador.OnEcho(Eco(e, 0), 10_000));

        Assert.Equal(4, rastreador.Discarded);
        Assert.Equal(1, rastreador.EchoesReceived);
        Assert.Equal(10_000, rastreador.LastRttMs);
    }

    [Fact]
    public void Media_movel_pesa_um_oitavo_da_amostra_nova()
    {
        var rastreador = new RttTracker(Tps);
        var a = rastreador.OnPingSent();
        rastreador.OnEcho(Eco(a, 0), 40);
        var b = rastreador.OnPingSent();
        rastreador.OnEcho(Eco(b, 1000), 1080);

        Assert.Equal(80, rastreador.LastRttMs);
        Assert.Equal(45, rastreador.AverageRttMs); // 40 + (80 - 40) / 8
    }

    [Fact]
    public void Cinco_pings_sem_eco_voltam_a_nao_medido_e_um_eco_novo_volta_a_medir()
    {
        var rastreador = new RttTracker(Tps);
        var id = rastreador.OnPingSent();
        rastreador.OnEcho(Eco(id, 0), 30);

        for (var i = 0; i < RttTracker.MissedPingsBeforeReset - 1; i++) rastreador.OnPingSent();
        Assert.NotNull(rastreador.LastRttMs); // 4 sem eco ainda segura o último valor
        rastreador.OnPingSent();

        Assert.Null(rastreador.LastRttMs);
        Assert.Null(rastreador.AverageRttMs);
        Assert.Equal(ControlMessage.RttNotMeasured, rastreador.LastRttMicros);

        var novo = rastreador.OnPingSent();
        Assert.True(rastreador.OnEcho(Eco(novo, 100_000), 100_020));
        Assert.Equal(20, rastreador.LastRttMs);
        Assert.Equal(20, rastreador.AverageRttMs); // a média recomeça, sem herdar a antiga
    }

    [Fact]
    public void Eco_duplicado_ou_fora_de_ordem_ou_de_ping_que_nao_existe_e_descartado_sem_corromper()
    {
        var rastreador = new RttTracker(Tps);
        var a = rastreador.OnPingSent();
        var b = rastreador.OnPingSent();

        Assert.True(rastreador.OnEcho(Eco(b, 0), 50)); // b chega antes de a
        Assert.False(rastreador.OnEcho(Eco(b, 0), 60)); // duplicado
        Assert.False(rastreador.OnEcho(Eco(a, 0), 70)); // a, mais velho que o último aceito
        Assert.False(rastreador.OnEcho(Eco(b + 5, 0), 80)); // id que nunca foi enviado
        Assert.False(rastreador.OnEcho(new ControlMessage(ControlType.Ping, b, 0, 0), 90)); // ping no lugar de eco

        Assert.Equal(50, rastreador.LastRttMs);
        Assert.Equal(1, rastreador.EchoesReceived);
        Assert.Equal(4, rastreador.Discarded);
    }

    [Fact]
    public void Id_que_da_a_volta_continua_valido()
    {
        var rastreador = new RttTracker(Tps, firstId: uint.MaxValue - 1);
        var a = rastreador.OnPingSent();
        var b = rastreador.OnPingSent();
        var c = rastreador.OnPingSent();

        Assert.Equal(uint.MaxValue, a);
        Assert.Equal(0u, b);
        Assert.Equal(1u, c);
        Assert.True(rastreador.OnEcho(Eco(a, 0), 10));
        Assert.True(rastreador.OnEcho(Eco(c, 0), 20));
        Assert.False(rastreador.OnEcho(Eco(b, 0), 30));
    }

    [Fact]
    public void Ping_e_eco_nao_alocam()
    {
        var rastreador = new RttTracker(Tps);
        for (var i = 0; i < 100; i++) rastreador.OnEcho(Eco(rastreador.OnPingSent(), i), i + 10);

        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10_000; i++) rastreador.OnEcho(Eco(rastreador.OnPingSent(), i), i + 10);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - antes);
    }
}
