using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.Tests;

// Lógica da tela Receber (Etapa 6, parte 2a, D10). Sessão com UDP real em 127.0.0.1 e saída e microfone falsos, nada em %APPDATA%, relógio virtual.
public class ReceiveViewModelTests : IDisposable
{
    private static readonly long Tps = Stopwatch.Frequency;

    private readonly SessionRig _rig = new();
    private readonly List<LocalInterface> _rede = [new("Wi-Fi", true, true, [IPAddress.Parse("192.168.0.10")])];
    private readonly List<AudioEndpoint> _saidas = [new("saida-1", "Alto-falantes"), new("saida-2", "Fone")];
    private readonly List<AudioEndpoint> _microfones = [new("mic-1", "Microfone do notebook")];
    private readonly List<string> _copiado = [];
    private LocalAddressProvider? _enderecos;
    private DeviceCatalog? _dispositivos;
    private Action? _avisoRede;
    private Action? _avisoDispositivos;
    private long _agora = Stopwatch.GetTimestamp();

    private sealed class Nada : IDisposable
    {
        public void Dispose()
        {
        }
    }

    public void Dispose()
    {
        _rig.Dispose();
        _enderecos?.Dispose();
        _dispositivos?.Dispose();
    }

    // As listas falsas são lidas na criação: cada teste ajusta _rede, _saidas e _microfones antes de chamar Novo.
    private ReceiveViewModel Novo()
    {
        _enderecos = new LocalAddressProvider(() => _rede, aviso =>
        {
            _avisoRede = aviso;
            return new Nada();
        });
        _dispositivos = new DeviceCatalog(() => _saidas, () => _microfones, aviso =>
        {
            _avisoDispositivos = aviso;
            return new Nada();
        });
        return new ReceiveViewModel(_rig.Session, _rig.Settings, _enderecos, _dispositivos, _copiado.Add, () => _agora);
    }

    private static SenderKey Chave(uint ip, ushort porta) => new(ip, porta);

