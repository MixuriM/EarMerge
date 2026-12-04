using EarMerge.Core;

namespace EarMerge.Tests;

public class PacketReceiveStatsTests
{
    private readonly PacketReceiveStats _estatisticas = new();

    private static byte[] Pacote(uint sequencia, uint timestamp = 0)
    {
        var bytes = new byte[PacketHeader.Size + PcmBlockFragmenter.BlockBytes];
        new PacketHeader(PacketChannel.System, sequencia, timestamp, 48000, 2, 1, PcmBlockFragmenter.BlockBytes).Write(bytes);
        return bytes;
    }

    private PacketVerdict Receber(uint sequencia) => _estatisticas.Accept(Pacote(sequencia), out _);

    private void Receber(params uint[] sequencias)
    {
        foreach (var s in sequencias) Receber(s);
    }

    [Fact]
    public void Primeiro_pacote_nao_conta_perda_qualquer_que_seja_a_sequencia()
    {
        Assert.Equal(PacketVerdict.InOrder, Receber(5000));

        Assert.Equal(1, _estatisticas.Received);
        Assert.Equal(0, _estatisticas.Lost);
    }

    [Fact]
    public void Pacotes_em_ordem_nao_geram_perda()
    {
        Receber(10, 11, 12);

        Assert.Equal(3, _estatisticas.Received);
        Assert.Equal(0, _estatisticas.Lost);
        Assert.Equal(0, _estatisticas.OutOfOrder);
        Assert.Equal(0, _estatisticas.Duplicates);
    }

    [Fact]
    public void Salto_na_sequencia_conta_os_pacotes_que_faltaram()
    {
        Receber(10, 14);

        Assert.Equal(2, _estatisticas.Received);
        Assert.Equal(3, _estatisticas.Lost);
    }

    [Fact]
    public void Pacote_atrasado_que_chega_depois_deixa_de_ser_perdido()
    {
        Receber(10, 12);
        Assert.Equal(1, _estatisticas.Lost);

        Assert.Equal(PacketVerdict.OutOfOrder, Receber(11));

        Assert.Equal(0, _estatisticas.Lost);
        Assert.Equal(1, _estatisticas.OutOfOrder);
        Assert.Equal(3, _estatisticas.Received);
    }

    [Fact]
    public void Pacote_repetido_e_duplicado_e_nao_conta_como_recebido()
    {
        Receber(10, 11);

        Assert.Equal(PacketVerdict.Duplicate, Receber(11)); // o mais recente
        Assert.Equal(PacketVerdict.Duplicate, Receber(10)); // um anterior

        Assert.Equal(2, _estatisticas.Received);
        Assert.Equal(2, _estatisticas.Duplicates);
        Assert.Equal(0, _estatisticas.Lost);
    }

    [Fact]
    public void Atrasado_repetido_e_duplicado()
    {
        Receber(10, 12, 11);

        Assert.Equal(PacketVerdict.Duplicate, Receber(11));

        Assert.Equal(1, _estatisticas.Duplicates);
        Assert.Equal(0, _estatisticas.Lost);
    }

    [Fact]
    public void Sequencia_que_da_a_volta_do_uint32_nao_gera_perda()
    {
        Receber(uint.MaxValue - 1, uint.MaxValue, 0, 1);

        Assert.Equal(4, _estatisticas.Received);
        Assert.Equal(0, _estatisticas.Lost);
        Assert.Equal(0, _estatisticas.OutOfOrder);
    }

    [Fact]
    public void Perda_na_volta_do_uint32_e_contada()
    {
        Receber(uint.MaxValue, 2);

        Assert.Equal(2, _estatisticas.Lost); // 0 e 1
    }

    [Fact]
    public void Atrasado_na_volta_do_uint32_e_fora_de_ordem()
    {
        Receber(uint.MaxValue - 1, 1);
        Assert.Equal(2, _estatisticas.Lost); // uint.MaxValue e 0

        Assert.Equal(PacketVerdict.OutOfOrder, Receber(uint.MaxValue));

        Assert.Equal(1, _estatisticas.Lost);
        Assert.Equal(1, _estatisticas.OutOfOrder);
    }

    [Fact]
    public void Muito_atrasado_alem_da_janela_e_fora_de_ordem_e_nao_desconta_a_perda()
    {
        Receber(10, 200);
        Assert.Equal(189, _estatisticas.Lost);

        Assert.Equal(PacketVerdict.OutOfOrder, Receber(10));

        Assert.Equal(1, _estatisticas.OutOfOrder);
        Assert.Equal(189, _estatisticas.Lost);
    }

    [Fact]
    public void Pacote_anterior_ao_primeiro_visto_nao_vira_recebido_nem_desconta_perda()
    {
        Receber(10, 12);

        Assert.Equal(PacketVerdict.Duplicate, Receber(9));

        Assert.Equal(1, _estatisticas.Lost);
        Assert.Equal(2, _estatisticas.Received);
    }

    [Fact]
    public void Salto_so_no_timestamp_nao_e_perda()
    {
        _estatisticas.Accept(Pacote(1, 0), out _);
        _estatisticas.Accept(Pacote(2, 240 * 50), out _); // 50 blocos silenciosos não enviados

        Assert.Equal(0, _estatisticas.Lost);
    }

    [Fact]
    public void Datagrama_invalido_so_incrementa_o_contador_de_invalidos()
    {
        Receber(10);

        Assert.Equal(PacketVerdict.Invalid, _estatisticas.Accept(new byte[] { 1, 2, 3 }, out _));
        Assert.Equal(PacketVerdict.Invalid, _estatisticas.Accept([], out _));

        Assert.Equal(2, _estatisticas.Invalid);
        Assert.Equal(1, _estatisticas.Received);
        Assert.Equal(0, _estatisticas.Lost);
        Assert.Equal(PacketVerdict.InOrder, Receber(11));
        Assert.Equal(0, _estatisticas.Lost);
    }

    [Fact]
    public void Devolve_o_cabecalho_lido()
    {
        _estatisticas.Accept(Pacote(77, 1234), out var cabecalho);

        Assert.Equal(77u, cabecalho.Sequence);
        Assert.Equal(1234u, cabecalho.Timestamp);
    }

    [Fact]
    public void Reset_zera_os_contadores_e_o_proximo_pacote_e_o_primeiro()
    {
        Receber(10, 14, 14);
        _estatisticas.Accept(new byte[3], out _);

        _estatisticas.Reset();

        Assert.Equal([0L, 0L, 0L, 0L, 0L],
            [_estatisticas.Received, _estatisticas.Lost, _estatisticas.OutOfOrder, _estatisticas.Duplicates, _estatisticas.Invalid]);
        Assert.Equal(PacketVerdict.InOrder, Receber(3));
        Assert.Equal(0, _estatisticas.Lost);
    }

    [Fact]
    public void Percentual_de_perda_e_perdidos_sobre_esperados()
    {
        Assert.Equal(0, _estatisticas.LossPercent);

        Receber(0, 1, 2, 4); // 4 recebidos, 1 perdido: 1 de 5

        Assert.Equal(20.0, _estatisticas.LossPercent, 6);
    }

    [Fact]
    public void Accept_nao_aloca()
    {
        var pacotes = Enumerable.Range(0, 1000).Select(i => Pacote((uint)i)).ToArray();
        _estatisticas.Accept(Pacote(uint.MaxValue), out _); // aquece

        var antes = GC.GetAllocatedBytesForCurrentThread();
        foreach (var pacote in pacotes)
            _estatisticas.Accept(pacote, out _);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - antes);
    }
}
