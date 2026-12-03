using EarMerge.Core;

namespace EarMerge.Tests;

public class Pcm16Tests
{
    [Theory]
    [InlineData(0f, 0)]
    [InlineData(1f, 32767)]
    [InlineData(-1f, -32767)]
    [InlineData(0.5f, 16384)]
    [InlineData(-0.5f, -16384)]
    [InlineData(2f, 32767)]
    [InlineData(-2f, -32767)]
    [InlineData(float.PositiveInfinity, 32767)]
    [InlineData(float.NegativeInfinity, -32767)]
    [InlineData(float.NaN, 0)]
    public void FromFloat_converte_e_limita(float entrada, short esperado)
    {
        Assert.Equal(esperado, Pcm16.FromFloat(entrada));
    }
}
