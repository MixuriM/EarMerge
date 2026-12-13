using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.Tests;

// Textos, medidor e nome acessível do cartão do emissor (Etapa 6, parte 2b, D2, D4 e D9). Só o view model, sem tela.
public class SenderCardViewModelTests
{
    private static SenderSnapshot Snapshot(SenderState state = SenderState.Active, double loss = 0, long lost = 0, long received = 15300, long underruns = 0,
        double buffer = 30, double output = 5, double? rtt = 6, double latency = 38, float peak = 0.5f, float rms = 0.25f) =>
        new(state, received, lost, 0, 0, 0, underruns, 0, 0, 0, 0, 0, 0, 0, new Level(peak, rms), loss, buffer, output, rtt, latency);

    private static SenderCardViewModel Cartao(SenderSnapshot snapshot, string? nome = "Notebook-Marcos", bool chave = false)
    {
        var card = new SenderCardViewModel(new SenderKey(0x0E00A8C0, 50412), (_, _) => true);
        card.Update(new SenderStatus(card.Key, snapshot, nome), chave);
        return card;
    }

    [Fact]
    public void Ativo_mostra_latencia_perda_e_rtt_com_virgula_decimal()
    {
        var card = Cartao(Snapshot());

        Assert.Equal("Ativo", card.StateText);
        Assert.Equal("38 ms", card.LatencyText);
        Assert.Equal("0,0%", card.LossText);
        Assert.Equal("6 ms", card.RttText);
    }

    [Fact]
    public void Detalhes_do_cartao_expandido_vem_do_snapshot()
    {
        var card = Cartao(Snapshot(buffer: 30, output: 5, rtt: 6, lost: 0, received: 15300, underruns: 2));

        Assert.Equal("buffer 30 ms + saída 5 ms + rede 3 ms", card.LatencyDetail);
        Assert.Equal("0 perdidos de 15\u00A0300 recebidos, 2 esvaziamentos", card.LossDetail);
    }

    [Fact]
    public void Sem_RTT_a_rede_fica_sem_RTT_e_o_RTT_vira_traco()
    {
        var card = Cartao(Snapshot(SenderState.Connecting, rtt: null, latency: 42, output: 10), nome: null);

        Assert.Equal("-", card.RttText);
        Assert.Equal("buffer 30 ms + saída 10 ms + rede sem RTT", card.LatencyDetail);
        Assert.Equal("Conectando", card.StateText);
        Assert.Equal("192.168.0.14:50412", card.DisplayName);
        Assert.Equal("Nome não informado", card.SecondaryName);
    }

    [Fact]
    public void Com_nome_a_segunda_linha_e_o_endereco()
    {
        var card = Cartao(Snapshot());

        Assert.Equal("192.168.0.14:50412", card.SecondaryName);
        Assert.True(card.HasName);
        Assert.Equal("192.168.0.14", card.Ip);
        Assert.Equal(50412, card.Port);
        Assert.Equal("IP 192.168.0.14, Porta UDP 50412", card.AddressDescription);
    }

    [Fact]
    public void Desconectado_nao_inventa_numeros()
    {
        var card = Cartao(Snapshot(SenderState.Disconnected, rtt: null, latency: 12));

        Assert.Equal("-", card.LatencyText);
        Assert.Equal("-", card.LossText);
        Assert.Equal("-", card.RttText);
        Assert.Equal("buffer - + saída - + rede -", card.LatencyDetail);
        Assert.Equal("sem dados", card.LossDetail);
        Assert.Equal("Notebook-Marcos, Desconectado", card.AutomationName);
    }

    [Fact]
    public void Nome_acessivel_segue_o_padrao_da_Etapa_5()
    {
        var card = Cartao(Snapshot(loss: 1.26, latency: 38.4));

        Assert.Equal("Notebook-Marcos, Ativo", card.AutomationName);
        Assert.Equal("latência 38 milissegundos, perda 1,3 por cento", card.AutomationHelp);
    }

    [Theory]
    [InlineData(0f, 0.0)]
    [InlineData(1f, 1.0)]
    [InlineData(0.001f, 0.0)] // -60 dBFS é o piso
    [InlineData(0.1f, 2.0 / 3.0)] // -20 dBFS
    [InlineData(float.NaN, 0.0)]
    [InlineData(5f, 1.0)]
    [InlineData(-1f, 0.0)]
    public void Medidor_vai_de_0_a_1_pela_escala_de_decibeis_sem_quebrar_fora_da_faixa(float linear, double esperado)
    {
        var card = Cartao(Snapshot(rms: linear, peak: linear));

        Assert.Equal(esperado, card.LevelRmsUnit, 3);
        Assert.Equal(esperado, card.LevelPeakUnit, 3);
    }

    [Fact]
    public void Atualizar_sem_mudanca_nao_levanta_eventos()
    {
        var card = Cartao(Snapshot());
        var eventos = 0;
        card.PropertyChanged += (_, _) => eventos++;

        for (var i = 0; i < 100; i++) card.Update(new SenderStatus(card.Key, Snapshot(), "Notebook-Marcos"), false);

        Assert.Equal(0, eventos);
    }

    [Fact]
    public void Selo_do_microfone_tem_texto_longo_e_curto()
    {
        var card = Cartao(Snapshot(), chave: true);
        card.MicrophoneBadge = MicrophoneBadge.Sending;

        Assert.Equal("Microfone transmitindo", card.MicrophoneBadgeText);
        Assert.Equal("Transmitindo", card.MicrophoneBadgeShortText);

        card.MicrophoneBadge = MicrophoneBadge.NoAccess;
        Assert.Equal("Sem acesso ao microfone", card.MicrophoneBadgeText);
        card.MicrophoneBadge = MicrophoneBadge.Disconnected;
        Assert.Equal("Microfone desconectado", card.MicrophoneBadgeText);
        card.MicrophoneBadge = MicrophoneBadge.Muted;
        Assert.Equal("Microfone mudo", card.MicrophoneBadgeText);
        card.MicrophoneBadge = MicrophoneBadge.None;
        Assert.Null(card.MicrophoneBadgeText);
    }

    [Fact]
    public void Nome_acessivel_da_chave_diz_o_emissor_e_o_estado()
    {
        var card = Cartao(Snapshot(), chave: true);
        Assert.Equal("Microfone de Notebook-Marcos, ligado", card.MicrophoneSwitchName);

        card.MicrophoneEnabled = false;
        Assert.Equal("Microfone de Notebook-Marcos, desligado", card.MicrophoneSwitchName);
    }
}
