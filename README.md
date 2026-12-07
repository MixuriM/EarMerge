# EarMerge

Junta o áudio de vários computadores Windows em um único fone, ligado ao PC receptor, via UDP na rede local.

## Estado do projeto

Versão 0.1.0 (marco M1, prova de conceito). Funciona só pelos consoles de teste em `tools/`: ainda não há janela, instalador, jitter buffer, mixer nem vários emissores.

- Etapa 0 (viabilidade e ambiente): concluída em 03/12/2026. Resultados em [docs/etapa-0-resultados.md](docs/etapa-0-resultados.md).
- Etapa 1 (captura em console): concluída em 04/12/2026. O projeto captura o áudio do sistema por processo (48000 Hz, 2 canais, float 32 bits), converte para PCM 16 bits, divide em blocos de 5 ms, detecta silêncio e mede o nível. Medido só no notebook do autor, com um driver Realtek e um fone Bluetooth. Resultados e limites em [docs/etapa-1-resultados.md](docs/etapa-1-resultados.md).
- Etapa 2 (envio e reprodução com um emissor): concluída em 07/12/2026. O áudio do notebook sai por UDP (porta 50555, 48000 Hz, 2 canais, PCM 16 bits) e toca no PC. O `SenderTest` silencia a saída do notebook pelo mudo do dispositivo, grava o estado original em `%LOCALAPPDATA%\EarMerge\mudo-pendente.json` antes de silenciar e restaura ao parar, no Ctrl+C, ao fechar a janela e na próxima abertura depois de uma queda; `--restaurar` devolve o mudo pendente e `--sem-mudo` não toca no mudo. Em cabo: 10 minutos sem perda pela sequência e sem cortes ouvidos (relato do autor). Em Wi-Fi 5 GHz o áudio corta muito, e a fila de 100 ms do receptor sobe cerca de 8 ms por minuto e estoura depois de cerca de 10 minutos: o jitter buffer e a correção de deriva ficam para a Etapa 3. Medido só com um notebook, um PC, um fone Bluetooth e um driver Realtek, no Windows 10.0.26300. Resultados e limites em [docs/etapa-2-resultados.md](docs/etapa-2-resultados.md).
- Próxima: Etapa 3 (núcleo do receptor), ainda não iniciada.

O que ainda não funciona: microfone de retorno, vários emissores, interface, instalador, pareamento (o receptor aceita qualquer pacote válido na rede local) e qualquer uso com Wi-Fi.

## Requisitos

- Windows 10 build 20348 ou superior, ou Windows 11. Só o build 10.0.26300 foi testado.
- SDK do .NET 10 (versão fixada em `global.json`).

## Como compilar e testar

```
dotnet build EarMerge.sln -c Release
dotnet test EarMerge.sln -c Release
```

Para ouvir o áudio do notebook no PC, na raiz do repositório e com a regra de firewall de entrada UDP 50555 no PC (perfil Privado). Nunca rode o receptor com áudio na mesma máquina do emissor: forma laço.

No PC (receptor):

```
dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll
```

No notebook (emissor), com o IP do PC. Silencia o notebook; para só devolver um mudo pendente use `--restaurar` no lugar do IP:

```
dotnet tools\SenderTest\bin\Release\net10.0-windows10.0.19041.0\SenderTest.dll <ip do PC> --segundos 600
```

Para ver só a captura funcionando (toque algo antes; o WAV é opcional e deve ficar fora do repositório):

```
dotnet tools\CaptureTest\bin\Release\net10.0-windows10.0.19041.0\CaptureTest.dll 10 "$env:TEMP\EarMerge\captura.wav"
```

## Estrutura

- `src/EarMerge.Core`: conversão para PCM 16 bits, blocos de 5 ms, detector de silêncio, medidor de nível, protocolo UDP (cabeçalho, montagem de pacotes, contadores) e a lógica do mudo com arquivo de pendências, sem dependência de Windows. O jitter buffer e o mixer virão nas próximas etapas.
- `src/EarMerge.Audio`: captura do áudio do Windows (NAudio), reprodução, identificação da saída padrão, mudo por dispositivo e observação da troca da saída padrão.
- `src/EarMerge.Network`: só soquetes UDP, envio e recepção.
- `src/EarMerge.App`: janela WPF (ainda vazia).
- `tests/EarMerge.Tests`: testes automatizados (xUnit).
- `tools/`: consoles de diagnóstico descartáveis (rede, loopback, captura por processo, cabo virtual, captura em console, emissor e receptor da Etapa 2).
- `docs/`: decisões técnicas e resultados das medições.
- `scripts/`: scripts de apoio (sincronização das ramificações).

## Documentação

Veja a pasta [docs](docs/) e o [CHANGELOG](CHANGELOG.md).
