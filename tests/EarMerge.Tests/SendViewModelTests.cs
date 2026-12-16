using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.Tests;

/// <summary>Tela Enviar montada com os falsos da parte 3a: sessão com UDP real em 127.0.0.1, captura, retorno e mudo falsos, relógio virtual, lista de dispositivos falsa.</summary>
internal sealed class SendRig : IDisposable
{
    private static readonly long TicksPerMs = Stopwatch.Frequency / 1000;
    public SenderRig Rig { get; } = new();
    public FakeStore Store { get; } = new();
    public SettingsService Settings { get; }
    public List<AudioEndpoint> Outputs { get; } = [new("saida-1", "Alto-falantes (Realtek)", EndpointKind.Speakers, true), new("cabo-in", "CABLE Input (VB-Audio Virtual Cable)", EndpointKind.Speakers)];
    public List<AudioEndpoint> Microphones { get; } = [new("mic-1", "Microfone (Realtek)", EndpointKind.Microphone, true), new("cabo-out", "CABLE Output (VB-Audio Virtual Cable)", EndpointKind.Microphone)];
    public List<string> Opened { get; } = [];
    public int DialogCalls { get; private set; }
    public bool DialogAnswer { get; set; } = true;
    public long Now { get; set; } = Stopwatch.GetTimestamp();
    public DeviceCatalog Devices { get; }
    public SendViewModel Vm { get; }
    public int Port { get; } = SenderRig.FreePort();
    public UdpClient? Pc { get; private set; }

    public SendRig(string pcAddress = "", bool withCable = true)
    {
        if (!withCable)
        {
            Outputs.RemoveAt(1);
            Microphones.RemoveAt(1);
        }

        Settings = new SettingsService(Store, AppSettings.Defaults with { PcAddress = pcAddress, Port = Port });
        Devices = new DeviceCatalog(() => [.. Outputs], () => [.. Microphones], _ => new Nada());
        Vm = new SendViewModel(Rig.Session, Settings, Devices, Opened.Add, () =>
        {
            DialogCalls++;
            return Task.FromResult(DialogAnswer);
        }, () => Now);
    }

    private sealed class Nada : IDisposable
    {
        public void Dispose()
        {
        }
    }

    public async Task StartAsync(string address = "127.0.0.1")
    {
        Vm.AddressText = address;
        await Vm.ToggleSendingCommand.ExecuteAsync(null);
    }

    public void Advance(double seconds) => Now += (long)(seconds * Stopwatch.Frequency);

    /// <summary>Faz o "PC" mandar um pacote de microfone (canal 2) ao emissor, da porta e do IP de destino, como o receptor faria.</summary>
    public void PcSendsMicrophone(int packets = 3)
    {
        Pc ??= new UdpClient(new IPEndPoint(IPAddress.Loopback, Port));
        var builder = new PacketBuilder(PacketChannel.Microphone);
        var payload = new byte[PcmBlockFragmenter.BlockBytes];
        var packet = new byte[PacketBuilder.MaxPacketBytes];
        for (var i = 0; i < packets; i++)
        {
            var length = builder.Build(payload, packet);
            Pc.Send(packet, length, new IPEndPoint(IPAddress.Loopback, Rig.Session.Sender!.LocalPort));
        }

        var until = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 2;
        while (Rig.Session.Sender!.MicrophoneReceivedCount < packets && Stopwatch.GetTimestamp() < until) Thread.Sleep(5);
    }

    public void ControlEcho()
    {
        var rtt = Rig.Session.Rtt!;
        var id = rtt.OnPingSent();
        var sent = Stopwatch.GetTimestamp();
        Assert.True(rtt.OnEcho(new ControlMessage(ControlType.Echo, id, sent, ControlMessage.RttNotMeasured), sent + 6 * TicksPerMs));
    }

    public void Dispose()
    {
        Pc?.Dispose();
        Vm.ToggleSendingCommand.Cancel();
        Rig.Dispose();
        Devices.Dispose();
    }
}

