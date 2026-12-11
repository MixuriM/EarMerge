using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EarMerge.App.Services;
using EarMerge.Core;

namespace EarMerge.App.ViewModels;

/// <summary>Uma opção das listas de saída e microfone. <paramref name="Id"/> nulo é "padrão do Windows"; <paramref name="Available"/> falso é o dispositivo salvo que não está mais ativo.</summary>
public sealed record DeviceChoice(string? Id, string Name, bool Available = true);

/// <summary>
/// Tela Receber, só a lógica (Etapa 6, parte 2a, D10). A tela chama <see cref="Refresh"/> cerca de 30 vezes por segundo, na thread da interface (o temporizador é da parte 2b):
/// os avisos de outras threads (mudança de rede, de dispositivo, de configuração) só levantam uma bandeira, e a reconstrução das listas acontece dentro do <see cref="Refresh"/>.
/// Escolher saída ou microfone grava pelo <see cref="SettingsService"/> na hora (D6). Os textos de estado e de erro são escolha do projeto, sem fonte: a parte 2b os confere com o mockup.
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
    private readonly Dictionary<SenderKey, SenderCardViewModel> _cards = [];
    private int _addressesDirty = 1, _devicesDirty = 1;
    private bool _applying;

    public ReceiveViewModel(ReceiverSession session, SettingsService settings, LocalAddressProvider addresses, DeviceCatalog devices, Action<string> copy, Func<long>? clock = null)
    {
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

    public ObservableCollection<LocalAddress> Addresses { get; } = [];

    public ObservableCollection<DeviceChoice> Outputs { get; } = [];

    public ObservableCollection<DeviceChoice> Microphones { get; } = [];

    public ObservableCollection<SenderCardViewModel> Senders { get; } = [];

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
        if (_session.State == ReceiverState.Running) _session.Stop();
        else _session.Start();
        Refresh();
    }

    /// <summary>Copia o IP (sem a porta: o campo do emissor aceita só IPv4). Sem argumento copia o principal.</summary>
    [RelayCommand]
    private void CopyAddress(LocalAddress? address)
    {
        var text = address?.Address ?? PrimaryAddress;
        if (text is not null) _copy(text);
    }

    /// <summary>Atualiza tudo o que muda com o tempo. Só da thread da interface.</summary>
    public void Refresh()
    {
        if (Interlocked.Exchange(ref _addressesDirty, 0) == 1) RebuildAddresses();
        if (Interlocked.Exchange(ref _devicesDirty, 0) == 1) RebuildDevices();
        SyncSenders(); // antes da sessão: o texto de estado conta os emissores
        SyncSession();
        SyncMicrophone();
    }

    private void RebuildAddresses()
    {
        var list = _addresses.Addresses;
        Addresses.Clear();
        foreach (var address in list) Addresses.Add(address);
        PrimaryAddress = list.Count > 0 ? list[0].Address : null;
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
        target.Clear();
        target.Add(new DeviceChoice(null, DefaultDeviceName));
        foreach (var device in found) target.Add(new DeviceChoice(device.Id, device.Name));

        // Dispositivo salvo que não está mais ativo: a escolha continua visível, marcada, em vez de parecer "padrão" enquanto a sessão tenta o dispositivo antigo.
        if (savedId is not null && target.All(c => c.Id != savedId)) target.Add(new DeviceChoice(savedId, UnavailableDeviceName, Available: false));
        select(target.First(c => c.Id == savedId));
    }

    private void SyncSession()
    {
        var state = _session.State;
        State = state;
        Error = _session.Error;
        Port = state == ReceiverState.Running ? _session.Port : _settings.Current.Port;
        ButtonText = state == ReceiverState.Running ? "Parar recepção" : "Iniciar recepção";
        ErrorText = _session.Error switch
        {
            ReceiverError.PortInUse => $"A porta {Port} já está em uso por outro programa.",
            ReceiverError.PortDenied => $"O Windows não deixou o EarMerge usar a porta {Port}.",
            ReceiverError.Other => "Não consegui iniciar a recepção.",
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
            ReceiverState.Error => ErrorText ?? "Não consegui iniciar a recepção.",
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

        var statuses = registry.GetSnapshots(_clock(), _session.Output?.LatencyMilliseconds ?? 0);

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

            card.Update(status, registry.IsMicrophoneEnabled(status.Key));
        }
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
    }
}
