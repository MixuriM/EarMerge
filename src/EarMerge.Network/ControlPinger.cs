using System.Diagnostics;
using EarMerge.Core;

namespace EarMerge.Network;

/// <summary>
/// Ping do emissor: 1 por segundo no canal 3, pelo MESMO soquete do áudio (<see cref="UdpAudioSender"/>), e o RTT medido com o relógio do próprio emissor
/// no <see cref="RttTracker"/>. O ping leva o último RTT medido, que o receptor mostra para este emissor. Usa um <see cref="PacketBuilder"/> próprio do canal 3,
/// porque o do áudio roda na thread de captura e não é thread-safe. A thread de envio usa relógio absoluto e dorme em um evento: o <see cref="Dispose"/> a acorda.
/// <para>
/// Com um nome (Etapa 6, parte 2a, D7), manda também a mensagem de nome (<see cref="SenderName"/>) logo depois do primeiro ping e de novo a cada
/// <see cref="DefaultNameIntervalMs"/>, porque o pacote UDP pode se perder e o receptor só guarda o nome de quem já está no registro. O receptor nunca responde a ela.
/// </para>
/// </summary>
public sealed class ControlPinger : IDisposable
{
    /// <summary>1 ping por segundo por emissor: dá RTT novo a cada segundo e custa 37 bytes, contra o limite de 50 ecos por segundo do receptor.</summary>
    public const int DefaultIntervalMs = 1000;

    private readonly UdpAudioSender _sender;
    private readonly RttTracker _tracker;
    private readonly long _intervalTicks;
    /// <summary>Reenvio do nome do emissor (escolha do projeto, sem fonte): o ping vem 1 vez por segundo, e o nome custa no máximo 54 bytes a cada 5 s.</summary>
    public const int DefaultNameIntervalMs = 5000;

    private readonly PacketBuilder _builder = new(PacketChannel.Control);
    private readonly byte[] _namePayload = new byte[SenderName.MaxPayloadBytes];
    private readonly int _nameLength;
    private readonly long _nameIntervalTicks;
    private readonly ManualResetEventSlim _stop = new();
    private Thread? _thread;
    private long _invalidEchoes;
    private int _disposed;

    /// <param name="intervalMs">Só os testes mudam o valor; o uso real é <see cref="DefaultIntervalMs"/>.</param>
    /// <param name="name">Nome do emissor (<c>Environment.MachineName</c>). Nulo, vazio ou que fica vazio depois da limpeza: não manda nome, e o receptor mostra IP e porta.</param>
    /// <param name="nameIntervalMs">Só os testes mudam o valor; o uso real é <see cref="DefaultNameIntervalMs"/>.</param>
    public ControlPinger(UdpAudioSender sender, RttTracker tracker, int intervalMs = DefaultIntervalMs, string? name = null, int nameIntervalMs = DefaultNameIntervalMs)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(tracker);
        ArgumentOutOfRangeException.ThrowIfLessThan(intervalMs, 1);
        _sender = sender;
        _tracker = tracker;
        ArgumentOutOfRangeException.ThrowIfLessThan(nameIntervalMs, 1);
        _intervalTicks = intervalMs * Stopwatch.Frequency / 1000;
        _nameIntervalTicks = nameIntervalMs * Stopwatch.Frequency / 1000;
        _nameLength = SenderName.Write(name, _namePayload);
        _sender.ControlReceived += OnControl;
    }

    /// <summary>Datagramas de canal 3 do destino que não eram um eco bem formado.</summary>
    public long InvalidEchoes => Interlocked.Read(ref _invalidEchoes);

    /// <summary>Começa a receber ecos e a enviar o primeiro ping já.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (_thread is not null) throw new InvalidOperationException("O pinger já foi iniciado.");

        _sender.StartReceive();
        _thread = new Thread(Loop) { IsBackground = true, Name = "EarMerge.ControlPinger" };
        _thread.Start();
    }

    private void OnControl(ReadOnlySpan<byte> payload, long nowTicks)
    {
        if (ControlMessage.TryParse(payload, out var message)) _tracker.OnEcho(message, nowTicks);
        else Interlocked.Increment(ref _invalidEchoes);
    }

    private void Loop()
    {
        var payload = new byte[ControlMessage.PayloadSize];
        var packet = new byte[PacketHeader.Size + Math.Max(ControlMessage.PayloadSize, SenderName.MaxPayloadBytes)]; // o nome é maior que o ping
        var next = Stopwatch.GetTimestamp();
        var nextName = next;
        while (!_stop.IsSet)
        {
            var id = _tracker.OnPingSent();
            new ControlMessage(ControlType.Ping, id, Stopwatch.GetTimestamp(), _tracker.LastRttMicros).Write(payload);
            if (!_sender.Send(packet.AsSpan(0, _builder.Build(payload, packet)))) _builder.UndoSequence();

            if (_nameLength > 0 && Stopwatch.GetTimestamp() >= nextName) // depois do ping: o ping cria a entrada, e o nome só vale para quem já está registrado
            {
                if (!_sender.Send(packet.AsSpan(0, _builder.Build(_namePayload.AsSpan(0, _nameLength), packet)))) _builder.UndoSequence();
                nextName = Stopwatch.GetTimestamp() + _nameIntervalTicks;
            }

            next += _intervalTicks;
            var now = Stopwatch.GetTimestamp();
            if (next <= now) next = now + _intervalTicks; // atrasou (suspensão do PC): recomeça o ritmo, sem rajada de pings para compensar
            var waitMs = (next - now) * 1000 / Stopwatch.Frequency;
            if (_stop.Wait((int)Math.Max(waitMs, 1))) break;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop.Set();
        _thread?.Join(TimeSpan.FromSeconds(2));
        _sender.ControlReceived -= OnControl;
    }
}
