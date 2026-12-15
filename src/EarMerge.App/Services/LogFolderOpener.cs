using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace EarMerge.App.Services;

/// <summary>
/// "Abrir pasta de logs" (Etapa 6, parte 3b, D6c): cria a pasta se faltar e abre no Explorer pelo caminho COMPLETO do <c>explorer.exe</c> da pasta do Windows, nunca por busca no PATH nem no
/// diretório atual (mesma lição do <c>mmsys.cpl</c> da parte 3a). O lançador entra por parâmetro: os testes não iniciam processo.
/// </summary>
public sealed class LogFolderOpener(string folder, Func<string> windowsDirectory, Action<ProcessStartInfo> start)
{
    /// <summary>Falso se a pasta não pôde ser criada ou o Explorer não abriu.</summary>
    public bool Open()
    {
        try
        {
            Directory.CreateDirectory(folder);
            var info = new ProcessStartInfo(Path.Combine(windowsDirectory(), "explorer.exe")) { UseShellExecute = false };
            info.ArgumentList.Add(folder);
            start(info);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }
}
