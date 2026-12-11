namespace EarMerge.Core;

/// <summary>
/// Saída de áudio do receptor, como a sessão do app a vê (Etapa 6, parte 2a, D5): o <c>AudioOutput</c> a implementa e os testes usam um falso,
/// para nenhum teste abrir dispositivo. <see cref="IDisposable.Dispose"/> para de ler o mixer.
/// </summary>
public interface IReceiverOutput : IDisposable
{
    OutputState State { get; }

    /// <summary>Latência efetiva da saída aberta, ou 0 sem saída.</summary>
    int LatencyMilliseconds { get; }

    string? DeviceName { get; }

    void Start();
}

/// <summary>Captura do microfone do PC, como a sessão do app a vê (D5): o <c>MicrophoneController</c> a implementa e os testes usam um falso. <see cref="IDisposable.Dispose"/> fecha o microfone.</summary>
public interface IReceiverMicrophone : IDisposable
{
    /// <summary>A captura está aberta.</summary>
    bool IsOpen { get; }

    string? DeviceName { get; }

    /// <summary>Motivo da falha mais recente, ou <see cref="MicrophoneFailureReason.None"/>.</summary>
    MicrophoneFailureReason FailureReason { get; }

    void Start();
}
