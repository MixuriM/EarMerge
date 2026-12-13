using System.Diagnostics;
using System.IO;

namespace EarMerge.App.Services;

/// <summary>
/// Diagnóstico opcional da tremida ao clicar em "Iniciar recepção" (13/12/2026). Só funciona com a variável de ambiente <c>EARMERGE_DIAG=1</c>; sem ela nada é gravado.
/// Depois de <see cref="Begin"/> grava por 2,5 s linhas com o tempo em ms em <c>%TEMP%\EarMerge\tremida.txt</c> (nunca o conteúdo da tela, só nomes de propriedades,
/// tamanhos e tempos). Descartável: sai quando a causa for achada.
/// </summary>
public static class UiTrace
{
    private const double WindowMs = 2500;
    private static readonly bool Enabled = Environment.GetEnvironmentVariable("EARMERGE_DIAG") == "1";
    private static readonly string Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "EarMerge", "tremida.txt");
    private static long _t0;
    private static readonly object Gate = new();

    public static bool IsOn => Enabled && _t0 != 0 && Stopwatch.GetElapsedTime(_t0).TotalMilliseconds < WindowMs;

    /// <summary>Marca o instante do clique e começa uma janela de gravação.</summary>
    public static void Begin(string what)
    {
        if (!Enabled) return;
        lock (Gate)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            _t0 = Stopwatch.GetTimestamp();
            File.AppendAllText(Path, $"--- {DateTime.Now:yyyy-MM-dd HH:mm:ss} {what} ---{Environment.NewLine}");
        }
    }

    public static void Write(string line)
    {
        if (!IsOn) return;
        lock (Gate)
        {
            File.AppendAllText(Path, $"{Stopwatch.GetElapsedTime(_t0).TotalMilliseconds,7:F1} ms  {line}{Environment.NewLine}");
        }
    }
}
