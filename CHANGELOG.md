# Changelog

## [Não lançado]

### Adicionado
- Estrutura inicial da solução, testes de exemplo e integração contínua.
- Core: conversor float para PCM 16 bits, fragmentador em blocos de 5 ms, detector de silêncio e medidor de nível (Etapa 1, parte 1).
- Audio: `SystemAudioCapture` (captura por processo em formato fixo de 48000 Hz, 2 canais, float 32 bits) e `OutputDeviceInfo` (saída padrão ou por identificador, só leitura) (Etapa 1, parte 2).
- `tools/CaptureTest`: mede ritmo, silêncio, nível e CPU da captura e grava WAV opcional (Etapa 1, parte 2).
- `tools/StartupGapTest`: compara os primeiros pacotes zerados da captura por processo com o loopback do sistema no mesmo relógio (QPC).
- `docs/etapa-1-resultados.md`: resultados dos testes T1 a T7 de 04/12/2026.

### Alterado
- `EarMerge.Audio` e `EarMerge.App` passam para `net10.0-windows10.0.19041.0`.
- `.gitignore` ignora `*.wav`.
