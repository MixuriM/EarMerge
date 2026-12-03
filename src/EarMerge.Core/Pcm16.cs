namespace EarMerge.Core;

/// <summary>Conversão de amostra float de 32 bits para PCM de 16 bits.</summary>
public static class Pcm16
{
    /// <summary>Limita em -1 e 1, NaN vira 0. Escala simétrica de 32767 (-1 vira -32767).</summary>
    public static short FromFloat(float sample)
    {
        if (float.IsNaN(sample)) return 0;
        sample = Math.Clamp(sample, -1f, 1f);
        return (short)MathF.Round(sample * short.MaxValue, MidpointRounding.AwayFromZero);
    }
}
