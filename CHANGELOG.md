# Changelog

## [Não lançado]

### Adicionado
- Estrutura inicial da solução, testes de exemplo e integração contínua.
- Core: conversor float para PCM 16 bits, fragmentador em blocos de 5 ms, detector de silêncio e medidor de nível (Etapa 1, parte 1).
- Audio: `SystemAudioCapture` (captura por processo em formato fixo de 48000 Hz, 2 canais, float 32 bits) e `OutputDeviceInfo` (saída padrão ou por identificador, só leitura) (Etapa 1, parte 2).
- `tools/CaptureTest`: mede ritmo, silêncio, nível e CPU da captura e grava WAV opcional (Etapa 1, parte 2).
- `tools/StartupGapTest`: compara os primeiros pacotes zerados da captura por processo com o loopback do sistema no mesmo relógio (QPC).
- `docs/etapa-1-resultados.md`: resultados dos testes T1 a T7 de 04/12/2026.
- Core: protocolo UDP (`PacketHeader` de 20 bytes little-endian, `PacketBuilder`, `PacketReceiveStats` com janela de 64 pacotes) e porta padrão 50555 (Etapa 2, parte 1).
- Network: `UdpAudioSender` (soquete não conectado, sem fragmentação IP, erros contados) e `UdpAudioReceiver` (thread própria, troca de origem zera contadores) (Etapa 2, parte 1).
- Audio: `PcmPlayer` (`WasapiPlayerBuilder`, modo compartilhado, event sync, 30 ms) com fila `BufferedWaveProvider`, e `OutputDeviceInfo.ListActive()` (Etapa 2, parte 1).
- `tools/SenderTest` e `tools/ReceiverTest`: emissor e receptor de teste com `--segundos N`; o receptor tem o modo `list` e `--sem-audio` (Etapa 2, parte 1).
- `docs/etapa-2-resultados.md`: resultados dos testes T1 a T6 de 04/12/2026.

### Corrigido
- Core: `PacketBuilder.UndoSequence()` e `SenderTest`: a sequência passa a avançar só em pacote enviado (D2); antes um envio que falhava virava perda falsa no receptor.
- Network: `UdpAudioSender.LastError` guarda o código do último erro de soquete; `SenderTest` o imprime.

### Alterado
- `EarMerge.Audio` e `EarMerge.App` passam para `net10.0-windows10.0.19041.0`.
- `.gitignore` ignora `*.wav`.