public class SendViewModelTests
{
    [Theory]
    [InlineData("192.168.0")]
    [InlineData("abc")]
    [InlineData("192.168.0.256")]
    [InlineData("1.2.3.4.5")]
    public void Ip_invalido_mostra_a_mensagem_e_desabilita_iniciar(string text)
    {
        using var s = new SendRig();
        s.Vm.AddressText = text;
        Assert.Equal(SendViewModel.AddressInvalidText, s.Vm.AddressError);
        Assert.False(s.Vm.ToggleSendingCommand.CanExecute(null));
    }

    [Fact]
    public void Ip_vazio_vale_mas_nao_deixa_iniciar()
    {
        using var s = new SendRig();
        Assert.Null(s.Vm.AddressError);
        Assert.False(s.Vm.ToggleSendingCommand.CanExecute(null));
        Assert.Equal("Sem destino", s.Vm.ConnectionText);
    }

    [Theory]
    [InlineData("1023")]
    [InlineData("70000")]
    [InlineData("0")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("-5")]
    public void Porta_invalida_mostra_a_mensagem_e_desabilita_iniciar(string text)
    {
        using var s = new SendRig("192.168.0.14");
        s.Vm.PortText = text;
        Assert.Equal("Porta inválida. Use um número de 1024 a 65535.", s.Vm.PortError);
        Assert.False(s.Vm.ToggleSendingCommand.CanExecute(null));
    }

    [Fact]
    public void Ip_e_porta_validos_habilitam_iniciar_e_limpam_os_erros()
    {
        using var s = new SendRig();
        s.Vm.AddressText = "192.168.0.14";
        s.Vm.PortText = "45555";
        Assert.Null(s.Vm.AddressError);
        Assert.Null(s.Vm.PortError);
        Assert.True(s.Vm.ToggleSendingCommand.CanExecute(null));
    }

    [Fact]
    public void O_ip_lembrado_aparece_com_a_dica_e_some_ao_editar()
    {
        using var s = new SendRig("192.168.0.14");
        Assert.Equal("192.168.0.14", s.Vm.AddressText);
        Assert.Equal("IP lembrado da última vez que o envio foi iniciado.", s.Vm.AddressHint);
        s.Vm.AddressText = "192.168.0.15";
        Assert.Null(s.Vm.AddressHint);
    }

    [Fact]
    public async Task Iniciar_com_sucesso_grava_o_ip_e_a_porta_uma_vez_e_trava_os_campos()
    {
        using var s = new SendRig();
        s.Vm.AddressText = "127.0.0.1";
        s.Vm.AddressText = "127.0.0.1 "; // digitar não grava
        Assert.Empty(s.Store.Saved);

        await s.Vm.ToggleSendingCommand.ExecuteAsync(null);

        Assert.Equal(SenderSessionState.Running, s.Vm.State);
        Assert.Equal("Parar envio", s.Vm.ButtonText);
        Assert.False(s.Vm.FieldsEnabled);
        var saved = Assert.Single(s.Store.Saved);
        Assert.Equal("127.0.0.1", saved.PcAddress);
        Assert.Equal(s.Port, saved.Port);
    }

    [Fact]
    public async Task Falha_ao_iniciar_nao_grava_o_ip()
    {
        using var s = new SendRig();
        s.Rig.FailCreateCapture = true;

        await s.StartAsync();

        Assert.Equal(SenderSessionState.Error, s.Vm.State);
        Assert.Empty(s.Store.Saved);
        Assert.Equal("Não consegui abrir a captura de áudio", s.Vm.ErrorTitle);
        Assert.True(s.Vm.FieldsEnabled);
        Assert.Equal("Iniciar envio", s.Vm.ButtonText);
        Assert.Equal("Envio parado", s.Vm.ConnectionText);
    }

