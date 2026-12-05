using EarMerge.Core;

namespace EarMerge.Tests;

public class PacketBuilderTests
{
    private static byte[] Payload(byte valor = 0x11)
    {
        var payload = new byte[PcmBlockFragmenter.BlockBytes];
        payload.AsSpan().Fill(valor);
        return payload;
    }

    private static PacketHeader Ler(ReadOnlySpan<byte> pacote)
    {
        Assert.True(PacketHeader.TryParse(pacote, out var cabecalho));
        return cabecalho;
    }

    [Fact]
    public void Primeiro_pacote_tem_sequencia_e_timestamp_iniciais_e_payload_copiado()
    {
        var montador = new PacketBuilder(PacketChannel.System);
        var destino = new byte[PacketBuilder.MaxPacketBytes];
        var payload = Payload(0x5A);

        var tamanho = montador.Build(payload, destino);

        Assert.Equal(PacketHeader.Size + PcmBlockFragmenter.BlockBytes, tamanho);
        var cabecalho = Ler(destino.AsSpan(0, tamanho));
        Assert.Equal(PacketChannel.System, cabecalho.Channel);
        Assert.Equal(0u, cabecalho.Sequence);
        Assert.Equal(0u, cabecalho.Timestamp);
        Assert.Equal(48000u, cabecalho.SampleRate);
        Assert.Equal(2, cabecalho.Channels);
        Assert.Equal(1, cabecalho.Format);
        Assert.Equal(960, cabecalho.PayloadSize);
        Assert.Equal(payload, destino.AsSpan(PacketHeader.Size, payload.Length).ToArray());
    }

    [Fact]
    public void Sequencia_avanca_1_e_timestamp_avanca_240_por_pacote_enviado()
    {
        var montador = new PacketBuilder(PacketChannel.System);
        var destino = new byte[PacketBuilder.MaxPacketBytes];

        var primeiro = Ler(destino.AsSpan(0, montador.Build(Payload(), destino)));
        var segundo = Ler(destino.AsSpan(0, montador.Build(Payload(), destino)));
        var terceiro = Ler(destino.AsSpan(0, montador.Build(Payload(), destino)));

        Assert.Equal([0u, 1u, 2u], [primeiro.Sequence, segundo.Sequence, terceiro.Sequence]);
        Assert.Equal([0u, 240u, 480u], [primeiro.Timestamp, segundo.Timestamp, terceiro.Timestamp]);
    }

    [Fact]
    public void Bloco_silencioso_nao_enviado_avanca_so_o_timestamp()
    {
        var montador = new PacketBuilder(PacketChannel.System);
        var destino = new byte[PacketBuilder.MaxPacketBytes];

        var antes = Ler(destino.AsSpan(0, montador.Build(Payload(), destino)));
        montador.SkipBlock();
        montador.SkipBlock();
        var depois = Ler(destino.AsSpan(0, montador.Build(Payload(), destino)));

        Assert.Equal(antes.Sequence + 1, depois.Sequence); // sem salto: não é perda
        Assert.Equal(antes.Timestamp + 3 * 240, depois.Timestamp); // salto só no timestamp: silêncio
    }

    [Fact]
    public void Sequencia_e_timestamp_dao_a_volta_sem_erro()
    {
        var montador = new PacketBuilder(PacketChannel.System, uint.MaxValue, uint.MaxValue - 100);
        var destino = new byte[PacketBuilder.MaxPacketBytes];

        var ultimo = Ler(destino.AsSpan(0, montador.Build(Payload(), destino)));
        var seguinte = Ler(destino.AsSpan(0, montador.Build(Payload(), destino)));

        Assert.Equal(uint.MaxValue, ultimo.Sequence);
        Assert.Equal(0u, seguinte.Sequence);
        Assert.Equal(unchecked(uint.MaxValue - 100 + 240), seguinte.Timestamp);
    }

    [Fact]
    public void Envio_que_falhou_devolve_o_numero_da_sequencia_e_o_timestamp_segue_o_tempo()
    {
        var montador = new PacketBuilder(PacketChannel.System);
        var destino = new byte[PacketBuilder.MaxPacketBytes];

        var primeiro = Ler(destino.AsSpan(0, montador.Build(Payload(), destino)));
        montador.Build(Payload(), destino); // este envio falhou
        montador.UndoSequence();
        var depois = Ler(destino.AsSpan(0, montador.Build(Payload(), destino)));

        Assert.Equal(primeiro.Sequence + 1, depois.Sequence); // sem salto: o receptor não vê perda
        Assert.Equal(primeiro.Timestamp + 2 * 240, depois.Timestamp); // o tempo passou mesmo assim
    }

    [Fact]
    public void Desfazer_a_sequencia_em_zero_da_a_volta_do_uint32()
    {
        var montador = new PacketBuilder(PacketChannel.System);
        var destino = new byte[PacketBuilder.MaxPacketBytes];

        montador.Build(Payload(), destino);
        montador.UndoSequence();
        var depois = Ler(destino.AsSpan(0, montador.Build(Payload(), destino)));

        Assert.Equal(0u, depois.Sequence);
    }

    [Fact]
    public void Usa_o_canal_pedido()
    {
        var montador = new PacketBuilder(PacketChannel.Microphone);
        var destino = new byte[PacketBuilder.MaxPacketBytes];

        Assert.Equal(PacketChannel.Microphone, Ler(destino.AsSpan(0, montador.Build(Payload(), destino))).Channel);
    }

    [Fact]
    public void Payload_maior_que_o_limite_lanca()
    {
        var montador = new PacketBuilder(PacketChannel.System);

        Assert.Throws<ArgumentOutOfRangeException>(() => montador.Build(new byte[PacketHeader.MaxPayload + 4], new byte[2000]));
    }

    [Fact]
    public void Destino_pequeno_lanca()
    {
        var montador = new PacketBuilder(PacketChannel.System);

        Assert.Throws<ArgumentException>(() => montador.Build(Payload(), new byte[PacketHeader.Size + 959]));
    }

    [Fact]
    public void Build_e_SkipBlock_nao_alocam()
    {
        var montador = new PacketBuilder(PacketChannel.System);
        var destino = new byte[PacketBuilder.MaxPacketBytes];
        var payload = Payload();
        montador.Build(payload, destino); // aquece

        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            montador.Build(payload, destino);
            montador.SkipBlock();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - antes);
    }
}
