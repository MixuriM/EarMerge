using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using EarMerge.Core;

namespace EarMerge.Network;

/// <summary>Pacote de canal 3 (o eco) vindo do destino. Roda na thread de recepção do emissor: não bloquear. O span só vale durante a chamada.</summary>
public delegate void ControlPacketHandler(ReadOnlySpan<byte> payload, long nowTicks);

/// <summary>
/// Envia pacotes prontos por UDP para um receptor (IPv4), em soquete não conectado e com o bit de não fragmentar ligado.
/// Sem alocação por pacote enviado. Erro de envio (rede caída, soquete fechado) é contado e nunca lançado.
/// Pode ser chamado da thread de captura: não bloqueia além do próprio SendTo, não faz E/S de console nem de disco.
/// <para>
/// Também recebe, no MESMO soquete e em thread própria (<see cref="StartReceive"/>): o receptor identifica o emissor por IP e porta de origem, então o ping
/// do canal de controle só casa com a entrada do registro se sair da porta do áudio. Só aceita datagrama que veio do endereço e da porta do destino e que
/// seja pacote de canal 3 (o eco) ou de canal 2 (o microfone de retorno, Etapa 4) válido; o resto é contado em <see cref="DiscardedReceived"/> e descartado
/// (um terceiro não forja eco nem microfone). Limite conhecido: um receptor com várias interfaces pode responder de outro IP que não o do destino, e o pacote seria descartado.
/// O microfone vai para um <see cref="JitterBuffer"/> de <see cref="MicrophoneTargetMs"/> ms (<see cref="Microphone"/>); ler esse buffer é da parte 2.
/// </para>
/// </summary>
public sealed class UdpAudioSender : IDisposable
{
    private readonly Socket _socket;
    private readonly SocketAddress _target;
    private long _sent, _errors, _controlReceived, _microphoneReceived, _discarded, _receiveErrors;
    private int _lastError;
    private readonly Lock _threadGate = new();
    private Thread? _receiveThread;
    private volatile bool _stop;
    private int _disposed;

    /// <summary>Atraso alvo do jitter buffer do microfone: menor que o dos 30 ms do áudio do sistema, para a voz atrasar pouco (plano da Etapa 4, item 4.3).</summary>
    public const int MicrophoneTargetMs = 20;

    /// <param name="microphoneTargetMs">Atraso alvo do jitter buffer do microfone, de 5 a 200 ms (o padrão é <see cref="MicrophoneTargetMs"/>).</param>
    public UdpAudioSender(IPAddress address, int port = PacketHeader.DefaultPort, int microphoneTargetMs = MicrophoneTargetMs)
    {
        ArgumentNullException.ThrowIfNull(address);
        Microphone = new JitterBuffer(microphoneTargetMs); // valida o limite antes de abrir o soquete
        if (address.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException("Só IPv4 é suportado.", nameof(address));

        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            _socket.DontFragment = true;
            UdpSocketOptions.IgnoreConnectionReset(_socket); // receptor fora do ar: cada envio devolveria um ICMP que viraria exceção na thread de recepção
            _socket.Bind(new IPEndPoint(IPAddress.Any, 0)); // explícito: ReceiveFrom exige soquete já ligado, e a porta tem de ser a mesma do áudio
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

    /// <summary>Porta local de onde sai tudo (áudio e controle) e para onde o eco volta.</summary>
    public int LocalPort => ((IPEndPoint)_socket.LocalEndPoint!).Port;

    /// <summary>Pacotes de canal 3 válidos vindos do destino e entregues em <see cref="ControlReceived"/>.</summary>
    public long ControlReceivedCount => Interlocked.Read(ref _controlReceived);

    /// <summary>Pacotes de canal 2 (microfone) válidos vindos do destino e entregues a <see cref="Microphone"/>.</summary>
    public long MicrophoneReceivedCount => Interlocked.Read(ref _microphoneReceived);

    /// <summary>Jitter buffer do microfone de retorno. Quem lê (saída no "CABLE Input") é da parte 2 da Etapa 4; aqui só se escreve, da thread de recepção.</summary>
    public JitterBuffer Microphone { get; }

    /// <summary>Datagramas recebidos e descartados: origem diferente do destino, não IPv4, inválidos ou de outro canal que não o 2 nem o 3.</summary>
    public long DiscardedReceived => Interlocked.Read(ref _discarded);

    public long ReceiveErrors => Interlocked.Read(ref _receiveErrors);

    /// <summary>Eco do receptor. Registre antes de <see cref="StartReceive"/>.</summary>
    public event ControlPacketHandler? ControlReceived;

    /// <summary>Começa a receber na thread própria. Idempotente.</summary>
    public void StartReceive()
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        lock (_threadGate) // publicar e iniciar juntos: um Dispose concorrente nunca faz Join em thread que não começou
        {
            if (_receiveThread is not null) return;
            _receiveThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "EarMerge.UdpSenderReceive" };
            _receiveThread.Start();
        }
    }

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

    private void ReceiveLoop()
    {
        var buffer = new byte[ushort.MaxValue + 1]; // maior que qualquer datagrama UDP: nada chega truncado
        var from = new SocketAddress(AddressFamily.InterNetwork);
        var targetRaw = _target.Buffer;

        while (!_stop)
        {
            int length;
            try
            {
                length = _socket.ReceiveFrom(buffer, SocketFlags.None, from);
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset)
            {
                continue; // o Windows entrega o ICMP "porta inalcançável" de um envio anterior como erro de recepção: não é falha, e cada um vem de um envio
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
            // Bytes 2 a 7 do SocketAddress IPv4: porta e endereço. Exige o mesmo destino para quem responde.
            var fromDestination = from.Family == AddressFamily.InterNetwork && from.Size >= 8 && from.Buffer.Span[2..8].SequenceEqual(targetRaw.Span[2..8]);
            if (!fromDestination || !PacketHeader.TryParse(datagram, out var header) || header.Channel == PacketChannel.System)
            {
                Interlocked.Increment(ref _discarded);
                continue;
            }

            if (header.Channel == PacketChannel.Microphone)
            {
                Interlocked.Increment(ref _microphoneReceived);
                Microphone.Push(header, datagram[PacketHeader.Size..], now);
                continue;
            }

            Interlocked.Increment(ref _controlReceived);
            ControlReceived?.Invoke(datagram[PacketHeader.Size..], now);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop = true;
        _socket.Dispose(); // desbloqueia o ReceiveFrom
        Thread? thread;
        lock (_threadGate) thread = _receiveThread;
        thread?.Join(TimeSpan.FromSeconds(2));
    }
}
