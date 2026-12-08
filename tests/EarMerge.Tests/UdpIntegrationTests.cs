using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using EarMerge.Core;
using EarMerge.Network;

namespace EarMerge.Tests;

// Integração em 127.0.0.1, sem áudio. Porta escolhida pelo sistema (porta 0).
public class UdpIntegrationTests
{
    private sealed record Recebido(SenderKey Chave, PacketHeader Cabecalho, byte[] Payload, long Instante);

    private static (UdpAudioReceiver Receptor, List<Recebido> Recebidos) AbrirReceptor()
    {
        var receptor = new UdpAudioReceiver(0);
        var recebidos = new List<Recebido>();
        receptor.PacketReceived += (SenderKey chave, in PacketHeader cabecalho, ReadOnlySpan<byte> payload, long instante) =>
        {
            lock (recebidos) recebidos.Add(new Recebido(chave, cabecalho, payload.ToArray(), instante));
        };
        receptor.Start();
        return (receptor, recebidos);
    }

    private static int Contagem(List<Recebido> recebidos)
    {
        lock (recebidos) return recebidos.Count;
    }

    private static void Esperar(Func<bool> condicao) =>
        Assert.True(SpinWait.SpinUntil(condicao, TimeSpan.FromSeconds(5)), "tempo esgotado esperando pacotes em 127.0.0.1");

    private static void EnviarBlocos(UdpAudioSender emissor, PacketBuilder montador, int quantidade, byte valor)
    {
        var payload = new byte[PcmBlockFragmenter.BlockBytes];
        payload.AsSpan().Fill(valor);
        var destino = new byte[PacketBuilder.MaxPacketBytes];
        for (var i = 0; i < quantidade; i++)
            Assert.True(emissor.Send(destino.AsSpan(0, montador.Build(payload, destino))));
    }

    private static byte[] Pacote(PacketChannel canal, uint sequencia, uint timestamp)
    {
        var bytes = new byte[PacketHeader.Size + PcmBlockFragmenter.BlockBytes];
        new PacketHeader(canal, sequencia, timestamp, PacketHeader.SupportedSampleRate, PacketHeader.SupportedChannels, PacketHeader.FormatPcm16, (ushort)PcmBlockFragmenter.BlockBytes).Write(bytes);
        return bytes;
    }

    [Fact]
    public void Pacotes_enviados_chegam_inteiros_e_em_ordem_com_a_origem_e_o_instante()
    {
        var (receptor, recebidos) = AbrirReceptor();
        using var _ = receptor;
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.LocalPort);
        var antes = Stopwatch.GetTimestamp();

        EnviarBlocos(emissor, new PacketBuilder(PacketChannel.System), 20, 0x33);

