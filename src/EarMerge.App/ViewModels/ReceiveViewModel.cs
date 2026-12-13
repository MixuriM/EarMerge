using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EarMerge.App.Services;
using EarMerge.Core;

namespace EarMerge.App.ViewModels;

/// <summary>Aviso de lista (Etapa 6, parte 2b): todos os emissores em silêncio ou todos sem sinal.</summary>
public enum NoticeKind { None, Silence, NoSignal }

/// <summary>
/// Outra rede do PC, para a linha com o nome da rede, o IP e a porta separados e o botão de copiar dela. <paramref name="Address"/> é só o IP;
/// <paramref name="Text"/> é a linha inteira ("Outra rede: Ethernet 192.168.0.20:45555"), usada como nome para a UI Automation.
/// </summary>
public sealed record OtherAddress(string Address, string Text, string Interface = "", int Port = 0)
{
    // O ItemsControl usa ToString() como nome do item na UI Automation (achado no smoke do app real: o Narrador leria "OtherAddress { Address = ... }").
    public override string ToString() => Text;
}

/// <summary>
/// Uma opção das listas de saída e microfone. <paramref name="Id"/> nulo é "padrão do Windows"; <paramref name="Available"/> falso é o dispositivo salvo que não está mais ativo.
/// <paramref name="Kind"/> escolhe o ícone (o "padrão do Windows" leva o tipo do dispositivo que é o padrão agora).
/// </summary>
public sealed record DeviceChoice(string? Id, string Name, bool Available = true, EndpointKind Kind = EndpointKind.Unknown);

/// <summary>
/// Tela Receber, só a lógica (Etapa 6, parte 2a, D10). A tela chama <see cref="Refresh"/> cerca de 30 vezes por segundo, na thread da interface (o temporizador é da parte 2b):
/// os avisos de outras threads (mudança de rede, de dispositivo, de configuração) só levantam uma bandeira, e a reconstrução das listas acontece dentro do <see cref="Refresh"/>.
/// Escolher saída ou microfone grava pelo <see cref="SettingsService"/> na hora (D6). Os textos de estado e de erro foram conferidos com o mockup na parte 2b (D11): onde diferiam, o mockup valeu.
/// </summary>
public sealed partial class ReceiveViewModel : ObservableObject
{
    public const string DefaultDeviceName = "Padrão do Windows";
    public const string UnavailableDeviceName = "Dispositivo indisponível";

    private readonly ReceiverSession _session;
    private readonly SettingsService _settings;
    private readonly LocalAddressProvider _addresses;
    private readonly DeviceCatalog _devices;
    private readonly Action<string> _copy;
    private readonly Func<long> _clock;
    private readonly Action<string>? _openUri;
    private readonly Dictionary<SenderKey, SenderCardViewModel> _cards = [];
    private int _addressesDirty = 1, _devicesDirty = 1;
    private bool _applying;
    private bool _wasEmpty = true;
    private long _announcedAt;
    private long _outputDownSince;

    /// <summary>Segundos que a saída pode ficar sem tocar, com a recepção rodando, antes de aparecer o aviso de saída desconectada (escolha minha: a abertura leva cerca de meio segundo, e a de um fone Bluetooth pode levar mais).</summary>
    public const double OutputGraceSeconds = 2;
    private readonly LevelSmoother _microphoneSmoother = new();

    public ReceiveViewModel(ReceiverSession session, SettingsService settings, LocalAddressProvider addresses, DeviceCatalog devices, Action<string> copy, Func<long>? clock = null, Action<string>? openUri = null)
    {
        _openUri = openUri;
        _session = session;
        _settings = settings;
        _addresses = addresses;
        _devices = devices;
        _copy = copy;
        _clock = clock ?? Stopwatch.GetTimestamp;

        addresses.Changed += () => Volatile.Write(ref _addressesDirty, 1);
        devices.Changed += () => Volatile.Write(ref _devicesDirty, 1);
        settings.Changed += () => Volatile.Write(ref _devicesDirty, 1);
        Refresh();
    }

    /// <summary>"Reduzir movimento" do Windows ligado: os medidores mostram cada leitura sem suavizar. A janela escreve aqui.</summary>
    public bool ReduceMotion { get; set; }

