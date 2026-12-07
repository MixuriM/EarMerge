using EarMerge.Core;

namespace EarMerge.Tests;

/// <summary>Relógio virtual: 1000 ticks por segundo, então 1 tick = 1 ms. Idle em 2000 ticks, Disconnected em 10000.</summary>
public class SenderStateMachineTests
{
    private readonly SenderStateMachine _machine = new(1000);

    [Fact]
    public void Comeca_desconectado_e_o_primeiro_pacote_leva_a_Connecting()
    {
        Assert.Equal(SenderState.Disconnected, _machine.State);

        _machine.OnPacket(0);

        Assert.Equal(SenderState.Connecting, _machine.State);
    }

    [Fact]
    public void Fim_do_pre_enchimento_leva_Connecting_a_Active_e_nao_mexe_nos_outros_estados()
    {
        _machine.OnPlaybackStarted();
        Assert.Equal(SenderState.Disconnected, _machine.State);

        _machine.OnPacket(0);
        _machine.OnPlaybackStarted();
        Assert.Equal(SenderState.Active, _machine.State);

        _machine.OnPlaybackStarted();
        Assert.Equal(SenderState.Active, _machine.State);
    }

    [Fact]
    public void Idle_comeca_exatamente_em_2_segundos_sem_pacote()
    {
        _machine.OnPacket(5000);
        _machine.OnPlaybackStarted();

        Assert.Equal(SenderState.Active, _machine.Update(5000 + 1999));
        Assert.Equal(SenderState.Idle, _machine.Update(5000 + 2000));
    }

    [Fact]
    public void Disconnected_comeca_exatamente_em_10_segundos_sem_pacote()
    {
        _machine.OnPacket(0);
        _machine.OnPlaybackStarted();

        Assert.Equal(SenderState.Idle, _machine.Update(9999));
        Assert.Equal(SenderState.Disconnected, _machine.Update(10_000));
    }

    [Fact]
    public void Pacote_depois_de_Idle_volta_por_Connecting_e_refaz_o_pre_enchimento()
    {
        _machine.OnPacket(0);
        _machine.OnPlaybackStarted();
        _machine.Update(2500);
        Assert.Equal(SenderState.Idle, _machine.State);

        _machine.OnPacket(2500);

        Assert.Equal(SenderState.Connecting, _machine.State);
        _machine.OnPlaybackStarted();
        Assert.Equal(SenderState.Active, _machine.State);
    }

    [Fact]
    public void Pacote_que_chega_depois_do_limiar_conta_como_volta_de_Idle_mesmo_sem_Update_antes()
    {
        _machine.OnPacket(0);
        _machine.OnPlaybackStarted();

        _machine.OnPacket(2000); // 2000 ticks sem pacote: o emissor tinha ficado ocioso

        Assert.Equal(SenderState.Connecting, _machine.State);
    }

    [Fact]
    public void Pacote_um_tick_antes_do_limiar_mantem_Active()
    {
        _machine.OnPacket(0);
        _machine.OnPlaybackStarted();

        _machine.OnPacket(1999);

        Assert.Equal(SenderState.Active, _machine.State);
    }

    [Fact]
    public void Pacote_depois_de_Disconnected_volta_por_Connecting()
    {
        _machine.OnPacket(0);
        _machine.OnPlaybackStarted();
        _machine.Update(20_000);
        Assert.Equal(SenderState.Disconnected, _machine.State);

        _machine.OnPacket(20_000);

        Assert.Equal(SenderState.Connecting, _machine.State);
    }

    [Fact]
    public void Connecting_sem_pacotes_tambem_fica_ocioso()
    {
        _machine.OnPacket(0);

        Assert.Equal(SenderState.Connecting, _machine.Update(1999));
        Assert.Equal(SenderState.Idle, _machine.Update(2000));
    }

    [Fact]
    public void Relogio_que_anda_para_tras_nao_muda_o_estado()
    {
        _machine.OnPacket(5000);
        _machine.OnPlaybackStarted();

        Assert.Equal(SenderState.Active, _machine.Update(100));
    }

    [Fact]
    public void Recomecar_leva_de_volta_a_Connecting()
    {
        _machine.OnPacket(0);
        _machine.OnPlaybackStarted();

        _machine.Restart();

        Assert.Equal(SenderState.Connecting, _machine.State);
    }

    [Fact]
    public void Os_limiares_seguem_a_frequencia_do_relogio()
    {
        var m = new SenderStateMachine(10_000_000); // Stopwatch.Frequency típico
        m.OnPacket(0);
        m.OnPlaybackStarted();

        Assert.Equal(SenderState.Active, m.Update(20_000_000 - 1));
        Assert.Equal(SenderState.Idle, m.Update(20_000_000));
        Assert.Equal(SenderState.Idle, m.Update(100_000_000 - 1));
        Assert.Equal(SenderState.Disconnected, m.Update(100_000_000));
    }
}