        Esperar(() => Contagem(recebidos) == 20);
        Assert.Equal(20, emissor.Sent);
        Assert.Equal(0, emissor.Errors);
        Assert.Equal(0, receptor.InvalidPackets);
        lock (recebidos)
        {
            Assert.Equal(Enumerable.Range(0, 20).Select(i => (uint)i), recebidos.Select(r => r.Cabecalho.Sequence));
            Assert.All(recebidos, r => Assert.Equal(PacketChannel.System, r.Cabecalho.Channel));
            Assert.All(recebidos, r => Assert.True(r.Payload.All(b => b == 0x33) && r.Payload.Length == PcmBlockFragmenter.BlockBytes));
            Assert.Single(recebidos.Select(r => r.Chave).Distinct());
            Assert.All(recebidos, r => Assert.InRange(r.Instante, antes, Stopwatch.GetTimestamp()));
        }
    }

    [Fact]
    public void Datagrama_invalido_ou_gigante_e_contado_e_nao_chega_ao_tratador()
    {
        var (receptor, recebidos) = AbrirReceptor();
        using var _ = receptor;
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.LocalPort);

        emissor.Send(new byte[] { 1, 2, 3 });
        emissor.Send(new byte[3000]); // maior que um datagrama do protocolo
        emissor.Send(new byte[60000]); // quase o teto de um datagrama UDP
        var curto = Pacote(PacketChannel.System, 0, 0);
        emissor.Send(curto.AsSpan(0, curto.Length - 1)); // tamanho declarado diferente do que chegou
        EnviarBlocos(emissor, new PacketBuilder(PacketChannel.System), 1, 0x01);

        Esperar(() => Contagem(recebidos) == 1);
        Esperar(() => receptor.InvalidPackets == 4);
        Assert.Equal(0, receptor.ReceiveErrors);
    }

    [Fact]
    public void Entrega_tambem_o_pacote_fora_de_ordem_e_o_duplicado_porque_a_contagem_e_do_jitter_buffer()
    {
        var (receptor, recebidos) = AbrirReceptor();
        using var _ = receptor;
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.LocalPort);

        foreach (var sequencia in new uint[] { 0, 2, 1, 1 })
            Assert.True(emissor.Send(Pacote(PacketChannel.System, sequencia, sequencia * 240)));

        Esperar(() => Contagem(recebidos) == 4);
        lock (recebidos) Assert.Equal(new uint[] { 0, 2, 1, 1 }, recebidos.Select(r => r.Cabecalho.Sequence));
    }

    [Fact]
    public void Dois_emissores_no_mesmo_ip_chegam_com_duas_chaves_e_o_registro_conta_cada_um()
    {
        var (receptor, recebidos) = AbrirReceptor();
        using var _ = receptor;
        var registro = new SenderRegistry();
        receptor.PacketReceived += (SenderKey chave, in PacketHeader cabecalho, ReadOnlySpan<byte> payload, long instante) =>
            registro.Push(chave, cabecalho, payload, instante);
        using var primeiro = new UdpAudioSender(IPAddress.Loopback, receptor.LocalPort);
        using var segundo = new UdpAudioSender(IPAddress.Loopback, receptor.LocalPort);

        EnviarBlocos(primeiro, new PacketBuilder(PacketChannel.System), 5, 0x01);
        EnviarBlocos(segundo, new PacketBuilder(PacketChannel.System, 5000), 3, 0x02);

        Esperar(() => Contagem(recebidos) == 8);
        Esperar(() => registro.Entries.Sum(e => e.Buffer.Received) == 8);
        var chaves = registro.Entries.Select(e => e.Key).ToArray();
        Assert.Equal(2, chaves.Length);
        Assert.Equal(chaves[0].Address, chaves[1].Address);
        Assert.NotEqual(chaves[0].Port, chaves[1].Port);
        // 127.0.0.1 na ordem dos bytes do SocketAddress: prova a montagem da chave.
        Assert.Equal(BitConverter.ToUInt32([127, 0, 0, 1]), chaves[0].Address);
        Assert.Equal(new long[] { 3, 5 }, registro.Entries.Select(e => e.Buffer.Received).Order().ToArray());
        Assert.Equal(0, registro.Entries.Sum(e => e.Buffer.Lost));
    }

    [Fact]
    public void Pacote_de_microfone_e_de_controle_invalido_chega_ao_tratador_mas_o_registro_ignora_e_conta()
    {
        var (receptor, recebidos) = AbrirReceptor();
        using var _ = receptor;
        var registro = new SenderRegistry();
        receptor.PacketReceived += (SenderKey chave, in PacketHeader cabecalho, ReadOnlySpan<byte> payload, long instante) =>
            registro.Push(chave, cabecalho, payload, instante);
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.LocalPort);

        emissor.Send(Pacote(PacketChannel.Microphone, 0, 0));
        emissor.Send(Pacote(PacketChannel.Control, 0, 0));
        emissor.Send(Pacote(PacketChannel.System, 0, 0));

        Esperar(() => Contagem(recebidos) == 3);
        Esperar(() => registro.IgnoredChannel == 1 && registro.ControlInvalid == 1 && registro.Created == 1); // o controle com payload de áudio é controle inválido, não "outro canal" // o tratador de recepção do teste roda antes do registro: esperar o registro, não só o tratador
        Assert.Equal(1, registro.Count);
        Assert.Equal(1, registro.Created);
    }

    [Fact]
    public void Erro_de_envio_guarda_o_codigo_do_soquete()
    {
        using var emissor = new UdpAudioSender(IPAddress.Loopback, 50555);
        Assert.Equal(SocketError.Success, emissor.LastError);

        Assert.False(emissor.Send(new byte[70000])); // maior que o máximo de um datagrama UDP

        Assert.Equal(1, emissor.Errors);
        Assert.Equal(SocketError.MessageSize, emissor.LastError);
    }

    [Fact]
    public void Envio_depois_do_Dispose_e_contado_como_erro_e_nao_lanca()
    {
        var emissor = new UdpAudioSender(IPAddress.Loopback, 50555);
        emissor.Dispose();

        Assert.False(emissor.Send(new byte[PacketHeader.Size]));

        Assert.Equal(1, emissor.Errors);
        Assert.Equal(0, emissor.Sent);
    }

    [Fact]
    public void Emissor_com_receptor_desligado_nao_lanca()
    {
        int portaLivre;
        using (var receptor = new UdpAudioReceiver(0)) portaLivre = receptor.LocalPort;
        using var emissor = new UdpAudioSender(IPAddress.Loopback, portaLivre);

        EnviarBlocos(emissor, new PacketBuilder(PacketChannel.System), 5, 0x01);

        Assert.Equal(5, emissor.Sent);
    }

    [Fact]
    public void Dispose_do_receptor_para_a_thread_e_pode_repetir()
    {
        var receptor = new UdpAudioReceiver(0);
        receptor.Start();

        receptor.Dispose();
        receptor.Dispose();
    }

    [Fact]
    public void Emissor_so_aceita_IPv4()
    {
        Assert.Throws<ArgumentException>(() => new UdpAudioSender(IPAddress.IPv6Loopback, 50555));
    }
}
