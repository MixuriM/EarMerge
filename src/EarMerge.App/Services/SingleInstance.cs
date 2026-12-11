using System.Runtime.InteropServices;
using System.Security.Principal;

namespace EarMerge.App.Services;

/// <summary>
/// Instância única por usuário: um mutex nomeado decide quem é a primeira, e um evento nomeado avisa a primeira
/// para vir para a frente. Sem administrador: os dois objetos ficam no espaço de nomes da sessão do usuário.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _show;
    private RegisteredWaitHandle? _wait;

    private SingleInstance(Mutex mutex, EventWaitHandle show)
    {
        _mutex = mutex;
        _show = show;
    }

    /// <summary>Devolve a instância se esta é a primeira; senão avisa a primeira e devolve <c>null</c>.</summary>
    public static SingleInstance? TryAcquire()
    {
        var sid = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
        var mutex = new Mutex(initiallyOwned: true, $@"Local\EarMerge-{sid}", out var first);
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\EarMerge-{sid}-mostrar");
        if (first) return new SingleInstance(mutex, show);

        AllowSetForegroundWindow(-1); // sem isto o Windows pode só piscar o botão da primeira janela na barra
        show.Set();
        show.Dispose();
        mutex.Dispose();
        return null;
    }

    /// <summary>Chama <paramref name="onShow"/> (em thread do pool) a cada segunda execução.</summary>
    public void WhenAnotherStarts(Action onShow) =>
        _wait = ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => onShow(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _wait?.Unregister(null);
        _show.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
