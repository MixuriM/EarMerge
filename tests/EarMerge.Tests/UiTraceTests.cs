using EarMerge.App.Services;

namespace EarMerge.Tests;

public class UiTraceTests
{
    [Fact]
    public void Sem_EARMERGE_DIAG_nada_e_gravado()
    {
        Assert.NotEqual("1", Environment.GetEnvironmentVariable("EARMERGE_DIAG"));
        UiTrace.Begin("teste");
        UiTrace.Write("teste");

        Assert.False(UiTrace.IsOn);
    }
}
