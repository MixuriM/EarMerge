using NAudio.CoreAudioApi;

namespace EarMerge.Audio;

/// <summary>
/// Observa os dispositivos padrão (qualquer fluxo e papel) e a chegada, a remoção e a mudança de estado de dispositivos. Os eventos do Windows chegam na thread de áudio dele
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
        // Todo fluxo e todo papel (Etapa 4, parte 2): o anti-laço do "CABLE Input" olha os três papéis de saída e a captura do microfone segue a entrada
        // padrão. Os consumidores releem o estado e ignoram o aviso que não lhes diz respeito.
        _client.DefaultDeviceChanged += (_, _) => Signal();
        _client.DeviceAdded += (_, _) => Signal();
        _client.DeviceRemoved += (_, _) => Signal();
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
