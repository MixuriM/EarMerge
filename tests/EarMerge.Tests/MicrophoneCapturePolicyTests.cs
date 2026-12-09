using EarMerge.Core;

namespace EarMerge.Tests;

// Etapa 4, parte 2 (D3, D4): quando abrir, fechar e reabrir a captura do microfone. Lógica pura, tempo virtual de 1000 ticks por segundo (1 tick = 1 ms).
public class MicrophoneCapturePolicyTests
{
    private const long Tps = 1000;

    private static MicrophoneCapturePolicy Nova() => new(Tps);

    private static MicrophoneDecision Aberto(MicrophoneCapturePolicy p, bool quer, long agora) => p.Decide(quer, true, agora);

    private static MicrophoneDecision Fechado(MicrophoneCapturePolicy p, bool quer, long agora) => p.Decide(quer, false, agora);

    // ---- D3: só abre com chave ligada ----

    [Fact]
    public void Sem_chave_e_fechado_nao_faz_nada_e_nao_marca_prazo()
    {
        var d = Fechado(Nova(), false, 0);

        Assert.Equal(MicrophoneAction.None, d.Action);
        Assert.Equal(Timeout.Infinite, d.WaitMs);
    }

    [Fact]
    public void Com_chave_e_fechado_abre()
    {
        Assert.Equal(MicrophoneAction.Open, Fechado(Nova(), true, 0).Action);
    }

    [Fact]
    public void Com_chave_e_aberto_nao_faz_nada()
    {
        Assert.Equal(MicrophoneAction.None, Aberto(Nova(), true, 0).Action);
    }

    [Fact]
    public void Sem_chave_e_aberto_fecha_na_hora()
    {
        Assert.Equal(MicrophoneAction.Close, Aberto(Nova(), false, 0).Action);
    }

    [Fact]
    public void Liga_e_desliga_rapido_fecha_sem_esperar_e_reabre_sem_esperar()
    {
        var p = Nova();
        Assert.Equal(MicrophoneAction.Open, Fechado(p, true, 0).Action);
        p.Opened(1);

        Assert.Equal(MicrophoneAction.Close, Aberto(p, false, 5).Action); // o indicador do Windows apaga já
        Assert.Equal(MicrophoneAction.Open, Fechado(p, true, 10).Action); // abertura que deu certo não impõe espera
    }

    // ---- D4: falha de abertura não vira laço quente ----

    [Fact]
    public void Falha_de_abertura_nao_tenta_de_novo_por_conta_propria_nem_marca_prazo()
    {
        var p = Nova();
        Assert.Equal(MicrophoneAction.Open, Fechado(p, true, 0).Action);
        p.Failed(0);

        foreach (var t in new long[] { 10, 600, 10_000, 3_600_000 })
        {
            var d = Fechado(p, true, t);
            Assert.Equal(MicrophoneAction.None, d.Action);
            Assert.Equal(Timeout.Infinite, d.WaitMs); // nenhum temporizador: só o Windows ou a chave reabrem
        }
    }

    [Fact]
    public void Aviso_do_Windows_reabre_respeitando_o_intervalo_minimo()
    {
        var p = Nova();
        p.Failed(0);
        p.Signal();

        var cedo = Fechado(p, true, 100);
        Assert.Equal(MicrophoneAction.None, cedo.Action);
        Assert.Equal(MicrophoneCapturePolicy.MinRetryMs - 100, cedo.WaitMs);

        Assert.Equal(MicrophoneAction.Open, Fechado(p, true, MicrophoneCapturePolicy.MinRetryMs).Action);
    }

    [Fact]
    public void Falha_repetida_exige_um_aviso_novo_a_cada_tentativa_e_a_conta_zera_ao_abrir()
    {
        var p = Nova();
        for (var i = 1; i <= 3; i++)
        {
            var t = i * 1000L;
            p.Signal();
            Assert.Equal(MicrophoneAction.Open, Fechado(p, true, t).Action);
            p.Failed(t);
            Assert.Equal(i, p.Failures);
            Assert.Equal(MicrophoneAction.None, Fechado(p, true, t + 5000).Action); // sem aviso novo, nada
        }

        p.Signal();
        Assert.Equal(MicrophoneAction.Open, Fechado(p, true, 10_000).Action);
        p.Opened(10_000);
        Assert.Equal(0, p.Failures);
    }

    [Fact]
    public void Aviso_em_rajada_logo_depois_da_falha_nao_gera_tentativas_antes_do_intervalo()
    {
        var p = Nova();
        p.Failed(1000);
        var tentativas = 0;
        for (long t = 1000; t < 1000 + MicrophoneCapturePolicy.MinRetryMs; t += 10)
        {
            p.Signal();
            if (Fechado(p, true, t).Action == MicrophoneAction.Open) tentativas++;
        }

        Assert.Equal(0, tentativas);
        p.Signal();
        Assert.Equal(MicrophoneAction.Open, Fechado(p, true, 1000 + MicrophoneCapturePolicy.MinRetryMs).Action);
    }

