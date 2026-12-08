using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using EarMerge.Core;

namespace EarMerge.Network;

/// <summary>
/// Recebe um pacote válido de qualquer canal, na ordem de chegada (inclui o fora de ordem e o duplicado). <paramref name="source"/> é IP e porta de origem
/// e <paramref name="nowTicks"/> é <c>Stopwatch.GetTimestamp()</c> da chegada. O span só vale durante a chamada, na thread de recepção.
/// </summary>
public delegate void AudioPacketHandler(SenderKey source, in PacketHeader header, ReadOnlySpan<byte> payload, long nowTicks);

/// <summary>
/// Responde a um pacote de canal 3: escreve a resposta (o payload, sem cabeçalho) em <paramref name="response"/> e devolve o tamanho, ou zero para não responder.
/// Roda na thread de recepção, antes de <see cref="UdpAudioReceiver.PacketReceived"/>. Não pode lançar por conteúdo recebido. <c>ControlEchoResponder.Respond</c> encaixa.
/// </summary>
public delegate int ControlResponder(ReadOnlySpan<byte> payload, long nowTicks, Span<byte> response);

/// <summary>
/// Escuta uma porta UDP em todas as interfaces IPv4, em thread própria, com um buffer reaproveitado. Só soquete e validação do cabeçalho (D3):
/// o datagrama válido é entregue com a chave de origem (IP e porta, montada dos bytes do endereço sem alocar) e o instante da chegada.
/// Contagem por sequência, reordenação e escolha do canal são do <c>JitterBuffer</c> e do <c>SenderRegistry</c>; aqui só se contam os inválidos e os erros de recepção.
/// Nada lança por conteúdo recebido e nada cresce: o buffer tem o tamanho máximo de um datagrama UDP.
/// Com um <see cref="ControlResponder"/>, o pacote de canal 3 é respondido ao endereço de origem, pelo mesmo soquete, sem alocar: só a lógica de montar a
/// resposta e o limite de taxa são do Core, aqui só se envia. O erro de envio do eco é contado e nunca lançado.
/// </summary>
public sealed class UdpAudioReceiver : IDisposable
{
    // SocketAddress de IPv4 (sockaddr_in): 0-1 família, 2-3 porta em ordem de rede, 4-7 endereço.
    private const int PortOffset = 2;
    private const int AddressOffset = 4;
    private const int IPv4AddressSize = 8;

    private readonly Socket _socket;
    private Thread? _thread;
    private volatile bool _stop;
    private readonly ControlResponder? _controlResponder;
    private long _invalidPackets, _receiveErrors, _echosSent, _echoErrors;
    private int _disposed;

    /// <param name="port">Porta UDP. Com 0 o sistema escolhe uma livre (<see cref="LocalPort"/>).</param>
    /// <param name="controlResponder">Quem responde ao canal 3 (o eco). Nulo: o canal 3 só é entregue em <see cref="PacketReceived"/>, sem resposta.</param>
    public UdpAudioReceiver(int port = PacketHeader.DefaultPort, ControlResponder? controlResponder = null)
    {
        _controlResponder = controlResponder;
        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            UdpSocketOptions.IgnoreConnectionReset(_socket); // o eco para uma origem que sumiu volta como ICMP: sem isto cada um vira erro e sleep na thread de recepção
            _socket.Bind(new IPEndPoint(IPAddress.Any, port));
        }
        catch
        {
            _socket.Dispose();
            throw;
        }
    }

    public int LocalPort => ((IPEndPoint)_socket.LocalEndPoint!).Port;

    /// <summary>Datagramas descartados por não serem do protocolo (tamanho, marcador, versão, formato) ou por origem que não é IPv4.</summary>
    public long InvalidPackets => Interlocked.Read(ref _invalidPackets);

    public long ReceiveErrors => Interlocked.Read(ref _receiveErrors);

    /// <summary>Ecos entregues ao sistema operacional.</summary>
    public long EchosSent => Interlocked.Read(ref _echosSent);

    /// <summary>Ecos que o envio recusou (soquete fechado, rede caída). Contados, nunca lançados.</summary>
    public long EchoErrors => Interlocked.Read(ref _echoErrors);

    /// <summary>Pacote válido. Roda na thread de recepção: não bloquear. Registre antes de <see cref="Start"/>.</summary>
    public event AudioPacketHandler? PacketReceived;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (_thread is not null) throw new InvalidOperationException("O receptor já foi iniciado.");

        _thread = new Thread(Loop) { IsBackground = true, Name = "EarMerge.UdpReceiver" };
        _thread.Start();
    }

    private void Loop()
    {
        var buffer = new byte[ushort.MaxValue + 1]; // maior que qualquer datagrama UDP: nada chega truncado
        var from = new SocketAddress(AddressFamily.InterNetwork);
        var echoPayload = new byte[ControlMessage.PayloadSize];
        var echoPacket = new byte[PacketHeader.Size + ControlMessage.PayloadSize];
        var echoBuilder = new PacketBuilder(PacketChannel.Control); // só esta thread usa

        while (!_stop)
        {
            int length;
            try
            {
                length = _socket.ReceiveFrom(buffer, SocketFlags.None, from);
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset)
            {
                continue; // cinto e suspensório do ioctl acima, que só existe no Windows
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException)
            {
                if (_stop) break;
                Interlocked.Increment(ref _receiveErrors);
                Thread.Sleep(10); // evita laço quente se o erro se repetir
                continue;
            }

            var now = Stopwatch.GetTimestamp();
            var datagram = buffer.AsSpan(0, length);
            if (from.Family != AddressFamily.InterNetwork || from.Size < IPv4AddressSize || !PacketHeader.TryParse(datagram, out var header))
            {
                Interlocked.Increment(ref _invalidPackets);
                continue;
            }

            var raw = from.Buffer.Span;
            var key = new SenderKey(BinaryPrimitives.ReadUInt32LittleEndian(raw[AddressOffset..]), BinaryPrimitives.ReadUInt16BigEndian(raw[PortOffset..]));
            if (header.Channel == PacketChannel.Control && _controlResponder is not null)
                Echo(datagram[PacketHeader.Size..], now, from, echoPayload, echoPacket, echoBuilder); // antes de entregar: o RTT do emissor inclui este tempo
            PacketReceived?.Invoke(key, in header, datagram[PacketHeader.Size..], now);
        }
    }

    private void Echo(ReadOnlySpan<byte> payload, long now, SocketAddress to, byte[] echoPayload, byte[] echoPacket, PacketBuilder builder)
    {
        var size = _controlResponder!(payload, now, echoPayload);
        if (size <= 0 || size > echoPayload.Length) return; // o limite vale também contra um responsável que erre: o eco nunca passa do buffer

        var length = builder.Build(echoPayload.AsSpan(0, size), echoPacket);
        try
        {
            _socket.SendTo(echoPacket.AsSpan(0, length), SocketFlags.None, to);
            Interlocked.Increment(ref _echosSent);
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            builder.UndoSequence();
            Interlocked.Increment(ref _echoErrors);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop = true;
        _socket.Dispose(); // desbloqueia o ReceiveFrom
        _thread?.Join(TimeSpan.FromSeconds(2));
    }
}
