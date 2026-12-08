using EarMerge.Core;

namespace EarMerge.Tests;

public class JitterBufferRestartTests
{
    private const int Block = JitterTestSupport.Block;

    // Alvo de 30 ms = 1440 quadros = 6 pacotes de 240.
    private static JitterBuffer Tocando(out int proximo)
    {
        var buffer = new JitterBuffer(30);
        for (var i = 0; i < 6; i++) JitterTestSupport.PushBlock(buffer, i, 1000);
        proximo = 6;
        return buffer;
    }

    private static SenderState Estado(JitterBuffer buffer) => buffer.GetSnapshot(0, 0, null).State;

    [Fact]
    public void Restart_volta_a_pre_encher_e_devolve_silencio_ate_o_alvo()
    {
        var buffer = Tocando(out var proximo);
        Assert.Equal(SenderState.Active, Estado(buffer));
        Assert.Equal(1000, JitterTestSupport.ReadLeft(buffer, 480)[479]);

        buffer.Restart();

        Assert.Equal(SenderState.Connecting, Estado(buffer));
        // O começo da leitura ainda desce em fade (1,5 ms) a partir do último áudio tocado; dali em diante é silêncio.
        JitterTestSupport.AssertAll(JitterTestSupport.ReadLeft(buffer, 480), JitterTestSupport.Fade, 480, 0);

        // Cinco pacotes novos ainda não chegam ao alvo: segue silêncio. O sexto fecha o pré-enchimento.
        const uint longe = 100_000;
        for (var i = 0; i < 5; i++) JitterTestSupport.PushBlock(buffer, proximo + i, 2000, firstTimestamp: longe);
        JitterTestSupport.AssertAll(JitterTestSupport.ReadLeft(buffer, 480), 0, 480, 0);
        JitterTestSupport.PushBlock(buffer, proximo + 5, 2000, firstTimestamp: longe);
        Assert.Equal(SenderState.Active, Estado(buffer));
        var depois = JitterTestSupport.ReadLeft(buffer, 480);
        Assert.Equal(2000, depois[479]);
    }

    [Fact]
    public void Restart_mantem_os_contadores_e_aceita_timestamp_muito_a_frente_sem_ressincronizar()
    {
        var buffer = Tocando(out var proximo);
        var recebidos = buffer.Received;

        buffer.Restart();
        Assert.Equal(recebidos, buffer.Received);

        JitterTestSupport.PushBlock(buffer, proximo, 3000, firstTimestamp: 150_000);

        Assert.Equal(0, buffer.Resyncs);
        Assert.Equal(recebidos + 1, buffer.Received);
        Assert.Equal(0, buffer.Lost);
    }

    [Fact]
    public void Restart_de_buffer_sem_pacote_nao_faz_nada_de_ruim()
    {
        var buffer = new JitterBuffer(30);

        buffer.Restart();

        Assert.Equal(SenderState.Disconnected, Estado(buffer));
        JitterTestSupport.AssertAll(JitterTestSupport.ReadLeft(buffer, 480), 0, 480, 0);
    }
}
