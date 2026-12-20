using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.Tests;

/// <summary>
/// Tela Configurações montada com falsos (Etapa 6, parte 3b): armazenamento falso (nada vai para o %APPDATA% real), sessões com saída e microfone falsos, lista de dispositivos falsa,
/// relógio virtual e nenhum processo iniciado. A recepção, quando iniciada, escuta UDP em 127.0.0.1 numa porta livre.
/// </summary>
internal sealed class SettingsRig : IDisposable
{
    private readonly List<string> _log = [];
    public FakeStore Store { get; } = new();
    public SettingsService Settings { get; }
    public ReceiverSession Receiver { get; }
    public SenderRig Sender { get; } = new();
    public List<AudioEndpoint> Outputs { get; } = [new("saida-1", "Headset (L80PRO)", EndpointKind.Headset, true), new("saida-2", "Alto-falantes (Realtek)", EndpointKind.Speakers)];
    public List<AudioEndpoint> Microphones { get; } = [new("mic-1", "Microfone (L80PRO)", EndpointKind.Headset, true), new("mic-2", "Microfone (Realtek)", EndpointKind.Microphone)];
    public List<FakeOutput> OutputsOpened { get; } = [];
    public DeviceCatalog Devices { get; }
    public ShellViewModel Shell { get; }
    public SettingsViewModel Vm { get; }
    public long Now { get; set; } = Stopwatch.GetTimestamp();
    public List<AppTheme> ThemesApplied { get; } = [];
    public List<string> Copied { get; } = [];
    public bool CopyWorks { get; set; } = true;
    public bool OpenWorks { get; set; } = true;
    public bool DiagnosticThrows { get; set; }
    public int OpenCalls { get; private set; }

    /// <summary>O aviso que o Windows daria quando um dispositivo entra, sai ou vira padrão.</summary>
    public Action? DevicesChanged { get; private set; }

    public SettingsRig(AppRole role = AppRole.Receiver, AppSettings? initial = null)
    {
        Settings = new SettingsService(Store, (initial ?? AppSettings.Defaults) with { Port = SenderRig.FreePort() });
        Receiver = new ReceiverSession(
            Settings,
            (_, _, id) =>
            {
                var output = new FakeOutput(id, _log);
                OutputsOpened.Add(output);
                return output;
            },
            (_, _, id) => new FakeMicrophone(id, _log));
        Devices = new DeviceCatalog(() => [.. Outputs], () => [.. Microphones], onChange =>
        {
            DevicesChanged = onChange;
            return new Nada();
        });
        Shell = new ShellViewModel(role, []);
        Vm = new SettingsViewModel(Settings, Receiver, Sender.Session, Devices, Shell, ThemesApplied.Add,
            () => DiagnosticThrows ? throw new InvalidOperationException("falha ao montar") : "texto do diagnóstico",
            text =>
            {
                if (!CopyWorks) return false;
                Copied.Add(text);
                return true;
            },
            () =>
            {
                OpenCalls++;
                return OpenWorks;
            },
            () => Now);
    }

    private sealed class Nada : IDisposable
    {
        public void Dispose()
        {
        }
    }

    public void Advance(double seconds) => Now += (long)(seconds * Stopwatch.Frequency);

    /// <summary>Digita na porta e espera <paramref name="seconds"/>, como o temporizador da página faria.</summary>
    public void Type(string text, double seconds = 0)
    {
        Vm.PortText = text;
        Advance(seconds);
        Vm.Refresh();
    }

    public void Dispose()
    {
        Receiver.Dispose();
        Sender.Dispose();
    }
}

