using EarMerge.Core;

namespace EarMerge.App.Services;

/// <summary>
/// Junta os dados do "Copiar diagnóstico" (Etapa 6, parte 3b, D6b) do estado do app. Só texto de estado: nenhum IP, nome da máquina, nome do usuário nem identificador de dispositivo entra aqui
/// (o <see cref="DiagnosticReport"/> ainda limpa o resultado). Em erro, o motivo técnico da sessão vai junto.
/// </summary>
public static class DiagnosticSnapshot
{
    public static DiagnosticInfo Collect(string appVersion, Version windows, AppRole? role, AppSettings settings, ReceiverSession receiver, SenderSession sender, IReadOnlyList<string> logTail)
    {
        var counters = new List<string>(receiver.Counters());
        if (sender.State is SenderSessionState.Starting or SenderSessionState.Running || sender.Sent > 0)
            counters.Add($"Pacotes enviados: {sender.Sent}, erros de envio: {sender.SendErrors}");

        return new DiagnosticInfo(
            appVersion,
            $"{windows.Major}.{windows.Minor} (build {windows.Build})",
            role switch { AppRole.Sender => "Emissor", AppRole.Receiver => "Receptor", _ => "nenhum (tela inicial)" },
            settings.Port,
            settings.ReceiverDelayMs,
            settings.Theme switch { AppTheme.Light => "Claro", AppTheme.Auto => "Automático", _ => "Escuro" },
            receiver.State switch
            {
                ReceiverState.Running => "rodando",
                ReceiverState.Error => $"erro {receiver.Error}: {receiver.ErrorDetail}",
                _ => "parada",
            },
            sender.State switch
            {
                SenderSessionState.Starting => "iniciando",
                SenderSessionState.Running => "rodando",
                SenderSessionState.Error => $"erro {sender.Error}: {sender.ErrorDetail}",
                _ => "parado",
            },
            counters,
            logTail);
    }
}
