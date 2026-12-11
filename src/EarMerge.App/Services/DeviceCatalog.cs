using System.Runtime.InteropServices;
using EarMerge.Core;

namespace EarMerge.App.Services;

/// <summary>
/// Saídas e microfones ativos para a tela escolher (Etapa 6, parte 2a, D10). As listas vêm de delegates (no app, <c>AudioEndpoints.ListActive</c>) e o aviso de que
/// algum dispositivo entrou, saiu ou virou padrão vem de <paramref name="watch"/> (no app, o <c>DefaultOutputWatcher</c>). <see cref="Changed"/> roda na thread do Windows:
/// quem escuta só sinaliza. Falha ao listar devolve lista vazia, nunca lança.
/// </summary>
public sealed class DeviceCatalog : IDisposable
{
    private readonly Func<IReadOnlyList<AudioEndpoint>> _outputs;
    private readonly Func<IReadOnlyList<AudioEndpoint>> _microphones;
    private readonly IDisposable? _watcher;

    public DeviceCatalog(Func<IReadOnlyList<AudioEndpoint>> outputs, Func<IReadOnlyList<AudioEndpoint>> microphones, Func<Action, IDisposable>? watch = null)
    {
        _outputs = outputs;
        _microphones = microphones;
        _watcher = watch?.Invoke(() => Changed?.Invoke());
    }

    public event Action? Changed;

    public IReadOnlyList<AudioEndpoint> ListOutputs() => Safe(_outputs);

    public IReadOnlyList<AudioEndpoint> ListMicrophones() => Safe(_microphones);

    public void Dispose() => _watcher?.Dispose();

    private static IReadOnlyList<AudioEndpoint> Safe(Func<IReadOnlyList<AudioEndpoint>> list)
    {
        try
        {
            return list();
        }
        catch (Exception e) when (e is COMException or InvalidOperationException)
        {
            return [];
        }
    }
}
