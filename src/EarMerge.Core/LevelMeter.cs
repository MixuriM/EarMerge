using System.Buffers.Binary;

namespace EarMerge.Core;

/// <summary>Pico e RMS lineares, de 0 a 1 (1 = fundo de escala).</summary>
public readonly record struct Level(float Peak, float Rms);

/// <summary>Mede blocos PCM 16 bits little-endian e converte para dBFS e para a escala 0 a 1 da interface.</summary>
public static class LevelMeter
{
    public const float FloorDbfs = -60f;

    public static Level Measure(ReadOnlySpan<byte> pcm16Block)
    {
        int count = pcm16Block.Length / sizeof(short);
        if (count == 0) return default;

        int peak = 0;
        double sumSquares = 0;
        for (int i = 0; i < count; i++)
        {
            int s = BinaryPrimitives.ReadInt16LittleEndian(pcm16Block[(i * sizeof(short))..]);
            peak = Math.Max(peak, Math.Abs(s));
            sumSquares += (double)s * s;
        }

        const float fullScale = 32768f;
        return new Level(peak / fullScale, (float)Math.Sqrt(sumSquares / count) / fullScale);
    }

    /// <summary>Linear para dBFS. 0 vira menos infinito.</summary>
    public static float ToDbfs(float linear) => 20f * MathF.Log10(linear);

    /// <summary>dBFS para 0 a 1: -60 dBFS ou menos vira 0, 0 dBFS ou mais vira 1.</summary>
    public static float ToUnit(float dbfs) => Math.Clamp((dbfs - FloorDbfs) / -FloorDbfs, 0f, 1f);
}
