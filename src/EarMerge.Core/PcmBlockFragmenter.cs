using System.Buffers.Binary;

namespace EarMerge.Core;

/// <summary>Recebe o bloco PCM 16 bits pronto. O span só vale durante a chamada.</summary>
public delegate void PcmBlockHandler(ReadOnlySpan<byte> block);

/// <summary>
/// Converte float de 32 bits (48000 Hz, 2 canais, entrelaçado) em blocos fixos de 5 ms em PCM 16 bits little-endian.
/// Mantém o resto entre chamadas e reaproveita um único buffer. Não é thread-safe.
/// </summary>
public sealed class PcmBlockFragmenter(PcmBlockHandler onBlock)
{
    public const int SampleRate = 48000;
    public const int Channels = 2;
    public const int FramesPerBlock = 240;
    public const int SamplesPerBlock = FramesPerBlock * Channels;
    public const int BlockBytes = SamplesPerBlock * sizeof(short);

    private readonly byte[] _buffer = new byte[BlockBytes];
    private int _bytes;

    public void Write(ReadOnlySpan<float> samples)
    {
        foreach (float s in samples)
        {
            BinaryPrimitives.WriteInt16LittleEndian(_buffer.AsSpan(_bytes), Pcm16.FromFloat(s));
            _bytes += sizeof(short);
            if (_bytes == BlockBytes)
            {
                onBlock(_buffer);
                _bytes = 0;
            }
        }
    }
}