    private void Ping(SenderKey chave, long instante)
    {
        var payload = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Ping, 1, instante, ControlMessage.RttNotMeasured).Write(payload);
        _rig.Session.Registry!.Push(chave, JitterTestSupport.Header(0, 0, payload.Length) with { Channel = PacketChannel.Control }, payload, instante);
    }

    private void Nome(SenderKey chave, string nome, long instante)
    {
        var payload = new byte[SenderName.MaxPayloadBytes];
        var tamanho = SenderName.Write(nome, payload);
        _rig.Session.Registry!.Push(chave, JitterTestSupport.Header(0, 0, tamanho) with { Channel = PacketChannel.Control }, payload.AsSpan(0, tamanho), instante);
    }

    [Fact]
    public void Parada_mostra_Iniciar_recepcao_e_a_porta_das_configuracoes()
    {
        var vm = Novo();

        Assert.Equal(ReceiverState.Stopped, vm.State);
        Assert.False(vm.IsRunning);
        Assert.Equal("Iniciar recepção", vm.ButtonText);
        Assert.Equal("Recepção parada", vm.StatusText);
        Assert.Equal(_rig.Settings.Current.Port, vm.Port);
        Assert.Null(vm.ErrorText);
    }

    [Fact]
    public void Botao_inicia_e_para_e_o_texto_acompanha()
    {
        var vm = Novo();

        vm.ToggleReceptionCommand.Execute(null);
        Assert.Equal(ReceiverState.Running, vm.State);
        Assert.True(vm.IsRunning);
        Assert.Equal("Parar recepção", vm.ButtonText);
        Assert.Equal($"Escutando na porta {_rig.Session.Port}, nenhum emissor ainda", vm.StatusText);

        vm.ToggleReceptionCommand.Execute(null);
        Assert.Equal(ReceiverState.Stopped, vm.State);
        Assert.Equal("Iniciar recepção", vm.ButtonText);
    }

    [Fact]
    public void Iniciar_e_parar_repetidos_pelo_botao_nao_lancam()
    {
        var vm = Novo();

        for (var i = 0; i < 10; i++) vm.ToggleReceptionCommand.Execute(null);

        Assert.Equal(ReceiverState.Stopped, vm.State);
        Assert.Equal(5, _rig.Outputs.Count);
    }

    [Fact]
    public void Porta_em_uso_vira_erro_com_texto_e_o_botao_segue_oferecendo_iniciar()
    {
        using var ocupante = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        ocupante.Bind(new IPEndPoint(IPAddress.Any, _rig.Settings.Current.Port));
        var vm = Novo();

        vm.ToggleReceptionCommand.Execute(null);

        Assert.Equal(ReceiverState.Error, vm.State);
        Assert.Equal(ReceiverError.PortInUse, vm.Error);
        Assert.Equal($"A porta {_rig.Settings.Current.Port} está em uso", vm.ErrorText);
        Assert.Equal("Outro programa já usa esta porta. Feche esse programa ou escolha outra porta em Configurações.", vm.ErrorHelp);
        Assert.Equal(vm.ErrorText, vm.StatusText);
        Assert.Equal("A recepção está parada", vm.EmptyTitle);
        Assert.Equal("Resolva o aviso acima e inicie a recepção de novo.", vm.EmptyText);
        Assert.Equal("Iniciar recepção", vm.ButtonText);
        Assert.Empty(vm.Senders);
    }

    [Fact]
    public void Enderecos_vem_ordenados_e_o_principal_e_o_provavel()
    {
        _rede.Add(new LocalInterface("VirtualBox", true, false, [IPAddress.Parse("192.168.56.1")]));

        var vm = Novo();

        Assert.Equal(["192.168.0.10", "192.168.56.1"], vm.Addresses.Select(a => a.Address));
        Assert.Equal("192.168.0.10", vm.PrimaryAddress);
    }

    [Fact]
    public void Mudanca_de_rede_so_aparece_no_Refresh_e_atualiza_a_lista_e_o_principal()
    {
        var vm = Novo();

        _rede[0] = new LocalInterface("Wi-Fi", true, true, [IPAddress.Parse("10.0.0.7")]);
        _avisoRede!();
        Assert.Equal("192.168.0.10", vm.PrimaryAddress); // o aviso (outra thread) só levanta a bandeira
        vm.Refresh();

        Assert.Equal("10.0.0.7", vm.PrimaryAddress);
        Assert.Equal(["10.0.0.7"], vm.Addresses.Select(a => a.Address));
    }

    [Fact]
    public void Sem_rede_nao_ha_endereco_principal_e_copiar_nao_faz_nada()
    {
        _rede.Clear();
        var vm = Novo();

        vm.CopyAddressCommand.Execute(null);

        Assert.Null(vm.PrimaryAddress);
        Assert.Empty(_copiado);
    }

    [Fact]
    public void Copiar_copia_so_o_IP_do_principal_ou_o_do_endereco_escolhido()
    {
        _rede.Add(new LocalInterface("VirtualBox", true, false, [IPAddress.Parse("192.168.56.1")]));
        var vm = Novo();

        vm.CopyAddressCommand.Execute(null);
        vm.CopyAddressCommand.Execute(vm.Addresses[1]);

        Assert.Equal(["192.168.0.10", "192.168.56.1"], _copiado);
    }

    [Fact]
    public void Listas_trazem_o_padrao_do_Windows_primeiro_e_a_escolha_salva()
    {
        _rig.Settings.Update(s => s with { OutputDeviceId = "saida-2" });

        var vm = Novo();

        Assert.Equal([null, "saida-1", "saida-2"], vm.Outputs.Select(o => o.Id));
        Assert.Equal(ReceiveViewModel.DefaultDeviceName, vm.Outputs[0].Name);
        Assert.Equal("saida-2", vm.SelectedOutput!.Id);
        Assert.Null(vm.SelectedMicrophone!.Id);
    }

    [Fact]
    public void Escolher_saida_ou_microfone_grava_pelo_servico_e_avisa_a_sessao()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        _rig.Log.Clear();

        vm.SelectedOutput = vm.Outputs.Single(o => o.Id == "saida-2");
        vm.SelectedMicrophone = vm.Microphones.Single(m => m.Id == "mic-1");

        Assert.Equal("saida-2", _rig.Settings.Current.OutputDeviceId);
        Assert.Equal("mic-1", _rig.Settings.Current.MicrophoneId);
        Assert.Equal(2, _rig.Store.Saved.Count);
        Assert.Equal(["saída padrão descartada", "saída saida-2 iniciada", "microfone padrão descartado", "microfone mic-1 iniciado"], _rig.Log);
    }

    [Fact]
    public void Montar_as_listas_nao_grava_nada()
    {
        var vm = Novo();
        _avisoDispositivos!();
        vm.Refresh();

        Assert.Empty(_rig.Store.Saved);
    }

    [Fact]
    public void Dispositivo_que_entra_ou_sai_atualiza_as_listas_sozinho()
    {
        var vm = Novo();

        _saidas.Add(new AudioEndpoint("saida-3", "HDMI"));
        _avisoDispositivos!();
        vm.Refresh();

        Assert.Contains(vm.Outputs, o => o.Id == "saida-3");

        _saidas.RemoveAt(0);
        _avisoDispositivos!();
        vm.Refresh();

        Assert.DoesNotContain(vm.Outputs, o => o.Id == "saida-1");
    }

    [Fact]
    public void Aviso_de_dispositivo_sem_mudanca_nao_refaz_as_listas()
    {
        // Ao iniciar a recepção o Windows avisa de dispositivos; refazer a lista esvazia a caixa por um quadro (a piscada relatada pelo Marcos em 13/12/2026).
        var vm = Novo();
        var mudancas = 0;
        vm.Outputs.CollectionChanged += (_, _) => mudancas++;
        vm.Microphones.CollectionChanged += (_, _) => mudancas++;
        var escolhida = vm.SelectedOutput;

        _avisoDispositivos!();
        vm.Refresh();

        Assert.Equal(0, mudancas);
        Assert.Same(escolhida, vm.SelectedOutput);
    }

    [Fact]
    public void Dispositivo_salvo_que_sumiu_continua_selecionado_e_marcado_como_indisponivel()
    {
        _rig.Settings.Update(s => s with { OutputDeviceId = "saida-2" });
        var vm = Novo();

        _saidas.RemoveAt(1);
        _avisoDispositivos!();
        vm.Refresh();

        Assert.Equal("saida-2", vm.SelectedOutput!.Id);
        Assert.False(vm.SelectedOutput.Available);
        Assert.Equal(ReceiveViewModel.UnavailableDeviceName, vm.SelectedOutput.Name);
        Assert.Equal("saida-2", _rig.Settings.Current.OutputDeviceId); // refazer a lista não troca a escolha do usuário
    }

    [Fact]
    public void Falha_ao_gravar_mantem_a_escolha_e_mostra_o_aviso()
    {
        var vm = Novo();
        _rig.Store.Fail = true;

        vm.SelectedOutput = vm.Outputs.Single(o => o.Id == "saida-1");
        vm.Refresh();

        Assert.Equal("saida-1", _rig.Settings.Current.OutputDeviceId);
        Assert.NotNull(vm.SettingsWarning);

        _rig.Store.Fail = false;
        vm.SelectedOutput = vm.Outputs.Single(o => o.Id == "saida-2");
        vm.Refresh();
        Assert.Null(vm.SettingsWarning);
    }

    [Fact]
    public void Emissor_aparece_com_nome_e_sem_nome_cai_em_IP_e_porta()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        var a = Chave(0x0700A8C0, 51234); // 192.168.0.7
        var b = Chave(0x0800A8C0, 40000);
        Ping(a, _agora);
        Ping(b, _agora);
        Nome(a, "NOTEBOOK", _agora);

        vm.Refresh();

        Assert.Equal(["NOTEBOOK", "192.168.0.8:40000"], vm.Senders.Select(s => s.DisplayName));
        Assert.Equal("192.168.0.7:51234", vm.Senders[0].Address);
        Assert.Equal("Recebendo de 2 emissores", vm.StatusText);
    }

    [Fact]
    public void Copiar_outra_rede_copia_so_o_ip_dela_e_anuncia()
    {
        _rede.Add(new LocalInterface("VirtualBox", true, false, [IPAddress.Parse("192.168.56.1")]));
        var vm = Novo();
        vm.Refresh();
        var outra = vm.OtherAddresses.First();

        vm.CopyOtherAddressCommand.Execute(outra);

        Assert.Equal(outra.Text, outra.ToString()); // o nome do item na UI Automation
        Assert.Equal(outra.Address, _copiado.Last());
        Assert.Equal("Endereço copiado", vm.Announcement);
    }

    [Fact]
    public void Cartao_segue_o_emissor_pela_chave_quando_o_da_frente_expira()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        var a = Chave(1, 1);
        var b = Chave(2, 2);
        var c = Chave(3, 3);
        Ping(a, _agora);
        Ping(b, _agora + 5 * Tps);
        Ping(c, _agora + 5 * Tps);
        _agora += 5 * Tps;
        vm.Refresh();
        var cartaoB = vm.Senders.Single(s => s.Key == b);
        var cartaoC = vm.Senders.Single(s => s.Key == c);
        cartaoB.IsExpanded = true;

        _agora += 6 * Tps; // 11 s do primeiro ping: A passa dos 10 s, B e C só 6 s
        Ping(b, _agora); // B segue vivo, C também, A calou
        Ping(c, _agora);
        vm.Refresh();

        Assert.Equal([b, c], vm.Senders.Select(s => s.Key));
        Assert.Same(cartaoB, vm.Senders[0]); // o mesmo cartão, não um novo na posição de A
        Assert.Same(cartaoC, vm.Senders[1]);
        Assert.True(vm.Senders[0].IsExpanded);
    }

    [Fact]
    public void Chave_do_microfone_liga_o_emissor_certo_mesmo_depois_de_outro_sair()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        var a = Chave(1, 1);
        var b = Chave(2, 2);
        Ping(a, _agora);
        Ping(b, _agora + 5 * Tps);
        _agora += 5 * Tps;
        vm.Refresh();
        _agora += 6 * Tps;
        Ping(b, _agora);
        vm.Refresh(); // A saiu: B passou para a posição 0

        vm.Senders[0].MicrophoneEnabled = true;

        Assert.True(_rig.Session.Registry!.IsMicrophoneEnabled(b));
        Assert.False(_rig.Session.Registry.IsMicrophoneEnabled(a));
        vm.Refresh();
        Assert.True(vm.MicrophoneWanted);
    }

    [Fact]
    public void Chave_de_emissor_que_ja_saiu_volta_desligada()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        var a = Chave(1, 1);
        Ping(a, _agora);
        vm.Refresh();
        var cartao = vm.Senders.Single();
        _agora += 11 * Tps;
        _rig.Session.Registry!.GetSnapshots(_agora, 0); // varre: A expirou, o cartão ainda não soube

        cartao.MicrophoneEnabled = true;

        Assert.False(cartao.MicrophoneEnabled);
    }

    [Fact]
    public void Parar_esvazia_a_lista_de_emissores()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        Ping(Chave(1, 1), _agora);
        vm.Refresh();
        Assert.Single(vm.Senders);

        vm.ToggleReceptionCommand.Execute(null);

        Assert.Empty(vm.Senders);
    }

    [Fact]
    public void Mudo_vale_na_sessao_e_sobrevive_a_um_reinicio()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);

        vm.MicrophoneMuted = true;
        Assert.True(_rig.Session.MicrophoneReturn!.Muted);

        vm.ToggleReceptionCommand.Execute(null);
        vm.ToggleReceptionCommand.Execute(null);
        Assert.True(_rig.Session.MicrophoneReturn!.Muted);
        Assert.True(vm.MicrophoneMuted);
    }

    [Fact]
    public void Microfone_expoe_aberto_transmitindo_e_o_motivo_da_falha_so_com_chave_ligada()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        var a = Chave(1, 1);
        Ping(a, _agora);
        vm.Refresh();
        var microfone = _rig.Microphones.Single();
        microfone.FailureReason = MicrophoneFailureReason.AccessDenied;

        vm.Refresh();
        Assert.Equal(MicrophoneFailureReason.None, vm.MicrophoneFailure); // sem chave ligada o microfone nem deveria abrir

        vm.Senders[0].MicrophoneEnabled = true;
        vm.Refresh();
        Assert.True(vm.MicrophoneWanted);
        Assert.False(vm.MicrophoneOpen);
        Assert.Equal(MicrophoneFailureReason.AccessDenied, vm.MicrophoneFailure);
        Assert.True(vm.MicrophoneSending);

        microfone.IsOpen = true;
        microfone.FailureReason = MicrophoneFailureReason.None;
        vm.MicrophoneMuted = true;
        vm.Refresh();
        Assert.True(vm.MicrophoneOpen);
        Assert.Equal(MicrophoneFailureReason.None, vm.MicrophoneFailure);
        Assert.False(vm.MicrophoneSending);
    }

    [Fact]
    public void Saida_informa_se_toca_e_o_nome_do_dispositivo()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        _rig.Outputs.Single().State = OutputState.NoOutput;
        _rig.Outputs.Single().DeviceName = null;

        vm.Refresh();
        Assert.False(vm.OutputPlaying);

        _rig.Outputs.Single().State = OutputState.Playing;
        _rig.Outputs.Single().DeviceName = "Fone";
        vm.Refresh();
        Assert.True(vm.OutputPlaying);
        Assert.Equal("Fone", vm.OutputDeviceName);
    }

    [Fact]
    public void Refresh_repetido_sem_mudanca_nao_levanta_eventos_de_propriedade()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        Ping(Chave(1, 1), _agora);
        vm.Refresh();
        var avisos = 0;
        vm.PropertyChanged += (_, _) => avisos++;
        vm.Senders[0].PropertyChanged += (_, _) => avisos++;

        for (var i = 0; i < 100; i++) vm.Refresh();

        Assert.Equal(0, avisos);
    }

    [Fact]
    public void Endereco_principal_leva_a_porta_e_o_nome_da_rede_no_rotulo()
    {
        _rede.Clear();
        _rede.Add(new("Wi-Fi", true, true, [IPAddress.Parse("192.168.0.14")]));
        _rede.Add(new("Ethernet", true, false, [IPAddress.Parse("192.168.0.20")]));
        var vm = Novo();
        var porta = _rig.Settings.Current.Port;

        Assert.Equal($"192.168.0.14:{porta}", vm.AddressLine);
        Assert.Equal("Endereço deste dispositivo na rede Wi-Fi, para digitar no emissor", vm.AddressLabel);
        var outra = Assert.Single(vm.OtherAddresses);
        Assert.Equal($"Outra rede: Ethernet 192.168.0.20:{porta}", outra.Text);
        Assert.Equal("192.168.0.20", outra.Address);
    }

    [Fact]
    public void Sem_rede_nao_ha_linha_de_endereco_e_o_rotulo_explica()
    {
        _rede.Clear();
        var vm = Novo();

        Assert.Null(vm.AddressLine);
        Assert.Equal("Este dispositivo não tem endereço de rede no momento.", vm.AddressLabel);
        Assert.Empty(vm.OtherAddresses);
    }

    [Fact]
    public void Linha_das_outras_redes_acompanha_a_porta_da_sessao()
    {
        _rede.Add(new("Ethernet", true, false, [IPAddress.Parse("192.168.0.20")]));
        var vm = Novo();
        _rig.Settings.Update(c => c with { Port = 45000 });
        vm.Refresh();
        Assert.Equal("192.168.0.10:45000", vm.AddressLine);
        Assert.Equal("Outra rede: Ethernet 192.168.0.20:45000", vm.OtherAddresses.Single().Text);
    }

    [Fact]
    public void Titulo_da_lista_e_o_estado_vazio_acompanham_a_recepcao()
    {
        var vm = Novo();
        var porta = _rig.Settings.Current.Port;
        Assert.Equal("Emissores (0)", vm.SendersTitle);
        Assert.True(vm.IsEmpty);
        Assert.Equal("Recepção parada", vm.EmptyTitle);
        Assert.Equal($"Toque em Iniciar recepção. Este dispositivo passa a escutar os emissores na porta {porta}.", vm.EmptyText);

        vm.ToggleReceptionCommand.Execute(null);
        Assert.Equal("Nenhum emissor conectado", vm.EmptyTitle);
        Assert.Equal($"No outro dispositivo, abra o EarMerge, escolha Emissor e digite 192.168.0.10 com a porta {porta}.", vm.EmptyText);

        Ping(Chave(1, 1), _agora);
        vm.Refresh();
        Assert.False(vm.IsEmpty);
        Assert.Equal("Emissores (1)", vm.SendersTitle);
    }

    [Fact]
    public void Estado_vazio_sem_rede_pede_o_endereco_do_PC()
    {
        _rede.Clear();
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);

        Assert.Equal($"No outro dispositivo, abra o EarMerge, escolha Emissor e digite o endereço deste dispositivo com a porta {_rig.Settings.Current.Port}.", vm.EmptyText);
    }

    [Fact]
    public void Texto_do_microfone_diz_fechado_capturando_ou_o_motivo()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        Assert.Equal("Fechado: nenhuma chave ligada", vm.MicrophoneStatusText);

        Ping(Chave(1, 1), _agora);
        vm.Refresh();
        vm.Senders[0].MicrophoneEnabled = true;
        vm.Refresh();
        Assert.Equal("Abrindo o microfone", vm.MicrophoneStatusText);

        var microfone = _rig.Microphones.Single();
        microfone.IsOpen = true;
        vm.Refresh();
        Assert.Equal("Capturando (chave de algum emissor ligada)", vm.MicrophoneStatusText);

        vm.MicrophoneMuted = true;
        vm.Refresh();
        Assert.Equal("Mudo: nenhum áudio sai", vm.MicrophoneStatusText);

        microfone.IsOpen = false;
        microfone.FailureReason = MicrophoneFailureReason.AccessDenied;
        vm.Refresh();
        Assert.Equal("Sem acesso ao microfone", vm.MicrophoneStatusText);
    }

    [Theory]
    [InlineData(MicrophoneFailureReason.AccessDenied, MicrophoneBadge.NoAccess, "Sem acesso ao microfone")]
    [InlineData(MicrophoneFailureReason.DeviceUnavailable, MicrophoneBadge.Disconnected, "Microfone desconectado")]
    [InlineData(MicrophoneFailureReason.Other, MicrophoneBadge.Failed, "Não consegui abrir o microfone")]
    public void Falha_do_microfone_marca_so_o_cartao_com_a_chave_ligada_e_abre_o_aviso(MicrophoneFailureReason motivo, MicrophoneBadge selo, string titulo)
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        Ping(Chave(1, 1), _agora);
        Ping(Chave(2, 2), _agora);
        vm.Refresh();
        var microfone = _rig.Microphones.Single();
        microfone.FailureReason = motivo;
        vm.Senders[0].MicrophoneEnabled = true;

        vm.Refresh();

        Assert.Equal(selo, vm.Senders[0].MicrophoneBadge);
        Assert.Equal(MicrophoneBadge.None, vm.Senders[1].MicrophoneBadge);
        Assert.Equal(titulo, vm.MicrophoneNoticeTitle);
        Assert.NotNull(vm.MicrophoneNoticeText);
    }

    [Fact]
    public void Selo_transmitindo_e_mudo_seguem_a_sessao_e_somem_com_a_chave_desligada()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        Ping(Chave(1, 1), _agora);
        vm.Refresh();
        _rig.Microphones.Single().IsOpen = true;
        vm.Senders[0].MicrophoneEnabled = true;
        vm.Refresh();
        Assert.Equal(MicrophoneBadge.Sending, vm.Senders[0].MicrophoneBadge);
        Assert.Null(vm.MicrophoneNoticeTitle);

        vm.MicrophoneMuted = true;
        vm.Refresh();
        Assert.Equal(MicrophoneBadge.Muted, vm.Senders[0].MicrophoneBadge);

        vm.Senders[0].MicrophoneEnabled = false;
        vm.Refresh();
        Assert.Equal(MicrophoneBadge.None, vm.Senders[0].MicrophoneBadge);
    }

    [Theory]
    [InlineData(new[] { SenderState.Idle, SenderState.Idle }, NoticeKind.Silence)]
    [InlineData(new[] { SenderState.Disconnected, SenderState.Disconnected }, NoticeKind.NoSignal)]
    [InlineData(new[] { SenderState.Idle, SenderState.Active }, NoticeKind.None)]
    [InlineData(new[] { SenderState.Disconnected, SenderState.Idle }, NoticeKind.None)]
    [InlineData(new SenderState[0], NoticeKind.None)]
    public void Aviso_de_silencio_ou_sem_sinal_so_quando_todos_os_emissores_estao_no_mesmo_estado(SenderState[] estados, NoticeKind esperado) =>
        Assert.Equal(esperado, ReceiveViewModel.NoticeFor(estados));

    [Fact]
    public void Emissores_em_silencio_mostram_o_aviso_do_mockup()
    {
        var vm = Novo();
        vm.ToggleReceptionCommand.Execute(null);
        Ping(Chave(1, 1), _agora); // só ping: a entrada nasce Idle
        vm.Refresh();

        Assert.Equal(NoticeKind.Silence, vm.Notice);
        Assert.Equal("Emissores em silêncio", vm.NoticeTitle);
        Assert.Equal("É normal quando o outro dispositivo não está tocando nada. O áudio volta sozinho assim que algo tocar.", vm.NoticeText);
    }

    [Fact]
    public void Saida_sem_dispositivo_avisa_e_diz_onde_toca_quando_toca()
    {
        var vm = Novo();
        Assert.Null(vm.OutputStatusText);

        vm.ToggleReceptionCommand.Execute(null);
        _rig.Outputs.Single().State = OutputState.NoOutput;
        _rig.Outputs.Single().DeviceName = null;
        vm.Refresh();
        Assert.Null(vm.OutputNoticeTitle); // abrindo: a saída abre em outra thread e o aviso vermelho não pode piscar ao iniciar
        Assert.Equal("Abrindo a saída", vm.OutputStatusText);

        _agora += (long)((ReceiveViewModel.OutputGraceSeconds + 0.1) * Stopwatch.Frequency);
        vm.Refresh();
        Assert.Equal("Saída de áudio desconectada", vm.OutputNoticeTitle);
        Assert.Equal("O EarMerge volta a tocar assim que ela for reconectada. Para usar outra saída, escolha-a na lista de saída de áudio.", vm.OutputNoticeText);
        Assert.Equal("Sem saída aberta", vm.OutputStatusText);

        _rig.Outputs.Single().State = OutputState.Playing;
        _rig.Outputs.Single().DeviceName = "Fone";
        vm.Refresh();
        Assert.Null(vm.OutputNoticeTitle);
        Assert.Equal("Tocando em Fone", vm.OutputStatusText);
    }

    [Fact]
    public void Medidor_do_microfone_vai_de_0_a_1()
    {
        var vm = Novo();
        Assert.Equal(0, vm.MicrophoneLevelUnit);
        Assert.Equal(0, vm.MicrophonePeakUnit);
    }

    [Fact]
    public void Copiar_avisa_o_leitor_de_tela_sem_mudar_a_area_de_transferencia_alem_do_IP()
    {
        var vm = Novo();
        vm.CopyAddressCommand.Execute(null);

        Assert.Equal(["192.168.0.10"], _copiado);
        Assert.Equal("Endereço copiado", vm.Announcement);

        _agora += 2 * Tps;
        vm.Refresh();
        Assert.Equal("Endereço copiado", vm.Announcement);
        _agora += 2 * Tps;
        vm.Refresh();
        Assert.Null(vm.Announcement);
    }
}
