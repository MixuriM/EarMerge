using NAudio.CoreAudioApi;

namespace EarMerge.Audio;

/// <summary>
/// Observa a saída padrão (Multimedia) e a chegada de dispositivos. Os eventos do Windows chegam na thread de áudio dele
/// e só sinalizam; <paramref name="onChange"/> roda numa thread própria, onde pode chamar a pilha de áudio sem risco de deadlock.
/// O primeiro sinal age na hora; os sinais que chegam nos 300 ms seguintes são juntados numa segunda chamada.
/// </summary>
public sealed class DefaultOutputWatcher : IDisposable
{
    private const int DebounceMs = 300;

    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly MMDeviceNotificationClient _client;
    private readonly AutoResetEvent _signal = new(false);
    private readonly ManualResetEventSlim _quit = new();
    private readonly Thread _worker;
    private readonly Action _onChange;
    private bool _disposed;

    public DefaultOutputWatcher(Action onChange)
    {
        _onChange = onChange;
        _client = _enumerator.CreateNotificationClient(useSynchronizationContext: false);
        _client.DefaultDeviceChanged += (_, e) =>
        {
            if (e.Flow == DataFlow.Render && e.Role == Role.Multimedia) Signal();
        };
        _client.DeviceAdded += (_, _) => Signal();
        _client.DeviceStateChanged += (_, _) => Signal();

        _worker = new Thread(Run) { IsBackground = true, Name = "EarMerge.DefaultOutputWatcher" };
        _worker.Start();
    }

    // Só sinaliza: nada de áudio, E/S ou trava aqui.
    private void Signal()
    {
        if (!_disposed) _signal.Set();
    }

    private void Run()
    {
        WaitHandle[] handles = [_signal, _quit.WaitHandle];
        while (WaitHandle.WaitAny(handles) == 0)
        {
            // Age já no primeiro sinal (o som novo vaza até o mudo); só depois espera, para juntar a rajada seguinte numa chamada.
            try
            {
                _onChange();
            }
            catch (Exception)
            {
                // O guarda já registra as falhas dele; uma exceção aqui não pode matar a observação.
            }

            if (_quit.Wait(DebounceMs)) return;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _quit.Set();
        _client.Dispose();
        _enumerator.Dispose();
        _worker.Join(2000);
    }
}
