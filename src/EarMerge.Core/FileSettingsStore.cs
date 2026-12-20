using System.Text;
using System.Text.Json;

namespace EarMerge.Core;

/// <summary>
/// <c>settings.json</c> com nomes em português para dar para editar à mão. Leitura tolerante: campo desconhecido é
/// ignorado e valor inválido volta ao padrão só daquele campo, com aviso. Arquivo que não é JSON de objeto vai para
/// <c>.corrompido-*</c> ao lado, como no <see cref="FilePendingMuteStore"/>. Gravação em temporário vizinho e troca.
/// </summary>
public sealed class FileSettingsStore(string path) : ISettingsStore
{
    private const int Version = 1;

    public SettingsLoadResult Load()
    {
        string text;
        try
        {
            text = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(AppSettings.Defaults, []);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Travado ou sem permissão: o arquivo pode estar bom, então não é movido e o app abre com os padrões.
            return new(AppSettings.Defaults, [$"Não consegui abrir as configurações ({e.Message}). Usei os padrões."]);
        }

        try
        {
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new FormatException("a raiz não é um objeto");
            return Parse(doc.RootElement);
        }
        catch (Exception e) when (e is JsonException or FormatException)
        {
            var guardado = SetAside();
            var onde = guardado is null ? "" : $" O arquivo antigo ficou em {Path.GetFileName(guardado)}.";
            return new(AppSettings.Defaults, [$"Não consegui ler as configurações ({e.Message}). Usei os padrões.{onde}"]);
        }
    }

    public void Save(AppSettings s)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
                {
                    w.WriteStartObject();
                    w.WriteNumber("versao", Version);
                    w.WriteString("ultimoPapel", s.LastRole switch { AppRole.Sender => "emissor", AppRole.Receiver => "receptor", _ => null });
                    w.WriteBoolean("mostrarTelaInicial", s.ShowHomeOnStart);
                    w.WriteString("ipDoPc", s.PcAddress);
                    w.WriteNumber("porta", s.Port);
                    w.WriteString("saidaId", s.OutputDeviceId);
                    w.WriteString("microfoneId", s.MicrophoneId);
                    w.WriteNumber("atrasoMs", s.ReceiverDelayMs);
                    w.WriteString("tema", s.Theme switch { AppTheme.Light => "claro", AppTheme.Auto => "automatico", _ => "escuro" });
                    w.WriteBoolean("iniciarComWindows", s.StartWithWindows);
                    w.WriteBoolean("iniciarMinimizado", s.StartMinimized);
                    w.WriteBoolean("fecharParaBandeja", s.CloseToTray);
                    w.WriteBoolean("atualizacaoAutomatica", s.AutoUpdate);
                    w.WriteBoolean("mostrarContadoresEnvio", s.ShowPacketCounters);
                    w.WriteEndObject();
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

    private static SettingsLoadResult Parse(JsonElement root)
    {
        var avisos = new List<string>();
        var d = AppSettings.Defaults;

        T Campo<T>(string nome, T padrao, Func<JsonElement, (bool Ok, T Valor)> ler)
        {
            if (!root.TryGetProperty(nome, out var e)) return padrao;
            var (ok, valor) = ler(e);
            if (ok) return valor;
            avisos.Add($"O campo \"{nome}\" está inválido; usei o padrão.");
            return padrao;
        }

        // Arquivo de antes da parte 3c: "papel" vira o último papel usado (só "emissor", ou "receptor" com "retomarUltimoPapel" ligado) e "retomarUltimoPapel" vira o oposto de "mostrarTelaInicial". Os campos novos, se existirem, vencem.
        var papelAntigo = root.TryGetProperty("ultimoPapel", out _) ? null : Campo<AppRole?>("papel", null, Papel);
        var retomarAntigo = root.TryGetProperty("mostrarTelaInicial", out _) ? null : Campo<bool?>("retomarUltimoPapel", null, e => Booleano(e) is (true, var v) ? (true, v) : (false, null));
        // "receptor" era o papel padrão do arquivo antigo, quase nunca uma escolha: só vale como último papel se o usuário tinha ligado "retomar o último papel". "emissor" sempre foi escolha.
        if (papelAntigo == AppRole.Receiver && retomarAntigo != true) papelAntigo = null;

        var s = new AppSettings
        {
            LastRole = Campo("ultimoPapel", papelAntigo ?? d.LastRole, Papel),
            ShowHomeOnStart = Campo("mostrarTelaInicial", retomarAntigo is { } retomar ? !retomar : d.ShowHomeOnStart, Booleano),
            PcAddress = Campo("ipDoPc", d.PcAddress, e => Texto(e) is { } t && AppSettings.IsValidAddress(t) ? (true, t) : (false, d.PcAddress)),
            Port = Campo("porta", d.Port, e => e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var n) && AppSettings.IsValidPort(n) ? (true, n) : (false, d.Port)),
            OutputDeviceId = Campo("saidaId", d.OutputDeviceId, Id),
            MicrophoneId = Campo("microfoneId", d.MicrophoneId, Id),
            ReceiverDelayMs = Campo("atrasoMs", d.ReceiverDelayMs, e => e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var n) && AppSettings.IsValidDelay(n) ? (true, n) : (false, d.ReceiverDelayMs)),
            Theme = Campo("tema", d.Theme, e => Texto(e) switch { "escuro" => (true, AppTheme.Dark), "claro" => (true, AppTheme.Light), "automatico" => (true, AppTheme.Auto), _ => (false, d.Theme) }),
            StartWithWindows = Campo("iniciarComWindows", d.StartWithWindows, Booleano),
            StartMinimized = Campo("iniciarMinimizado", d.StartMinimized, Booleano),
            CloseToTray = Campo("fecharParaBandeja", d.CloseToTray, Booleano),
            AutoUpdate = Campo("atualizacaoAutomatica", d.AutoUpdate, Booleano),
            ShowPacketCounters = Campo("mostrarContadoresEnvio", d.ShowPacketCounters, Booleano),
        };
        return new(s, avisos);
    }

    // Nulo é "sem último papel". O resto que não for emissor nem receptor é inválido.
    private static (bool, AppRole?) Papel(JsonElement e) => e.ValueKind == JsonValueKind.Null ? (true, null) : Texto(e) switch
    {
        "emissor" => (true, AppRole.Sender),
        "receptor" => (true, AppRole.Receiver),
        _ => (false, null),
    };

    private static string? Texto(JsonElement e) => e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    private static (bool, bool) Booleano(JsonElement e) => e.ValueKind is JsonValueKind.True or JsonValueKind.False ? (true, e.GetBoolean()) : (false, false);

    // Texto vazio ou nulo significa "seguir o padrão do Windows".
    private static (bool, string?) Id(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Null => (true, null),
        JsonValueKind.String => (true, string.IsNullOrEmpty(e.GetString()) ? null : e.GetString()),
        _ => (false, null),
    };

    private string? SetAside()
    {
        var destino = $"{path}.corrompido-{DateTime.Now:yyyyMMddHHmmss}";
        try
        {
            File.Move(path, destino, overwrite: true);
            return destino;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null; // o próximo Save troca o arquivo de qualquer forma
        }
    }
}