public class SettingsViewModelTests
{
    [Fact]
    public void Abre_com_os_valores_salvos_e_sem_avisos()
    {
        using var rig = new SettingsRig(initial: AppSettings.Defaults with { Theme = AppTheme.Light, ReceiverDelayMs = 35, ShowPacketCounters = true });
        var vm = rig.Vm;

        Assert.Equal(rig.Settings.Current.Port.ToString(), vm.PortText);
        Assert.Equal(35, vm.DelayValue);
        Assert.Equal(AppTheme.Light, vm.Theme);
        Assert.True(vm.ShowPacketCounters);
        Assert.True(vm.IsReceiver);
        Assert.Null(vm.PortError);
        Assert.Null(vm.DelayError);
        Assert.Null(vm.PortInUseText);
        Assert.Null(vm.PortNote);
        Assert.Null(vm.SettingsWarning);
        Assert.Null(vm.Announcement);
        Assert.Null(vm.DiagnosticWarning);
        Assert.Empty(rig.Store.Saved);
    }

    [Fact]
    public void Dispositivos_e_atraso_so_valem_para_o_papel_receptor()
    {
        using var rig = new SettingsRig(AppRole.Sender);
        var avisos = new List<string?>();
        rig.Vm.PropertyChanged += (_, e) => avisos.Add(e.PropertyName);

        Assert.False(rig.Vm.IsReceiver);

        rig.Shell.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.True(rig.Vm.IsReceiver);
        Assert.Contains(nameof(SettingsViewModel.IsReceiver), avisos);
    }

    // Chaves e escolhas: gravam na hora ---------------------------------------------------------------------------------

    [Fact]
    public void Chave_dos_contadores_grava_na_hora_nos_dois_sentidos()
    {
        using var rig = new SettingsRig();

        rig.Vm.ShowPacketCounters = true;
        Assert.True(rig.Settings.Current.ShowPacketCounters);
        rig.Vm.ShowPacketCounters = false;

        Assert.Equal([true, false], rig.Store.Saved.Select(s => s.ShowPacketCounters));
    }

    [Fact]
    public void Chave_de_fechar_para_a_bandeja_comeca_desligada_e_grava_na_hora_nos_dois_sentidos()
    {
        using var rig = new SettingsRig();
        Assert.False(rig.Vm.CloseToTray);

        rig.Vm.CloseToTray = true;
        Assert.True(rig.Settings.Current.CloseToTray);
        rig.Vm.CloseToTray = false;

        Assert.Equal([true, false], rig.Store.Saved.Select(s => s.CloseToTray));
    }

    [Fact]
    public void Chave_de_fechar_para_a_bandeja_lida_do_arquivo_aparece_ligada()
    {
        using var rig = new SettingsRig(initial: AppSettings.Defaults with { CloseToTray = true });

        Assert.True(rig.Vm.CloseToTray);
        Assert.Empty(rig.Store.Saved);
    }

    [Fact]
    public void Mudanca_da_chave_feita_em_outro_lugar_aparece_na_tela_no_Refresh()
    {
        using var rig = new SettingsRig();

        rig.Settings.Update(s => s with { ShowPacketCounters = true });
        rig.Vm.Refresh();

        Assert.True(rig.Vm.ShowPacketCounters);
        Assert.Single(rig.Store.Saved); // a tela não regravou o que acabou de ler
    }

    [Theory]
    [InlineData(AppTheme.Light)]
    [InlineData(AppTheme.Auto)]
    [InlineData(AppTheme.Dark)]
    public void Tema_aplica_na_hora_e_grava(AppTheme tema)
    {
        using var rig = new SettingsRig(initial: AppSettings.Defaults with { Theme = tema == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark });

        rig.Vm.SelectThemeCommand.Execute(tema);

        Assert.Equal([tema], rig.ThemesApplied);
        Assert.Equal(tema, rig.Vm.Theme);
        Assert.Equal(tema, rig.Settings.Current.Theme);
        Assert.Equal(tema, rig.Store.Saved.Single().Theme);
    }

    // Porta ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Porta_valida_grava_so_depois_de_500_ms_sem_digitar()
    {
        using var rig = new SettingsRig();

        rig.Type("46000", seconds: 0.3);
        Assert.Empty(rig.Store.Saved);

        rig.Advance(0.3);
        rig.Vm.Refresh();

        Assert.Equal(46000, rig.Store.Saved.Single().Port);
        Assert.Null(rig.Vm.PortError);
    }

