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
/// Escuta uma porta UDP em todas as interfaces IPv4, em thread própria, com um buffer reaproveitado. Só soquete e validação do cabeçalho (D3):
/// o datagrama válido é entregue com a chave de origem (IP e porta, montada dos bytes do endereço sem alocar) e o instante da chegada.
/// Contagem por sequência, reordenação e escolha do canal são do <c>JitterBuffer</c> e do <c>SenderRegistry</c>; aqui só se contam os inválidos e os erros de recepção.
/// Nada lança por conteúdo recebido e nada cresce: o buffer tem o tamanho máximo de um datagrama UDP.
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
    private long _invalidPackets, _receiveErrors;
    private int _disposed;

    /// <param name="port">Porta UDP. Com 0 o sistema escolhe uma livre (<see cref="LocalPort"/>).</param>
    public UdpAudioReceiver(int port = PacketHeader.DefaultPort)
    {
        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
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

        while (!_stop)
        {
            int length;
            try
            {
                length = _socket.ReceiveFrom(buffer, SocketFlags.None, from);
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
            PacketReceived?.Invoke(key, in header, datagram[PacketHeader.Size..], now);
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
