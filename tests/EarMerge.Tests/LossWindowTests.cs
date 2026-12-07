using EarMerge.Core;

namespace EarMerge.Tests;

/// <summary>Relógio virtual de 1000 ticks por segundo. A janela guarda 10 baldes de 1 s.</summary>
public class LossWindowTests
{
    private readonly LossWindow _window = new(1000);

    [Fact]
    public void Sem_pacotes_a_perda_e_zero()
    {
        Assert.Equal(0, _window.Percent(0));
    }

    [Fact]
    public void Calcula_perdidos_sobre_esperados()
    {
        _window.Record(0, 95, 0);
        _window.Record(500, 0, 5);

        Assert.Equal(5.0, _window.Percent(900), 6);
    }

    [Fact]
    public void Pacote_atrasado_que_chega_desfaz_a_perda_e_nunca_da_percentual_negativo()
    {
        _window.Record(0, 10, 3);
        _window.Record(100, 1, -1);
        Assert.Equal(2.0 / 13 * 100, _window.Percent(200), 6);

        _window.Record(15_000, 0, -50); // exagero: um desfazimento sem perda na janela
        Assert.Equal(0, _window.Percent(15_000));
    }

    [Fact]
    public void A_perda_sai_da_janela_depois_de_10_segundos()
    {
        _window.Record(0, 90, 10); // balde 0
        _window.Record(9000, 100, 0); // balde 9

        Assert.Equal(10.0 / 200 * 100, _window.Percent(9999), 6); // balde 0 ainda dentro
        Assert.Equal(0, _window.Percent(10_000)); // o balde 0 saiu, só sobra o balde 9 sem perda
    }

    [Fact]
    public void Silencio_longo_esvazia_a_janela_inteira()
    {
        _window.Record(0, 50, 50);

        Assert.Equal(0, _window.Percent(60_000));
    }

    [Fact]
    public void Baldes_pulados_sao_zerados_ao_reaproveitar_posicao()
    {
        _window.Record(0, 10, 10);
        _window.Record(10_000, 10, 0); // cai na mesma posição do balde 0

        Assert.Equal(0, _window.Percent(10_500));
    }

    [Fact]
    public void Relogio_que_anda_para_tras_nao_quebra()
    {
        _window.Record(5000, 10, 0);
        _window.Record(100, 10, 10);

        Assert.Equal(10.0 / 30 * 100, _window.Percent(5100), 6);
    }

    [Fact]
    public void Frequencia_invalida_e_recusada_no_construtor()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LossWindow(0));
    }
}