    public ObservableCollection<LocalAddress> Addresses { get; } = [];

    public ObservableCollection<DeviceChoice> Outputs { get; } = [];

    public ObservableCollection<DeviceChoice> Microphones { get; } = [];

    public ObservableCollection<SenderCardViewModel> Senders { get; } = [];

    /// <summary>As redes além da principal, com o texto pronto da linha e o IP para copiar.</summary>
    public ObservableCollection<OtherAddress> OtherAddresses { get; } = [];

    /// <summary>"192.168.0.14:45555": o que o usuário digita no emissor. Nulo sem rede. Copiar copia só o IP.</summary>
    [ObservableProperty]
    public partial string? AddressLine { get; private set; }

    [ObservableProperty]
    public partial string AddressLabel { get; private set; } = "";

    /// <summary>"Emissores (n)".</summary>
    [ObservableProperty]
    public partial string SendersTitle { get; private set; } = "Emissores (0)";

    public bool IsEmpty => Senders.Count == 0;

    [ObservableProperty]
    public partial string EmptyTitle { get; private set; } = "";

    [ObservableProperty]
    public partial string EmptyText { get; private set; } = "";

    /// <summary>Explicação do erro de iniciar, sob o título de <see cref="ErrorText"/>.</summary>
    [ObservableProperty]
    public partial string? ErrorHelp { get; private set; }

    [ObservableProperty]
    public partial NoticeKind Notice { get; private set; }

    [ObservableProperty]
    public partial string? NoticeTitle { get; private set; }

    [ObservableProperty]
    public partial string? NoticeText { get; private set; }

    /// <summary>Linha de estado sob o seletor de saída: onde toca, ou que não há saída aberta. Nula com a recepção parada.</summary>
    [ObservableProperty]
    public partial string? OutputStatusText { get; private set; }

    [ObservableProperty]
    public partial string? OutputNoticeTitle { get; private set; }

    [ObservableProperty]
    public partial string? OutputNoticeText { get; private set; }

    [ObservableProperty]
    public partial string MicrophoneStatusText { get; private set; } = "Fechado: nenhuma chave ligada";

    [ObservableProperty]
    public partial string? MicrophoneNoticeTitle { get; private set; }

    [ObservableProperty]
    public partial string? MicrophoneNoticeText { get; private set; }

    /// <summary>Medidor do microfone de 0 a 1 (decibéis de -60 a 0, sem mostrar dB).</summary>
    [ObservableProperty]
    public partial double MicrophoneLevelUnit { get; private set; }

    [ObservableProperty]
    public partial double MicrophonePeakUnit { get; private set; }

    /// <summary>Texto para a região viva do leitor de tela (por exemplo "Endereço copiado"). Zera antes de cada texto, para repetir o anúncio.</summary>
    [ObservableProperty]
    public partial string? Announcement { get; private set; }

    [ObservableProperty]
    public partial ReceiverState State { get; private set; }

    public bool IsRunning => State == ReceiverState.Running;

    [ObservableProperty]
    public partial string ButtonText { get; private set; } = "Iniciar recepção";

    [ObservableProperty]
    public partial string StatusText { get; private set; } = "Recepção parada";

    /// <summary>Texto do erro de iniciar (porta em uso ou negada), ou nulo.</summary>
    [ObservableProperty]
    public partial string? ErrorText { get; private set; }

    [ObservableProperty]
    public partial ReceiverError Error { get; private set; }

    /// <summary>Porta em uso (a de escuta com a recepção rodando, a das configurações fora disso).</summary>
    [ObservableProperty]
    public partial int Port { get; private set; }

    /// <summary>O IP que o usuário digita no emissor: o provável (rota padrão) ou o primeiro da lista. Nulo sem rede.</summary>
    [ObservableProperty]
    public partial string? PrimaryAddress { get; private set; }

    /// <summary>Aviso de que as configurações não foram gravadas (a escolha vale só até fechar o app), ou nulo.</summary>
    [ObservableProperty]
    public partial string? SettingsWarning { get; private set; }

    [ObservableProperty]
    public partial DeviceChoice? SelectedOutput { get; set; }