    [Fact]
    public async Task Parar_destrava_os_campos_e_devolve_o_mudo()
    {
        using var s = new SendRig();
        await s.StartAsync();

        await s.Vm.ToggleSendingCommand.ExecuteAsync(null);

        Assert.Equal(SenderSessionState.Stopped, s.Vm.State);
        Assert.True(s.Vm.FieldsEnabled);
        Assert.False(s.Rig.Devices.Muted["fone"]);
    }

    [Fact]
    public async Task Iniciando_mostra_tentando_conectar_e_iniciando_a_captura()
    {
        using var s = new SendRig();
        s.Rig.CaptureGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Vm.AddressText = "127.0.0.1";

        var start = s.Vm.ToggleSendingCommand.ExecuteAsync(null);

        Assert.Equal(SenderSessionState.Starting, s.Vm.State);
        Assert.Equal("Parar envio", s.Vm.ButtonText);
        Assert.Equal("Tentando conectar", s.Vm.ConnectionText);
        Assert.Equal(StatusKind.Connecting, s.Vm.ConnectionKind);
        Assert.Equal("Iniciando a captura", s.Vm.AudioStatusText);
        Assert.False(s.Vm.FieldsEnabled);
        s.Rig.CaptureGate.SetResult();
        await start;
        Assert.Equal(SenderSessionState.Running, s.Vm.State);
    }

    [Fact]
    public async Task Parar_envio_funciona_enquanto_a_captura_ainda_abre()
    {
        using var s = new SendRig();
        s.Rig.CaptureGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Vm.AddressText = "127.0.0.1";
        var start = s.Vm.ToggleSendingCommand.ExecuteAsync(null);
        Assert.Equal(SenderSessionState.Starting, s.Vm.State);
        Assert.True(s.Vm.ToggleSendingCommand.CanExecute(null), "o botão 'Parar envio' não pode ficar desligado enquanto a captura abre");

        s.Vm.ToggleSendingCommand.Execute(null);
        s.Rig.CaptureGate.SetResult();
        await start;

        Assert.Equal(SenderSessionState.Stopped, s.Vm.State);
        Assert.Empty(s.Store.Saved);
        Assert.False(s.Rig.Devices.Muted["fone"]);
    }

    [Fact]
    public async Task Sem_eco_ainda_tentando_depois_conectado_com_o_rtt()
    {
        using var s = new SendRig();
        await s.StartAsync();
        Assert.Equal("Tentando conectar", s.Vm.ConnectionText);
        Assert.Equal("Ida e volta (RTT): -", s.Vm.RttText);

        s.ControlEcho();
        s.Vm.Refresh();

        Assert.Equal("Conectado", s.Vm.ConnectionText);
        Assert.Equal(StatusKind.Active, s.Vm.ConnectionKind);
        Assert.Equal("Ida e volta (RTT): 6 ms", s.Vm.RttText);
        Assert.Null(s.Vm.NoResponseTitle);
    }

    [Fact]
    public async Task Cinco_pings_sem_eco_e_sem_resposta_com_a_faixa_e_o_envio_continua()
    {
        using var s = new SendRig();
        await s.StartAsync();
        for (var i = 0; i < RttTracker.MissedPingsBeforeReset; i++) s.Rig.Session.Rtt!.OnPingSent();

        s.Vm.Refresh();

        Assert.Equal("Sem resposta do receptor", s.Vm.ConnectionText);
        Assert.Equal("Ida e volta (RTT): - (não medido)", s.Vm.RttText);
        Assert.Equal("O receptor não respondeu", s.Vm.NoResponseTitle);
        Assert.Contains($"libere a porta UDP {s.Port} no firewall do receptor", s.Vm.NoResponseText);
        Assert.Contains("O envio continua mesmo sem resposta do receptor.", s.Vm.AudioDetailText);
        Assert.Equal(SenderSessionState.Running, s.Vm.State); // D4: o áudio segue
    }

