using EarMerge.Core;

namespace EarMerge.Tests;

public class SenderConnectionTests
{
    [Fact]
    public void Antes_de_qualquer_ping_esta_tentando() =>
        Assert.Equal(ConnectionState.Connecting, SenderConnection.Evaluate(0, 0, null));

    [Fact]
    public void Primeiro_ping_sem_eco_ainda_esta_tentando() =>
        Assert.Equal(ConnectionState.Connecting, SenderConnection.Evaluate(1, 0, null));

    [Fact]
    public void Eco_normal_esta_conectado() =>
        Assert.Equal(ConnectionState.Connected, SenderConnection.Evaluate(3, 3, 6.0, 0.4));

    [Fact]
    public void Quatro_pings_sem_eco_desde_o_inicio_ainda_esta_tentando() =>
        Assert.Equal(ConnectionState.Connecting, SenderConnection.Evaluate(4, 0, null));

    [Fact]
    public void Cinco_pings_sem_eco_desde_o_inicio_e_sem_resposta() =>
        Assert.Equal(ConnectionState.NoResponse, SenderConnection.Evaluate(RttTracker.MissedPingsBeforeReset, 0, null));

    [Fact]
    public void Eco_que_para_de_voltar_continua_conectado_ate_o_rastreador_zerar_o_rtt()
    {
        // 4 pings sem eco depois de um eco: o RttTracker ainda tem o RTT.
        Assert.Equal(ConnectionState.Connected, SenderConnection.Evaluate(14, 10, 6.0, 4.0));
        // 5 pings sem eco: o rastreador zerou o RTT.
        Assert.Equal(ConnectionState.NoResponse, SenderConnection.Evaluate(15, 10, null, 5.0));
    }

    [Fact]
    public void Eco_que_volta_depois_de_sem_resposta_conecta_de_novo()
    {
        Assert.Equal(ConnectionState.NoResponse, SenderConnection.Evaluate(20, 10, null, 10.0));
        Assert.Equal(ConnectionState.Connected, SenderConnection.Evaluate(21, 11, 8.5, 0.1));
    }

    [Fact]
    public void Relogio_sem_eco_com_o_rtt_ainda_medido_e_sem_resposta()
    {
        Assert.Equal(ConnectionState.Connected, SenderConnection.Evaluate(14, 10, 6.0, SenderConnection.MaxSecondsWithoutEcho - 0.1));
        Assert.Equal(ConnectionState.NoResponse, SenderConnection.Evaluate(14, 10, 6.0, SenderConnection.MaxSecondsWithoutEcho));
    }

    [Fact]
    public void Sem_o_tempo_desde_o_eco_vale_so_o_rtt() =>
        Assert.Equal(ConnectionState.Connected, SenderConnection.Evaluate(14, 10, 6.0));

    [Fact]
    public void Segue_o_rastreador_de_verdade()
    {
        var tracker = new RttTracker(1000);
        Assert.Equal(ConnectionState.Connecting, Of(tracker));
        for (var i = 0; i < RttTracker.MissedPingsBeforeReset; i++) tracker.OnPingSent();
        Assert.Equal(ConnectionState.NoResponse, Of(tracker));

        var id = tracker.OnPingSent();
        Assert.True(tracker.OnEcho(new ControlMessage(ControlType.Echo, id, 100, ControlMessage.RttNotMeasured), 106));
        Assert.Equal(ConnectionState.Connected, Of(tracker));
        for (var i = 0; i < RttTracker.MissedPingsBeforeReset; i++) tracker.OnPingSent();
        Assert.Equal(ConnectionState.NoResponse, Of(tracker));
    }

    private static ConnectionState Of(RttTracker tracker) => SenderConnection.Evaluate(tracker.PingsSent, tracker.EchoesReceived, tracker.LastRttMs);
}
