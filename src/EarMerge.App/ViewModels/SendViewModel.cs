using System.Diagnostics;
using System.Globalization;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EarMerge.App.Services;
using EarMerge.Core;

namespace EarMerge.App.ViewModels;

/// <summary>Cor e ícone de uma linha de estado (Etapa 5, parte 1: o estado nunca é só cor, todo valor tem ícone e texto).</summary>
public enum StatusKind { Idle, Connecting, Active, Error, Warning }

/// <summary>Estado do microfone de retorno visto do Emissor (D5 da parte 3a; a galeria "estados do microfone" da Etapa 5, parte 2b).</summary>
public enum SendMicrophoneState { Disabled, Waiting, Transmitting, Refused, NoCable, OutputFailed }

/// <summary>
/// Tela Enviar, só a lógica (Etapa 6, parte 3a, D5 a D8). A página chama <see cref="Refresh"/> a no máximo 30 vezes por segundo, na thread da interface; a captura, o ping e o
/// observador de dispositivos rodam em outras threads e só gravam números e bandeiras que o <see cref="Refresh"/> lê. Os textos foram conferidos com os PNG da Etapa 5 (D11): onde o
/// mockup e este prompt diferem, o texto vem do prompt e o conflito está em <c>docs/etapa-6-resultados.md</c>. "Iniciar envio" SILENCIA a saída deste dispositivo (<see cref="SenderSession"/>).
/// </summary>
public sealed partial class SendViewModel : ObservableObject
{
    public const string AddressInvalidText = "IP inválido. Use quatro números de 0 a 255 separados por ponto, como 192.168.0.14.";
    public static string PortInvalidText => $"Porta inválida. Use um número de {AppSettings.MinPort} a {AppSettings.MaxPort}.";

    /// <summary>Segundos com a saída do "CABLE Input" fechada, com o retorno ligado e o laço não recusado, antes de aparecer "O retorno do microfone está parado" (a abertura leva cerca de meio segundo; escolha minha, como a da saída da tela Receber).</summary>
    public const double OutputGraceSeconds = 2;

    /// <summary>Segundos sem pacote de microfone novo para voltar de "transmitindo" a "aguardando" (escolha minha, sem fonte: o PC manda um pacote a cada 5 ms).</summary>
    public const double MicrophoneSilenceSeconds = 1;

    private readonly SenderSession _session;
    private readonly SettingsService _settings;
    private readonly DeviceCatalog _devices;
    private readonly Action<string> _openUri;
    private readonly Func<Task<bool>> _askInstallCable;
    private readonly Func<long> _clock;
    private readonly LevelSmoother _audioSmoother = new();
    private readonly LevelSmoother _microphoneSmoother = new();
    private int _devicesDirty = 1, _settingsDirty = 1;
    private bool _cableFound, _cableMissingShown, _addressFromMemory, _muteAbsentHidden;
    private int _lastSavedPort;
    private RttTracker? _rtt;
    private long _echoes, _echoAt, _idleSince, _micCount, _micAt, _micDownSince;

    public SendViewModel(SenderSession session, SettingsService settings, DeviceCatalog devices, Action<string> openUri, Func<Task<bool>> askInstallCable, Func<long>? clock = null)
    {
        _session = session;
        _settings = settings;
        _devices = devices;
        _openUri = openUri;
        _askInstallCable = askInstallCable;
        _clock = clock ?? Stopwatch.GetTimestamp;

        devices.Changed += () => Volatile.Write(ref _devicesDirty, 1);
        settings.Changed += () => Volatile.Write(ref _settingsDirty, 1);
        _addressFromMemory = settings.Current.PcAddress.Length > 0;
        PortText = settings.Current.Port.ToString(CultureInfo.InvariantCulture);
        AddressText = settings.Current.PcAddress;
        _lastSavedPort = settings.Current.Port;
        Refresh();
    }

    /// <summary>"Reduzir movimento" do Windows ligado: os medidores mostram cada leitura sem suavizar. A janela escreve aqui.</summary>
    public bool ReduceMotion { get; set; }

    // Campos ----------------------------------------------------------------------------------------------------------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHowTo))]
    public partial string AddressText { get; set; } = "";

    [ObservableProperty]
    public partial string PortText { get; set; } = "";

