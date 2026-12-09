using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using EarMerge.Core;
using EarMerge.Network;

namespace EarMerge.Tests;

// Etapa 4, parte 1, rede (D3 e D7): o canal 2 sai do soquete do receptor e chega ao emissor, que só o aceita do destino. Integração em 127.0.0.1, sem áudio.
public class MicrophoneNetworkTests
{
    private const int FloatsPerBlock = PcmBlockFragmenter.SamplesPerBlock;

    // Etapa 4, parte 2 (D9): o alvo do jitter buffer do microfone vem do construtor (--mic-alvo-ms do SenderTest), com o mesmo limite do JitterBuffer.
    [Theory]
    [InlineData(JitterBuffer.MinTargetMs - 1)]
    [InlineData(JitterBuffer.MaxTargetMs + 1)]
    public void Alvo_do_microfone_fora_do_limite_e_recusado(int alvoMs)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new UdpAudioSender(IPAddress.Loopback, 45555, alvoMs));
    }

    [Theory]
    [InlineData(JitterBuffer.MinTargetMs)]
    [InlineData(60)]
    [InlineData(JitterBuffer.MaxTargetMs)]
    public void Alvo_do_microfone_dentro_do_limite_e_aceito_e_o_padrao_continua_20(int alvoMs)
    {
        using var configurado = new UdpAudioSender(IPAddress.Loopback, 45555, alvoMs);
        using var padrao = new UdpAudioSender(IPAddress.Loopback, 45555);

        Assert.NotNull(configurado.Microphone);
        Assert.Equal(20, UdpAudioSender.MicrophoneTargetMs);
        Assert.NotNull(padrao.Microphone);
    }

    private sealed class Rede : IDisposable
    {
        public readonly SenderRegistry Registro = new();
        public readonly UdpAudioReceiver Receiver;
        public readonly MicrophoneReturn Retorno;

        public Rede()
        {
            Receiver = new UdpAudioReceiver(0, new ControlEchoResponder().Respond);
            Receiver.PacketReceived += (SenderKey chave, in PacketHeader cabecalho, ReadOnlySpan<byte> payload, long instante) =>
                Registro.Push(chave, cabecalho, payload, instante);
            Receiver.Start();
            Retorno = new MicrophoneReturn(Registro, Receiver.SendTo);
        }

        public void Dispose() => Receiver.Dispose();
    }

    private static void Esperar(Func<bool> condicao) =>
        Assert.True(SpinWait.SpinUntil(condicao, TimeSpan.FromSeconds(5)), "tempo esgotado esperando o canal 2 em 127.0.0.1");

    private static float[] Blocos(int quantidade, float valor) => Enumerable.Repeat(valor, quantidade * FloatsPerBlock).ToArray();

    /// <summary>Emissor que se apresenta ao receptor só com um ping (D1), sem mandar áudio. Devolve a chave que o receptor viu.</summary>
    private static SenderKey Apresentar(Rede rede, UdpAudioSender emissor)
    {
        var payload = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Ping, 1, Stopwatch.GetTimestamp(), ControlMessage.RttNotMeasured).Write(payload);
        var pacote = new byte[PacketHeader.Size + payload.Length];
        new PacketBuilder(PacketChannel.Control).Build(payload, pacote);
        emissor.Send(pacote);
        Esperar(() => rede.Registro.Entries.Any(e => e.Key.Port == emissor.LocalPort));
        return rede.Registro.Entries.Single(e => e.Key.Port == emissor.LocalPort).Key;
    }

    [Fact]
    public void Canal_2_sai_da_porta_do_receptor_chega_ao_emissor_e_o_buffer_de_20_ms_entrega_os_quadros()
    {
        using var rede = new Rede();
        using var emissor = new UdpAudioSender(IPAddress.Loopback, rede.Receiver.LocalPort);
        emissor.StartReceive();
        var chave = Apresentar(rede, emissor);
        Assert.Equal(SenderState.Idle, rede.Registro.GetSnapshots(Stopwatch.GetTimestamp(), 0).Single().Snapshot.State);

        rede.Registro.SetMicrophone(chave, true);
        rede.Retorno.Write(Blocos(40, 0.25f));

        Esperar(() => emissor.MicrophoneReceivedCount == 40);
        Assert.Equal(0, emissor.DiscardedReceived); // o emissor só aceita datagrama do IP e da porta do destino: chegou, logo saiu da porta do receptor
        Assert.Equal(40, emissor.Microphone.Received);
        Assert.Equal(0, emissor.Microphone.Lost);
        Assert.Equal(40, rede.Receiver.DatagramsSent);
        Assert.Equal(0, rede.Receiver.SendErrors);
        var quadros = new byte[960 * JitterBuffer.BytesPerFrame];
        emissor.Microphone.Read(quadros, Stopwatch.GetTimestamp());
        var maior = Enumerable.Range(0, 960).Max(i => System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(quadros.AsSpan(i * 4)));
        Assert.Equal(Pcm16.FromFloat(0.25f), maior);
    }

    [Fact]
    public void Sem_chave_ligada_nenhum_pacote_chega_e_o_primeiro_depois_de_ligar_e_o_de_sequencia_zero()
    {
        using var rede = new Rede();
        using var emissor = new UdpAudioSender(IPAddress.Loopback, rede.Receiver.LocalPort);
        emissor.StartReceive();
        var chave = Apresentar(rede, emissor);

        rede.Retorno.Write(Blocos(100, 0.25f)); // sem chave: nada sai
        Assert.Equal(0, rede.Receiver.DatagramsSent);
        rede.Registro.SetMicrophone(chave, true);
        rede.Retorno.Write(Blocos(1, 0.25f)); // sentinela: se algum pacote anterior existisse, chegaria antes dele no mesmo soquete

        Esperar(() => emissor.MicrophoneReceivedCount >= 1);
        Thread.Sleep(50);
        Assert.Equal(1, emissor.MicrophoneReceivedCount);
        Assert.Equal(1, emissor.Microphone.Received);
        Assert.Equal(0, emissor.Microphone.Lost);
    }

    [Fact]
    public void Dois_emissores_so_o_da_chave_ligada_recebe()
    {
        using var rede = new Rede();
        using var a = new UdpAudioSender(IPAddress.Loopback, rede.Receiver.LocalPort);
        using var b = new UdpAudioSender(IPAddress.Loopback, rede.Receiver.LocalPort);
        a.StartReceive();
        b.StartReceive();
        var chaveA = Apresentar(rede, a);
        Apresentar(rede, b);

        rede.Registro.SetMicrophone(chaveA, true);
        rede.Retorno.Write(Blocos(10, 0.25f));

        Esperar(() => a.MicrophoneReceivedCount == 10);
        Thread.Sleep(50);
        Assert.Equal(0, b.MicrophoneReceivedCount);
        Assert.Equal(0, b.DiscardedReceived);
    }

    [Fact]
    public void Canal_2_de_outra_origem_e_descartado_e_contado_e_nao_chega_ao_buffer()
    {
        using var falsoReceptor = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        falsoReceptor.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using var emissor = new UdpAudioSender(IPAddress.Loopback, ((IPEndPoint)falsoReceptor.LocalEndPoint!).Port);
        emissor.StartReceive();
        using var intruso = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        intruso.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var pacote = new byte[PacketBuilder.MaxPacketBytes];
        var tamanho = new PacketBuilder(PacketChannel.Microphone).Build(new byte[PcmBlockFragmenter.BlockBytes], pacote);

        intruso.SendTo(pacote.AsSpan(0, tamanho), new IPEndPoint(IPAddress.Loopback, emissor.LocalPort));
        // Mesma máquina, porta diferente do destino: o outro IP não dá para simular em 127.0.0.1, e a regra compara IP e porta juntos.
        using var mesmoIpOutraPorta = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        mesmoIpOutraPorta.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        mesmoIpOutraPorta.SendTo(pacote.AsSpan(0, tamanho), new IPEndPoint(IPAddress.Loopback, emissor.LocalPort));

        Esperar(() => emissor.DiscardedReceived == 2);
        Assert.Equal(0, emissor.MicrophoneReceivedCount);
        Assert.Equal(0, emissor.Microphone.Received);
        Assert.Equal(0, emissor.ReceiveErrors);
    }

    [Fact]
    public void Canal_2_hostil_vindo_do_destino_nao_lanca_e_o_emissor_segue_recebendo()
    {
        using var falsoReceptor = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        falsoReceptor.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using var emissor = new UdpAudioSender(IPAddress.Loopback, ((IPEndPoint)falsoReceptor.LocalEndPoint!).Port);
        emissor.StartReceive();
        var destino = new IPEndPoint(IPAddress.Loopback, emissor.LocalPort);
        var pacote = new byte[PacketBuilder.MaxPacketBytes];

        void Mandar(PacketBuilder montador, int payload) => falsoReceptor.SendTo(pacote.AsSpan(0, montador.Build(new byte[payload], pacote)), destino);

        Mandar(new PacketBuilder(PacketChannel.Microphone), 7); // não é múltiplo de um quadro
        Mandar(new PacketBuilder(PacketChannel.Microphone), 0); // vazio
        Mandar(new PacketBuilder(PacketChannel.Microphone), PacketHeader.MaxPayload); // o teto do protocolo
        Mandar(new PacketBuilder(PacketChannel.Microphone, uint.MaxValue, uint.MaxValue - 100), 960); // sequência e tempo na volta
        Mandar(new PacketBuilder(PacketChannel.Microphone, 12345678, 87654321), 960); // salto enorme: ressincroniza só o buffer do microfone
        falsoReceptor.SendTo(new byte[] { 1, 2, 3 }, destino);
        falsoReceptor.SendTo(new byte[60000], destino);
        Mandar(new PacketBuilder(PacketChannel.Microphone), 960); // um válido depois do lixo

        Esperar(() => emissor.MicrophoneReceivedCount == 6 && emissor.DiscardedReceived == 2);
        Assert.Equal(0, emissor.ReceiveErrors);
        Assert.Equal(1, emissor.Microphone.TruncatedPayloads);
        var saida = new byte[480 * JitterBuffer.BytesPerFrame];
        emissor.Microphone.Read(saida, Stopwatch.GetTimestamp()); // ler também não lança
    }

    [Fact]
    public void Dispose_do_receptor_com_envio_em_andamento_nao_trava_nem_lanca_e_o_envio_seguinte_so_conta_erro()
    {
        var rede = new Rede();
        var alvo = new SenderKey(BitConverter.ToUInt32([127, 0, 0, 1]), 9);
        var pacote = new byte[PacketHeader.Size + PcmBlockFragmenter.BlockBytes];
        new PacketBuilder(PacketChannel.Microphone).Build(new byte[PcmBlockFragmenter.BlockBytes], pacote);
        var parar = false;
        Exception? erro = null;
        var envios = new Thread(() =>
        {
            try
            {
                while (!Volatile.Read(ref parar)) rede.Receiver.SendTo(alvo, pacote);
            }
            catch (Exception e)
            {
                erro = e;
            }
        });
        envios.Start();
        Esperar(() => rede.Receiver.DatagramsSent > 0);

        var relogio = Stopwatch.StartNew();
        rede.Dispose();
        Thread.Sleep(20); // a thread de envio ainda chama SendTo com o soquete fechado
        Volatile.Write(ref parar, true);

        Assert.True(envios.Join(TimeSpan.FromSeconds(5)), "o envio travou");
        Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(5));
        Assert.Null(erro);
        Assert.False(rede.Receiver.SendTo(alvo, pacote));
        Assert.True(rede.Receiver.SendErrors > 0);
        rede.Dispose(); // repetir é seguro
    }

    [Fact]
    public void Pacote_maior_que_um_datagrama_UDP_e_erro_contado_e_nao_excecao()
    {
        using var rede = new Rede();
        var alvo = new SenderKey(BitConverter.ToUInt32([127, 0, 0, 1]), 9);

        Assert.False(rede.Receiver.SendTo(alvo, new byte[70000]));

        Assert.Equal(1, rede.Receiver.SendErrors);
        Assert.Equal(0, rede.Receiver.DatagramsSent);
    }
}
