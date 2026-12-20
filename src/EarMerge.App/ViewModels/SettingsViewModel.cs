using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EarMerge.App.Services;
using EarMerge.Core;

namespace EarMerge.App.ViewModels;

/// <summary>
/// Tela Configurações, só a lógica (Etapa 6, parte 3b). Chave, seleção e tema gravam na hora pelo <see cref="SettingsService"/>. Campo de texto (porta) e <c>NumberBox</c> (atraso) gravam 500 ms depois da última
/// mudança ou ao perder o foco, o que vier primeiro (D2). Valor inválido NUNCA é gravado: a mensagem aparece sob o campo e o valor salvo continua valendo; ao sair da tela, o campo volta ao valor salvo.
/// A página chama <see cref="Refresh"/> a cada 250 ms enquanto está visível (thread da interface); os avisos de outras threads só levantam bandeira. Saída e microfone usam a MESMA lista e o MESMO caminho de
/// gravação da tela Receber (<see cref="DeviceChoices"/>, <see cref="SettingsService"/>): a <c>ReceiverSession</c> troca o dispositivo com a recepção rodando e as duas telas se refletem pelo <c>Changed</c>.
/// Porta e atraso só valem na próxima vez que iniciar (a <c>ReceiverSession</c> lê os dois só ao iniciar), e a tela diz isso quando há sessão rodando. Textos sem fonte no mockup estão listados em docs/etapa-6-resultados.md.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    public static string PortInfoText => $"O Emissor e o Receptor precisam usar a mesma porta. A padrão é {PacketHeader.DefaultPort}.";
    public static string PortInvalidText => SendViewModel.PortInvalidText;
    public const string DelayInfoText = "De 20 a 40 ms, de 5 em 5 ms. Padrão: 30 ms.";
    public const string DelayInvalidText = "Atraso inválido. Use um valor de 20 a 40 ms, de 5 em 5.";
    public const string PortNoteText = "Vale na próxima vez que você iniciar.";
    public const string DelayNoteText = "Vale na próxima vez que você iniciar a recepção.";
    public const string DefaultDeviceName = "Seguir o padrão do Windows";
    public const string CopiedText = "Diagnóstico copiado";
    public const string CopyFailedText = "Não consegui copiar: outro programa está usando a área de transferência. Tente de novo.";
    public const string BuildFailedText = "Não consegui montar o diagnóstico. Tente de novo.";
    public const string OpenLogsFailedText = @"Não consegui abrir a pasta de logs. Ela fica em %APPDATA%\EarMerge\logs.";
    public const string SettingsWarningText = "Não consegui gravar as configurações: a escolha vale só até fechar o app.";

    /// <summary>Espera, em segundos, depois da última mudança de um campo digitado antes de gravar (D2).</summary>
    public const double DebounceSeconds = 0.5;

    private readonly SettingsService _settings;
    private readonly ReceiverSession _receiver;
    private readonly SenderSession _sender;
    private readonly DeviceCatalog _devices;
    private readonly ShellViewModel _shell;
    private readonly Action<AppTheme> _applyTheme;
    private readonly Func<string> _buildDiagnostic;
    private readonly Func<string, bool> _copy;
    private readonly Func<bool> _openLogs;
    private readonly Func<long> _clock;
    private int _devicesDirty = 1, _settingsDirty = 1;
    private bool _applying;
    private bool _portPending, _delayPending;
    private long _portTypedAt, _delayChangedAt, _announcedAt;

    public SettingsViewModel(SettingsService settings, ReceiverSession receiver, SenderSession sender, DeviceCatalog devices, ShellViewModel shell, Action<AppTheme> applyTheme,
        Func<string> buildDiagnostic, Func<string, bool> copy, Func<bool> openLogs, Func<long>? clock = null)
    {
        _settings = settings;
        _receiver = receiver;
        _sender = sender;
        _devices = devices;
        _shell = shell;
        _applyTheme = applyTheme;
        _buildDiagnostic = buildDiagnostic;
        _copy = copy;
        _openLogs = openLogs;
        _clock = clock ?? Stopwatch.GetTimestamp;

        devices.Changed += () => Volatile.Write(ref _devicesDirty, 1);
        settings.Changed += () =>
        {
            Volatile.Write(ref _devicesDirty, 1);
            Volatile.Write(ref _settingsDirty, 1);
        };
        shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellViewModel.Role)) OnPropertyChanged(nameof(IsReceiver));
            if (e.PropertyName is nameof(ShellViewModel.Role) or nameof(ShellViewModel.Page) or nameof(ShellViewModel.SettingsFromHome)) OnPropertyChanged(nameof(ShowReceiverSections));
        };
        ResetFields();
        Refresh();
    }

    /// <summary>Botão Voltar: volta à página do papel atual (o comando é do <see cref="ShellViewModel"/>).</summary>
    public IRelayCommand CloseSettingsCommand => _shell.CloseSettingsCommand;

    /// <summary>"Trocar a porta" da tela Receber pediu o foco no campo da porta (D3). A página foca o campo.</summary>
    public event Action? PortFocusRequested
    {
        add => _shell.PortFocusRequested += value;
        remove => _shell.PortFocusRequested -= value;
    }

    /// <summary>O papel é Receptor: só ele mostra Dispositivos e Atraso do receptor (decisão 5 da Etapa 5).</summary>
    public bool IsReceiver => _shell.Role == AppRole.Receiver;

    /// <summary>Dispositivos e Atraso aparecem para o Receptor e, nas Configurações abertas da Home, para todos (parte 3c, D6): cada seção traz o papel no título.</summary>
    public bool ShowReceiverSections => _shell.SettingsFromHome || IsReceiver;

    public ObservableCollection<DeviceChoice> Outputs { get; } = [];

    public ObservableCollection<DeviceChoice> Microphones { get; } = [];

    [ObservableProperty]
    public partial DeviceChoice? SelectedOutput { get; set; }

    [ObservableProperty]
    public partial DeviceChoice? SelectedMicrophone { get; set; }

    [ObservableProperty]
    public partial bool ShowPacketCounters { get; set; }

    /// <summary>"Mostrar a tela inicial ao abrir": a mesma opção da caixa da Home, uma só fonte (<see cref="AppSettings.ShowHomeOnStart"/>).</summary>
    [ObservableProperty]
    public partial bool ShowHomeOnStart { get; set; }

    [ObservableProperty]
    public partial string PortText { get; set; } = "";

    /// <summary>Mensagem de porta inválida, ou nulo. Só aparece depois do atraso de 500 ms ou de o campo perder o foco.</summary>
    [ObservableProperty]
    public partial string? PortError { get; private set; }

    /// <summary>"A porta N está em uso por outro programa...", enquanto a recepção falhou por isso nesta porta e a porta salva não mudou.</summary>
    [ObservableProperty]
    public partial string? PortInUseText { get; private set; }

    [ObservableProperty]
    public partial string? PortNote { get; private set; }

    /// <summary>Valor do <c>NumberBox</c> do atraso (nulo com o campo vazio ou ilegível).</summary>
    [ObservableProperty]
    public partial double? DelayValue { get; set; }

    [ObservableProperty]
    public partial string? DelayError { get; private set; }

    [ObservableProperty]
    public partial string? DelayNote { get; private set; }

    [ObservableProperty]
    public partial AppTheme Theme { get; private set; }

    /// <summary>"Não consegui gravar as configurações...", enquanto a última gravação falhou.</summary>
    [ObservableProperty]
    public partial string? SettingsWarning { get; private set; }

    /// <summary>"Diagnóstico copiado": região viva educada; some em 3 s.</summary>
    [ObservableProperty]
    public partial string? Announcement { get; private set; }

    /// <summary>Falha de copiar ou de abrir a pasta de logs (aviso, nunca exceção). Fica até a próxima tentativa que der certo.</summary>
    [ObservableProperty]
    public partial string? DiagnosticWarning { get; private set; }

    partial void OnShowHomeOnStartChanged(bool value)
    {
        if (!_applying) _settings.Update(s => s with { ShowHomeOnStart = value });
    }

    partial void OnShowPacketCountersChanged(bool value)
    {
        if (!_applying) _settings.Update(s => s with { ShowPacketCounters = value });
    }

    partial void OnSelectedOutputChanged(DeviceChoice? value)
    {
        if (!_applying && value is not null) _settings.Update(s => s with { OutputDeviceId = value.Id });
    }

    partial void OnSelectedMicrophoneChanged(DeviceChoice? value)
    {
        if (!_applying && value is not null) _settings.Update(s => s with { MicrophoneId = value.Id });
    }

    partial void OnPortTextChanged(string value)
    {
        if (_applying) return;
        _portPending = true;
        _portTypedAt = _clock();
    }

    partial void OnDelayValueChanged(double? value)
    {
        if (_applying) return;
        _delayPending = true;
        _delayChangedAt = _clock();
    }

    [RelayCommand]
    private void SelectTheme(AppTheme theme)
    {
        _settings.Update(s => s with { Theme = theme });
        _applyTheme(theme);
        Theme = theme;
    }

    [RelayCommand]
    private void CopyDiagnostic()
    {
        string text;
        try
        {
            text = _buildDiagnostic();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            DiagnosticWarning = BuildFailedText; // montar o texto nunca derruba a tela
            return;
        }

        if (!_copy(text))
        {
            DiagnosticWarning = CopyFailedText;
            return;
        }

        DiagnosticWarning = null;
        Announcement = null; // zera antes: o mesmo texto de novo levanta a mudança
        Announcement = CopiedText;
        _announcedAt = _clock();
    }

    [RelayCommand]
    private void OpenLogFolder() => DiagnosticWarning = _openLogs() ? null : OpenLogsFailedText;

    /// <summary>A porta perdeu o foco: grava já, se for válida (D2).</summary>
    public void PortLostFocus()
    {
        if (_portPending) CommitPort();
    }

    /// <summary>O atraso gravado, para o campo voltar a ele quando o texto sai incompleto (por exemplo "3").</summary>
    public int SavedDelayMs => _settings.Current.ReceiverDelayMs;

    /// <summary>
    /// O texto do campo do atraso mudou (a cada tecla). O <c>NumberBox</c> só passa o valor ao modelo quando perde o foco, e clicar num espaço vazio da tela não tira o foco do campo
    /// (G1h, 20/12/2026: o aviso de erro ficava na tela mesmo com 30 digitado). Texto que já é um atraso aceito vira o valor na hora e segue o caminho normal (grava depois de 500 ms e limpa o erro).
    /// Texto ainda inválido não faz nada: o aviso só aparece ao sair do campo.
    /// </summary>
    public void DelayTextEdited(string? text)
    {
        if (int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var ms) && AppSettings.IsValidDelay(ms) && DelayValue != ms)
            DelayValue = ms;
    }

    /// <summary>O <c>NumberBox</c> do atraso perdeu o foco: grava já, se for válido.</summary>
    public void DelayLostFocus()
    {
        if (_delayPending) CommitDelay();
    }

    /// <summary>A tela saiu de vista: o que está pendente e é válido é gravado, e campo com valor inválido volta ao valor salvo (D2).</summary>
    public void Leave()
    {
        if (_portPending) CommitPort();
        if (_delayPending) CommitDelay();
        ResetFields();
    }

    /// <summary>Atualiza tudo o que muda com o tempo. Só da thread da interface.</summary>
    public void Refresh()
    {
        var now = _clock();
        if (_portPending && Seconds(_portTypedAt, now) >= DebounceSeconds) CommitPort();
        if (_delayPending && Seconds(_delayChangedAt, now) >= DebounceSeconds) CommitDelay();
        if (Interlocked.Exchange(ref _devicesDirty, 0) == 1) RebuildDevices();
        if (Interlocked.Exchange(ref _settingsDirty, 0) == 1) SyncSettings();

        var current = _settings.Current;
        SettingsWarning = _settings.LastSaveError is null ? null : SettingsWarningText;
        PortInUseText = PortFailureText(current.Port);
        var senderBusy = _sender.State is SenderSessionState.Starting or SenderSessionState.Running;
        var receiving = _receiver.State == ReceiverState.Running;
        PortNote = receiving || senderBusy ? PortNoteText : null;
        DelayNote = receiving ? DelayNoteText : null;
        if (Announcement is not null && Seconds(_announcedAt, now) > 3) Announcement = null;
    }

    private string? PortFailureText(int savedPort)
    {
        if (_receiver.ErrorPort != savedPort) return null; // a porta já mudou, ou não há erro: o estado some
        return _receiver.Error switch
        {
            ReceiverError.PortInUse => $"A porta {savedPort} está em uso por outro programa. Escolha outra porta ou feche o programa que a usa.",
            ReceiverError.PortDenied => $"O Windows não deixou o EarMerge usar a porta {savedPort}. Escolha outra porta.",
            _ => null,
        };
    }

    private void CommitPort()
    {
        _portPending = false;
        if (int.TryParse(PortText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) && AppSettings.IsValidPort(port))
        {
            PortError = null;
            _settings.Update(s => s with { Port = port });
        }
        else
        {
            PortError = PortInvalidText; // nada é gravado: o valor salvo continua valendo
        }
    }

    private void CommitDelay()
    {
        _delayPending = false;
        if (DelayValue is { } value && value == Math.Floor(value) && AppSettings.IsValidDelay((int)value))
        {
            DelayError = null;
            _settings.Update(s => s with { ReceiverDelayMs = (int)value });
        }
        else
        {
            DelayError = DelayInvalidText;
        }
    }

    // Outro lugar (a tela Enviar) pode ter mudado a porta: o campo acompanha o valor salvo, a não ser que o usuário esteja digitando ou com erro na tela.
    private void SyncSettings()
    {
        var current = _settings.Current;
        _applying = true;
        try
        {
            ShowPacketCounters = current.ShowPacketCounters;
            ShowHomeOnStart = current.ShowHomeOnStart;
            Theme = current.Theme;
            if (!_portPending && PortError is null) PortText = current.Port.ToString(CultureInfo.InvariantCulture);
            if (!_delayPending && DelayError is null) DelayValue = current.ReceiverDelayMs;
        }
        finally
        {
            _applying = false;
        }
    }

    private void ResetFields()
    {
        _portPending = false;
        _delayPending = false;
        PortError = null;
        DelayError = null;
        _applying = true;
        try
        {
            var current = _settings.Current;
            PortText = current.Port.ToString(CultureInfo.InvariantCulture);
            DelayValue = current.ReceiverDelayMs;
            ShowPacketCounters = current.ShowPacketCounters;
            ShowHomeOnStart = current.ShowHomeOnStart;
            Theme = current.Theme;
        }
        finally
        {
            _applying = false;
        }
    }

    private void RebuildDevices()
    {
        _applying = true;
        try
        {
            var current = _settings.Current;
            DeviceChoices.Fill(Outputs, _devices.ListOutputs(), current.OutputDeviceId, v => SelectedOutput = v, DefaultDeviceName);
            DeviceChoices.Fill(Microphones, _devices.ListMicrophones(), current.MicrophoneId, v => SelectedMicrophone = v, DefaultDeviceName);
        }
        finally
        {
            _applying = false;
        }
    }

    private static double Seconds(long from, long to) => (to - from) / (double)Stopwatch.Frequency;
}
