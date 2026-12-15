using System.Net;
using EarMerge.App.Services;
using EarMerge.Core;

namespace EarMerge.Tests;

// D2 da parte 3a: o mudo da saída volta em TODO caminho (parar, descartar, falha no meio de iniciar, captura que cai, saída de emergência, abertura seguinte). Tudo com falsos.
public class SenderSessionTests
{
    private static async Task<SenderRig> Running()
    {
        var rig = new SenderRig();
        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());
        return rig;
    }

    [Fact]
    public async Task Iniciar_abre_a_captura_antes_de_silenciar_e_ao_fim_esta_rodando()
    {
        using var rig = await Running();

        Assert.Equal(SenderSessionState.Running, rig.Session.State);
        Assert.True(rig.Session.MuteEngaged);
        Assert.True(rig.Devices.Muted["fone"]);
        Assert.True(rig.Store.Disk.ContainsKey("fone")); // a pendência foi gravada antes de silenciar (e fica até restaurar)
        Assert.True(rig.Log.IndexOf("captura iniciada") < rig.Log.IndexOf("mudo fone=True"), "silenciou antes de a captura iniciar");
        Assert.Single(rig.Watchers);
    }

    [Fact]
    public async Task Inicio_e_fim_do_envio_vao_para_o_log_em_arquivo_sem_entrar_na_lista_da_tela()
    {
        var rig = new SenderRig();
        var linhas = new List<string>();
        rig.Session.LogLine += linhas.Add;
        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());

        rig.Session.Stop();

        Assert.Equal(["envio iniciado", "envio parado"], linhas.Where(l => l.StartsWith("envio ")));
        Assert.All(rig.Session.Log, l => Assert.DoesNotContain("envio iniciado", l));
        rig.Dispose();
    }

    [Fact]
    public async Task Parar_devolve_o_mudo_descarta_tudo_e_apaga_a_pendencia()
    {
        using var rig = await Running();

        rig.Session.Stop();

        Assert.Equal(SenderSessionState.Stopped, rig.Session.State);
        Assert.False(rig.Devices.Muted["fone"]);
        Assert.Empty(rig.Store.Disk);
        Assert.True(rig.Captures[0].Disposed);
        Assert.True(rig.Watchers[0].Disposed);
        Assert.Equal(0, rig.Session.UnrestoredMutes);
    }

    [Fact]
    public async Task O_mudo_volta_antes_de_qualquer_descarte()
    {
        using var rig = await Running();

        rig.Session.Stop();

        var unmute = rig.Log.IndexOf("mudo fone=False");
        Assert.True(unmute >= 0 && unmute < rig.Log.IndexOf("captura descartada") && unmute < rig.Log.IndexOf("observador descartado"));
    }

    [Fact]
    public async Task Parar_duas_vezes_nao_lanca_e_nao_mexe_no_mudo_de_novo()
    {
        using var rig = await Running();
        rig.Session.Stop();
        var events = rig.Log.Count;

        rig.Session.Stop();

        Assert.Equal(events, rig.Log.Count);
        Assert.Equal(SenderSessionState.Stopped, rig.Session.State);
        Assert.False(rig.Devices.Muted["fone"]);
    }

    [Fact]
    public async Task Dispose_devolve_o_mudo_e_pode_ser_chamado_duas_vezes()
    {
        var rig = await Running();

        rig.Session.Dispose();
        rig.Session.Dispose();

        Assert.False(rig.Devices.Muted["fone"]);
        Assert.Empty(rig.Store.Disk);
        Assert.True(rig.Captures[0].Disposed);
    }

    [Fact]
    public async Task Pode_iniciar_de_novo_depois_de_parar_com_tudo_novo()
    {
        using var rig = await Running();
        rig.Session.Stop();

        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());

        Assert.Equal(SenderSessionState.Running, rig.Session.State);
        Assert.Equal(2, rig.Captures.Count);
        Assert.True(rig.Devices.Muted["fone"]);
        rig.Session.Stop();
        Assert.False(rig.Devices.Muted["fone"]);
    }

    [Fact]
    public async Task Falha_ao_criar_a_captura_nao_silencia_nada_e_vira_erro_com_motivo()
    {
        using var rig = new SenderRig { FailCreateCapture = true };

        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());

        Assert.Equal(SenderSessionState.Error, rig.Session.State);
        Assert.Equal(SenderError.CaptureOpenFailed, rig.Session.Error);
        Assert.Contains("captura não abriu", rig.Session.ErrorDetail);
        Assert.False(rig.Devices.Muted["fone"]);
        Assert.DoesNotContain("mudo fone=True", rig.Log);
    }

    [Fact]
    public async Task Falha_ao_iniciar_a_captura_descarta_o_que_abriu_e_nao_silencia()
    {
        using var rig = new SenderRig { FailCaptureStart = true };

        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());

        Assert.Equal(SenderError.CaptureOpenFailed, rig.Session.Error);
        Assert.True(rig.Captures[0].Disposed);
        Assert.False(rig.Devices.Muted["fone"]);
        Assert.DoesNotContain("mudo fone=True", rig.Log);
    }

    [Fact]
    public async Task Falha_no_meio_de_iniciar_depois_de_silenciar_restaura_o_mudo()
    {
        using var rig = new SenderRig { FailWatch = true };

        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());

        Assert.Equal(SenderSessionState.Error, rig.Session.State);
        Assert.Equal(SenderError.Other, rig.Session.Error);
        Assert.Contains("mudo fone=True", rig.Log); // chegou a silenciar...
        Assert.False(rig.Devices.Muted["fone"]);    // ...e devolveu
        Assert.Empty(rig.Store.Disk);
        Assert.True(rig.Captures[0].Disposed);
    }

    [Fact]
    public async Task Soquete_que_nao_abre_vira_erro_de_soquete_sem_tocar_no_mudo()
    {
        using var rig = new SenderRig();

        await rig.Session.StartAsync(IPAddress.IPv6Loopback, SenderRig.FreePort()); // o UdpAudioSender só aceita IPv4

        Assert.Equal(SenderError.SocketFailed, rig.Session.Error);
        Assert.Empty(rig.Captures);
        Assert.False(rig.Devices.Muted["fone"]);
    }

    [Fact]
    public async Task Pendencia_de_uma_queda_anterior_e_restaurada_na_abertura()
    {
        var rig = new SenderRig();
        rig.Devices.Muted["fone"] = true;      // o app anterior morreu com o fone mudo
        rig.Store.Disk = new() { ["fone"] = false };

        var left = rig.Session.RestorePendingOnStartup();

        Assert.Equal(0, left);
        Assert.False(rig.Devices.Muted["fone"]);
        Assert.Empty(rig.Store.Disk);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Pendencia_de_uma_queda_anterior_e_restaurada_ao_iniciar_antes_de_silenciar()
    {
        using var rig = new SenderRig();
        rig.Devices.Muted["fone"] = true;
        rig.Store.Disk = new() { ["fone"] = false };

        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());

        var unmute = rig.Log.IndexOf("mudo fone=False");
        var mute = rig.Log.IndexOf("mudo fone=True");
        Assert.True(unmute >= 0 && unmute < mute);
        Assert.True(rig.Devices.Muted["fone"]); // e silenciou de novo, agora com a pendência nova
    }

    [Fact]
    public async Task Restauracao_de_emergencia_com_o_envio_rodando_devolve_o_mudo()
    {
        using var rig = await Running();

        var left = rig.Session.EmergencyRestore();

        Assert.Equal(0, left);
        Assert.False(rig.Devices.Muted["fone"]);
        Assert.Empty(rig.Store.Disk);
    }

    [Fact]
    public async Task Restauracao_de_emergencia_sem_sessao_le_o_arquivo_de_pendencias()
    {
        using var rig = new SenderRig();
        rig.Devices.Muted["fone"] = true;
        rig.Store.Disk = new() { ["fone"] = false };

        Assert.Equal(0, rig.Session.EmergencyRestore());

        Assert.False(rig.Devices.Muted["fone"]);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Dispositivo_ausente_fica_pendente_como_ausente_e_falha_comum_nao()
    {
        using var rig = await Running();
        rig.Devices.Absent = true;
        rig.Session.Stop();
        Assert.Equal(1, rig.Session.UnrestoredMutes);
        Assert.True(rig.Session.UnrestoredDevices.Single().Absent);

        rig.Devices.Absent = false;
        rig.Devices.FailUnmute = true;
        rig.Session.RetryPendingMutes();
        Assert.False(rig.Session.UnrestoredDevices.Single().Absent);
    }

    [Fact]
    public async Task Dispositivo_que_volta_recebe_o_mudo_de_volta_pelo_retry()
    {
        using var rig = await Running();
        rig.Devices.Absent = true;
        rig.Session.Stop();
        Assert.True(rig.Devices.Muted["fone"]);

        rig.Devices.Absent = false; // o fone reconectou
        Assert.Equal(0, rig.Session.RetryPendingMutes());

        Assert.False(rig.Devices.Muted["fone"]);
        Assert.Empty(rig.Store.Disk);
        Assert.Empty(rig.Session.UnrestoredDevices);
    }

    [Fact]
    public async Task Esquecer_a_pendencia_apaga_o_arquivo_sem_tocar_no_mudo()
    {
        using var rig = await Running();
        rig.Devices.Absent = true;
        rig.Session.Stop();
        rig.Log.Clear();

        Assert.Equal(0, rig.Session.ForgetPendingMutes());

        Assert.Empty(rig.Store.Disk);
        Assert.Equal(0, rig.Session.UnrestoredMutes);
        Assert.True(rig.Devices.Muted["fone"]); // continua como estava
        Assert.DoesNotContain(rig.Log, l => l.StartsWith("mudo ")); // nenhum SetMute
    }

    [Fact]
    public async Task Esquecer_a_pendencia_com_envio_rodando_nao_apaga_nada()
    {
        using var rig = await Running();

        rig.Session.ForgetPendingMutes();

        Assert.True(rig.Store.Disk.ContainsKey("fone")); // é a entrada do dispositivo silenciado agora
    }

    [Fact]
    public async Task Restauracao_que_falha_conta_a_pendencia_e_nao_lanca()
    {
        using var rig = await Running();
        rig.Devices.FailUnmute = true;

        rig.Session.Stop();

        Assert.Equal(1, rig.Session.UnrestoredMutes);
        Assert.True(rig.Store.Disk.ContainsKey("fone")); // a pendência fica para a próxima abertura
        Assert.Contains(rig.Session.Log, l => l.Contains("pendência"));
    }

    [Fact]
    public async Task Captura_que_cai_sozinha_e_percebida_no_Poll_e_devolve_o_mudo()
    {
        using var rig = await Running();

        rig.Captures[0].Fail(new InvalidOperationException("fone desconectado (falso)"));
        Assert.Equal(SenderSessionState.Running, rig.Session.State); // a thread de captura só sinaliza
        rig.Session.Poll();

        Assert.Equal(SenderSessionState.Error, rig.Session.State);
        Assert.Equal(SenderError.CaptureStopped, rig.Session.Error);
        Assert.Contains("fone desconectado", rig.Session.ErrorDetail);
        Assert.False(rig.Devices.Muted["fone"]);
        Assert.True(rig.Captures[0].Disposed);
    }

    [Fact]
    public async Task Captura_que_cai_pede_o_Poll_na_interface_para_o_mudo_voltar_com_a_tela_fora_de_vista()
    {
        using var rig = await Running();

        rig.Captures[0].Fail(new InvalidOperationException("fone saiu (falso)"));
        var pedido = Assert.Single(rig.Posted); // sem a página Enviar visível ninguém mais chamaria o Poll
        pedido();

        Assert.Equal(SenderSessionState.Error, rig.Session.State);
        Assert.False(rig.Devices.Muted["fone"]);
        Assert.Contains(rig.Session.Log, l => l.Contains("CaptureStopped"));
    }

    [Fact]
    public async Task Parar_a_pedido_nao_parece_captura_que_caiu()
    {
        using var rig = await Running();

        rig.Session.Stop();
        rig.Captures[0].Fail(null); // o evento chega atrasado, depois de tirado o tratador: nada acontece
        rig.Session.Poll();

        Assert.Equal(SenderSessionState.Stopped, rig.Session.State);
    }

    [Fact]
    public async Task Parar_enquanto_a_captura_abre_descarta_sem_silenciar()
    {
        using var rig = new SenderRig { CaptureGate = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var start = rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());
        Assert.Equal(SenderSessionState.Starting, rig.Session.State);

        rig.Session.Stop();
        rig.CaptureGate.SetResult();
        await start;

        Assert.Equal(SenderSessionState.Stopped, rig.Session.State);
        Assert.True(rig.Captures[0].Disposed);
        Assert.False(rig.Devices.Muted["fone"]);
        Assert.DoesNotContain("mudo fone=True", rig.Log);
    }

    [Fact]
    public async Task Troca_da_saida_padrao_silencia_a_nova_e_devolve_a_antiga()
    {
        using var rig = await Running();
        rig.Devices.Muted["alto-falante"] = false;
        rig.Devices.Default = "alto-falante";

        rig.Watchers[0].Fire();

        Assert.True(rig.Devices.Muted["alto-falante"]);
        Assert.False(rig.Devices.Muted["fone"]);
        rig.Session.Stop();
        Assert.False(rig.Devices.Muted["alto-falante"]);
    }

    [Fact]
    public async Task Retorno_do_microfone_liga_e_desliga_e_fecha_antes_da_captura()
    {
        using var rig = await Running();

        Assert.True(rig.Session.StartMicrophone());
        Assert.True(rig.Session.StartMicrophone()); // idempotente: não abre outro
        Assert.Single(rig.Playbacks);
        rig.Session.StopMicrophone();
        Assert.True(rig.Playbacks[0].Disposed);

        Assert.True(rig.Session.StartMicrophone());
        rig.Session.Stop();
        Assert.True(rig.Playbacks[1].Disposed);
        Assert.True(rig.Log.IndexOf("retorno descartado", rig.Log.LastIndexOf("retorno iniciado")) < rig.Log.LastIndexOf("captura descartada"));
    }

    [Fact]
    public async Task Retorno_do_microfone_que_falha_ao_iniciar_guarda_o_motivo_e_nao_derruba_o_envio()
    {
        using var rig = await Running();
        rig.FailPlaybackStart = true;

        Assert.False(rig.Session.StartMicrophone());

        Assert.Contains("retorno não iniciou", rig.Session.MicrophoneError);
        Assert.True(rig.Playbacks[0].Disposed);
        Assert.Null(rig.Session.Playback);
        Assert.Equal(SenderSessionState.Running, rig.Session.State);
    }

    [Fact]
    public async Task Retorno_do_microfone_sem_envio_rodando_nao_abre_nada()
    {
        using var rig = new SenderRig();

        Assert.False(rig.Session.StartMicrophone());
        Assert.Empty(rig.Playbacks);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Contadores_do_envio_ficam_depois_de_parar()
    {
        using var rig = await Running();
        var samples = new float[240 * 2 * 4];
        Array.Fill(samples, 0.25f);
        rig.Captures[0].Raise(samples);
        var sent = rig.Session.Sent;
        Assert.True(sent > 0);

        rig.Session.Stop();

        Assert.Equal(sent, rig.Session.Sent);
        Assert.Equal(0, rig.Session.SendErrors);
    }
}