    [ObservableProperty]
    public partial string? AddressError { get; private set; }

    [ObservableProperty]
    public partial string? PortError { get; private set; }

    /// <summary>"IP lembrado da última vez que o envio foi iniciado." Só enquanto o campo ainda tem o IP que veio das configurações.</summary>
    [ObservableProperty]
    public partial string? AddressHint { get; private set; }

    /// <summary>Os campos só podem ser editados com o envio parado (D7).</summary>
    [ObservableProperty]
    public partial bool FieldsEnabled { get; private set; } = true;

    partial void OnAddressTextChanged(string value)
    {
        _addressFromMemory = _addressFromMemory && value.Trim() == _settings.Current.PcAddress;
        Validate();
    }

    partial void OnPortTextChanged(string value) => Validate();

    private bool TryParse(out IPAddress address, out int port)
    {
        address = IPAddress.None;
        port = 0;
        var text = AddressText.Trim();
        if (text.Length == 0 || !AppSettings.IsValidAddress(text) || !IPAddress.TryParse(text, out var parsed)) return false;
        address = parsed;
        return int.TryParse(PortText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && AppSettings.IsValidPort(port);
    }

    private void Validate()
    {
        var address = AddressText.Trim();
        AddressError = AppSettings.IsValidAddress(address) ? null : AddressInvalidText;
        PortError = int.TryParse(PortText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) && AppSettings.IsValidPort(port) ? null : PortInvalidText;
        AddressHint = _addressFromMemory && address.Length > 0 ? "IP lembrado da última vez que o envio foi iniciado." : null;
        ToggleSendingCommand.NotifyCanExecuteChanged();
    }

    // Botão ------------------------------------------------------------------------------------------------------------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHowTo))]
    public partial SenderSessionState State { get; private set; }

    /// <summary>Cartão "Como conectar": só no estado vazio do mockup (envio parado, sem IP digitado).</summary>
    public bool ShowHowTo => State is SenderSessionState.Stopped && AddressText.Trim().Length == 0;

    /// <summary>Enviando ou ainda abrindo a captura: o botão vira "Parar envio".</summary>
    public bool IsRunning => State is SenderSessionState.Running or SenderSessionState.Starting;

    [ObservableProperty]
    public partial string ButtonText { get; private set; } = "Iniciar envio";

    /// <summary>Parar sempre vale. Iniciar só com IP preenchido e válido e porta válida (vazio vale na validação, mas não inicia: D7).</summary>
    public bool CanToggle => IsRunning || (AddressText.Trim().Length > 0 && AddressError is null && PortError is null);

    partial void OnStateChanged(SenderSessionState value)
    {
        OnPropertyChanged(nameof(IsRunning));
        FieldsEnabled = !IsRunning;
        ToggleSendingCommand.NotifyCanExecuteChanged();
    }

    // Concorrente: durante "Iniciando a captura" o botão já diz "Parar envio" e tem de poder cancelar a abertura.
    [RelayCommand(CanExecute = nameof(CanToggle), AllowConcurrentExecutions = true)]
    private async Task ToggleSending()
    {
        if (IsRunning)
        {
            _session.Stop();
            Refresh();
            return;
        }

        await StartAsync();
    }

    /// <summary>Para e inicia de novo (o botão "Tentar de novo" das faixas).</summary>
    [RelayCommand]
    private async Task Retry()
    {
        _session.Stop();
        await StartAsync();
    }

    private async Task StartAsync()
    {
        if (!TryParse(out var address, out var port)) return;
        var startTask = _session.StartAsync(address, port);
        Refresh(); // mostra "Iniciando a captura" enquanto a captura abre
        await startTask;
        // Parar durante "Iniciando" e iniciar de novo com outro destino faz esta chamada antiga ver a execução nova rodando: só grava se o destino dos campos é o dela.
        if (_session.State == SenderSessionState.Running && TryParse(out var current, out var currentPort) && current.Equals(address) && currentPort == port)
        {
            // D7: grava o IP e a porta só quando o envio iniciou, nunca a cada tecla.
            var ip = address.ToString();
            _addressFromMemory = false;
            _settings.Update(s => s with { PcAddress = ip, Port = port });
        }

        Refresh();
    }

    // Faixas (avisos) --------------------------------------------------------------------------------------------------

    [ObservableProperty]
    public partial string? ErrorTitle { get; private set; }

    [ObservableProperty]
    public partial string? ErrorText { get; private set; }

    /// <summary>A captura parou: oferece abrir as configurações de som.</summary>
    [ObservableProperty]
    public partial bool ErrorOffersSound { get; private set; }

    [ObservableProperty]
    public partial string? NoResponseTitle { get; private set; }

    [ObservableProperty]
    public partial string? NoResponseText { get; private set; }

    [ObservableProperty]
    public partial string? MuteWarningTitle { get; private set; }

    [ObservableProperty]
    public partial string? MuteWarningText { get; private set; }

    /// <summary>Aviso calmo (informação, não alerta): a pendência do mudo é só de saída desconectada, que o app devolve quando ela voltar.</summary>
    [ObservableProperty]
    public partial string? MuteAbsentTitle { get; private set; }

    [ObservableProperty]
    public partial string? MuteAbsentText { get; private set; }

    [ObservableProperty]
    public partial string? SettingsWarning { get; private set; }

    // Conexão ----------------------------------------------------------------------------------------------------------

    [ObservableProperty]
    public partial string ConnectionText { get; private set; } = "Sem destino";

    [ObservableProperty]
    public partial StatusKind ConnectionKind { get; private set; } = StatusKind.Idle;

    [ObservableProperty]
    public partial string RttText { get; private set; } = "Ida e volta (RTT): -";

    [ObservableProperty]
    public partial ConnectionState Connection { get; private set; }

    // Áudio capturado --------------------------------------------------------------------------------------------------

    [ObservableProperty]
    public partial double AudioLevelUnit { get; private set; }

    [ObservableProperty]
    public partial double AudioPeakUnit { get; private set; }

    [ObservableProperty]
    public partial string AudioStatusText { get; private set; } = "";

    [ObservableProperty]
    public partial StatusKind AudioStatusKind { get; private set; } = StatusKind.Idle;

    /// <summary>Linha de apoio sob o estado: aviso de que o áudio só é capturado depois de iniciar, enviados e erros, ou o motivo do silêncio.</summary>
    [ObservableProperty]
    public partial string AudioDetailText { get; private set; } = "O áudio só é capturado depois de iniciar o envio.";

    [ObservableProperty]
    public partial string MuteNoteText { get; private set; } = "A saída deste dispositivo fica silenciada enquanto envia e o som volta ao parar.";

    [ObservableProperty]
    public partial bool AudioIdle { get; private set; }

    [ObservableProperty]
    public partial long PacketsSent { get; private set; }

    [ObservableProperty]
    public partial long SendErrors { get; private set; }

    // Microfone --------------------------------------------------------------------------------------------------------

    [ObservableProperty]
    public partial SendMicrophoneState Microphone { get; private set; } = SendMicrophoneState.Disabled;

    [ObservableProperty]
    public partial string MicrophoneStatusText { get; private set; } = "Microfone desativado";

    [ObservableProperty]
    public partial string MicrophoneButtonText { get; private set; } = "Ativar microfone";

    /// <summary>O botão só vale com o envio rodando: o retorno toca o buffer que o soquete do envio recebe. Sem envio, desligado (conflito com o estado "erro" do mockup, registrado).</summary>
    [ObservableProperty]
    public partial bool MicrophoneButtonEnabled { get; private set; }

    [ObservableProperty]
    public partial double MicrophoneLevelUnit { get; private set; }

    [ObservableProperty]
    public partial double MicrophonePeakUnit { get; private set; }

    [ObservableProperty]
    public partial string? MicrophoneNoticeTitle { get; private set; }

    [ObservableProperty]
    public partial string? MicrophoneNoticeText { get; private set; }

    /// <summary>A faixa do microfone oferece "Abrir configurações de som" (laço ou saída do cabo parada).</summary>
    [ObservableProperty]
    public partial bool NoticeOffersSound { get; private set; }

    /// <summary>A faixa do laço oferece a janela Som clássica (onde está o padrão de comunicação).</summary>
    [ObservableProperty]
    public partial bool NoticeOpensClassicSound { get; private set; }

    /// <summary>A faixa do microfone oferece as configurações de som novas (saída do cabo parada).</summary>
    [ObservableProperty]
    public partial bool NoticeOffersSettingsSound { get; private set; }

    /// <summary>A faixa do microfone oferece "Abrir página da VB-Audio" (cabo ausente).</summary>
    [ObservableProperty]
    public partial bool NoticeOffersCablePage { get; private set; }

    [ObservableProperty]
    public partial bool CableInstalled { get; private set; }

    [ObservableProperty]
    public partial string CableText { get; private set; } = "VB-Cable não instalado";

    [RelayCommand]
    private async Task ToggleMicrophone()
    {
        if (_session.Playback is not null)
        {
            _session.StopMicrophone();
            Refresh();
            return;
        }

        if (!_cableFound)
        {
            // D6: sem o cabo, o diálogo explica e só abre a página oficial; o retorno segue desativado.
            _cableMissingShown = true;
            if (await _askInstallCable()) OpenVirtualCablePage();
            Refresh();
            return;
        }

        _session.StartMicrophone();
        Refresh();
    }

    [RelayCommand]
    private void OpenSoundSettings() => _openUri("ms-settings:sound");

    /// <summary>Esconde o aviso calmo da saída desconectada. A pendência continua gravada e o som volta quando a saída reaparecer: só some o cartão, até o app abrir de novo ou o aviso deixar de valer.</summary>
    [RelayCommand]
    private void HideMuteAbsent()
    {
        _muteAbsentHidden = true;
        Refresh();
    }

    /// <summary>Janela Som clássica (<c>mmsys.cpl</c> da pasta do sistema, aba Reprodução): só nela se muda o dispositivo padrão de comunicação, que o texto do laço pede (S1k, 14/12/2026).</summary>
    [RelayCommand]
    private void OpenClassicSound() => _openUri(System.IO.Path.Combine(Environment.SystemDirectory, "mmsys.cpl")); // caminho completo: nome solto seria procurado na pasta atual e no PATH

    /// <summary>Abre SÓ a página oficial da VB-Audio (constante do Core), nunca um endereço lido da rede.</summary>
    [RelayCommand]
    private void OpenVirtualCablePage() => _openUri(VirtualCable.OfficialPage);

    // Atualização ------------------------------------------------------------------------------------------------------

    /// <summary>Atualiza tudo o que muda com o tempo. Só da thread da interface.</summary>
    public void Refresh()
    {
        _session.Poll();
        if (Interlocked.Exchange(ref _devicesDirty, 0) == 1) RescanCable();
        if (Interlocked.Exchange(ref _settingsDirty, 0) == 1) SyncSettings();

        var now = _clock();
        State = _session.State;
        ButtonText = IsRunning ? "Parar envio" : "Iniciar envio";
        SettingsWarning = _settings.LastSaveError is null ? null : "Não consegui gravar as configurações: o IP e a porta valem só até fechar o app.";

        SyncConnection(now);
        SyncAudio(now);
        SyncMicrophone(now);
        SyncNotices();
    }

    private void SyncSettings()
    {
        // A porta também se muda em Configurações (parte 3b): com o envio parado, o campo acompanha o valor gravado.
        var saved = _settings.Current.Port;
        if (saved == _lastSavedPort) return;
        _lastSavedPort = saved;
        if (!IsRunning) PortText = saved.ToString(CultureInfo.InvariantCulture);
    }

    private void RescanCable()
    {
        var scan = VirtualCable.Scan(_devices.ListOutputs(), _devices.ListMicrophones());
        _cableFound = scan.HasInput;
        if (_cableFound) _cableMissingShown = false;
        CableInstalled = _cableFound;
        CableText = _cableFound ? "VB-Cable instalado" : "VB-Cable não instalado";
    }

    private void SyncConnection(long now)
    {
        var rtt = _session.Rtt;
        if (!ReferenceEquals(rtt, _rtt))
        {
            _rtt = rtt;
            _echoes = 0;
            _echoAt = now;
        }

        switch (State)
        {
            case SenderSessionState.Starting:
                Connection = ConnectionState.Connecting;
                (ConnectionText, ConnectionKind, RttText) = ("Tentando conectar", StatusKind.Connecting, "Ida e volta (RTT): -");
                return;
            case SenderSessionState.Running when rtt is not null:
                if (rtt.EchoesReceived != _echoes)
                {
                    _echoes = rtt.EchoesReceived;
                    _echoAt = now;
                }

                var sinceEcho = _echoes == 0 ? (double?)null : (now - _echoAt) / (double)Stopwatch.Frequency;
                var rttMs = rtt.LastRttMs;
                Connection = SenderConnection.Evaluate(rtt.PingsSent, rtt.EchoesReceived, rttMs, sinceEcho);
                (ConnectionText, ConnectionKind, RttText) = Connection switch
                {
                    ConnectionState.Connected => ("Conectado", StatusKind.Active, $"Ida e volta (RTT): {FormatMs(rttMs)}"),
                    ConnectionState.NoResponse => ("Sem resposta do receptor", StatusKind.Idle, "Ida e volta (RTT): - (não medido)"),
                    _ => ("Tentando conectar", StatusKind.Connecting, "Ida e volta (RTT): -"),
                };
                return;
        }

        Connection = ConnectionState.Connecting;
        RttText = "Ida e volta (RTT): -";
        if (State == SenderSessionState.Error) (ConnectionText, ConnectionKind) = ("Envio parado", StatusKind.Error);
        else if (AddressText.Trim().Length == 0 || AddressError is not null) (ConnectionText, ConnectionKind) = ("Sem destino", StatusKind.Idle);
        else (ConnectionText, ConnectionKind) = ("Envio parado", StatusKind.Idle);
    }

    private void SyncAudio(long now)
    {
        var running = State == SenderSessionState.Running && _session.Pipeline is not null;
        var level = running ? _session.Pipeline!.TakeLevel() : default;
        AudioIdle = running && _session.Pipeline!.IsIdle;
        (AudioLevelUnit, AudioPeakUnit) = _audioSmoother.Update(ToUnit(level.Rms), ToUnit(level.Peak), now, ReduceMotion);

        PacketsSent = _session.Sent;
        SendErrors = _session.SendErrors;
        // Contadores ocultos por padrão (pedido do Marcos, S1b); a chave de Configurações os liga. Erro de envio acima de zero aparece sempre, para uma falha não passar calada.
        var show = _settings.Current.ShowPacketCounters;
        var sent = show ? $"Enviados: {PacketsSent.ToString("N0", SenderCardViewModel.Culture)} {(PacketsSent == 1 ? "pacote" : "pacotes")}" : "";
        var errors = show || SendErrors > 0 ? $"{SendErrors.ToString("N0", SenderCardViewModel.Culture)} {(SendErrors == 1 ? "erro" : "erros")} de envio" : "";
        var counters = string.Join(", ", new[] { sent, errors }.Where(t => t.Length > 0));

        if (!AudioIdle) _idleSince = 0;
        else if (_idleSince == 0) _idleSince = now;

        switch (State)
        {
            case SenderSessionState.Starting:
                (AudioStatusText, AudioStatusKind, AudioDetailText) = ("Iniciando a captura", StatusKind.Connecting, counters);
                break;
            case SenderSessionState.Running when AudioIdle:
                // O detector marca ocioso depois de 500 ms de silêncio: o tempo mostrado soma esses 500 ms ao tempo desde que a tela viu o silêncio.
                var seconds = Math.Max(1, (int)Math.Round((now - _idleSince) / (double)Stopwatch.Frequency + 0.5));
                (AudioStatusText, AudioStatusKind, AudioDetailText) = ("Silêncio neste dispositivo", StatusKind.Idle, $"Sem som há {seconds} s: o envio de áudio pausa sozinho e volta quando houver som. Não é erro.");
                break;
            case SenderSessionState.Running:
                (AudioStatusText, AudioStatusKind) = ("Enviando áudio", StatusKind.Active);
                AudioDetailText = Connection == ConnectionState.NoResponse ? string.Join(". ", new[] { counters, "O envio continua mesmo sem resposta do receptor." }.Where(t => t.Length > 0)) : counters;
                break;
            case SenderSessionState.Error:
                (AudioStatusText, AudioStatusKind, AudioDetailText) = ("Captura parada", StatusKind.Error, counters.Length > 0 ? $"{counters} antes de parar" : "");
                break;
            default:
                (AudioStatusText, AudioStatusKind, AudioDetailText) = ("", StatusKind.Idle, "O áudio só é capturado depois de iniciar o envio.");
                break;
        }

        var muteFailed = State == SenderSessionState.Running && !_session.MuteEngaged;
        MuteNoteText = muteFailed
            ? "O EarMerge não conseguiu silenciar a saída deste dispositivo: o som continua tocando aqui enquanto envia."
            : "A saída deste dispositivo fica silenciada enquanto envia e o som volta ao parar.";
    }

    private void SyncMicrophone(long now)
    {
        var playback = _session.Playback;
        var running = State == SenderSessionState.Running;
        MicrophoneButtonEnabled = running;
        MicrophoneButtonText = playback is null ? "Ativar microfone" : "Desativar microfone";

        var state = SendMicrophoneState.Disabled;
        Level level = default;
        if (playback is not null)
        {
            var sender = _session.Sender;
            var count = sender?.MicrophoneReceivedCount ?? 0;
            if (count != _micCount)
            {
                _micCount = count;
                _micAt = now;
            }

            var recent = count > 0 && (now - _micAt) / (double)Stopwatch.Frequency < MicrophoneSilenceSeconds;
            var playing = playback.OutputState == OutputState.Playing;
            if (playing) _micDownSince = 0;
            else if (_micDownSince == 0) _micDownSince = now;
            var graceOver = (now - _micDownSince) / (double)Stopwatch.Frequency >= OutputGraceSeconds;

            state = playback.Decision switch
            {
                CableReturnDecision.RefusedLoop => SendMicrophoneState.Refused,
                CableReturnDecision.NoCable => SendMicrophoneState.NoCable,
                CableReturnDecision.Play when !playing && graceOver => SendMicrophoneState.OutputFailed,
                CableReturnDecision.Play when playing && recent => SendMicrophoneState.Transmitting,
                _ => SendMicrophoneState.Waiting,
            };
            if (state == SendMicrophoneState.Transmitting) level = playback.Level;
        }
        else
        {
            _micDownSince = 0;
            _micCount = 0;
        }

        Microphone = state;
        (MicrophoneLevelUnit, MicrophonePeakUnit) = _microphoneSmoother.Update(ToUnit(level.Rms), ToUnit(level.Peak), now, ReduceMotion);
        MicrophoneStatusText = state switch
        {
            SendMicrophoneState.Disabled => "Microfone desativado",
            SendMicrophoneState.Transmitting => "Microfone transmitindo",
            SendMicrophoneState.Waiting => "Aguardando o receptor enviar o microfone",
            _ => "Retorno do microfone parado", // recusado, sem cabo ou saída parada: o motivo está na faixa logo abaixo (texto sem fonte no mockup)
        };

        (MicrophoneNoticeTitle, MicrophoneNoticeText) = state switch
        {
            SendMicrophoneState.Refused => ("Retorno do microfone recusado",
                "O CABLE Input está como dispositivo padrão de reprodução do Windows (de saída ou de comunicação), e o retorno formaria um laço de áudio. Abra a janela Som (botão ao lado) e, na aba Reprodução, escolha outro dispositivo como padrão e como padrão de comunicação. Depois, ative o microfone de novo."),
            SendMicrophoneState.NoCable => ("VB-Cable não instalado", "O retorno do microfone fica desligado até a instalação. O resto do app funciona normalmente."),
            SendMicrophoneState.OutputFailed => ("O retorno do microfone está parado", "O CABLE Input não abriu ou foi removido. O EarMerge tenta de novo quando o Windows avisar de uma mudança de dispositivo."),
            // Falha ao criar ou iniciar o retorno (texto sem fonte no mockup): sem isto o clique em "Ativar microfone" não faria nada visível.
            _ when running && playback is null && _session.MicrophoneError is not null => ("Não consegui ativar o retorno do microfone", "O EarMerge não conseguiu abrir o retorno no CABLE Input. Confira a saída do CABLE Input na janela Som e clique em Ativar microfone de novo."),
            _ when _cableMissingShown && !_cableFound => ("VB-Cable não instalado", "O retorno do microfone fica desligado até a instalação. O resto do app funciona normalmente."),
            _ => ((string?)null, (string?)null),
        };
        NoticeOffersSound = state is SendMicrophoneState.Refused or SendMicrophoneState.OutputFailed || (running && playback is null && _session.MicrophoneError is not null);
        NoticeOpensClassicSound = state is SendMicrophoneState.Refused;
        NoticeOffersSettingsSound = NoticeOffersSound && !NoticeOpensClassicSound;
        NoticeOffersCablePage = MicrophoneNoticeTitle is not null && !NoticeOffersSound;
    }

    private void SyncNotices()
    {
        (ErrorTitle, ErrorText) = _session.Error switch
        {
            SenderError.CaptureStopped => ("A captura de áudio parou", "O dispositivo de saída foi desconectado ou mudou. Reconecte o fone ou escolha outra saída padrão no Windows e inicie o envio de novo."),
            SenderError.CaptureOpenFailed => ("Não consegui abrir a captura de áudio", "O Windows não deixou o EarMerge capturar o som deste dispositivo. Tente de novo; se continuar, feche outros programas de áudio."),
            SenderError.SocketFailed => ("Não consegui abrir o envio", "O EarMerge não conseguiu abrir a conexão com o receptor. Confira o IP e a porta e tente de novo."),
            SenderError.Other => ("Não consegui iniciar o envio", "Algo impediu o início. Tente de novo."),
            _ => ((string?)null, (string?)null),
        };
        ErrorOffersSound = _session.Error == SenderError.CaptureStopped;

        (NoResponseTitle, NoResponseText) = State == SenderSessionState.Running && Connection == ConnectionState.NoResponse
            ? ("O receptor não respondeu", $"Confira o IP e a porta e se o EarMerge está em Receptor no outro dispositivo. Se estiver tudo certo, libere a porta UDP {PortText.Trim()} no firewall do receptor.")
            : ((string?)null, (string?)null);

        // Pendência só de saída desconectada não é falha: o mudo fica gravado na saída e o app o devolve quando ela voltar (SenderSession.RetryPendingMutes). Alerta só se houver falha de verdade.
        var unrestored = _session.UnrestoredMutes;
        var pending = _session.UnrestoredDevices;
        var idle = State is not (SenderSessionState.Running or SenderSessionState.Starting);
        var absentOnly = idle && unrestored > 0 && pending.Count == unrestored && pending.All(p => p.Absent);

        (MuteWarningTitle, MuteWarningText) = (State, unrestored > 0 && !absentOnly, _session.MuteEngaged) switch
        {
            (SenderSessionState.Running, _, false) => ("Não consegui silenciar a saída deste dispositivo", "O envio funciona, mas o som continua tocando aqui também. Se precisar, silencie a saída à mão na janela Som do Windows."),
            (not (SenderSessionState.Running or SenderSessionState.Starting), true, _) => ("O som deste dispositivo pode continuar mudo", "Não consegui devolver o som. Abra o EarMerge de novo para tentar outra vez ou tire o mudo da saída no Windows."),
            _ => ((string?)null, (string?)null),
        };

        if (unrestored == 0 || pending.Any(p => !p.Absent)) _muteAbsentHidden = false; // escondido só enquanto restar pendência de saída desconectada; sumiu ou virou falha, o próximo caso aparece de novo

        if (absentOnly && !_muteAbsentHidden)
        {
            var names = string.Join(", ", pending.Select(p => p.Name).Where(n => n.Length > 0).Distinct());
            (MuteAbsentTitle, MuteAbsentText) = ("Uma saída está desconectada e ficou muda",
                $"O som de {(names.Length > 0 ? names : "uma saída")} ficou mudo no último envio. O EarMerge devolve o som quando ela reconectar, com o app aberto. Se não for usar essa saída agora, pode ocultar este aviso: a pendência continua e o som volta do mesmo jeito.");
        }
        else
        {
            (MuteAbsentTitle, MuteAbsentText) = (null, null);
        }
    }

    private static string FormatMs(double? ms) => ms is null ? "-" : ms.Value < 1 ? "menos de 1 ms" : $"{Math.Round(ms.Value).ToString("N0", SenderCardViewModel.Culture)} ms";

    private static double ToUnit(float linear) => float.IsNaN(linear) ? 0 : LevelMeter.ToUnit(LevelMeter.ToDbfs(Math.Max(linear, 0f)));
}
