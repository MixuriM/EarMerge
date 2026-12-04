using System.Net;
using System.Net.Sockets;
using EarMerge.Core;

namespace EarMerge.Network;

/// <summary>Recebe o payload de um pacote válido e em ordem. O span só vale durante a chamada, na thread de recepção.</summary>
public delegate void AudioPacketHandler(in PacketHeader header, ReadOnlySpan<byte> payload);

/// <summary>
/// Escuta uma porta UDP em todas as interfaces IPv4, em thread própria, com um buffer reaproveitado.
/// Valida cada datagrama (D3) e conta pela sequência em <see cref="Stats"/>. Entrega ao tratador só pacote válido e em ordem:
/// atrasado e duplicado são contados e descartados, a reordenação é da Etapa 3.
/// Um emissor por vez (D8): se o endereço de origem de um pacote válido mudar depois da primeira origem, zera os contadores. Só pacote válido troca a origem.
/// </summary>
public sealed class UdpAudioReceiver : IDisposable
{
    private readonly Socket _socket;
    private Thread? _thread;
    private volatile bool _stop;
    private long _sourceChanges, _receiveErrors;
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

    public PacketReceiveStats Stats { get; } = new();

    /// <summary>Quantas vezes a origem mudou, contando a primeira.</summary>
    public long SourceChanges => Interlocked.Read(ref _sourceChanges);

    public long ReceiveErrors => Interlocked.Read(ref _receiveErrors);

    /// <summary>Pacote válido e em ordem. Roda na thread de recepção: não bloquear. Registre antes de <see cref="Start"/>.</summary>
    public event AudioPacketHandler? PacketReceived;

    /// <summary>Nova origem (a primeira ou um emissor reiniciado). Roda antes de <see cref="Stats"/> ser zerado, na thread de recepção.</summary>
    public event Action<IPEndPoint>? SourceChanged;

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
        var accepted = new SocketAddress(AddressFamily.InterNetwork);
        var hasSource = false;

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

            var datagram = buffer.AsSpan(0, length);
            if (PacketHeader.TryParse(datagram, out _) && (!hasSource || !from.Equals(accepted)))
            {
                var restarted = hasSource;
                from.Buffer.Span.CopyTo(accepted.Buffer.Span);
                accepted.Size = from.Size;
                hasSource = true;
                Interlocked.Increment(ref _sourceChanges);
                SourceChanged?.Invoke((IPEndPoint)new IPEndPoint(IPAddress.Any, 0).Create(accepted));
                if (restarted) Stats.Reset(); // a primeira origem não zera: os inválidos de antes dela continuam contados
            }

            if (Stats.Accept(datagram, out var header) == PacketVerdict.InOrder)
                PacketReceived?.Invoke(in header, datagram[PacketHeader.Size..]);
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
