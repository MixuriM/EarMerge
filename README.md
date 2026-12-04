# EarMerge

Junta o áudio de vários computadores Windows em um único fone, ligado ao PC receptor, via UDP na rede local.

## Estado do projeto

Em desenvolvimento, ainda sem versão utilizável: o app não envia nem reproduz áudio.

- Etapa 0 (viabilidade e ambiente): concluída em 03/12/2026. Resultados em [docs/etapa-0-resultados.md](docs/etapa-0-resultados.md).
- Etapa 1 (captura em console): concluída em 04/12/2026. O projeto captura o áudio do sistema por processo (48000 Hz, 2 canais, float 32 bits), converte para PCM 16 bits, divide em blocos de 5 ms, detecta silêncio e mede o nível. Medido só no notebook do autor, com um driver Realtek e um fone Bluetooth. Resultados e limites em [docs/etapa-1-resultados.md](docs/etapa-1-resultados.md).
- Próxima: Etapa 2 (envio e reprodução com um emissor), ainda não iniciada.

## Requisitos

- Windows 10 build 20348 ou superior, ou Windows 11. Só o build 10.0.26300 foi testado.
- SDK do .NET 10 (versão fixada em `global.json`).

## Como compilar e testar

```
dotnet build EarMerge.sln -c Release
dotnet test EarMerge.sln -c Release
```

Para ver a captura funcionando (toque algo antes; o WAV é opcional e deve ficar fora do repositório):

```
dotnet tools\CaptureTest\bin\Release\net10.0-windows10.0.19041.0\CaptureTest.dll 10 "$env:TEMP\EarMerge\captura.wav"
```

## Estrutura

- `src/EarMerge.Core`: conversão para PCM 16 bits, blocos de 5 ms, detector de silêncio e medidor de nível, sem dependência de Windows. O protocolo, o jitter buffer e o mixer virão nas próximas etapas.
- `src/EarMerge.Audio`: captura do áudio do Windows (NAudio) e identificação da saída padrão.
- `src/EarMerge.Network`: UDP (ainda sem lógica).
- `src/EarMerge.App`: janela WPF (ainda vazia).
- `tests/EarMerge.Tests`: testes automatizados (xUnit).
- `tools/`: consoles de diagnóstico descartáveis (rede, loopback, captura por processo, cabo virtual, captura em console).
- `docs/`: decisões técnicas e resultados das medições.
- `scripts/`: scripts de apoio (sincronização das ramificações).

## Documentação

Veja a pasta [docs](docs/) e o [CHANGELOG](CHANGELOG.md).
