using System.Text;
using System.Text.Json;

namespace EarMerge.Core;

/// <summary>
/// Arquivo de pendências em JSON: <c>{"versao":1,"dispositivos":{"&lt;id&gt;":false}}</c> (o valor é o mudo original).
/// Grava em arquivo temporário vizinho, descarrega para o disco e troca por renomeação, então o arquivo nunca fica pela metade.
/// </summary>
public sealed class FilePendingMuteStore(string path) : IPendingMuteStore
{
    private const int Version = 1;

    public IReadOnlyDictionary<string, bool> Load()
    {
        string text;
        try
        {
            text = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (FileNotFoundException)
        {
            return new Dictionary<string, bool>();
        }
        catch (DirectoryNotFoundException)
        {
            return new Dictionary<string, bool>();
        }

        try
        {
            return Parse(text);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            SetAside();
            throw new PendingStoreCorruptedException($"{Path.GetFileName(path)}: {e.Message}", e);
        }
    }

    public void Save(IReadOnlyDictionary<string, bool> entries)
    {
        if (entries.Count == 0)
        {
            File.Delete(path);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                using (var writer = new Utf8JsonWriter(stream))
                {
                    writer.WriteStartObject();
                    writer.WriteNumber("versao", Version);
                    writer.WriteStartObject("dispositivos");
                    foreach (var (id, original) in entries) writer.WriteBoolean(id, original);
                    writer.WriteEndObject();
                    writer.WriteEndObject();
                }

                stream.Flush(flushToDisk: true);
            }

            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    private static Dictionary<string, bool> Parse(string text)
    {
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("versao", out var version) || version.ValueKind != JsonValueKind.Number || version.GetInt32() != Version
            || !root.TryGetProperty("dispositivos", out var devices) || devices.ValueKind != JsonValueKind.Object)
            throw new FormatException("estrutura ou versão desconhecida");

        var result = new Dictionary<string, bool>();
        foreach (var property in devices.EnumerateObject())
        {
            if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new FormatException($"valor inválido para '{property.Name}'");
            result[property.Name] = property.Value.GetBoolean();
        }

        return result;
    }

    // Guarda o arquivo ruim ao lado para o Marcos poder olhar, e libera o nome para o próximo Save.
    private void SetAside()
    {
        try
        {
            File.Move(path, $"{path}.corrompido-{DateTime.Now:yyyyMMddHHmmss}", overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Se não deu para mover, o próximo Save troca o arquivo de qualquer forma.
        }
    }
}
