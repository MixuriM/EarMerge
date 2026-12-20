using System.Diagnostics;
using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.App.Tray;

/// <summary>
/// O app como a bandeja o vê: lê as sessões e os view models que já existem, sem estado novo. Roda na thread da interface (temporizador de 1 s).
/// Com a janela escondida as telas não atualizam, então aqui a captura do Emissor que parou sozinha é percebida (<see cref="SenderSession.Poll"/>)
/// e os emissores que sumiram do Receptor expiram (<see cref="SenderRegistry.Sweep"/>), como a Home já faz.
/// </summary>
public sealed class TrayApp(
    ShellViewModel shell,
    ReceiverSession receiver,
    SenderSession sender,
    SendViewModel send,
    ReceiveViewModel receive,
    Func<bool> windowHidden,
    Action openWindow,
    Action<AppRole> showPage,
    Func<bool> requestExit,
    Action<string> log) : ITrayApp
{
    private readonly MicrophoneActivity _activity = new();
    private long _playbackDownSince;

    public bool WindowHidden => windowHidden();

    public bool MicrophoneReturnFailed { get; private set; }

    /// <summary>Papel da sessão que roda, senão o escolhido na janela.</summary>
    public AppRole? CurrentRole => shell.ActiveRole ?? shell.Role;

    public TrayStatus ReadStatus()
    {
        var now = Stopwatch.GetTimestamp();
        var role = CurrentRole;
        var run = TrayRunState.Stopped;
        var senders = 0;
        var microphone = false;
        var playbackDown = false;

        if (role == AppRole.Sender)
        {
            sender.Poll();
            run = sender.State switch
            {
                SenderSessionState.Running or SenderSessionState.Starting => TrayRunState.Running,
                SenderSessionState.Error => TrayRunState.Error,
                _ => TrayRunState.Stopped,
            };
            if (sender.State == SenderSessionState.Running && sender.Playback is { } playback)
            {
                var recent = _activity.Recent(sender.Sender?.MicrophoneReceivedCount ?? 0, now);
                microphone = MicrophoneActivity.IsTransmitting(playback.Decision, playback.OutputState, recent);
                playbackDown = playback.Decision != CableReturnDecision.Play || playback.OutputState != OutputState.Playing;
            }
            else
            {
                _activity.Reset();
            }
        }
        else if (role == AppRole.Receiver)
        {
            run = receiver.State switch
            {
                ReceiverState.Running => TrayRunState.Running,
                ReceiverState.Error => TrayRunState.Error,
                _ => TrayRunState.Stopped,
            };
            if (run == TrayRunState.Running)
            {
                receiver.Registry?.Sweep(now);
                senders = receiver.Registry?.Count ?? 0;
                microphone = receiver.MicrophoneReturn?.IsSending ?? false;
            }
        }

        // Retorno parado por mais que a carência da tela Enviar: o aviso do mockup. Antes disso a saída ainda está abrindo.
        if (!playbackDown) _playbackDownSince = 0;
        else if (_playbackDownSince == 0) _playbackDownSince = now;
        MicrophoneReturnFailed = playbackDown && (now - _playbackDownSince) / (double)Stopwatch.Frequency >= SendViewModel.OutputGraceSeconds;

        return new TrayStatus(role, run, senders, microphone);
    }

    public IReadOnlyList<SenderStatus> ReadSenders()
    {
        if (receiver.Registry is not { } registry) return [];
        return registry.GetSnapshots(Stopwatch.GetTimestamp(), 0);
    }

    public void OpenWindow() => openWindow();

    public void StartOrStop(AppRole role) => _ = StartOrStopAsync(role);

    public bool RequestExit() => requestExit();

    // Mesmo caminho das telas: ToggleReception e ToggleSending (D4). Sem IP, ou iniciar que falhou: a janela abre na tela do papel, que mostra o motivo.
    private async Task StartOrStopAsync(AppRole role)
    {
        var flow = new TrayStartStop(
            r => r == AppRole.Sender ? send.IsRunning : receive.IsRunning,
            r => r == AppRole.Sender ? send.CanToggle : true,
            r =>
            {
                if (r == AppRole.Sender) return send.ToggleSendingCommand.ExecuteAsync(null);
                receive.ToggleReceptionCommand.Execute(null);
                return Task.CompletedTask;
            },
            r => r == AppRole.Sender ? sender.State == SenderSessionState.Error : receiver.State == ReceiverState.Error,
            showPage);
        try
        {
            await flow.RunAsync(role);
            // Parou, mas o mudo não voltou: o aviso mora na tela Enviar, que pode estar escondida. A tela mostra o motivo e o que fazer.
            if (role == AppRole.Sender && sender.UnrestoredMutes > 0) showPage(role);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log($"iniciar ou parar pela bandeja falhou: {e.GetType().Name}: {e.Message}");
            try
            {
                showPage(role);
            }
            catch (Exception inner) when (inner is not OutOfMemoryException)
            {
                log($"não consegui abrir a tela depois da falha: {inner.GetType().Name}: {inner.Message}");
            }
        }
    }
}
