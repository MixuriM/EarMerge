using EarMerge.Core;

namespace EarMerge.App.Tray;

public enum PresenceKind { Connected, Disconnected }

public readonly record struct PresenceEvent(PresenceKind Kind, string Name);

/// <summary>
/// Não há evento de emissor que conecta ou desconecta no Core: a bandeja compara a lista de emissores de uma leitura com a da anterior (D8 da parte 4a).
/// Presente é todo emissor que não está Disconnected (Idle, com o PC em silêncio, continua conectado). Quem some da lista ou vira Disconnected desconectou.
/// </summary>
public sealed class SenderPresenceTracker
{
    private readonly Dictionary<SenderKey, string> _present = [];

    public IReadOnlyList<PresenceEvent> Update(IEnumerable<SenderStatus> current)
    {
        var events = new List<PresenceEvent>();
        var now = new Dictionary<SenderKey, string>();
        foreach (var s in current)
            if (s.Snapshot.State != SenderState.Disconnected)
                now[s.Key] = s.Name ?? _present.GetValueOrDefault(s.Key) ?? "Um emissor";

        foreach (var (key, name) in now)
            if (!_present.ContainsKey(key)) events.Add(new(PresenceKind.Connected, name));
        foreach (var (key, name) in _present)
            if (!now.ContainsKey(key)) events.Add(new(PresenceKind.Disconnected, name));

        _present.Clear();
        foreach (var (key, name) in now) _present[key] = name;
        return events;
    }

    /// <summary>A sessão acabou ou recomeçou: o que existia não conta mais.</summary>
    public void Reset() => _present.Clear();
}

public enum TrayNotificationKind { Info, Warning, Error }

public sealed record TrayNotification(TrayNotificationKind Kind, string Text);

/// <summary>
/// Decide quando a bandeja avisa (D8 e D9). Só com a janela escondida ou minimizada (com ela à frente o app já mostra o evento), no máximo uma notificação a cada
/// <see cref="MinIntervalMs"/>, agrupando rajadas, erro na frente, sem som (o host que mostra pede NIIF_NOSOUND). O tempo na tela é do Windows: o balão não aceita tempo próprio.
/// </summary>
public sealed class TrayNotifier(Func<long> nowMs, Func<bool> windowHidden, Action<TrayNotification> show)
{
    /// <summary>Escolha minha, sem fonte: o mockup não diz o intervalo.</summary>
    public const long MinIntervalMs = 5_000;

    private readonly List<string> _connected = [];
    private readonly List<string> _disconnected = [];
    private readonly List<string> _errors = [];
    private long _lastShownAt = long.MinValue / 2;
    private bool _firstHideDone;

    public void Add(PresenceEvent e)
    {
        if (!windowHidden()) return;
        (e.Kind == PresenceKind.Connected ? _connected : _disconnected).Add(e.Name);
    }

    public void AddError(string text)
    {
        if (!windowHidden() || _errors.Contains(text)) return;
        _errors.Add(text);
    }

    /// <summary>Janela acabou de ir para a bandeja: avisa que o app continua rodando, uma vez por execução (D9).</summary>
    public void NotifyFirstHide()
    {
        if (_firstHideDone) return;
        _firstHideDone = true;
        Emit(new(TrayNotificationKind.Info, "O EarMerge continua rodando na bandeja. Clique no ícone para abrir a janela.")); // sem fonte: o mockup não traz este texto
    }

    /// <summary>Chamar a cada leitura (cerca de 1 s). Mostra, no máximo, uma notificação.</summary>
    public void Tick()
    {
        if (!windowHidden())
        {
            _connected.Clear();
            _disconnected.Clear();
            _errors.Clear();
            return;
        }

        if (nowMs() - _lastShownAt < MinIntervalMs) return;

        if (_errors.Count > 0)
        {
            Emit(new(TrayNotificationKind.Error, _errors[0]));
            _errors.RemoveAt(0);
        }
        else if (_connected.Count > 0)
        {
            Emit(new(TrayNotificationKind.Info, Group(_connected, "conectou", "conectaram")));
            _connected.Clear();
        }
        else if (_disconnected.Count > 0)
        {
            Emit(new(TrayNotificationKind.Info, Group(_disconnected, "desconectou", "desconectaram")));
            _disconnected.Clear();
        }
    }

    private void Emit(TrayNotification notification)
    {
        _lastShownAt = nowMs();
        show(notification);
    }

    private static string Group(List<string> names, string one, string many) =>
        names.Count == 1 ? $"{names[0]} {one}" : $"{names.Count} emissores {many}";
}