    [Fact]
    public async Task Eco_que_volta_depois_de_sem_resposta_limpa_a_faixa()
    {
        using var s = new SendRig();
        await s.StartAsync();
        for (var i = 0; i < RttTracker.MissedPingsBeforeReset; i++) s.Rig.Session.Rtt!.OnPingSent();
        s.Vm.Refresh();
        Assert.NotNull(s.Vm.NoResponseTitle);

        s.ControlEcho();
        s.Vm.Refresh();

        Assert.Equal("Conectado", s.Vm.ConnectionText);
        Assert.Null(s.Vm.NoResponseTitle);
    }

    [Fact]
    public async Task Audio_com_som_mostra_enviando_o_nivel_e_os_pacotes()
    {
        using var s = new SendRig();
        await s.StartAsync();
        var samples = new float[240 * 2 * 20];
        Array.Fill(samples, 0.5f);

        s.Rig.Captures[0].Raise(samples);
        s.Vm.Refresh();

        Assert.Equal("Enviando áudio", s.Vm.AudioStatusText);
        Assert.Equal(StatusKind.Active, s.Vm.AudioStatusKind);
        Assert.False(s.Vm.AudioIdle);
        Assert.True(s.Vm.AudioLevelUnit > 0.5 && s.Vm.AudioLevelUnit <= 1, $"nível {s.Vm.AudioLevelUnit}");
        Assert.True(s.Vm.PacketsSent > 0);
        Assert.Equal("", s.Vm.AudioDetailText); // contadores ocultos por padrão (pedido do Marcos, S1b)

        s.Settings.Update(x => x with { ShowPacketCounters = true });
        s.Vm.Refresh();
        Assert.Contains("Enviados:", s.Vm.AudioDetailText);
        Assert.Contains("0 erros de envio", s.Vm.AudioDetailText);

        s.Settings.Update(x => x with { ShowPacketCounters = false });
        s.Vm.Refresh();
        Assert.Equal("", s.Vm.AudioDetailText);
    }

    [Fact]
    public async Task Erro_de_envio_acima_de_zero_aparece_mesmo_com_os_contadores_ocultos()
    {
        using var s = new SendRig();
        await s.StartAsync();
        s.Vm.Refresh();
        Assert.Equal("", s.Vm.AudioDetailText);

        for (var i = 0; i < 3; i++) Assert.False(s.Rig.Session.Sender!.Send(new byte[70000])); // maior que qualquer datagrama UDP: o soquete recusa e o erro é contado
        s.Vm.Refresh();

        Assert.Equal("3 erros de envio", s.Vm.AudioDetailText);
    }

    [Fact]
    public async Task Silencio_de_meio_segundo_vira_ocioso_com_o_texto_de_nao_e_erro()
    {
        using var s = new SendRig();
        await s.StartAsync();
        var silence = new float[240 * 2 * (SilenceDetector.DefaultSilentBlocksToIdle + 4)];

        s.Rig.Captures[0].Raise(silence);
        s.Vm.Refresh();
        s.Advance(11.5);
        s.Vm.Refresh();

        Assert.True(s.Vm.AudioIdle);
        Assert.Equal("Silêncio neste dispositivo", s.Vm.AudioStatusText);
        Assert.Equal(StatusKind.Idle, s.Vm.AudioStatusKind);
        Assert.Equal("Sem som há 12 s: o envio de áudio pausa sozinho e volta quando houver som. Não é erro.", s.Vm.AudioDetailText);
        Assert.Equal(0, s.Vm.AudioLevelUnit);
    }

