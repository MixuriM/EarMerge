namespace EarMerge.Core;

/// <summary>
/// Chave do microfone de um emissor (Etapa 4, D2) e o canal 2 dele (D3): sequência e timestamp próprios, no <see cref="PacketBuilder"/> da rota.
/// Desligada ao nascer, ligada e desligada com a sessão rodando, sem persistência. Quem liga e desliga é o <see cref="SenderRegistry.SetMicrophone"/>;
/// a entrada que expira tem a rota desligada na saída, então quem ainda segura a lista antiga não envia mais nada a ela. A entrada que volta depois de
/// expirar é outra entrada, com outra rota, desligada.
/// <para>
/// A verificação da chave e o envio acontecem sob o mesmo lock que <see cref="Set"/> usa: quando <see cref="Set"/> volta com falso, nenhum bloco novo sai,
/// nem um que a captura já estivesse montando. O lock é curto (um <c>SendTo</c>) e só a captura e quem liga a chave o disputam.
/// </para>
/// </summary>
public sealed class MicrophoneRoute
{
    private readonly Lock _gate = new();
    private readonly PacketBuilder _builder = new(PacketChannel.Microphone);
    private volatile bool _enabled;
    private long _sent, _errors;

    public bool Enabled => _enabled;

    /// <summary>Pacotes entregues ao sistema operacional por esta rota.</summary>
    public long Sent => Interlocked.Read(ref _sent);

    /// <summary>Envios que o <see cref="MicrophonePacketSink"/> recusou (a sequência não avança: D2 da Etapa 2).</summary>
    public long Errors => Interlocked.Read(ref _errors);

    internal void Set(bool enabled)
    {
        lock (_gate) _enabled = enabled;
    }

    /// <summary>Bloco de 5 ms: monta e envia se a chave está ligada, senão só avança o timestamp. <paramref name="scratch"/> é do chamador (a captura).</summary>
    internal void Deliver(SenderKey target, ReadOnlySpan<byte> block, Span<byte> scratch, MicrophonePacketSink sink)
    {
        lock (_gate)
        {
            if (!_enabled)
            {
                _builder.SkipBlock();
                return;
            }

            var length = _builder.Build(block, scratch);
            if (sink(target, scratch[..length]))
            {
                Interlocked.Increment(ref _sent);
                return;
            }

            _builder.UndoSequence(); // o timestamp não volta: o tempo passou
            Interlocked.Increment(ref _errors);
        }
    }

    /// <summary>Bloco de 5 ms que não sai (mudo): avança só o timestamp, para o silêncio ter o tamanho certo do outro lado.</summary>
    internal void Skip()
    {
        lock (_gate) _builder.SkipBlock();
    }
}
