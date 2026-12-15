namespace EarMerge.Core;

/// <summary>Acesso ao mudo dos dispositivos de saída. A implementação real fica no EarMerge.Audio.</summary>
public interface IMuteDevices
{
    /// <summary>Identificador da saída padrão (papel Multimedia), ou nulo se não houver.</summary>
    string? GetDefaultOutputId();

    /// <summary>Estado atual do mudo. Lança exceção se o dispositivo estiver ausente.</summary>
    bool GetMute(string deviceId);

    /// <summary>Muda só o mudo, nunca o volume. Lança <see cref="DeviceNotActiveException"/> se o dispositivo estiver desligado ou ausente e outra exceção se falhar por outro motivo.</summary>
    void SetMute(string deviceId, bool muted);

    /// <summary>Nome legível para o log. Não lança exceção: na falha devolve o próprio identificador.</summary>
    string DescribeDevice(string deviceId);
}

/// <summary>Arquivo de pendências: identificador do dispositivo e o estado original do mudo.</summary>
public interface IPendingMuteStore
{
    /// <summary>Lê as entradas. Arquivo inexistente é lista vazia. Lança <see cref="PendingStoreCorruptedException"/> se estiver ilegível.</summary>
    IReadOnlyDictionary<string, bool> Load();

    /// <summary>Grava todas as entradas de forma atômica. Lança exceção se não conseguir gravar.</summary>
    void Save(IReadOnlyDictionary<string, bool> entries);
}

public sealed class PendingStoreCorruptedException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>O dispositivo não está ativo (desconectado, desabilitado ou ausente): não é falha, é um dispositivo que ainda não voltou.</summary>
public sealed class DeviceNotActiveException(string message) : InvalidOperationException(message);

/// <summary>Pendência de mudo que continua em aberto. <see cref="Name"/> é vazio quando o Windows não deu um nome legível (nunca o identificador); <see cref="Absent"/> é verdadeiro se o dispositivo não está ativo.</summary>
public readonly record struct PendingMute(string Name, bool Absent);

/// <summary>
/// Silencia a saída padrão pelo mudo do dispositivo e garante o caminho de volta (D1 a D7 da parte 2 da Etapa 2).
/// Regra central: a entrada com o estado original é gravada ANTES de silenciar e só é apagada DEPOIS de restaurar.
/// Todos os métodos são seguros entre threads (uma trava) e nenhum lança exceção por falha de dispositivo ou de arquivo.
/// Os eventos do Windows devem só sinalizar: quem chama <see cref="OnDefaultChanged"/> é outra thread.
/// </summary>
public sealed class OutputMuteGuard(IMuteDevices devices, IPendingMuteStore store, Action<string> log)
{
    private readonly object _lock = new();
    private readonly Dictionary<string, bool> _pending = [];
    private readonly HashSet<string> _absent = [];
    private string? _engagedId;
    private bool _active, _closed, _loaded;

    // Arquivo ilegível por outro motivo que não corrupção: não dá para saber quantas pendências existem, então nunca devolve 0.
    private const int UnknownPending = 1;

    /// <summary>Restaura todas as pendências (D4). Devolve quantas continuam pendentes.</summary>
    public int RestorePending()
    {
        lock (_lock)
        {
            return EnsureLoaded() ? RestoreAll() : UnknownPending;
        }
    }

    /// <summary>Silencia a saída padrão atual. Falso se não silenciou (o log diz o motivo).</summary>
    public bool Engage()
    {
        lock (_lock)
        {
            if (_closed) return false;
            _active = true;
            if (!EnsureLoaded()) return false;

            var id = devices.GetDefaultOutputId();
            if (id is null)
            {
                log("sem dispositivo de saída padrão: nada foi silenciado");
                return false;
            }

            return Apply(id);
        }
    }

    /// <summary>A saída padrão pode ter mudado ou um dispositivo pode ter voltado (D4, D5): devolve o estado do antigo e silencia o novo. Mesmo dispositivo: não silencia de novo (D7).</summary>
    public void OnDefaultChanged()
    {
        lock (_lock)
        {
            if (_closed || !_active || !EnsureLoaded()) return;

            var id = devices.GetDefaultOutputId();
            if (id is not null && id != _engagedId)
            {
                // Silencia o novo ANTES de devolver o antigo: o som já sai no novo padrão e não pode vazar enquanto se restaura o antigo.
                _engagedId = null;
                Apply(id);
            }

            // Restaura o antigo (dispositivo já mudo, D6, não tem entrada) e qualquer pendente que voltou (fone reconectado), sem tocar no silenciado.
            foreach (var other in _pending.Keys.Where(k => k != _engagedId).ToList()) RestoreOne(other);
        }
    }

    /// <summary>Devolve o estado de todos os dispositivos e fecha a guarda (não silencia mais nada). Devolve quantas pendências sobraram.</summary>
    public int Release()
    {
        lock (_lock)
        {
            _closed = true;
            _engagedId = null;
            return EnsureLoaded() ? RestoreAll() : UnknownPending;
        }
    }

