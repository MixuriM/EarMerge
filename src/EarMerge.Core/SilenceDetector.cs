namespace EarMerge.Core;

/// <summary>
/// Vira ocioso após N blocos PCM 16 bits seguidos inteiramente zerados e volta a ativo no primeiro bloco com som.
/// Conta blocos, sem timer: sem blocos de entrada, o estado não muda. Não é thread-safe.
/// </summary>
public sealed class SilenceDetector
{
    /// <summary>Provisório: 500 ms em blocos de 5 ms. Confirmar com teste real.</summary>
    public const int DefaultSilentBlocksToIdle = 100;

    private readonly int _silentBlocksToIdle;
    private int _silentBlocks;

    public SilenceDetector(int silentBlocksToIdle = DefaultSilentBlocksToIdle)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(silentBlocksToIdle, 1);
        _silentBlocksToIdle = silentBlocksToIdle;
    }

    public bool IsIdle => _silentBlocks >= _silentBlocksToIdle;

    /// <summary>Processa um bloco e devolve o estado depois dele (true = ocioso, não enviar).</summary>
    public bool Process(ReadOnlySpan<byte> block)
    {
        if (block.ContainsAnyExcept((byte)0))
            _silentBlocks = 0;
        else if (_silentBlocks < _silentBlocksToIdle)
            _silentBlocks++;
        return IsIdle;
    }
}
