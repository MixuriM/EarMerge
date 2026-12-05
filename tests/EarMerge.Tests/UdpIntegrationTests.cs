using System.Net;
using System.Net.Sockets;
using EarMerge.Core;
using EarMerge.Network;

namespace EarMerge.Tests;

// Integração em 127.0.0.1, sem áudio. Porta escolhida pelo sistema (porta 0).
public class UdpIntegrationTests
{
    private sealed record Recebido(PacketHeader Cabecalho, byte[] Payload);

    private static (UdpAudioReceiver Receptor, List<Recebido> Recebidos) AbrirReceptor()
    {
        var receptor = new UdpAudioReceiver(0);
        var recebidos = new List<Recebido>();
        receptor.PacketReceived += (in PacketHeader cabecalho, ReadOnlySpan<byte> payload) =>
        {
            lock (recebidos) recebidos.Add(new Recebido(cabecalho, payload.ToArray()));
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

    [Fact]
    public void Pacotes_enviados_chegam_inteiros_e_em_ordem()
    {
        var (receptor, recebidos) = AbrirReceptor();
        using var _ = receptor;
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.LocalPort);

        EnviarBlocos(emissor, new PacketBuilder(PacketChannel.System), 20, 0x33);

        Esperar(() => Contagem(recebidos) == 20);
        Assert.Equal(20, emissor.Sent);
        Assert.Equal(0, emissor.Errors);
        Assert.Equal(20, receptor.Stats.Received);
        Assert.Equal(0, receptor.Stats.Lost);
        Assert.Equal(0, receptor.Stats.Invalid);
        lock (recebidos)
        {
            Assert.Equal(Enumerable.Range(0, 20).Select(i => (uint)i), recebidos.Select(r => r.Cabecalho.Sequence));
            Assert.All(recebidos, r => Assert.Equal(PacketChannel.System, r.Cabecalho.Channel));
            Assert.All(recebidos, r => Assert.True(r.Payload.All(b => b == 0x33) && r.Payload.Length == PcmBlockFragmenter.BlockBytes));
        }
    }

    [Fact]
    public void Datagrama_invalido_e_contado_e_nao_chega_ao_tratador()
    {
        var (receptor, recebidos) = AbrirReceptor();
        using var _ = receptor;
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.LocalPort);

        emissor.Send(new byte[] { 1, 2, 3 });
        emissor.Send(new byte[3000]); // maior que um datagrama do protocolo
        EnviarBlocos(emissor, new PacketBuilder(PacketChannel.System), 1, 0x01);

        Esperar(() => Contagem(recebidos) == 1);
        Esperar(() => receptor.Stats.Invalid == 2);
        Assert.Equal(1, receptor.Stats.Received);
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
    public void Emissor_reiniciado_com_outra_porta_de_origem_zera_os_contadores()
    {
        var (receptor, recebidos) = AbrirReceptor();
        using var _ = receptor;
        var origens = new List<IPEndPoint>();
        receptor.SourceChanged += origem => origens.Add(origem);

        using (var primeiro = new UdpAudioSender(IPAddress.Loopback, receptor.LocalPort))
        {
            var montador = new PacketBuilder(PacketChannel.System);
            EnviarBlocos(primeiro, montador, 3, 0x01);
            montador.Build(new byte[PcmBlockFragmenter.BlockBytes], new byte[PacketBuilder.MaxPacketBytes]); // salta 1 na sequência
            EnviarBlocos(primeiro, montador, 1, 0x01);
            Esperar(() => Contagem(recebidos) == 4);
            Assert.Equal(1, receptor.Stats.Lost);
        }

        using var segundo = new UdpAudioSender(IPAddress.Loopback, receptor.LocalPort);
        EnviarBlocos(segundo, new PacketBuilder(PacketChannel.System, 5000), 2, 0x02);

        Esperar(() => Contagem(recebidos) == 6);
        Assert.Equal(2, receptor.Stats.Received);
        Assert.Equal(0, receptor.Stats.Lost);
        Assert.Equal(2, receptor.SourceChanges);
        Assert.Equal(2, origens.Count);
        Assert.NotEqual(origens[0], origens[1]);
        Assert.Equal(IPAddress.Loopback, origens[1].Address);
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
