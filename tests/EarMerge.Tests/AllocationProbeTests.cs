namespace EarMerge.Tests;

public class AllocationProbeTests
{
    [Fact]
    public void Medir_com_regiao_sem_GC_ja_ativa_nao_lanca()
    {
        // O Measure externo deixa uma região ativa; o interno cai na mesma condição que derrubou o
        // Zero_alocacao_por_pacote_com_emissores_ja_criados ("The NoGCRegion mode was already in progress").
        var alocado = AllocationProbe.Measure(() => AllocationProbe.Measure(() => { }));

        Assert.True(alocado >= 0);
    }
}