    [Fact]
    public async Task Captura_que_cai_vira_erro_com_a_faixa_e_oferece_as_configuracoes_de_som()
    {
        using var s = new SendRig();
        await s.StartAsync();
        var samples = new float[240 * 2 * 10];
        Array.Fill(samples, 0.3f);
        s.Rig.Captures[0].Raise(samples);

        s.Rig.Captures[0].Fail(new InvalidOperationException("fone saiu"));
        s.Vm.Refresh();

        Assert.Equal(SenderSessionState.Error, s.Vm.State);
        Assert.Equal("A captura de áudio parou", s.Vm.ErrorTitle);
        Assert.True(s.Vm.ErrorOffersSound);
        Assert.Equal("Captura parada", s.Vm.AudioStatusText);
        Assert.Equal("", s.Vm.AudioDetailText); // sem contadores, nada a dizer "antes de parar"
        Assert.Equal("Iniciar envio", s.Vm.ButtonText);
        Assert.False(s.Rig.Devices.Muted["fone"]);
        s.Vm.OpenSoundSettingsCommand.Execute(null);
        Assert.Equal(["ms-settings:sound"], s.Opened);
    }

    [Fact]
    public async Task Tentar_de_novo_para_e_inicia_de_novo()
    {
        using var s = new SendRig();
        await s.StartAsync();
        s.Rig.Captures[0].Fail(new InvalidOperationException("fone saiu"));
        s.Vm.Refresh();
        Assert.Equal(SenderSessionState.Error, s.Vm.State);

        await s.Vm.RetryCommand.ExecuteAsync(null);

        Assert.Equal(SenderSessionState.Running, s.Vm.State);
        Assert.Null(s.Vm.ErrorTitle);
        Assert.Equal(2, s.Rig.Captures.Count);
    }

    [Fact]
    public async Task Mudo_nao_devolvido_avisa_depois_de_parar()
    {
        using var s = new SendRig();
        await s.StartAsync();
        s.Rig.Devices.FailUnmute = true;

        s.Vm.ToggleSendingCommand.Execute(null);
        s.Vm.Refresh();

        Assert.Equal("O som deste dispositivo pode continuar mudo", s.Vm.MuteWarningTitle);
    }

    [Fact]
    public async Task Mudo_nao_devolvido_por_falha_comum_continua_alerta_e_sem_aviso_calmo()
    {
        using var s = new SendRig();
        await s.StartAsync();
        s.Rig.Devices.FailUnmute = true;

        s.Vm.ToggleSendingCommand.Execute(null);
        s.Vm.Refresh();

        Assert.NotNull(s.Vm.MuteWarningTitle);
        Assert.Null(s.Vm.MuteAbsentTitle);
    }

    [Fact]
    public async Task Saida_desconectada_mostra_aviso_calmo_com_o_nome_e_sem_alerta()
    {
        using var s = new SendRig();
        s.Rig.Devices.Names["fone"] = "Fone de teste";
        await s.StartAsync();
        s.Rig.Devices.Absent = true;

        s.Vm.ToggleSendingCommand.Execute(null);
        s.Vm.Refresh();

        Assert.Null(s.Vm.MuteWarningTitle);
        Assert.Equal("Uma saída está desconectada e ficou muda", s.Vm.MuteAbsentTitle);
        Assert.Contains("Fone de teste", s.Vm.MuteAbsentText);
    }

    [Fact]
    public async Task Aviso_calmo_sem_nome_legivel_nunca_mostra_o_identificador()
    {
        using var s = new SendRig();
        await s.StartAsync();
        s.Rig.Devices.Absent = true;

        s.Vm.ToggleSendingCommand.Execute(null);
        s.Vm.Refresh();

        Assert.Contains("uma saída", s.Vm.MuteAbsentText);
        Assert.DoesNotContain("fone", s.Vm.MuteAbsentText); // "fone" é o identificador do falso
    }

    [Fact]
    public async Task Saida_que_volta_apaga_o_aviso_calmo()
    {
        using var s = new SendRig();
        await s.StartAsync();
        s.Rig.Devices.Absent = true;
        s.Vm.ToggleSendingCommand.Execute(null);
        s.Vm.Refresh();
        Assert.NotNull(s.Vm.MuteAbsentTitle);

        s.Rig.Devices.Absent = false;
        s.Rig.Session.RetryPendingMutes();
        s.Vm.Refresh();

        Assert.Null(s.Vm.MuteAbsentTitle);
        Assert.Null(s.Vm.MuteWarningTitle);
    }

