using EarMerge.Core;

namespace EarMerge.App.Tray;

/// <summary>O que o controlador da bandeja pede ao app. Os testes usam um falso; o app liga nas sessões, nos view models e na janela.</summary>
public interface ITrayApp
{
    TrayStatus ReadStatus();

    /// <summary>Emissores do Receptor com a recepção rodando; vazio nos outros casos.</summary>
    IReadOnlyList<SenderStatus> ReadSenders();

    /// <summary>O retorno do microfone do Emissor deveria estar transmitindo e parou (saída recusada, parada ou sem VB-Cable).</summary>
    bool MicrophoneReturnFailed { get; }

    /// <summary>A janela está escondida ou minimizada.</summary>
    bool WindowHidden { get; }

    /// <summary>Mostra, restaura e dá foco à janela (D5).</summary>
    void OpenWindow();

    /// <summary>Iniciar ou parar o papel atual pelo mesmo caminho das telas (D4).</summary>
    void StartOrStop(AppRole role);

    /// <summary>Sair de verdade (<see cref="ExitFlow"/>). Falso se o usuário cancelou.</summary>
    bool RequestExit();
}

/// <summary>
/// Liga o <see cref="ITrayHost"/> ao app: a cada <see cref="Tick"/> (cerca de 1 s) atualiza ícone, tooltip e menu e decide as notificações (D8); os eventos do host
/// viram ações do app. Toda a lógica de decisão está nas peças puras que ele usa.
/// </summary>
public sealed class TrayController : IDisposable
{
    private readonly ITrayHost _host;
    private readonly ITrayApp _app;
    private readonly SenderPresenceTracker _presence = new();
    private readonly TrayNotifier _notifier;
    private TrayStatus _status = new(null, TrayRunState.Stopped, 0, false);
    private TrayRunState _previousRun = TrayRunState.Stopped;
    private bool _microphoneWasFailing;
    private int _hiddenWithoutIcon;

    public TrayController(ITrayHost host, ITrayApp app, Func<long> nowMs)
    {
        _host = host;
        _app = app;
        _notifier = new TrayNotifier(nowMs, () => app.WindowHidden, host.Notify);
        host.Selected += OnSelected;
        host.CommandInvoked += OnCommand;
    }

    /// <summary>O ícone está de fato na bandeja (<see cref="ITrayHost.IsRegistered"/>).</summary>
    public bool IsRegistered => _host.IsRegistered;

    public void Tick()
    {
        _status = _app.ReadStatus();
        _host.Update(TrayText.IconState(_status), TrayText.Tooltip(_status), TrayMenu.Build(_status));

        // Só o Receptor com a recepção rodando tem lista de emissores; parar a recepção não é "desconectou" de cada um.
        if (_status is { Role: AppRole.Receiver, Run: TrayRunState.Running })
            foreach (var e in _presence.Update(_app.ReadSenders())) _notifier.Add(e);
        else
            _presence.Reset();

        if (_status.Run == TrayRunState.Error && _previousRun != TrayRunState.Error)
            _notifier.AddError(_status.Role == AppRole.Sender ? "O envio parou por um erro" : "A recepção parou por um erro"); // sem fonte: o mockup só tem o do microfone
        _previousRun = _status.Run;

        var failing = _app.MicrophoneReturnFailed;
        if (failing && !_microphoneWasFailing) _notifier.AddError("O retorno do microfone parou");
        _microphoneWasFailing = failing;

        // Janela escondida e sem ícone (o Explorer caiu): o app ficaria vivo sem como voltar. Depois de 3 s a janela reaparece.
        _hiddenWithoutIcon = _app.WindowHidden && !_host.IsRegistered ? _hiddenWithoutIcon + 1 : 0;
        if (_hiddenWithoutIcon == 3) _app.OpenWindow();

        _notifier.Tick();
    }

    /// <summary>A janela acabou de ir para a bandeja (fechar com a chave ligada): avisa uma vez por execução que o app continua rodando (D9).</summary>
    public void WindowWentToTray() => _notifier.NotifyFirstHide();

    public void Dispose()
    {
        _host.Selected -= OnSelected;
        _host.CommandInvoked -= OnCommand;
        _host.Dispose();
    }

    private void OnSelected() => _app.OpenWindow();

    private void OnCommand(TrayCommand command)
    {
        switch (command)
        {
            case TrayCommand.Open:
                _app.OpenWindow();
                break;
            case TrayCommand.StartStop when _status.Role is { } role:
                _app.StartOrStop(role);
                break;
            case TrayCommand.Exit:
                _app.RequestExit();
                break;
        }
    }
}

/// <summary>
/// "Iniciar ou parar" pelo menu (D4): usa o mesmo caminho das telas. Se falta algo para iniciar (sem IP, porta inválida), NÃO inicia escondido:
/// mostra a tela do papel, que explica o motivo. Se iniciou e falhou (porta em uso, VB-Cable), também mostra a tela.
/// </summary>
public sealed class TrayStartStop(Func<AppRole, bool> isRunning, Func<AppRole, bool> canStart, Func<AppRole, Task> toggle, Func<AppRole, bool> failed, Action<AppRole> showPage)
{
    public async Task RunAsync(AppRole role)
    {
        if (isRunning(role))
        {
            await toggle(role);
            return;
        }

        if (!canStart(role))
        {
            showPage(role);
            return;
        }

        await toggle(role);
        if (failed(role)) showPage(role);
    }
}
