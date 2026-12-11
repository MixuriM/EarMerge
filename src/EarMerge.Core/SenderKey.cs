namespace EarMerge.Core;

/// <summary>
/// Identidade de um emissor no receptor: IP e porta de origem (decisão do Marcos, 07/12/2026). Só IPv4, porque o soquete do receptor é IPv4.
/// <see cref="Address"/> guarda os 4 bytes do endereço na ordem em que chegam no <c>SocketAddress</c> (primeiro octeto no byte menos significativo):
/// serve só como chave de comparação, não como número de IP.
/// Um emissor reiniciado usa porta nova e vira outra chave; a antiga expira por ociosidade.
/// </summary>
public readonly record struct SenderKey(uint Address, ushort Port);

/// <summary>Um emissor registrado: a chave, o jitter buffer dele (áudio), o estado do canal de controle (vida e RTT) e a chave do microfone de retorno.</summary>
public readonly record struct SenderEntry(SenderKey Key, JitterBuffer Buffer, SenderControl Control, MicrophoneRoute Microphone);

/// <summary>Fotografia de um emissor com a chave dele.</summary>
/// <param name="Name">Nome que o emissor informou (já limpo, <see cref="SenderName"/>), ou nulo se não informou: a interface cai na chave (IP e porta).</param>
public readonly record struct SenderStatus(SenderKey Key, SenderSnapshot Snapshot, string? Name = null);