    [Fact]
    public void Desligar_e_ligar_a_chave_conta_como_nova_tentativa_sem_aviso_do_Windows()
    {
        var p = Nova();
        p.Failed(0);

        Assert.Equal(MicrophoneAction.None, Fechado(p, false, 100).Action); // chave desligada: nada, mas libera a nova tentativa
        var cedo = Fechado(p, true, 200);
        Assert.Equal(MicrophoneAction.None, cedo.Action); // o intervalo mínimo da falha ainda vale
        Assert.Equal(MicrophoneCapturePolicy.MinRetryMs - 200, cedo.WaitMs);
        Assert.Equal(MicrophoneAction.Open, Fechado(p, true, 600).Action);
    }

    // ---- D4: a captura para sozinha (microfone removido, trocado, negado) ----

    [Fact]
    public void Parou_depois_de_rodar_estavel_reabre_depois_do_intervalo_sem_precisar_de_aviso()
    {
        var p = Nova();
        p.Opened(0);
        p.Stopped(10_000);

        var cedo = Fechado(p, true, 10_000);
        Assert.Equal(MicrophoneAction.None, cedo.Action);
        Assert.Equal(MicrophoneCapturePolicy.MinRetryMs, cedo.WaitMs);
        Assert.Equal(MicrophoneAction.Open, Fechado(p, true, 10_000 + MicrophoneCapturePolicy.MinRetryMs).Action);
    }

    [Fact]
    public void Parou_logo_depois_de_abrir_conta_como_falha_e_espera_o_aviso()
    {
        var p = Nova();
        p.Opened(0);
        p.Stopped(MicrophoneCapturePolicy.StableMs - 1);

        Assert.Equal(1, p.Failures);
        Assert.Equal(MicrophoneAction.None, Fechado(p, true, 60_000).Action);
        p.Signal();
        Assert.Equal(MicrophoneAction.Open, Fechado(p, true, 60_000).Action);
    }

    [Fact]
    public void Abrir_e_parar_em_laco_nao_passa_de_uma_abertura_por_aviso()
    {
        var p = Nova();
        var aberturas = 0;
        long t = 0;
        for (var i = 0; i < 50; i++)
        {
            t += MicrophoneCapturePolicy.MinRetryMs;
            if (Fechado(p, true, t).Action != MicrophoneAction.Open) continue;
            aberturas++;
            p.Opened(t);
            p.Stopped(t + 1); // morre na hora, toda vez
        }

        Assert.Equal(1, aberturas); // sem aviso do Windows a primeira queda já bloqueia
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Aviso_fora_de_ordem_em_relacao_a_parada_leva_ao_mesmo_resultado(bool avisoAntes)
    {
        var p = Nova();
        p.Opened(0);
        if (avisoAntes) p.Signal();
        p.Stopped(10_000);
        if (!avisoAntes) p.Signal();

        Assert.Equal(MicrophoneAction.None, Fechado(p, true, 10_100).Action);
        Assert.Equal(MicrophoneAction.Open, Fechado(p, true, 10_000 + MicrophoneCapturePolicy.MinRetryMs).Action);
    }

    [Fact]
    public void Aviso_com_a_captura_aberta_e_chave_ligada_nao_reabre()
    {
        var p = Nova();
        p.Opened(0);
        p.Signal();

        Assert.Equal(MicrophoneAction.None, Aberto(p, true, 5000).Action);
    }

    // ---- Expiração da última chave (registro real) ----

    [Fact]
    public void Expirar_a_ultima_chave_ligada_manda_fechar_e_a_chave_nova_volta_desligada()
    {
        var registro = new SenderRegistry(30, Tps);
        var a = new SenderKey(1, 1);
        var payload = JitterTestSupport.Constant(1000);
        registro.Push(a, JitterTestSupport.Header(0, 0, payload.Length), payload, 0);
        registro.SetMicrophone(a, true);
        var p = Nova();

        Assert.Equal(MicrophoneAction.Open, Fechado(p, registro.AnyMicrophoneEnabled, 0).Action);
        p.Opened(0);

        registro.Sweep(10 * Tps);

        Assert.Equal(MicrophoneAction.Close, Aberto(p, registro.AnyMicrophoneEnabled, 10 * Tps).Action);
        registro.Push(a, JitterTestSupport.Header(0, 0, payload.Length), payload, 10 * Tps + 1);
        Assert.Equal(MicrophoneAction.None, Fechado(p, registro.AnyMicrophoneEnabled, 10 * Tps + 2).Action); // a entrada nova nasce com a chave desligada
    }
}