    [Fact]
    public async Task Ocultar_aviso_esconde_o_cartao_mas_mantem_a_pendencia_e_o_retry()
    {
        using var s = new SendRig();
        await s.StartAsync();
        s.Rig.Devices.Absent = true;
        s.Vm.ToggleSendingCommand.Execute(null);
        s.Vm.Refresh();
        Assert.NotNull(s.Vm.MuteAbsentTitle);

        s.Vm.HideMuteAbsentCommand.Execute(null);

        Assert.Null(s.Vm.MuteAbsentTitle);
        Assert.Null(s.Vm.MuteWarningTitle); // sumiu o aviso calmo e não virou alerta
        Assert.NotEmpty(s.Rig.Store.Disk); // a pendência continua gravada

        s.Vm.Refresh();
        Assert.Null(s.Vm.MuteAbsentTitle); // fica escondido nas atualizações seguintes

        s.Rig.Devices.Absent = false; // o fone volta: o som é devolvido do mesmo jeito
        Assert.Equal(0, s.Rig.Session.RetryPendingMutes());
        Assert.False(s.Rig.Devices.Muted["fone"]);
        Assert.Empty(s.Rig.Store.Disk);
    }

    [Fact]
    public async Task Aviso_ocultado_volta_quando_aparece_uma_pendencia_nova()
    {
        using var s = new SendRig();
        await s.StartAsync();
        s.Rig.Devices.Absent = true;
        s.Vm.ToggleSendingCommand.Execute(null);
        s.Vm.Refresh();
        s.Vm.HideMuteAbsentCommand.Execute(null);
        s.Rig.Devices.Absent = false;
        s.Rig.Session.RetryPendingMutes(); // a pendência acabou
        s.Vm.Refresh();

        await s.StartAsync(); // outro envio e outra saída ausente
        s.Rig.Devices.Absent = true;
        s.Vm.ToggleSendingCommand.Execute(null);
        s.Vm.Refresh();

        Assert.NotNull(s.Vm.MuteAbsentTitle);
    }

    [Fact]
    public async Task Saida_nao_silenciada_muda_a_nota_sob_o_medidor()
    {
        using var s = new SendRig();
        s.Rig.Devices.Default = null; // sem saída padrão: a guarda não silencia nada
        await s.StartAsync();

        Assert.False(s.Rig.Session.MuteEngaged);
        Assert.Contains("não conseguiu silenciar", s.Vm.MuteNoteText);
        Assert.Equal("Não consegui silenciar a saída deste dispositivo", s.Vm.MuteWarningTitle);
    }

    [Fact]
    public void Porta_mudada_em_configuracoes_aparece_no_campo_com_o_envio_parado()
    {
        using var s = new SendRig();
        s.Settings.Update(x => x with { Port = 50123 });
        s.Vm.Refresh();
        Assert.Equal("50123", s.Vm.PortText);
    }

    // Microfone ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void Sem_envio_o_botao_do_microfone_fica_desligado_e_o_estado_e_desativado()
    {
        using var s = new SendRig();
        Assert.False(s.Vm.MicrophoneButtonEnabled);
        Assert.Equal(SendMicrophoneState.Disabled, s.Vm.Microphone);
        Assert.Equal("Microfone desativado", s.Vm.MicrophoneStatusText);
        Assert.Equal("Ativar microfone", s.Vm.MicrophoneButtonText);
        Assert.True(s.Vm.CableInstalled);
        Assert.Equal("VB-Cable instalado", s.Vm.CableText);
    }

    [Fact]
    public async Task Ativar_microfone_liga_o_retorno_e_fica_aguardando_o_pc()
    {
        using var s = new SendRig();
        await s.StartAsync();

        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);

