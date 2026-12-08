using System.Buffers.Binary;

namespace EarMerge.Core;

/// <summary>
/// Mistura os emissores do <see cref="SenderRegistry"/> em PCM 16 bits (D5): lê cada <see cref="JitterBuffer"/> para um rascunho pré-alocado,
/// soma em <c>int</c> e passa por um limitador de ganho. Sem emissor, escreve silêncio. Só a thread de saída chama <see cref="Read"/>.
/// <para>
/// Limitador: ataque imediato (o ganho cai na hora para o pico caber em 16 bits), liberação exponencial de <see cref="ReleaseMs"/>, sem lookahead.
/// Com ganho 1 a saída é a própria soma, bit a bit. Sem lookahead, o pico que passa do limite é cortado no ganho exato dele e não passa nada
/// além de 16 bits, então não há volta de sinal. O ganho é de todos os emissores juntos: nenhum plano pede ganho por emissor.
/// </para>
/// Sem alocação depois do construtor. O tamanho da leitura é qualquer um: leituras maiores que o rascunho são feitas em pedaços.
/// </summary>
public sealed class Mixer(SenderRegistry registry)
{
    /// <summary>Rascunho de 960 quadros (20 ms): cobre as leituras típicas do WASAPI (5 a 10 ms) sem dividir; as maiores seguem em pedaços.</summary>
    public const int ScratchFrames = 960;

    /// <summary>Liberação do limitador: o ganho recupera 63% do que perdeu em 200 ms. Rápida demais bombeia, lenta demais abaixa o som por segundos.</summary>
    public const double ReleaseMs = 200;

    /// <summary>Abaixo disto (cerca de 0,0009 dB) o ganho volta a 1 de uma vez, para a saída voltar a ser bit a bit a soma.</summary>
    public const double SnapToUnity = 1e-4;

    private const int Max = short.MaxValue;
    private const int BytesPerFrame = JitterBuffer.BytesPerFrame;

    private static readonly double ReleaseCoefficient = 1 - Math.Exp(-1.0 / (ReleaseMs / 1000 * PcmBlockFragmenter.SampleRate));

    private readonly byte[] _scratch = new byte[ScratchFrames * BytesPerFrame];
    private readonly int[] _sum = new int[ScratchFrames * 2];
    private double _gain = 1.0;
    private long _limitedFrames;

    /// <summary>Ganho atual do limitador, de 0 a 1 (1 = sem redução).</summary>
    public double Gain => Volatile.Read(ref _gain);

    /// <summary>Quadros de saída em que o limitador estava reduzindo o ganho.</summary>
    public long LimitedFrames => Interlocked.Read(ref _limitedFrames);

    /// <summary>Preenche <paramref name="destination"/> inteiro. Bytes que não completam um quadro ficam zerados. <paramref name="nowTicks"/>: instante da leitura.</summary>
    public void Read(Span<byte> destination, long nowTicks)
    {
        var entries = registry.Entries; // uma referência a um array imutável: o registro pode trocar a lista no meio sem nos afetar
        var frames = destination.Length / BytesPerFrame;
        var done = 0;
        while (done < frames)
        {
            var n = Math.Min(ScratchFrames, frames - done);
            var sum = _sum.AsSpan(0, n * 2);
            sum.Clear();
            foreach (var entry in entries)
            {
                var scratch = _scratch.AsSpan(0, n * BytesPerFrame);
                entry.Buffer.Read(scratch, nowTicks);
                for (var i = 0; i < sum.Length; i++) sum[i] += BinaryPrimitives.ReadInt16LittleEndian(scratch[(i * 2)..]);
            }

            Limit(sum, destination.Slice(done * BytesPerFrame, n * BytesPerFrame));
            done += n;
        }

        destination[(frames * BytesPerFrame)..].Clear();
    }

    private void Limit(ReadOnlySpan<int> sum, Span<byte> destination)
    {
        var gain = _gain;
        var limited = 0L;
        for (var i = 0; i < sum.Length; i += 2)
        {
            var peak = Math.Max(Magnitude(sum[i]), Magnitude(sum[i + 1]));
            if (peak * gain > Max)
                gain = (double)Max / peak; // ataque imediato
            else if (gain < 1)
            {
                gain += (1 - gain) * ReleaseCoefficient;
                if (1 - gain < SnapToUnity) gain = 1;
            }

            if (gain < 1) limited++;
            for (var c = 0; c < 2; c++)
            {
                var value = gain == 1 ? sum[i + c] : (int)Math.Round(sum[i + c] * gain);
                BinaryPrimitives.WriteInt16LittleEndian(destination[((i + c) * 2)..], (short)Math.Clamp(value, short.MinValue, Max));
            }
        }

        Volatile.Write(ref _gain, gain);
        if (limited > 0) Interlocked.Add(ref _limitedFrames, limited);
    }

    /// <summary>Quanto o valor passa de zero na direção dele, de modo que -32768 ainda cabe (vale 32767) e -32769 não (vale 32768).</summary>
    private static int Magnitude(int value) => value >= 0 ? value : -value - 1;
}
