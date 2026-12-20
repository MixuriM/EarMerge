using EarMerge.Core;

namespace EarMerge.Tests;

public class DelayPrefixTests
{
    [Theory]
    [InlineData("")]
    [InlineData("2")]
    [InlineData("3")]
    [InlineData("4")]
    [InlineData("20")]
    [InlineData("25")]
    [InlineData("30")]
    [InlineData("35")]
    [InlineData("40")]
    public void Texto_que_ainda_pode_virar_um_atraso_aceito_passa(string texto) => Assert.True(AppSettings.IsDelayPrefix(texto));

    [Theory]
    [InlineData("1")]
    [InlineData("5")]
    [InlineData("19")]
    [InlineData("21")]
    [InlineData("33")]
    [InlineData("41")]
    [InlineData("45")]
    [InlineData("50")]
    [InlineData("-")]
    [InlineData("-60")]
    [InlineData("abc")]
    [InlineData(" ")]
    [InlineData("300")]
    [InlineData("2,5")]
    public void Texto_que_nunca_seria_aceito_nao_passa(string texto) => Assert.False(AppSettings.IsDelayPrefix(texto));
}
