using EarMerge.Core;

namespace EarMerge.Tests;

public class CallbackMeterTests
{
    private const long Tps = 1_000_000; // 1 tick = 1 us

    [Fact]
    public void Sem_leitura_tudo_zerado()
    {
        var s = new CallbackMeter(Tps).Snapshot();

        Assert.Equal(0, s.Reads);
        Assert.Equal(0, s.MinFrames);
        Assert.Equal(0, s.MaxFrames);
        Assert.Equal(0, s.MaxMicroseconds);
    }

    [Fact]
    public void Conta_leituras_menor_e_maior_pedido_e_o_maximo_de_duracao()
    {
        var meter = new CallbackMeter(Tps);

        meter.Record(480, 10);
        meter.Record(240, 70);
        meter.Record(1441, 30);

        var s = meter.Snapshot();
        Assert.Equal(3, s.Reads);
        Assert.Equal(240, s.MinFrames);
        Assert.Equal(1441, s.MaxFrames);
        Assert.Equal(70, s.MaxMicroseconds);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(49, 0)]
    [InlineData(50, 1)]
    [InlineData(199, 1)]
    [InlineData(200, 2)]
    [InlineData(999, 2)]
    [InlineData(1000, 3)]
    [InlineData(4999, 3)]
    [InlineData(5000, 4)]
    [InlineData(900_000, 4)]
    public void Histograma_cai_na_faixa_certa_nas_bordas(long microssegundos, int faixa)
    {
        var meter = new CallbackMeter(Tps);

        meter.Record(480, microssegundos);

        var s = meter.Snapshot();
        long[] faixas = [s.Under50Us, s.Under200Us, s.Under1Ms, s.Under5Ms, s.AtLeast5Ms];
        for (var i = 0; i < faixas.Length; i++) Assert.Equal(i == faixa ? 1 : 0, faixas[i]);
        Assert.Equal(microssegundos, s.MaxMicroseconds);
    }

    [Fact]
    public void Converte_ticks_do_Stopwatch_em_microssegundos()
    {
        var meter = new CallbackMeter(10_000_000); // 100 ns por tick

        meter.Record(480, 2_500); // 250 us

        Assert.Equal(250, meter.Snapshot().MaxMicroseconds);
        Assert.Equal(1, meter.Snapshot().Under1Ms);
    }

    [Fact]
    public void Registrar_nao_aloca()
    {
        var meter = new CallbackMeter(Tps);
        meter.Record(480, 10);

        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10_000; i++) meter.Record(480 + i % 7, i % 6000);
        var depois = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, depois - antes);
    }
}

public class OutputReopenPolicyTests
{
    [Theory]
    [InlineData(true, OutputState.Playing)]
    [InlineData(false, OutputState.Playing)]
    [InlineData(true, OutputState.NoOutput)]
    public void A_saida_que_parou_sempre_reabre(bool seguePadrao, OutputState estado)
    {
        Assert.True(OutputReopenPolicy.ShouldReopen(OutputTrigger.Stopped, seguePadrao, estado, "a", "a"));
    }

    [Fact]
    public void Sem_saida_qualquer_mudanca_de_dispositivo_tenta_abrir()
    {
        Assert.True(OutputReopenPolicy.ShouldReopen(OutputTrigger.DeviceChange, true, OutputState.NoOutput, null, null));
        Assert.True(OutputReopenPolicy.ShouldReopen(OutputTrigger.DeviceChange, false, OutputState.NoOutput, null, "fone"));
    }

    [Fact]
    public void Seguindo_o_padrao_reabre_so_se_o_padrao_mudou()
    {
        Assert.True(OutputReopenPolicy.ShouldReopen(OutputTrigger.DeviceChange, true, OutputState.Playing, "alto-falante", "fone"));
        Assert.False(OutputReopenPolicy.ShouldReopen(OutputTrigger.DeviceChange, true, OutputState.Playing, "fone", "fone"));
    }

    [Fact]
    public void Seguindo_o_padrao_sem_padrao_disponivel_reabre_para_cair_em_sem_saida()
    {
        Assert.True(OutputReopenPolicy.ShouldReopen(OutputTrigger.DeviceChange, true, OutputState.Playing, "fone", null));
    }

    [Fact]
    public void Dispositivo_fixo_tocando_ignora_mudanca_de_padrao()
    {
        Assert.False(OutputReopenPolicy.ShouldReopen(OutputTrigger.DeviceChange, false, OutputState.Playing, "fixo", "outro"));
    }
}
