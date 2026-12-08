using System.Net.Sockets;

namespace EarMerge.Network;

internal static class UdpSocketOptions
{
    private const int SioUdpConnReset = -1744830452; // SIO_UDP_CONNRESET (0x9800000C): só existe no Windows

    /// <summary>
    /// Desliga a entrega do ICMP "porta inalcançável" como <c>ConnectionReset</c> no próximo <c>ReceiveFrom</c>. Num soquete UDP não conectado
    /// ele não diz nada útil e, com origem forjada, deixaria um atacante parar a thread de recepção.
    /// </summary>
    public static void IgnoreConnectionReset(Socket socket)
    {
        if (OperatingSystem.IsWindows()) socket.IOControl(SioUdpConnReset, [0, 0, 0, 0], null);
    }
}
