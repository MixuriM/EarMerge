namespace EarMerge.Core;

/// <summary>
/// Estado de leitura de um emissor, pronto para a interface. É uma cópia consistente: <see cref="JitterBuffer.GetSnapshot"/> a tira dentro do
/// mesmo <c>lock</c> do produtor e do consumidor, então todos os campos são do mesmo instante. Custa uma espera de microssegundos para quem
/// estiver no meio de um <c>Push</c> ou <c>Read</c>; a alternativa, campos voláteis lidos um a um, daria recebidos e perdidos de instantes diferentes.
/// </summary>
public readonly record struct SenderSnapshot(
    SenderState State,
    long Received,
    long Lost,
    long OutOfOrder,
    long Duplicates,
    long LateDiscarded,
    long Underruns,
    long Overflows,
    long Resyncs,
    long TruncatedPayloads,
    long DriftDrops,
    long DriftRepeats,
    int BufferedFrames,
    double AverageLevelFrames,
    Level Level,
    double LossPercent,
    double BufferDelayMs,
    double OutputLatencyMs,
    double? RttMs,
    double EstimatedLatencyMs)
{
    /// <summary>
    /// Latência estimada (D9) = atraso do jitter buffer + latência configurada da saída + metade do RTT. É uma estimativa: soma valores
    /// configurados e medidos em momentos diferentes, e supõe rede simétrica na metade do RTT. Sem RTT medido (<c>null</c>) a parcela
    /// da rede fica de fora, o que subestima a latência de ponta a ponta.
    /// </summary>
    public static double EstimateLatencyMs(double bufferDelayMs, double outputLatencyMs, double? rttMs) =>
        bufferDelayMs + outputLatencyMs + (rttMs ?? 0) / 2;
}