    /// <summary>Pendências que sobraram depois da última tentativa de restaurar, com o nome legível e se o dispositivo está desligado.</summary>
    public IReadOnlyList<PendingMute> Unrestored()
    {
        lock (_lock)
        {
            return [.. _pending.Keys.Select(id =>
            {
                var name = devices.DescribeDevice(id);
                return new PendingMute(name == id ? "" : name, _absent.Contains(id));
            })];
        }
    }

    /// <summary>
    /// Apaga todas as pendências SEM mexer no mudo, a pedido do usuário (dispositivo que ele não vai mais usar). Só para quando não há silenciamento em curso: chamar durante um envio
    /// tiraria do arquivo o dispositivo que está silenciado agora. Devolve quantas continuam (falha ao gravar ou ao ler o arquivo).
    /// </summary>
    public int ForgetAll()
    {
        lock (_lock)
        {
            if (!EnsureLoaded()) return UnknownPending;
            if (_pending.Count == 0) return 0;

            var names = string.Join(", ", _pending.Keys.Select(devices.DescribeDevice));
            var backup = new Dictionary<string, bool>(_pending);
            _pending.Clear();
            try
            {
                store.Save(_pending);
            }
            catch (Exception e)
            {
                foreach (var (id, original) in backup) _pending[id] = original;
                log($"não consegui esquecer a pendência ({e.GetType().Name}: {e.Message}); continua pendente");
                return _pending.Count;
            }

            _absent.Clear();
            log($"pendência esquecida a pedido do usuário: {names}");
            return 0;
        }
    }

    // Se o arquivo não pôde ser lido por outro motivo que não corrupção, pode haver pendência desconhecida: não silenciar.
    private bool EnsureLoaded()
    {
        if (_loaded) return true;
        try
        {
            foreach (var (id, original) in store.Load()) _pending[id] = original;
        }
        catch (PendingStoreCorruptedException e)
        {
            log($"AVISO: arquivo de pendências corrompido ({e.Message}). Nenhum estado foi presumido; confira o mudo da saída no Windows.");
        }
        catch (Exception e)
        {
            log($"AVISO: não consegui ler o arquivo de pendências ({e.GetType().Name}: {e.Message}). Nada foi alterado.");
            return false;
        }

        _loaded = true;
        return true;
    }

    private bool Apply(string id)
    {
        var name = devices.DescribeDevice(id);
        bool current;
        try
        {
            current = devices.GetMute(id);
        }
        catch (Exception e)
        {
            log($"não consegui ler o mudo de '{name}': {e.GetType().Name}: {e.Message}");
            return false;
        }

        // D3: entrada pendente é a verdade, o estado atual pode ser o mudo deixado por uma queda.
        if (!_pending.ContainsKey(id))
        {
            if (current)
            {
                _engagedId = id;
                log($"'{name}' já estava mudo: continua mudo e nada será restaurado");
                return true;
            }

            _pending[id] = false;
            try
            {
                store.Save(_pending);
            }
            catch (Exception e)
            {
                _pending.Remove(id);
                log($"não consegui gravar o arquivo de pendências ({e.GetType().Name}: {e.Message}): '{name}' NÃO foi silenciado");
                return false;
            }
        }

        log($"'{name}': estado original {(_pending[id] ? "mudo" : "não mudo")}, gravado como pendente");
        try
        {
            devices.SetMute(id, true);
        }
        catch (Exception e)
        {
            log($"não consegui silenciar '{name}' ({e.GetType().Name}: {e.Message}); a entrada continua pendente");
            return false;
        }

        _engagedId = id;
        log($"'{name}': silenciado");
        return true;
    }

    private int RestoreAll()
    {
        foreach (var id in _pending.Keys.ToList()) RestoreOne(id);
        return _pending.Count;
    }

    private void RestoreOne(string id)
    {
        var name = devices.DescribeDevice(id);
        var original = _pending[id];
        try
        {
            devices.SetMute(id, original);
        }
        catch (DeviceNotActiveException e)
        {
            _absent.Add(id);
            log($"'{name}': não restaurei, dispositivo ausente ({e.Message}); continua pendente até ele voltar");
            return;
        }
        catch (Exception e)
        {
            _absent.Remove(id);
            log($"'{name}': não restaurei ({e.GetType().Name}: {e.Message}); continua pendente");
            return;
        }

        _absent.Remove(id);
        _pending.Remove(id);
        try
        {
            store.Save(_pending);
        }
        catch (Exception e)
        {
            _pending[id] = original;
            log($"'{name}': restaurado, mas não consegui apagar a entrada ({e.GetType().Name}: {e.Message}); continua pendente");
            return;
        }

        log($"'{name}': restaurado ({(original ? "mudo" : "não mudo")}), entrada apagada");
    }
}