        Assert.True(s.Vm.MicrophoneButtonEnabled);
        Assert.Equal("Desativar microfone", s.Vm.MicrophoneButtonText);
        Assert.Equal(SendMicrophoneState.Waiting, s.Vm.Microphone);
        Assert.Equal("Aguardando o receptor enviar o microfone", s.Vm.MicrophoneStatusText);
        Assert.Equal(0, s.Vm.MicrophoneLevelUnit);
        Assert.Equal(0, s.DialogCalls);
    }

    [Fact]
    public async Task Chegando_pacotes_do_microfone_fica_transmitindo_com_nivel_e_volta_a_aguardar_sem_eles()
    {
        using var s = new SendRig();
        await s.StartAsync();
        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);
        s.Rig.Playbacks[0].Level = new Level(0.4f, 0.2f);

        s.PcSendsMicrophone();
        s.Vm.Refresh();

        Assert.Equal(SendMicrophoneState.Transmitting, s.Vm.Microphone);
        Assert.Equal("Microfone transmitindo", s.Vm.MicrophoneStatusText);
        Assert.True(s.Vm.MicrophoneLevelUnit > 0);

        s.Advance(SendViewModel.MicrophoneSilenceSeconds + 0.5);
        s.Vm.Refresh();
        Assert.Equal(SendMicrophoneState.Waiting, s.Vm.Microphone);
    }

    [Fact]
    public async Task Falha_ao_ativar_o_retorno_mostra_a_faixa_em_vez_de_nao_fazer_nada()
    {
        using var s = new SendRig();
        await s.StartAsync();
        s.Rig.FailPlaybackStart = true;

        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);

        Assert.Equal(SendMicrophoneState.Disabled, s.Vm.Microphone);
        Assert.Equal("Não consegui ativar o retorno do microfone", s.Vm.MicrophoneNoticeTitle);
        Assert.True(s.Vm.NoticeOffersSound);

        s.Rig.FailPlaybackStart = false;
        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);
        Assert.Null(s.Vm.MicrophoneNoticeTitle);
        Assert.Equal(SendMicrophoneState.Waiting, s.Vm.Microphone);
    }

    [Fact]
    public async Task Desativar_microfone_desliga_o_retorno()
    {
        using var s = new SendRig();
        await s.StartAsync();
        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);

        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);

        Assert.True(s.Rig.Playbacks[0].Disposed);
        Assert.Equal(SendMicrophoneState.Disabled, s.Vm.Microphone);
        Assert.Equal("Ativar microfone", s.Vm.MicrophoneButtonText);
    }

    [Fact]
    public async Task Laco_do_cable_input_mostra_a_faixa_com_o_dispositivo_de_comunicacao()
    {
        using var s = new SendRig();
        await s.StartAsync();
        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);

        s.Rig.Playbacks[0].Decision = CableReturnDecision.RefusedLoop;
        s.Rig.Playbacks[0].OutputState = null;
        s.Vm.Refresh();

        Assert.Equal(SendMicrophoneState.Refused, s.Vm.Microphone);
        Assert.Equal("Retorno do microfone parado", s.Vm.MicrophoneStatusText);
        Assert.Equal("Retorno do microfone recusado", s.Vm.MicrophoneNoticeTitle);
        Assert.Contains("padrão de comunicação", s.Vm.MicrophoneNoticeText);
        Assert.Contains("ative o microfone de novo", s.Vm.MicrophoneNoticeText);
        Assert.DoesNotContain("chave", s.Vm.MicrophoneNoticeText); // a chave é do PC (Etapa 5, parte 2b)

        // S1k: o padrão de comunicação só se muda na janela Som clássica, não nas configurações novas.
        Assert.True(s.Vm.NoticeOpensClassicSound);
        Assert.False(s.Vm.NoticeOffersSettingsSound);
        s.Vm.OpenClassicSoundCommand.Execute(null);
        Assert.Equal([Path.Combine(Environment.SystemDirectory, "mmsys.cpl")], s.Opened); // caminho completo, nunca o nome solto
    }

    [Fact]
    public async Task Saida_do_cable_input_que_nao_abre_so_avisa_depois_da_carencia()
    {
        using var s = new SendRig();
        await s.StartAsync();
        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);
        s.Rig.Playbacks[0].OutputState = OutputState.NoOutput;

        s.Vm.Refresh();
        Assert.Equal(SendMicrophoneState.Waiting, s.Vm.Microphone); // abrindo
        s.Advance(SendViewModel.OutputGraceSeconds + 0.1);
        s.Vm.Refresh();

        Assert.Equal(SendMicrophoneState.OutputFailed, s.Vm.Microphone);
        Assert.Equal("O retorno do microfone está parado", s.Vm.MicrophoneNoticeTitle);
    }

    [Fact]
    public async Task Cable_removido_com_o_retorno_ligado_mostra_a_faixa_de_sem_vb_cable()
    {
        using var s = new SendRig();
        await s.StartAsync();
        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);

        s.Rig.Playbacks[0].Decision = CableReturnDecision.NoCable;
        s.Vm.Refresh();

        Assert.Equal(SendMicrophoneState.NoCable, s.Vm.Microphone);
        Assert.Equal("VB-Cable não instalado", s.Vm.MicrophoneNoticeTitle);
    }

    [Fact]
    public async Task Ativar_sem_o_cabo_abre_o_dialogo_e_so_abre_a_pagina_oficial_se_o_usuario_pedir()
    {
        using var s = new SendRig(withCable: false);
        await s.StartAsync();
        Assert.False(s.Vm.CableInstalled);
        Assert.Equal("VB-Cable não instalado", s.Vm.CableText);

        s.DialogAnswer = false;
        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);
        Assert.Equal(1, s.DialogCalls);
        Assert.Empty(s.Opened);
        Assert.Empty(s.Rig.Playbacks); // o retorno segue desativado
        Assert.Equal(SendMicrophoneState.Disabled, s.Vm.Microphone);
        Assert.Equal("VB-Cable não instalado", s.Vm.MicrophoneNoticeTitle);

        s.DialogAnswer = true;
        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);
        Assert.Equal([VirtualCable.OfficialPage], s.Opened);
    }

    [Fact]
    public async Task Cable_instalado_depois_atualiza_a_lista_e_some_a_faixa()
    {
        using var s = new SendRig(withCable: false);
        await s.StartAsync();
        s.DialogAnswer = false;
        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);
        Assert.NotNull(s.Vm.MicrophoneNoticeTitle);

        s.Outputs.Add(new("cabo-in", "CABLE Input (VB-Audio Virtual Cable)", EndpointKind.Speakers));
        s.Microphones.Add(new("cabo-out", "CABLE Output (VB-Audio Virtual Cable)", EndpointKind.Microphone));
        RaiseDevicesChanged(s);
        s.Vm.Refresh();

        Assert.True(s.Vm.CableInstalled);
        Assert.Null(s.Vm.MicrophoneNoticeTitle);
    }

    private static void RaiseDevicesChanged(SendRig s)
    {
        var field = typeof(DeviceCatalog).GetField("Changed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        ((Action?)field.GetValue(s.Devices))?.Invoke();
    }

    [Fact]
    public void Abrir_a_pagina_do_cabo_usa_so_a_constante_do_core()
    {
        using var s = new SendRig();
        s.Vm.OpenVirtualCablePageCommand.Execute(null);
        Assert.Equal(["https://vb-audio.com/Cable/"], s.Opened);
    }

    [Fact]
    public async Task Parar_o_envio_desliga_tambem_o_retorno_do_microfone()
    {
        using var s = new SendRig();
        await s.StartAsync();
        await s.Vm.ToggleMicrophoneCommand.ExecuteAsync(null);

        await s.Vm.ToggleSendingCommand.ExecuteAsync(null);

        Assert.True(s.Rig.Playbacks[0].Disposed);
        Assert.Equal(SendMicrophoneState.Disabled, s.Vm.Microphone);
        Assert.False(s.Vm.MicrophoneButtonEnabled);
    }
}
