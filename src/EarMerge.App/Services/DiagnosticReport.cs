using System.Text;

namespace EarMerge.App.Services;

/// <summary>Os dados do relatório de diagnóstico, já em texto. Nada aqui pode levar IP, nome da máquina, nome do usuário nem identificador de dispositivo: o <see cref="DiagnosticReport"/> ainda limpa o resultado.</summary>
public sealed record DiagnosticInfo(
    string AppVersion,
    string WindowsVersion,
    string Role,
    int Port,
    int DelayMs,
    string Theme,
    string ReceiverState,
    string SenderState,
    IReadOnlyList<string> Counters,
    IReadOnlyList<string> LogTail);

/// <summary>
/// Texto do botão "Copiar diagnóstico" (Etapa 6, parte 3b, D6b): versão do app, versão e build do Windows, papel, porta, atraso, tema, estado das sessões, contadores e as últimas
/// <see cref="LogLines"/> linhas do log. O repositório é público e o Marcos cola isto em issues, então o texto inteiro passa pelo <see cref="PrivacyScrubber"/> antes de sair.
/// </summary>
public static class DiagnosticReport
{
    public const int LogLines = 20;

    public static string Build(DiagnosticInfo info, PrivacyScrubber scrubber)
    {
        var text = new StringBuilder();
        text.Append("EarMerge: diagnóstico\n");
        text.Append($"Versão do app: {info.AppVersion}\n");
        text.Append($"Windows: {info.WindowsVersion}\n");
        text.Append($"Papel: {info.Role}\n");
        text.Append($"Porta UDP: {info.Port}\n");
        text.Append($"Atraso do receptor: {info.DelayMs} ms\n");
        text.Append($"Tema: {info.Theme}\n");
        text.Append($"Recepção: {info.ReceiverState}\n");
        text.Append($"Envio: {info.SenderState}\n");
        text.Append("Contadores:\n");
        if (info.Counters.Count == 0) text.Append("  nenhum (sessão parada)\n");
        foreach (var line in info.Counters) text.Append($"  {line}\n");
        text.Append($"Últimas {LogLines} linhas do log:\n");
        var tail = info.LogTail.TakeLast(LogLines).ToList();
        if (tail.Count == 0) text.Append("  (log vazio)\n");
        foreach (var line in tail) text.Append($"  {line}\n");
        return scrubber.Clean(text.ToString());
    }
}
