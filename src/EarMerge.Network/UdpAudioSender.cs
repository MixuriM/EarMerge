using System.Net;
using System.Net.Sockets;
using EarMerge.Core;

namespace EarMerge.Network;

/// <summary>
/// Envia pacotes prontos por UDP para um receptor (IPv4), em soquete não conectado e com o bit de não fragmentar ligado.
/// Sem alocação por pacote enviado. Erro de envio (rede caída, soquete fechado) é contado e nunca lançado.
/// Pode ser chamado da thread de captura: não bloqueia além do próprio SendTo, não faz E/S de console nem de disco.
/// </summary>
public sealed class UdpAudioSender : IDisposable
{
    private readonly Socket _socket;
    private readonly SocketAddress _target;
    private long _sent, _errors;
    private int _lastError;

    public UdpAudioSender(IPAddress address, int port = PacketHeader.DefaultPort)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException("Só IPv4 é suportado.", nameof(address));

        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            _socket.DontFragment = true;
            _target = new IPEndPoint(address, port).Serialize();
        }
        catch
        {
            _socket.Dispose();
            throw;
        }
    }

    /// <summary>Pacotes entregues ao sistema operacional. Não garante que o receptor os recebeu.</summary>
    public long Sent => Interlocked.Read(ref _sent);

    public long Errors => Interlocked.Read(ref _errors);

    /// <summary>Código do último erro de soquete (<see cref="SocketError.Success"/> se nunca houve). Só para diagnóstico.</summary>
    public SocketError LastError => (SocketError)Volatile.Read(ref _lastError);

    /// <summary>Envia um datagrama. Falso se o envio falhou (contado em <see cref="Errors"/>).</summary>
    public bool Send(ReadOnlySpan<byte> packet)
    {
        try
        {
            _socket.SendTo(packet, SocketFlags.None, _target);
            Interlocked.Increment(ref _sent);
            return true;
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            if (e is SocketException socketException) Volatile.Write(ref _lastError, (int)socketException.SocketErrorCode);
            Interlocked.Increment(ref _errors);
            return false;
        }
    }

    public void Dispose() => _socket.Dispose();
}
