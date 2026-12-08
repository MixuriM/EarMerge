using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using EarMerge.Core;
using EarMerge.Network;

namespace EarMerge.Tests;

// Integração em 127.0.0.1, sem áudio, porta escolhida pelo sistema. Canal de controle: eco no receptor e ping no emissor (Etapa 3, parte 3).
public class ControlChannelIntegrationTests
{
    private sealed class Receptor : IDisposable
    {
        public readonly ControlEchoResponder Responsavel = new();
        public readonly SenderRegistry Registro = new();
        public readonly UdpAudioReceiver Receiver;

        public Receptor()
        {
            Receiver = new UdpAudioReceiver(0, Responsavel.Respond);
            Receiver.PacketReceived += (SenderKey chave, in PacketHeader cabecalho, ReadOnlySpan<byte> payload, long instante) =>
                Registro.Push(chave, cabecalho, payload, instante);
            Receiver.Start();
        }

        public void Dispose() => Receiver.Dispose();
    }

    private static void Esperar(Func<bool> condicao) =>
        Assert.True(SpinWait.SpinUntil(condicao, TimeSpan.FromSeconds(5)), "tempo esgotado esperando o canal de controle em 127.0.0.1");

    private static byte[] DatagramaPing(uint id, int payloadExtra = 0, ControlType tipo = ControlType.Ping)
    {
        var payload = new byte[ControlMessage.PayloadSize + payloadExtra];
        new ControlMessage(tipo, id, Stopwatch.GetTimestamp(), ControlMessage.RttNotMeasured).Write(payload);
        var pacote = new byte[PacketHeader.Size + payload.Length];
        var tamanho = new PacketBuilder(PacketChannel.Control).Build(payload, pacote);
        Assert.Equal(pacote.Length, tamanho);
        return pacote;
    }

    private static void EnviarAudio(UdpAudioSender emissor, int blocos)
    {
        var montador = new PacketBuilder(PacketChannel.System);
        var payload = new byte[PcmBlockFragmenter.BlockBytes];
        var destino = new byte[PacketBuilder.MaxPacketBytes];
        for (var i = 0; i < blocos; i++) emissor.Send(destino.AsSpan(0, montador.Build(payload, destino)));
    }

