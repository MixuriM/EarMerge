using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace EarMerge.App.Services;

/// <summary>
/// Log em arquivo de texto simples (Etapa 6, parte 3b, D6a): <c>earmerge-AAAAMMDD.log</c> na pasta dada (no app, <c>%APPDATA%\EarMerge\logs</c>), até <see cref="MaxFileBytes"/> por arquivo
/// (cheio, o dia segue em <c>earmerge-AAAAMMDD-2.log</c>) e no máximo <see cref="MaxFiles"/> arquivos (o mais antigo sai). <see cref="Write"/> limpa o texto pelo <see cref="PrivacyScrubber"/>,
/// guarda a linha na memória e enfileira a gravação numa thread própria: nunca lança, nunca bloqueia a interface, e falha de disco só deixa a linha na memória
/// (<see cref="LastWriteError"/>). A fila tem 1000 linhas; cheia, a linha nova some do arquivo (continua na memória). Só texto de eventos: áudio nunca passa por aqui.
/// </summary>
public sealed partial class FileLog : IDisposable
{
    public const int MaxFileBytes = 1024 * 1024;
    public const int MaxFiles = 7;
    private const int QueueLimit = 1000;
    private const int MemoryLines = 200;

    private readonly string _folder;
    private readonly Func<string, string> _clean;
    private readonly Func<DateTime> _now;
    private readonly BlockingCollection<Action> _queue = new(QueueLimit);
    private readonly LinkedList<string> _tail = [];
    private readonly Thread _thread;
    private volatile string? _lastWriteError;
    private int _disposed;

    public FileLog(string folder, Func<string, string> clean, Func<DateTime>? now = null)
    {
        _folder = folder;
        _clean = clean;
        _now = now ?? (() => DateTime.Now);
        _thread = new Thread(Pump) { IsBackground = true, Name = "Log em arquivo" };
        _thread.Start();
    }

    public string Folder => _folder;

    /// <summary>Motivo da última falha de gravação em disco, ou nulo.</summary>
    public string? LastWriteError => _lastWriteError;

    /// <summary>Qualquer thread. Texto vazio é ignorado.</summary>
    public void Write(string line)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(line) || Volatile.Read(ref _disposed) == 1) return;
            var stamp = _now();
            var text = $"{stamp:HH:mm:ss.fff} {_clean(line.Replace('\r', ' ').Replace('\n', ' '))}";
            lock (_tail)
            {
                _tail.AddLast(text);
                if (_tail.Count > MemoryLines) _tail.RemoveFirst();
            }

            _queue.TryAdd(() => Append(stamp, text));
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // O log nunca derruba o app (D6a).
        }
    }

    /// <summary>As últimas <paramref name="count"/> linhas, já limpas, da memória (valem mesmo se o disco falhou).</summary>
    public IReadOnlyList<string> Tail(int count)
    {
        lock (_tail) return [.. _tail.TakeLast(count)];
    }

    /// <summary>Espera o que já foi escrito chegar ao disco (para os testes e para o fim do app). Até 5 s.</summary>
    public void Flush()
    {
        if (Volatile.Read(ref _disposed) == 1) return;
        using var done = new ManualResetEventSlim();
        if (_queue.TryAdd(done.Set)) done.Wait(TimeSpan.FromSeconds(5));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        _queue.CompleteAdding();
        _thread.Join(TimeSpan.FromSeconds(2));
    }

    private void Pump()
    {
        foreach (var job in _queue.GetConsumingEnumerable())
        {
            try
            {
                job();
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                _lastWriteError = e.Message; // a thread não pode morrer: o log seguinte tenta de novo
            }
        }
    }

    private void Append(DateTime stamp, string text)
    {
        try
        {
            Directory.CreateDirectory(_folder);
            var path = CurrentFile(stamp, out var created);
            File.AppendAllText(path, text + "\n", new UTF8Encoding(false));
            if (created) Rotate();
            _lastWriteError = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            _lastWriteError = e.Message;
        }
    }

    // O primeiro arquivo do dia, ou o seguinte quando o anterior chegou ao limite.
    private string CurrentFile(DateTime stamp, out bool created)
    {
        var day = stamp.ToString("yyyyMMdd");
        for (var index = 1; ; index++)
        {
            var path = Path.Combine(_folder, index == 1 ? $"earmerge-{day}.log" : $"earmerge-{day}-{index}.log");
            var info = new FileInfo(path);
            if (!info.Exists) { created = true; return path; }
            if (info.Length < MaxFileBytes) { created = false; return path; }
        }
    }

    private void Rotate()
    {
        var files = Directory.GetFiles(_folder, "earmerge-*.log")
            .Select(path => (Path: path, Match: LogName().Match(Path.GetFileName(path))))
            .Where(f => f.Match.Success)
            .OrderBy(f => f.Match.Groups[1].Value, StringComparer.Ordinal)
            .ThenBy(f => f.Match.Groups[2].Success ? int.Parse(f.Match.Groups[2].Value) : 1)
            .ToList();
        foreach (var old in files.Take(Math.Max(0, files.Count - MaxFiles)))
        {
            try
            {
                File.Delete(old.Path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _lastWriteError = e.Message;
            }
        }
    }

    [GeneratedRegex(@"^earmerge-(\d{8})(?:-(\d+))?\.log$")]
    private static partial Regex LogName();
}
