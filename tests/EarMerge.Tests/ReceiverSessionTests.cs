using System.Net;
using System.Net.Sockets;
using EarMerge.App.Services;
using EarMerge.Core;
using EarMerge.Network;

namespace EarMerge.Tests;

// Sessão do receptor (Etapa 6, parte 2a, D3 a D5). UDP real em 127.0.0.1, saída e microfone falsos.
public class ReceiverSessionTests
{
    private static void Esperar(Func<bool> condicao) =>
        Assert.True(SpinWait.SpinUntil(condicao, TimeSpan.FromSeconds(5)), "tempo esgotado esperando a sessão");

    private static bool PortaLivre(int porta)
    {
        try
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Bind(new IPEndPoint(IPAddress.Any, porta));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    [Fact]
    public void Nasce_parada_e_so_cria_o_que_precisa_ao_iniciar()
    {
        using var rig = new SessionRig();

        Assert.Equal(ReceiverState.Stopped, rig.Session.State);
        Assert.Null(rig.Session.Registry);
        Assert.Equal(0, rig.Session.Port);
        Assert.Empty(rig.Outputs);
    }

    [Fact]
    public void Iniciar_escuta_a_porta_das_configuracoes_e_inicia_saida_e_microfone()
    {
        using var rig = new SessionRig();

        rig.Session.Start();

        Assert.Equal(ReceiverState.Running, rig.Session.State);
        Assert.Equal(rig.Settings.Current.Port, rig.Session.Port);
        Assert.False(PortaLivre(rig.Session.Port));
        Assert.True(rig.Outputs.Single().Started);
        Assert.Single(rig.Microphones);
        Assert.NotNull(rig.Session.Registry);
        Assert.Equal(["saída padrão iniciada", "microfone padrão iniciado"], rig.Log);
    }

    [Fact]
    public void Linhas_de_registro_contam_iniciar_parar_e_erro_sem_ip()
    {
        using var ocupante = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        ocupante.Bind(new IPEndPoint(IPAddress.Any, 0));
        var ocupada = ((IPEndPoint)ocupante.LocalEndPoint!).Port;
        using var livre = new SessionRig();
        var linhas = new List<string>();
        livre.Session.LogLine += linhas.Add;

        livre.Session.Start();
        livre.Session.Stop();
        livre.Settings.Update(s => s with { Port = ocupada });
        livre.Session.Start();

        Assert.StartsWith("recepção iniciada na porta ", linhas[0]);
        Assert.Equal("recepção parada", linhas[1]);
        Assert.StartsWith("recepção com erro PortInUse: SocketException", linhas[2]);
        Assert.DoesNotContain(linhas, l => l.Contains("127.0.0.1") || l.Contains("192.168"));
    }

    [Fact]
    public void Contadores_so_existem_com_a_recepcao_rodando()
    {
        using var rig = new SessionRig();
        Assert.Empty(rig.Session.Counters());

        rig.Session.Start();
        var rodando = rig.Session.Counters();
        rig.Session.Stop();

        Assert.Equal(5, rodando.Count);
        Assert.Contains("Pacotes inválidos: 0", rodando);
        Assert.Empty(rig.Session.Counters());
    }

    [Fact]
    public void Iniciar_usa_o_atraso_dos_dispositivos_escolhidos()
    {
        using var rig = new SessionRig();
        rig.Settings.Update(s => s with { OutputDeviceId = "fone", MicrophoneId = "mic", ReceiverDelayMs = 40 });

        rig.Session.Start();

        Assert.Equal("fone", rig.Outputs.Single().Id);
        Assert.Equal("mic", rig.Microphones.Single().Id);
    }

    [Fact]
    public void Parar_libera_a_porta_e_descarta_microfone_antes_da_saida()
    {
        using var rig = new SessionRig();
        rig.Session.Start();
        var porta = rig.Session.Port;
        rig.Log.Clear();

        rig.Session.Stop();

        Assert.Equal(ReceiverState.Stopped, rig.Session.State);
        Assert.True(PortaLivre(porta));
        Assert.Null(rig.Session.Registry);
        Assert.Equal(["microfone padrão descartado", "saída padrão descartada"], rig.Log);
    }

    [Fact]
    public void Iniciar_e_parar_repetidos_nao_vazam_nem_lancam()
    {
        using var rig = new SessionRig();
        var porta = rig.Settings.Current.Port;

        for (var i = 0; i < 20; i++)
        {
            rig.Session.Start();
            Assert.Equal(ReceiverState.Running, rig.Session.State);
            rig.Session.Stop();
            Assert.True(PortaLivre(porta), $"a porta ficou presa na volta {i}");
        }

        Assert.Equal(20, rig.Outputs.Count);
        Assert.All(rig.Outputs, o => Assert.True(o.Disposed));
        Assert.All(rig.Microphones, m => Assert.True(m.Disposed));
    }

    [Fact]
    public void Iniciar_de_novo_cria_instancias_novas_e_registro_vazio()
    {
        using var rig = new SessionRig();
        rig.Session.Start();
        var primeiro = rig.Session.Registry;
        rig.Session.Stop();

        rig.Session.Start();

        Assert.NotSame(primeiro, rig.Session.Registry);
        Assert.Equal(2, rig.Outputs.Count);
    }

    [Fact]
    public void Iniciar_com_a_sessao_rodando_e_parar_parada_sao_idempotentes()
    {
        using var rig = new SessionRig();

        rig.Session.Stop();
        rig.Session.Start();
        rig.Session.Start();
        rig.Session.Stop();
        rig.Session.Stop();

        Assert.Single(rig.Outputs);
        Assert.Equal(ReceiverState.Stopped, rig.Session.State);
    }

    [Fact]
    public void Dispose_para_a_sessao_e_e_idempotente_e_depois_nao_inicia()
    {
        var rig = new SessionRig();
        rig.Session.Start();
        var porta = rig.Session.Port;

        rig.Session.Dispose();
        rig.Session.Dispose();

        Assert.True(PortaLivre(porta));
        Assert.Throws<ObjectDisposedException>(rig.Session.Start);
    }

    [Fact]
    public void Porta_em_uso_vira_erro_com_motivo_e_nao_lanca()
    {
        using var ocupante = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        ocupante.Bind(new IPEndPoint(IPAddress.Any, 0));
        var porta = ((IPEndPoint)ocupante.LocalEndPoint!).Port;
        using var rig = new SessionRig(porta);
        var avisos = 0;
        rig.Session.StateChanged += () => avisos++;

        rig.Session.Start();

        Assert.Equal(ReceiverState.Error, rig.Session.State);
        Assert.Equal(ReceiverError.PortInUse, rig.Session.Error);
        Assert.Contains("SocketException", rig.Session.ErrorDetail);
        Assert.Null(rig.Session.Registry);
        Assert.Equal(1, avisos);
        Assert.All(rig.Outputs, o => Assert.True(o.Disposed)); // o que foi criado antes da falha não fica vivo
    }

    [Fact]
    public void Depois_do_erro_liberar_a_porta_e_iniciar_de_novo_funciona_e_parar_limpa_o_erro()
    {
        var ocupante = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        ocupante.Bind(new IPEndPoint(IPAddress.Any, 0));
        var porta = ((IPEndPoint)ocupante.LocalEndPoint!).Port;
        using var rig = new SessionRig(porta);
        rig.Session.Start();
        Assert.Equal(ReceiverState.Error, rig.Session.State);

        ocupante.Dispose();
        rig.Session.Start();

        Assert.Equal(ReceiverState.Running, rig.Session.State);
        Assert.Equal(ReceiverError.None, rig.Session.Error);

        rig.Session.Stop();
        Assert.Equal(ReceiverState.Stopped, rig.Session.State);
    }

    [Fact]
    public void Parar_no_estado_de_erro_volta_a_parada_sem_erro()
    {
        using var ocupante = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        ocupante.Bind(new IPEndPoint(IPAddress.Any, 0));
        using var rig = new SessionRig(((IPEndPoint)ocupante.LocalEndPoint!).Port);
        rig.Session.Start();

        rig.Session.Stop();

        Assert.Equal(ReceiverState.Stopped, rig.Session.State);
        Assert.Equal(ReceiverError.None, rig.Session.Error);
    }

    [Fact]
    public void Falha_ao_criar_a_saida_vira_erro_Other_e_libera_a_porta()
    {
        var porta = SessionRig.FreePort();
        var store = new FakeStore();
        var settings = new SettingsService(store, AppSettings.Defaults with { Port = porta });
        using var session = new ReceiverSession(settings, (_, _, _) => throw new InvalidOperationException("sem saída"), (_, _, _) => throw new InvalidOperationException("não deveria chegar"));

        session.Start();

        Assert.Equal(ReceiverState.Error, session.State);
        Assert.Equal(ReceiverError.Other, session.Error);
        Assert.True(PortaLivre(porta));
    }

    [Fact]
    public void Trocar_a_saida_com_a_sessao_rodando_descarta_a_antiga_antes_de_criar_a_nova_e_mantem_o_registro()
    {
        using var rig = new SessionRig();
        rig.Session.Start();
        var registro = rig.Session.Registry;
        rig.Log.Clear();

        rig.Settings.Update(s => s with { OutputDeviceId = "fone" });

        Assert.Equal(["saída padrão descartada", "saída fone iniciada"], rig.Log);
        Assert.Same(registro, rig.Session.Registry);
        Assert.Same(rig.Outputs[1], rig.Session.Output);
        Assert.Single(rig.Microphones); // o microfone não foi mexido
    }

    [Fact]
    public void Trocar_o_microfone_com_a_sessao_rodando_troca_so_o_microfone()
    {
        using var rig = new SessionRig();
        rig.Session.Start();
        rig.Log.Clear();

        rig.Settings.Update(s => s with { MicrophoneId = "usb" });

        Assert.Equal(["microfone padrão descartado", "microfone usb iniciado"], rig.Log);
        Assert.Single(rig.Outputs);
    }

    [Fact]
    public void Mudar_porta_ou_atraso_com_a_sessao_rodando_nao_reinicia()
    {
        using var rig = new SessionRig();
        rig.Session.Start();
        rig.Log.Clear();

        rig.Settings.Update(s => s with { Port = 50000, ReceiverDelayMs = 35 });

        Assert.Empty(rig.Log);
        Assert.Equal(ReceiverState.Running, rig.Session.State);
    }

    [Fact]
    public void Trocar_dispositivo_com_a_sessao_parada_nao_cria_nada()
    {
        using var rig = new SessionRig();

        rig.Settings.Update(s => s with { OutputDeviceId = "fone" });

        Assert.Empty(rig.Outputs);
    }

    [Fact]
    public void Mudo_do_microfone_vale_para_a_sessao_atual_e_para_a_proxima()
    {
        using var rig = new SessionRig();
        rig.Session.Start();

        rig.Session.MicrophoneMuted = true;
        Assert.True(rig.Session.MicrophoneReturn!.Muted);

        rig.Session.Stop();
        rig.Session.Start();
        Assert.True(rig.Session.MicrophoneReturn!.Muted);
    }

    [Fact]
    public void Falha_ao_abrir_a_saida_nova_na_troca_ao_vivo_para_a_sessao_em_erro_sem_lancar_e_libera_a_porta()
    {
        var porta = SessionRig.FreePort();
        var log = new List<string>();
        var antigas = new List<FakeOutput>();
        var settings = new SettingsService(new FakeStore(), AppSettings.Defaults with { Port = porta });
        using var session = new ReceiverSession(
            settings,
            (_, _, id) =>
            {
                if (id == "quebrada") throw new InvalidOperationException("sem saída");
                var saida = new FakeOutput(id, log);
                antigas.Add(saida);
                return saida;
            },
            (_, _, id) => new FakeMicrophone(id, log));
        session.Start();

        settings.Update(s => s with { OutputDeviceId = "quebrada" });

        Assert.Equal(ReceiverState.Error, session.State);
        Assert.Equal(ReceiverError.Other, session.Error);
        Assert.Null(session.Registry);
        Assert.True(antigas.Single().Disposed);
        Assert.True(PortaLivre(porta));
    }

    [Fact]
    public void Ping_com_nome_chega_ao_registro_pela_sessao_ponta_a_ponta()
    {
        using var rig = new SessionRig();
        rig.Session.Start();
        using var emissor = new UdpAudioSender(IPAddress.Loopback, rig.Session.Port);
        using var pinger = new ControlPinger(emissor, new RttTracker(System.Diagnostics.Stopwatch.Frequency), intervalMs: 50, name: "NOTEBOOK", nameIntervalMs: 50);

        pinger.Start();

        Esperar(() => rig.Session.Registry!.Entries.Length == 1 && rig.Session.Registry.Entries[0].Control.Name == "NOTEBOOK");
        Esperar(() => rig.Session.Registry!.Entries[0].Control.RttMs(System.Diagnostics.Stopwatch.GetTimestamp()) is not null); // o eco voltou: o responsável da sessão está ligado
    }
}