    private static Socket SoqueteCru(int portaDoReceptor)
    {
        var soquete = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 500 };
        soquete.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        soquete.Connect(IPAddress.Loopback, portaDoReceptor);
        return soquete;
    }

    private static int ReceberOuMenosUm(Socket soquete, byte[] buffer)
    {
        try
        {
            return soquete.Receive(buffer);
        }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.TimedOut)
        {
            return -1;
        }
    }

    [Fact]
    public void Emissor_com_pinger_mede_um_RTT_plausivel_e_o_contador_de_ecos_sobe()
    {
        using var receptor = new Receptor();
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.Receiver.LocalPort);
        var rastreador = new RttTracker(Stopwatch.Frequency);
        using var pinger = new ControlPinger(emissor, rastreador, intervalMs: 50);

        pinger.Start();

        Esperar(() => rastreador.EchoesReceived >= 2);
        Assert.InRange(rastreador.LastRttMs!.Value, 0.000001, 1000);
        Assert.InRange(rastreador.AverageRttMs!.Value, 0.000001, 1000);
        Assert.True(receptor.Receiver.EchosSent >= 2);
        Assert.Equal(0, rastreador.Discarded);
    }

    [Fact]
    public void Ping_e_audio_saem_da_mesma_porta_e_a_entrada_do_registro_recebe_o_RTT_informado()
    {
        using var receptor = new Receptor();
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.Receiver.LocalPort);
        EnviarAudio(emissor, 5);
        Esperar(() => receptor.Registro.Count == 1);
        var rastreador = new RttTracker(Stopwatch.Frequency);
        using var pinger = new ControlPinger(emissor, rastreador, intervalMs: 50);

        pinger.Start();

        Esperar(() => receptor.Registro.Entries.Length == 1 && receptor.Registro.Entries[0].Control.RttMs(Stopwatch.GetTimestamp()) is not null);
        var entrada = receptor.Registro.Entries.Single();
        Assert.Equal(emissor.LocalPort, entrada.Key.Port);
        Assert.InRange(entrada.Control.RttMs(Stopwatch.GetTimestamp())!.Value, 0.000001, 1000);
        Assert.Equal(1, receptor.Registro.Count); // o ping não criou outra entrada
        Assert.Equal(1, receptor.Registro.Created);
    }

    [Fact]
    public void Dois_emissores_tem_entradas_e_RTTs_separados()
    {
        using var receptor = new Receptor();
        using var a = new UdpAudioSender(IPAddress.Loopback, receptor.Receiver.LocalPort);
        using var b = new UdpAudioSender(IPAddress.Loopback, receptor.Receiver.LocalPort);
        EnviarAudio(a, 3);
        EnviarAudio(b, 3);
        Esperar(() => receptor.Registro.Count == 2);
        var rastreadorA = new RttTracker(Stopwatch.Frequency);
        var rastreadorB = new RttTracker(Stopwatch.Frequency);
        using var pingerA = new ControlPinger(a, rastreadorA, intervalMs: 50);
        using var pingerB = new ControlPinger(b, rastreadorB, intervalMs: 50);

        pingerA.Start();
        pingerB.Start();

        Esperar(() => receptor.Registro.Entries.Length == 2 && receptor.Registro.Entries.All(e => e.Control.RttMs(Stopwatch.GetTimestamp()) is not null));
        Assert.Equal(new[] { a.LocalPort, b.LocalPort }.Order(), receptor.Registro.Entries.Select(e => (int)e.Key.Port).Order());
        Assert.True(rastreadorA.EchoesReceived > 0 && rastreadorB.EchoesReceived > 0);
    }

    [Fact]
    public void Eco_tem_exatamente_o_tamanho_do_ping_e_ping_maior_nao_gera_resposta()
    {
        using var receptor = new Receptor();
        using var soquete = SoqueteCru(receptor.Receiver.LocalPort);
        var resposta = new byte[2048];

        var ping = DatagramaPing(5);
        soquete.Send(ping);
        var recebido = ReceberOuMenosUm(soquete, resposta);

        Assert.Equal(ping.Length, recebido);
        Assert.True(PacketHeader.TryParse(resposta.AsSpan(0, recebido), out var cabecalho));
        Assert.Equal(PacketChannel.Control, cabecalho.Channel);
        Assert.True(ControlMessage.TryParse(resposta.AsSpan(PacketHeader.Size, recebido - PacketHeader.Size), out var eco));
        Assert.Equal(new ControlMessage(ControlType.Echo, 5, eco.SentTicks, ControlMessage.RttNotMeasured), eco);

        soquete.Send(DatagramaPing(6, payloadExtra: 1383)); // 1400 bytes de payload: o teto do protocolo, maior que o fixo
        Assert.Equal(-1, ReceberOuMenosUm(soquete, resposta));
        Assert.Equal(1, receptor.Responsavel.Invalid);
    }

    [Fact]
    public void Ping_invalido_e_contado_e_nao_e_respondido_e_eco_no_lugar_de_ping_tambem()
    {
        using var receptor = new Receptor();
        using var soquete = SoqueteCru(receptor.Receiver.LocalPort);
        var resposta = new byte[2048];

        soquete.Send(DatagramaPing(1, payloadExtra: 1));
        soquete.Send(DatagramaPing(2, tipo: ControlType.Echo));
        Esperar(() => receptor.Responsavel.Invalid == 2);
        Assert.Equal(-1, ReceberOuMenosUm(soquete, resposta));

        soquete.Send(DatagramaPing(3)); // o receptor segue vivo
        Assert.True(ReceberOuMenosUm(soquete, resposta) > 0);
        Assert.Equal(2, receptor.Responsavel.Invalid);
        Assert.Equal(0, receptor.Receiver.ReceiveErrors);
    }

    [Fact]
    public void Excedente_ao_limite_de_taxa_e_descartado_e_contado()
    {
        using var receptor = new Receptor();
        using var soquete = SoqueteCru(receptor.Receiver.LocalPort);
        const int enviados = 120;

        for (uint i = 0; i < enviados; i++) soquete.Send(DatagramaPing(i));

        Esperar(() => receptor.Responsavel.Answered + receptor.Responsavel.Throttled == enviados);
        Assert.InRange(receptor.Responsavel.Answered, ControlEchoResponder.EchosPerSecond, ControlEchoResponder.EchosPerSecond + 10); // um pouco de reabastecimento durante o envio
        Assert.True(receptor.Responsavel.Throttled > 0);
        Assert.Equal(receptor.Responsavel.Answered, receptor.Receiver.EchosSent);
    }

    [Fact]
    public void Datagrama_gigante_nao_quebra_o_receptor_e_o_eco_seguinte_sai()
    {
        using var receptor = new Receptor();
        using var soquete = SoqueteCru(receptor.Receiver.LocalPort);
        var resposta = new byte[2048];

        soquete.Send(new byte[65000]);
        soquete.Send(DatagramaPing(1));

        Assert.True(ReceberOuMenosUm(soquete, resposta) > 0);
        Assert.Equal(1, receptor.Receiver.InvalidPackets);
        Assert.Equal(0, receptor.Receiver.ReceiveErrors);
    }

    [Fact]
    public void Eco_vindo_de_outra_origem_e_ignorado_e_nao_atualiza_o_RTT()
    {
        using var receptor = new Receptor();
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.Receiver.LocalPort);
        var rastreador = new RttTracker(Stopwatch.Frequency);
        using var pinger = new ControlPinger(emissor, rastreador, intervalMs: 50);
        emissor.StartReceive();
        var id = rastreador.OnPingSent(); // um ping "em voo": o eco forjado teria id válido
        using var intruso = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        intruso.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var payload = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Echo, id, Stopwatch.GetTimestamp(), 0).Write(payload);
        var pacote = new byte[PacketHeader.Size + payload.Length];
        new PacketBuilder(PacketChannel.Control).Build(payload, pacote);

        intruso.SendTo(pacote, new IPEndPoint(IPAddress.Loopback, emissor.LocalPort));

        Esperar(() => emissor.DiscardedReceived == 1);
        Assert.Equal(0, rastreador.EchoesReceived);
        Assert.Null(rastreador.LastRttMs);
        Assert.Equal(0, emissor.ControlReceivedCount);
    }

    [Fact]
    public void Lixo_e_pacote_que_nao_e_de_controle_vindo_do_destino_sao_descartados_e_contados()
    {
        // O "receptor" aqui é um soquete cru: responde ao emissor da própria origem, mas com lixo e com áudio.
        using var falsoReceptor = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        falsoReceptor.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using var emissor = new UdpAudioSender(IPAddress.Loopback, ((IPEndPoint)falsoReceptor.LocalEndPoint!).Port);
        emissor.StartReceive();
        emissor.Send(new byte[PacketHeader.Size]);
        var origem = new IPEndPoint(IPAddress.Loopback, emissor.LocalPort);

        falsoReceptor.SendTo(new byte[] { 1, 2, 3 }, origem);
        falsoReceptor.SendTo(new byte[60000], origem);
        var audio = new byte[PacketHeader.Size + PcmBlockFragmenter.BlockBytes];
        new PacketBuilder(PacketChannel.System).Build(new byte[PcmBlockFragmenter.BlockBytes], audio);
        falsoReceptor.SendTo(audio, origem);

        Esperar(() => emissor.DiscardedReceived == 3);
        Assert.Equal(0, emissor.ControlReceivedCount);
        Assert.Equal(0, emissor.ReceiveErrors);
    }

    [Fact]
    public void Emissor_a_um_receptor_desligado_nao_trava_a_recepcao_nem_conta_erro()
    {
        int portaLivre;
        using (var receptor = new UdpAudioReceiver(0)) portaLivre = receptor.LocalPort;
        using var emissor = new UdpAudioSender(IPAddress.Loopback, portaLivre);
        var rastreador = new RttTracker(Stopwatch.Frequency);
        using var pinger = new ControlPinger(emissor, rastreador, intervalMs: 20);

        pinger.Start();

        Esperar(() => rastreador.PingsSent >= 5); // cada ping a uma porta fechada volta como ICMP, que o Windows entrega como ConnectionReset
        Assert.Equal(0, rastreador.EchoesReceived);
        Assert.Equal(0, emissor.ReceiveErrors);
    }

    [Fact]
    public void Ping_de_origem_que_fechou_gera_ICMP_de_volta_e_o_receptor_nao_conta_erro_nem_dorme()
    {
        using var receptor = new Receptor();
        for (var i = 0; i < 40; i++) // cada eco para uma porta fechada volta como ICMP, que o Windows entrega como ConnectionReset no próximo ReceiveFrom
        {
            using var efemero = SoqueteCru(receptor.Receiver.LocalPort);
            efemero.Send(DatagramaPing((uint)i));
        } // fecha logo: o eco encontra a porta fechada

        using var vivo = SoqueteCru(receptor.Receiver.LocalPort);
        var relogio = Stopwatch.StartNew();
        vivo.Send(DatagramaPing(1000));
        var resposta = new byte[2048];

        Assert.True(ReceberOuMenosUm(vivo, resposta) > 0);
        Esperar(() => receptor.Responsavel.Answered >= 41 || receptor.Responsavel.Answered + receptor.Responsavel.Throttled >= 41);
        Assert.Equal(0, receptor.Receiver.ReceiveErrors);
        Assert.True(relogio.ElapsedMilliseconds < 400, $"a thread de recepção ficou parada {relogio.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Dispose_com_as_threads_de_ping_e_de_recepcao_vivas_nao_trava_e_pode_repetir()
    {
        var receptor = new Receptor();
        var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.Receiver.LocalPort);
        var pinger = new ControlPinger(emissor, new RttTracker(Stopwatch.Frequency), intervalMs: 10);
        pinger.Start();
        Thread.Sleep(100);

        var relogio = Stopwatch.StartNew();
        pinger.Dispose();
        pinger.Dispose();
        emissor.Dispose();
        emissor.Dispose();
        receptor.Dispose();

        Assert.True(relogio.ElapsedMilliseconds < 1500, $"Dispose demorou {relogio.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Iniciar_duas_vezes_e_erro_de_uso_e_o_pinger_sem_Start_nao_envia_nada()
    {
        using var receptor = new Receptor();
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.Receiver.LocalPort);
        var rastreador = new RttTracker(Stopwatch.Frequency);
        using var pinger = new ControlPinger(emissor, rastreador, intervalMs: 20);

        Thread.Sleep(100);
        Assert.Equal(0, rastreador.PingsSent);
        pinger.Start();
        Assert.Throws<InvalidOperationException>((Action)pinger.Start);
    }
}