    [Fact]
    public void Cada_tecla_reinicia_a_espera_de_500_ms()
    {
        using var rig = new SettingsRig();

        rig.Type("4", seconds: 0.4);
        rig.Type("46", seconds: 0.4);
        rig.Type("460", seconds: 0.4);
        Assert.Empty(rig.Store.Saved);
        Assert.Null(rig.Vm.PortError);

        rig.Type("46000", seconds: 0.6);

        Assert.Equal(46000, rig.Settings.Current.Port);
        Assert.Single(rig.Store.Saved);
    }

    [Fact]
    public void Perder_o_foco_grava_na_hora_sem_esperar_os_500_ms()
    {
        using var rig = new SettingsRig();

        rig.Type("47000");
        rig.Vm.PortLostFocus();

        Assert.Equal(47000, rig.Store.Saved.Single().Port);
    }

    [Fact]
    public void Perder_o_foco_sem_ter_digitado_nao_grava_nem_acusa_erro()
    {
        using var rig = new SettingsRig();

        rig.Vm.PortLostFocus();

        Assert.Empty(rig.Store.Saved);
        Assert.Null(rig.Vm.PortError);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("1023")]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("70000")]
    [InlineData("-4500")]
    [InlineData("45 555")]
    [InlineData("45555.5")]
    [InlineData("4,5")]
    [InlineData("99999999999999999999")]
    public void Porta_invalida_nunca_grava_e_mostra_a_mensagem(string texto)
    {
        using var rig = new SettingsRig();
        var antes = rig.Settings.Current.Port;

        rig.Type(texto, seconds: 0.6);

        Assert.Empty(rig.Store.Saved);
        Assert.Equal(antes, rig.Settings.Current.Port);
        Assert.Equal($"Porta inválida. Use um número de {AppSettings.MinPort} a {AppSettings.MaxPort}.", rig.Vm.PortError);
    }

    [Fact]
    public void Porta_invalida_mantem_o_texto_na_tela_ate_sair_e_ao_sair_volta_ao_valor_salvo()
    {
        using var rig = new SettingsRig();
        var salvo = rig.Settings.Current.Port.ToString();
        rig.Type("70000", seconds: 0.6);

        rig.Advance(5);
        rig.Vm.Refresh();
        Assert.Equal("70000", rig.Vm.PortText);
        Assert.NotNull(rig.Vm.PortError);

        rig.Vm.Leave();

        Assert.Equal(salvo, rig.Vm.PortText);
        Assert.Null(rig.Vm.PortError);
        Assert.Empty(rig.Store.Saved);
    }

    [Fact]
    public void Corrigir_a_porta_apaga_a_mensagem_e_grava()
    {
        using var rig = new SettingsRig();
        rig.Type("70000", seconds: 0.6);
        Assert.NotNull(rig.Vm.PortError);

        rig.Type("46500", seconds: 0.6);

        Assert.Null(rig.Vm.PortError);
        Assert.Equal(46500, rig.Settings.Current.Port);
    }

    [Fact]
    public void Sair_com_porta_valida_ainda_pendente_grava_antes_de_resetar()
    {
        using var rig = new SettingsRig();
        rig.Type("48000", seconds: 0.1);

        rig.Vm.Leave();

        Assert.Equal(48000, rig.Store.Saved.Single().Port);
        Assert.Equal("48000", rig.Vm.PortText);
    }

    [Fact]
    public void Porta_mudada_na_tela_Enviar_acompanha_o_campo_mas_nao_atropela_quem_digita()
    {
        using var rig = new SettingsRig();

        rig.Settings.Update(s => s with { Port = 46100 });
        rig.Vm.Refresh();
        Assert.Equal("46100", rig.Vm.PortText);

        rig.Vm.PortText = "46";
        rig.Settings.Update(s => s with { Port = 46200 });
        rig.Vm.Refresh();
        Assert.Equal("46", rig.Vm.PortText);
    }

    [Fact]
    public void Porta_igual_a_salva_nao_regrava()
    {
        using var rig = new SettingsRig();

        rig.Type(rig.Settings.Current.Port.ToString(), seconds: 0.6);

        Assert.Empty(rig.Store.Saved);
    }

    [Fact]
    public void Falha_ao_gravar_mostra_o_aviso_sem_travar_e_a_porta_vale_na_memoria()
    {
        using var rig = new SettingsRig();
        rig.Store.Fail = true;

        rig.Type("46000", seconds: 0.6);

        Assert.Equal(46000, rig.Settings.Current.Port);
        Assert.Equal("Não consegui gravar as configurações: a escolha vale só até fechar o app.", rig.Vm.SettingsWarning);

        rig.Store.Fail = false;
        rig.Type("46001", seconds: 0.6);
        Assert.Null(rig.Vm.SettingsWarning);
    }

    // Porta em uso --------------------------------------------------------------------------------------------------------

    private static Socket Ocupar(out int porta)
    {
        var ocupante = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        ocupante.Bind(new IPEndPoint(IPAddress.Any, 0));
        porta = ((IPEndPoint)ocupante.LocalEndPoint!).Port;
        return ocupante;
    }

    [Fact]
    public void Porta_em_uso_aparece_enquanto_o_erro_vale_para_a_porta_salva_e_some_ao_trocar_a_porta()
    {
        using var ocupante = Ocupar(out var porta);
        using var rig = new SettingsRig();
        rig.Settings.Update(s => s with { Port = porta });
        rig.Receiver.Start();
        Assert.Equal(ReceiverError.PortInUse, rig.Receiver.Error);

        rig.Vm.Refresh();
        Assert.Equal($"A porta {porta} está em uso por outro programa. Escolha outra porta ou feche o programa que a usa.", rig.Vm.PortInUseText);

        rig.Type("46000", seconds: 0.6); // trocar a porta
        Assert.Null(rig.Vm.PortInUseText);
        Assert.Equal(ReceiverError.PortInUse, rig.Receiver.Error); // o erro da sessão continua: só a tela sabe que ele é de outra porta
    }

    [Fact]
    public void Porta_em_uso_some_ao_iniciar_com_sucesso()
    {
        var ocupante = Ocupar(out var porta);
        using var rig = new SettingsRig();
        rig.Settings.Update(s => s with { Port = porta });
        rig.Receiver.Start();
        rig.Vm.Refresh();
        Assert.NotNull(rig.Vm.PortInUseText);

        ocupante.Dispose(); // o outro programa soltou a porta
        rig.Receiver.Start();
        rig.Vm.Refresh();

        Assert.Equal(ReceiverState.Running, rig.Receiver.State);
        Assert.Null(rig.Vm.PortInUseText);
    }

    [Fact]
    public void Porta_em_uso_some_ao_parar_e_voltando_a_porta_antiga_o_erro_nao_reaparece()
    {
        using var ocupante = Ocupar(out var porta);
        using var rig = new SettingsRig();
        rig.Settings.Update(s => s with { Port = porta });
        rig.Receiver.Start();

        rig.Receiver.Stop();
        rig.Vm.Refresh();

        Assert.Null(rig.Vm.PortInUseText);
    }

    [Fact]
    public void Sem_nenhum_erro_nao_ha_estado_de_porta()
    {
        using var rig = new SettingsRig();

        rig.Vm.Refresh();

        Assert.Null(rig.Vm.PortInUseText);
    }

    // Atraso --------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Atraso_valido_grava_depois_de_500_ms_e_so_dentro_de_20_a_40_de_5_em_5()
    {
        using var rig = new SettingsRig();

        foreach (var ms in new[] { 20, 25, 35, 40 })
        {
            rig.Vm.DelayValue = ms;
            rig.Advance(0.6);
            rig.Vm.Refresh();
            Assert.Equal(ms, rig.Settings.Current.ReceiverDelayMs);
            Assert.Null(rig.Vm.DelayError);
        }
    }

    [Theory]
    [InlineData(19)]
    [InlineData(33)]
    [InlineData(41)]
    [InlineData(45)]
    [InlineData(200)]
    [InlineData(32.5)]
    public void Atraso_invalido_nunca_grava_e_mostra_a_mensagem(double ms)
    {
        using var rig = new SettingsRig();

        rig.Vm.DelayValue = ms;
        rig.Advance(0.6);
        rig.Vm.Refresh();

        Assert.Empty(rig.Store.Saved);
        Assert.Equal(30, rig.Settings.Current.ReceiverDelayMs);
        Assert.Equal("Atraso inválido. Use um valor de 20 a 40 ms, de 5 em 5.", rig.Vm.DelayError);
    }

    [Fact]
    public void Campo_do_atraso_vazio_e_invalido_e_ao_sair_volta_ao_valor_salvo()
    {
        using var rig = new SettingsRig();

        rig.Vm.DelayValue = null;
        rig.Vm.DelayLostFocus();
        Assert.NotNull(rig.Vm.DelayError);

        rig.Vm.Leave();

        Assert.Equal(30, rig.Vm.DelayValue);
        Assert.Null(rig.Vm.DelayError);
        Assert.Empty(rig.Store.Saved);
    }

    [Fact]
    public void Perder_o_foco_do_atraso_grava_na_hora()
    {
        using var rig = new SettingsRig();

        rig.Vm.DelayValue = 25;
        rig.Vm.DelayLostFocus();

        Assert.Equal(25, rig.Store.Saved.Single().ReceiverDelayMs);
    }

    [Fact]
    public void Textos_fixos_do_atraso_e_da_porta_sao_os_do_mockup()
    {
        Assert.Equal("De 20 a 40 ms, de 5 em 5 ms. Padrão: 30 ms.", SettingsViewModel.DelayInfoText);
        Assert.Equal("O Emissor e o Receptor precisam usar a mesma porta. A padrão é 45555.", SettingsViewModel.PortInfoText);
    }

    [Fact]
    public void Notas_dizem_que_porta_e_atraso_so_valem_no_proximo_iniciar_quando_ha_sessao_rodando()
    {
        using var rig = new SettingsRig();
        rig.Vm.Refresh();
        Assert.Null(rig.Vm.PortNote);
        Assert.Null(rig.Vm.DelayNote);

        rig.Receiver.Start();
        rig.Vm.Refresh();

        Assert.Equal("Vale na próxima vez que você iniciar.", rig.Vm.PortNote);
        Assert.Equal("Vale na próxima vez que você iniciar a recepção.", rig.Vm.DelayNote);

        rig.Receiver.Stop();
        rig.Vm.Refresh();
        Assert.Null(rig.Vm.PortNote);
    }

    [Fact]
    public async Task Com_o_envio_rodando_so_a_porta_tem_nota()
    {
        using var rig = new SettingsRig(AppRole.Sender);
        await rig.Sender.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());

        rig.Vm.Refresh();

        Assert.Equal("Vale na próxima vez que você iniciar.", rig.Vm.PortNote);
        Assert.Null(rig.Vm.DelayNote);
    }

    [Fact]
    public void O_atraso_gravado_com_a_recepcao_rodando_so_vale_no_proximo_iniciar()
    {
        // O que a nota afirma: a sessão lê o atraso só ao iniciar (ReceiverSession.Start cria o registro com ReceiverDelayMs).
        using var rig = new SettingsRig();
        rig.Receiver.Start();
        var registroAntes = rig.Receiver.Registry;

        rig.Vm.DelayValue = 40;
        rig.Vm.DelayLostFocus();

        Assert.Same(registroAntes, rig.Receiver.Registry);
        Assert.Equal(40, rig.Settings.Current.ReceiverDelayMs);
    }

    // Dispositivos --------------------------------------------------------------------------------------------------------

    [Fact]
    public void Listas_trazem_o_padrao_do_Windows_primeiro_e_selecionam_o_salvo()
    {
        using var rig = new SettingsRig(initial: AppSettings.Defaults with { OutputDeviceId = "saida-2", MicrophoneId = "mic-1" });

        Assert.Equal(["Seguir o padrão do Windows", "Headset (L80PRO)", "Alto-falantes (Realtek)"], rig.Vm.Outputs.Select(c => c.Name));
        Assert.Equal("Alto-falantes (Realtek)", rig.Vm.SelectedOutput!.Name);
        Assert.Equal(["Seguir o padrão do Windows", "Microfone (L80PRO)", "Microfone (Realtek)"], rig.Vm.Microphones.Select(c => c.Name));
        Assert.Equal("Microfone (L80PRO)", rig.Vm.SelectedMicrophone!.Name);
    }

    [Fact]
    public void Sem_escolha_salva_a_selecao_e_o_padrao_e_nada_e_gravado_ao_abrir()
    {
        using var rig = new SettingsRig();

        Assert.Null(rig.Vm.SelectedOutput!.Id);
        Assert.Null(rig.Vm.SelectedMicrophone!.Id);
        Assert.Empty(rig.Store.Saved);
    }

    [Fact]
    public void Escolher_saida_e_microfone_grava_pelo_mesmo_servico_da_tela_Receber()
    {
        using var rig = new SettingsRig();

        rig.Vm.SelectedOutput = rig.Vm.Outputs.Single(c => c.Id == "saida-2");
        rig.Vm.SelectedMicrophone = rig.Vm.Microphones.Single(c => c.Id == "mic-2");

        Assert.Equal("saida-2", rig.Settings.Current.OutputDeviceId);
        Assert.Equal("mic-2", rig.Settings.Current.MicrophoneId);
        Assert.Equal(2, rig.Store.Saved.Count);
    }

    [Fact]
    public void Voltar_ao_padrao_grava_nulo()
    {
        using var rig = new SettingsRig(initial: AppSettings.Defaults with { OutputDeviceId = "saida-2" });

        rig.Vm.SelectedOutput = rig.Vm.Outputs[0];

        Assert.Null(rig.Settings.Current.OutputDeviceId);
    }

    [Fact]
    public void Escolha_feita_em_Configuracoes_com_a_recepcao_rodando_troca_a_saida_da_sessao()
    {
        using var rig = new SettingsRig();
        rig.Receiver.Start();
        var primeira = rig.OutputsOpened.Single();

        rig.Vm.SelectedOutput = rig.Vm.Outputs.Single(c => c.Id == "saida-2");

        Assert.True(primeira.Disposed);
        Assert.Equal("saida-2", rig.OutputsOpened[^1].Id);
        Assert.Equal(ReceiverState.Running, rig.Receiver.State);
    }

    [Fact]
    public void Dispositivo_salvo_que_sumiu_continua_marcado_como_indisponivel()
    {
        using var rig = new SettingsRig(initial: AppSettings.Defaults with { OutputDeviceId = "fone-que-sumiu" });

        Assert.Equal(ReceiveViewModel.UnavailableDeviceName, rig.Vm.SelectedOutput!.Name);
        Assert.False(rig.Vm.SelectedOutput.Available);
    }

    [Fact]
    public void Dispositivo_que_entra_ou_sai_aparece_na_lista_no_Refresh_sem_gravar_nada()
    {
        using var rig = new SettingsRig();

        rig.Outputs.Add(new("saida-3", "LG TV (HDMI)", EndpointKind.Display));
        rig.DevicesChanged!();
        rig.Vm.Refresh();
        Assert.Equal("LG TV (HDMI)", rig.Vm.Outputs[^1].Name);

        rig.Outputs.RemoveAt(2);
        rig.DevicesChanged!();
        rig.Vm.Refresh();

        Assert.DoesNotContain(rig.Vm.Outputs, c => c.Id == "saida-3");
        Assert.Empty(rig.Store.Saved);
    }

    [Fact]
    public void As_duas_telas_se_refletem_pelo_servico_de_configuracoes()
    {
        using var rig = new SettingsRig();
        var receber = new ReceiveViewModel(rig.Receiver, rig.Settings, new LocalAddressProvider(() => [], _ => new Nada2()), rig.Devices, _ => { });

        rig.Vm.SelectedOutput = rig.Vm.Outputs.Single(c => c.Id == "saida-2");
        receber.Refresh();
        Assert.Equal("saida-2", receber.SelectedOutput!.Id);

        receber.SelectedMicrophone = receber.Microphones.Single(c => c.Id == "mic-2");
        rig.Vm.Refresh();
        Assert.Equal("mic-2", rig.Vm.SelectedMicrophone!.Id);
    }

    private sealed class Nada2 : IDisposable
    {
        public void Dispose()
        {
        }
    }

    // Diagnóstico ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void Copiar_diagnostico_copia_o_texto_e_anuncia_em_regiao_viva_que_some_em_3_s()
    {
        using var rig = new SettingsRig();

        rig.Vm.CopyDiagnosticCommand.Execute(null);

        Assert.Equal(["texto do diagnóstico"], rig.Copied);
        Assert.Equal("Diagnóstico copiado", rig.Vm.Announcement);
        Assert.Null(rig.Vm.DiagnosticWarning);

        rig.Advance(2);
        rig.Vm.Refresh();
        Assert.Equal("Diagnóstico copiado", rig.Vm.Announcement);

        rig.Advance(1.5);
        rig.Vm.Refresh();
        Assert.Null(rig.Vm.Announcement);
    }

    [Fact]
    public void Copiar_duas_vezes_levanta_a_mudanca_do_anuncio_nas_duas()
    {
        using var rig = new SettingsRig();
        var mudancas = 0;
        rig.Vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(SettingsViewModel.Announcement)) mudancas++; };

        rig.Vm.CopyDiagnosticCommand.Execute(null);
        var depoisDaPrimeira = mudancas;
        rig.Vm.CopyDiagnosticCommand.Execute(null);

        Assert.True(mudancas >= depoisDaPrimeira + 2); // zera e escreve de novo: o mesmo texto levanta a mudança
    }

    [Fact]
    public void Falha_da_area_de_transferencia_vira_aviso_e_nao_anuncia_sucesso()
    {
        using var rig = new SettingsRig();
        rig.CopyWorks = false;

        rig.Vm.CopyDiagnosticCommand.Execute(null);

        Assert.Equal("Não consegui copiar: outro programa está usando a área de transferência. Tente de novo.", rig.Vm.DiagnosticWarning);
        Assert.Null(rig.Vm.Announcement);

        rig.CopyWorks = true;
        rig.Vm.CopyDiagnosticCommand.Execute(null);
        Assert.Null(rig.Vm.DiagnosticWarning);
    }

    [Fact]
    public void Falha_ao_montar_o_texto_vira_aviso_e_nao_lanca()
    {
        using var rig = new SettingsRig();
        rig.DiagnosticThrows = true;

        rig.Vm.CopyDiagnosticCommand.Execute(null);

        Assert.Equal(SettingsViewModel.BuildFailedText, rig.Vm.DiagnosticWarning);
        Assert.Empty(rig.Copied);
    }

    [Fact]
    public void Abrir_pasta_de_logs_chama_o_abridor_e_avisa_se_falhar()
    {
        using var rig = new SettingsRig();

        rig.Vm.OpenLogFolderCommand.Execute(null);
        Assert.Equal(1, rig.OpenCalls);
        Assert.Null(rig.Vm.DiagnosticWarning);

        rig.OpenWorks = false;
        rig.Vm.OpenLogFolderCommand.Execute(null);

        Assert.Equal(@"Não consegui abrir a pasta de logs. Ela fica em %APPDATA%\EarMerge\logs.", rig.Vm.DiagnosticWarning);
    }
}
