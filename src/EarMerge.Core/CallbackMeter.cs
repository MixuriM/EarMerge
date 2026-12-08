namespace EarMerge.Core;

/// <summary>Leitura única da instrumentação do callback da saída.</summary>
public readonly record struct CallbackStatistics(
    long Reads,
    int MinFrames,
    int MaxFrames,
    long Under50Us,
    long Under200Us,
    long Under1Ms,
    long Under5Ms,
    long AtLeast5Ms,
    long MaxMicroseconds);

/// <summary>
/// Instrumentação barata do callback do WASAPI (D6): quantas leituras, o menor e o maior número de quadros pedidos e o histograma da duração.
/// A duração inclui a espera pelo <c>lock</c> dos jitter buffers, então é um limite superior da latência do <c>lock</c>.
/// Um só escritor (a thread de saída): contadores com leitura e escrita voláteis, sem lock nem alocação. Qualquer thread pode chamar
/// <see cref="Snapshot"/>; os campos podem ser de instantes vizinhos, o que não importa para um histograma.
/// </summary>
public sealed class CallbackMeter(long ticksPerSecond)
{
    private long _reads, _under50, _under200, _under1000, _under5000, _atLeast5000, _maxMicroseconds;
    private int _minFrames = int.MaxValue, _maxFrames;

    /// <summary>Registra uma leitura de <paramref name="frames"/> quadros que durou <paramref name="durationTicks"/> ticks.</summary>
    public void Record(int frames, long durationTicks)
    {
        var micros = (long)(Math.Max(durationTicks, 0) * 1e6 / ticksPerSecond);
        Add(ref _reads);
        if (frames < Volatile.Read(ref _minFrames)) Volatile.Write(ref _minFrames, frames);
        if (frames > Volatile.Read(ref _maxFrames)) Volatile.Write(ref _maxFrames, frames);
        if (micros > Volatile.Read(ref _maxMicroseconds)) Volatile.Write(ref _maxMicroseconds, micros);
        Add(ref micros < 50 ? ref _under50 : ref micros < 200 ? ref _under200 : ref micros < 1000 ? ref _under1000 : ref micros < 5000 ? ref _under5000 : ref _atLeast5000);
    }

    public CallbackStatistics Snapshot()
    {
        var reads = Volatile.Read(ref _reads);
        return new CallbackStatistics(
            reads,
            reads == 0 ? 0 : Volatile.Read(ref _minFrames),
            Volatile.Read(ref _maxFrames),
            Volatile.Read(ref _under50),
            Volatile.Read(ref _under200),
            Volatile.Read(ref _under1000),
            Volatile.Read(ref _under5000),
            Volatile.Read(ref _atLeast5000),
            Volatile.Read(ref _maxMicroseconds));
    }

    private static void Add(ref long field) => Volatile.Write(ref field, Volatile.Read(ref field) + 1);
}