    [ObservableProperty]
    public partial DeviceChoice? SelectedMicrophone { get; set; }

    [ObservableProperty]
    public partial bool OutputPlaying { get; private set; }

    [ObservableProperty]
    public partial string? OutputDeviceName { get; private set; }

    [ObservableProperty]
    public partial bool MicrophoneMuted { get; set; }

    /// <summary>Há emissor com a chave do microfone ligada (o microfone só abre assim).</summary>
    [ObservableProperty]
    public partial bool MicrophoneWanted { get; private set; }

    [ObservableProperty]
    public partial bool MicrophoneOpen { get; private set; }

    /// <summary>"Microfone transmitindo": chave ligada e mudo desligado.</summary>
    [ObservableProperty]
    public partial bool MicrophoneSending { get; private set; }

    /// <summary>Motivo da falha do microfone, só enquanto alguma chave está ligada e a captura não abriu.</summary>
    [ObservableProperty]
    public partial MicrophoneFailureReason MicrophoneFailure { get; private set; }

    [ObservableProperty]
    public partial double MicrophoneLevelPeak { get; private set; }

    [ObservableProperty]
    public partial double MicrophoneLevelRms { get; private set; }

    partial void OnStateChanged(ReceiverState value) => OnPropertyChanged(nameof(IsRunning));

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (UiTrace.IsOn && e.PropertyName is { } name && !name.Contains("Level", StringComparison.Ordinal))
        {
            var value = GetType().GetProperty(name)?.GetValue(this)?.ToString();
            UiTrace.Write($"propriedade {name} = {(value is { Length: > 40 } ? value[..40] + "..." : value)}");
        }
    }

    partial void OnSelectedOutputChanged(DeviceChoice? value)
    {
        if (!_applying && value is not null) _settings.Update(s => s with { OutputDeviceId = value.Id });
    }

    partial void OnSelectedMicrophoneChanged(DeviceChoice? value)
    {
        if (!_applying && value is not null) _settings.Update(s => s with { MicrophoneId = value.Id });
    }

    partial void OnMicrophoneMutedChanged(bool value)
    {
        if (!_applying) _session.MicrophoneMuted = value;
    }

    [RelayCommand]
    private void ToggleReception()
    {
        var starting = _session.State != ReceiverState.Running;
        UiTrace.Begin(starting ? "clique em Iniciar recepção" : "clique em Parar recepção");
        var watch = Stopwatch.StartNew();
        if (!starting) _session.Stop();
        else _session.Start();
        UiTrace.Write($"{(starting ? "Start" : "Stop")}() levou {watch.Elapsed.TotalMilliseconds:F1} ms (estado agora {_session.State})");
        Refresh();
    }

    /// <summary>Copia o IP (sem a porta: o campo do emissor aceita só IPv4). Sem argumento copia o principal.</summary>
    [RelayCommand]
    private void CopyAddress(LocalAddress? address)
    {
        var text = address?.Address ?? PrimaryAddress;
        if (text is null) return;
        _copy(text);
        Announce("Endereço copiado");
    }

    // Zera antes de escrever, para o mesmo texto de novo levantar a mudança; some em 3 s (Refresh).
    private void Announce(string text)
    {
        Announcement = null;
        Announcement = text;
        _announcedAt = _clock();
    }

    /// <summary>Copia o IP de uma das outras redes.</summary>
    [RelayCommand]
    private void CopyOtherAddress(OtherAddress? other)
    {
        if (other is null) return;
        _copy(other.Address);
        Announce("Endereço copiado");
    }

    /// <summary>Abre a página de privacidade do microfone do Windows (aviso "Sem acesso ao microfone").</summary>
    [RelayCommand]
    private void OpenMicrophonePrivacySettings() => _openUri?.Invoke("ms-settings:privacy-microphone");

    /// <summary>Atualiza tudo o que muda com o tempo. Só da thread da interface.</summary>
    public void Refresh()
    {
        if (Interlocked.Exchange(ref _devicesDirty, 0) == 1) RebuildDevices();
        SyncSenders(); // antes da sessão: o texto de estado conta os emissores
        SyncSession(); // a porta pode mudar aqui: as linhas de endereço levam a porta e são refeitas
        if (Interlocked.Exchange(ref _addressesDirty, 0) == 1) RebuildAddresses();
        SyncMicrophone();
        SyncTexts();
        if (Announcement is not null && (_clock() - _announcedAt) / (double)Stopwatch.Frequency > 3) Announcement = null; // o aviso some da tela depois de 3 s
    }

    private void RebuildAddresses()
    {
        var list = _addresses.Addresses;
        Addresses.Clear();
        foreach (var address in list) Addresses.Add(address);
        PrimaryAddress = list.Count > 0 ? list[0].Address : null;

        AddressLine = PrimaryAddress is null ? null : $"{PrimaryAddress}:{Port}";
        AddressLabel = list.Count > 0 ? $"Endereço deste PC na rede {list[0].InterfaceName}, para digitar no emissor" : "Este PC não tem endereço de rede no momento.";
        OtherAddresses.Clear();
        foreach (var other in list.Skip(1)) OtherAddresses.Add(new OtherAddress(other.Address, $"Outra rede: {other.InterfaceName} {other.Address}:{Port}", other.InterfaceName, Port));
    }

    private void RebuildDevices()
    {
        _applying = true;
        try
        {
            var settings = _settings.Current;
            Fill(Outputs, _devices.ListOutputs(), settings.OutputDeviceId, v => SelectedOutput = v);
            Fill(Microphones, _devices.ListMicrophones(), settings.MicrophoneId, v => SelectedMicrophone = v);
        }
        finally
        {
            _applying = false;
        }
    }

    private static void Fill(ObservableCollection<DeviceChoice> target, IReadOnlyList<AudioEndpoint> found, string? savedId, Action<DeviceChoice> select)
    {
        var wanted = new List<DeviceChoice> { new(null, DefaultDeviceName, Kind: found.FirstOrDefault(d => d.IsDefault).Kind) };
        foreach (var device in found) wanted.Add(new DeviceChoice(device.Id, device.Name, Kind: device.Kind));

        // Dispositivo salvo que não está mais ativo: a escolha continua visível, marcada, em vez de parecer "padrão" enquanto a sessão tenta o dispositivo antigo.
        if (savedId is not null && wanted.All(c => c.Id != savedId)) wanted.Add(new DeviceChoice(savedId, UnavailableDeviceName, Available: false));

        // Lista igual à que já está na tela: não mexe. Abrir a saída e o microfone ao iniciar a recepção faz o Windows avisar de dispositivos, e refazer a lista (Clear) esvazia
        // a caixa por um quadro, que aparece como uma piscada.
        if (!target.SequenceEqual(wanted))
        {
            target.Clear();
            foreach (var choice in wanted) target.Add(choice);
        }

        select(target.First(c => c.Id == savedId));
    }

    private void SyncSession()
    {
        var state = _session.State;
        State = state;
        Error = _session.Error;
        var port = state == ReceiverState.Running ? _session.Port : _settings.Current.Port;
        if (port != Port) Volatile.Write(ref _addressesDirty, 1);
        Port = port;
        ButtonText = state == ReceiverState.Running ? "Parar recepção" : "Iniciar recepção";
        ErrorText = _session.Error switch
        {
            ReceiverError.PortInUse => $"A porta {Port} está em uso",
            ReceiverError.PortDenied => $"O Windows não deixou o EarMerge usar a porta {Port}",
            ReceiverError.Other => "Não consegui iniciar a recepção",
            _ => null,
        };
        ErrorHelp = _session.Error switch
        {
            ReceiverError.PortInUse => "Outro programa já usa esta porta. Feche esse programa ou escolha outra porta em Configurações.",
            ReceiverError.PortDenied => "O Windows bloqueou esta porta para o EarMerge. Escolha outra porta em Configurações.",
            ReceiverError.Other => "Algo impediu o início. Tente de novo ou escolha outra porta em Configurações.",
            _ => null,
        };
        SettingsWarning = _settings.LastSaveError is null ? null : "Não consegui gravar as configurações: a escolha vale só até fechar o app.";

        if (_session.MicrophoneMuted != MicrophoneMuted)
        {
            _applying = true;
            MicrophoneMuted = _session.MicrophoneMuted;
            _applying = false;
        }

        var output = _session.Output;
        OutputPlaying = output?.State == OutputState.Playing;
        OutputDeviceName = output?.DeviceName;
        StatusText = state switch
        {
            ReceiverState.Stopped => "Recepção parada",
            ReceiverState.Error => ErrorText ?? "Não consegui iniciar a recepção",
            _ => Senders.Count == 0 ? $"Escutando na porta {Port}, nenhum emissor ainda" : Senders.Count == 1 ? "Recebendo de 1 emissor" : $"Recebendo de {Senders.Count} emissores",
        };
    }

    private void SyncSenders()
    {
        var registry = _session.Registry;
        if (registry is null)
        {
            if (Senders.Count > 0) Senders.Clear();
            _cards.Clear();
            return;
        }

        var now = _clock();
        var statuses = registry.GetSnapshots(now, _session.Output?.LatencyMilliseconds ?? 0);

        // Sai quem expirou, pela chave. Quem está na frente da lista pode sair sem mexer nos outros cartões.
        for (var i = Senders.Count - 1; i >= 0; i--)
        {
            var card = Senders[i];
            if (Contains(statuses, card.Key)) continue;
            Senders.RemoveAt(i);
            _cards.Remove(card.Key);
        }

        foreach (var status in statuses)
        {
            if (!_cards.TryGetValue(status.Key, out var card))
            {
                card = new SenderCardViewModel(status.Key, (key, on) => _session.Registry?.SetMicrophone(key, on) ?? false);
                _cards[status.Key] = card;
                Senders.Add(card);
            }

            card.Update(status, registry.IsMicrophoneEnabled(status.Key), now, ReduceMotion);
        }
    }

    /// <summary>Todos os emissores em silêncio, ou todos sem sinal. Lista vazia ou mista não avisa: o estado de cada cartão já diz.</summary>
    public static NoticeKind NoticeFor(IReadOnlyList<SenderState> states)
    {
        if (states.Count == 0) return NoticeKind.None;
        if (states.All(s => s == SenderState.Idle)) return NoticeKind.Silence;
        return states.All(s => s == SenderState.Disconnected) ? NoticeKind.NoSignal : NoticeKind.None;
    }

    private static bool Contains(SenderStatus[] statuses, SenderKey key)
    {
        foreach (var status in statuses)
            if (status.Key == key) return true;
        return false;
    }

    private void SyncMicrophone()
    {
        var registry = _session.Registry;
        var microphone = _session.Microphone;
        MicrophoneWanted = registry?.AnyMicrophoneEnabled ?? false;
        MicrophoneOpen = microphone?.IsOpen ?? false;
        MicrophoneSending = _session.MicrophoneReturn?.IsSending ?? false;
        MicrophoneFailure = MicrophoneWanted && !MicrophoneOpen && microphone is not null ? microphone.FailureReason : MicrophoneFailureReason.None;
        var level = _session.MicrophoneReturn?.Level ?? default;
        MicrophoneLevelPeak = level.Peak;
        MicrophoneLevelRms = level.Rms;
        (MicrophoneLevelUnit, MicrophonePeakUnit) = _microphoneSmoother.Update(ToUnit(level.Rms), ToUnit(level.Peak), _clock(), ReduceMotion);

        var failure = MicrophoneFailure;
        MicrophoneStatusText = failure switch
        {
            MicrophoneFailureReason.AccessDenied => "Sem acesso ao microfone",
            MicrophoneFailureReason.DeviceUnavailable => "Microfone desconectado",
            MicrophoneFailureReason.Other => "Não consegui abrir o microfone",
            _ when !MicrophoneWanted => "Fechado: nenhuma chave ligada",
            _ when MicrophoneMuted => "Mudo: nenhum áudio sai",
            _ when MicrophoneOpen => "Capturando (chave de algum emissor ligada)",
            _ => "Abrindo o microfone",
        };
        (MicrophoneNoticeTitle, MicrophoneNoticeText) = failure switch
        {
            MicrophoneFailureReason.AccessDenied => ("Sem acesso ao microfone", "O Windows bloqueou o microfone para o EarMerge. Libere em Configurações do Windows, Privacidade e segurança, Microfone. Depois desligue e ligue a chave deste emissor."),
            MicrophoneFailureReason.DeviceUnavailable => ("Microfone desconectado", "O EarMerge volta a usar o microfone sozinho quando o dispositivo for reconectado."),
            MicrophoneFailureReason.Other => ("Não consegui abrir o microfone", "Desligue e ligue a chave do emissor. Se continuar, escolha outro microfone na lista."),
            _ => ((string?)null, (string?)null),
        };

        var badge = failure switch
        {
            MicrophoneFailureReason.AccessDenied => MicrophoneBadge.NoAccess,
            MicrophoneFailureReason.DeviceUnavailable => MicrophoneBadge.Disconnected,
            MicrophoneFailureReason.Other => MicrophoneBadge.Failed,
            _ when MicrophoneMuted => MicrophoneBadge.Muted,
            _ when MicrophoneSending => MicrophoneBadge.Sending,
            _ => MicrophoneBadge.None,
        };
        foreach (var card in Senders) card.MicrophoneBadge = card.MicrophoneEnabled ? badge : MicrophoneBadge.None;
    }

    private static double ToUnit(float linear) => float.IsNaN(linear) ? 0 : LevelMeter.ToUnit(LevelMeter.ToDbfs(Math.Max(linear, 0f)));

    // Textos que dependem de mais de um estado: lista vazia, aviso da lista e da saída.
    private void SyncTexts()
    {
        SendersTitle = $"Emissores ({Senders.Count})";
        var empty = Senders.Count == 0;
        if (empty != _wasEmpty)
        {
            _wasEmpty = empty;
            OnPropertyChanged(nameof(IsEmpty));
        }

        (EmptyTitle, EmptyText) = State switch
        {
            ReceiverState.Stopped => ("Recepção parada", $"Toque em Iniciar recepção. O PC passa a escutar os emissores na porta {Port}."),
            ReceiverState.Error => ("A recepção está parada", "Resolva o aviso acima e inicie a recepção de novo."),
            _ => ("Nenhum emissor conectado", $"No outro PC, abra o EarMerge, escolha Emissor e digite {PrimaryAddress ?? "o endereço deste PC"} com a porta {Port}."),
        };

        var states = new SenderState[Senders.Count];
        for (var i = 0; i < states.Length; i++) states[i] = Senders[i].State;
        Notice = State == ReceiverState.Running ? NoticeFor(states) : NoticeKind.None;
        (NoticeTitle, NoticeText) = Notice switch
        {
            NoticeKind.Silence => ("Emissores em silêncio", "É normal quando o outro PC não está tocando nada. O áudio volta sozinho assim que algo tocar."),
            NoticeKind.NoSignal => ("Emissores sem sinal", $"Nenhum pacote chegou há mais de 10 segundos. Confira se o emissor continua aberto, se os dois PCs estão na mesma rede e se o Firewall do Windows permite a porta {Port}."),
            _ => ((string?)null, (string?)null),
        };

        var running = State == ReceiverState.Running && _session.Output is not null;

        // A saída abre em outra thread (AudioOutput.Start só acorda a thread de abertura), então logo depois de Iniciar o estado ainda é "sem saída" por cerca de meio segundo. Mostrar o
        // aviso vermelho nesse intervalo era a piscada relatada ao clicar em Iniciar recepção (13/12/2026): o aviso só aparece depois de OutputGrace sem tocar.
        if (!running || OutputPlaying) _outputDownSince = 0;
        else if (_outputDownSince == 0) _outputDownSince = _clock();
        var opening = running && !OutputPlaying && (_clock() - _outputDownSince) / (double)Stopwatch.Frequency < OutputGraceSeconds;
        var disconnected = running && !OutputPlaying && !opening;

        OutputStatusText = !running ? null : OutputPlaying ? (OutputDeviceName is null ? "Tocando" : $"Tocando em {OutputDeviceName}") : opening ? "Abrindo a saída" : "Sem saída aberta";
        (OutputNoticeTitle, OutputNoticeText) = disconnected
            ? ("Saída de áudio desconectada", "O EarMerge volta a tocar assim que ela for reconectada. Para usar outra saída, escolha-a na lista de saída de áudio.")
            : ((string?)null, (string?)null);
    }
}
