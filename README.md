# EarMerge

Junta o áudio de vários computadores Windows em um único fone, ligado ao PC receptor, via UDP na rede local.

## Estado do projeto

Última versão marcada: 0.1.0 (marco M1, prova de conceito). A Etapa 3 foi feita depois e entra na próxima versão (número a definir). Funciona só pelos consoles de teste em `tools/`: ainda não há janela nem instalador.

- Etapa 0 (viabilidade e ambiente): concluída em 03/12/2026. Resultados em [docs/etapa-0-resultados.md](docs/etapa-0-resultados.md).
- Etapa 1 (captura em console): concluída em 04/12/2026. O projeto captura o áudio do sistema por processo (48000 Hz, 2 canais, float 32 bits), converte para PCM 16 bits, divide em blocos de 5 ms, detecta silêncio e mede o nível. Medido só no notebook do autor, com um driver Realtek e um fone Bluetooth. Resultados e limites em [docs/etapa-1-resultados.md](docs/etapa-1-resultados.md).
- Etapa 2 (envio e reprodução com um emissor): concluída em 07/12/2026. O áudio do notebook sai por UDP (porta 50555 na época e 45555 desde a Etapa 3, 48000 Hz, 2 canais, PCM 16 bits) e toca no PC. O `SenderTest` silencia a saída do notebook pelo mudo do dispositivo, grava o estado original em `%LOCALAPPDATA%\EarMerge\mudo-pendente.json` antes de silenciar e restaura ao parar, no Ctrl+C, ao fechar a janela e na próxima abertura depois de uma queda; `--restaurar` devolve o mudo pendente e `--sem-mudo` não toca no mudo. Em cabo: 10 minutos sem perda pela sequência e sem cortes ouvidos (relato do autor). Em Wi-Fi 5 GHz o áudio corta muito, e a fila de 100 ms do receptor sobe cerca de 8 ms por minuto e estoura depois de cerca de 10 minutos: o jitter buffer e a correção de deriva vieram na Etapa 3. Medido só com um notebook, um PC, um fone Bluetooth e um driver Realtek, no Windows 10.0.26300. Resultados e limites em [docs/etapa-2-resultados.md](docs/etapa-2-resultados.md).
- Etapa 3 (núcleo do receptor): concluída em 08/12/2026. O receptor passou a ter jitter buffer por emissor (alvo de atraso de 30 ms por padrão, `--alvo-ms` de 5 a 200) com correção de deriva, até 8 emissores ao mesmo tempo (cada um identificado por IP e porta de origem), mixer com limitador, saída que segue a saída padrão do Windows (ou um dispositivo fixo) e um canal de controle com ping, eco e RTT por emissor, que também mantém o emissor vivo (Idle depois de 2 s sem áudio, removido depois de 10 s sem áudio e sem ping). Testes reais do autor (R1 a R11, 08/12/2026): eco 61/61 em cabo (RTT médio 0,46 ms) e em Wi-Fi (1,88 ms); dois emissores por 10 minutos sem perda e sem esvaziamento; 30 minutos em cabo com o atraso do buffer estável entre 26,9 e 31,0 ms e sem esvaziamento; troca e perda da saída de áudio seguidas pelo receptor; fone Bluetooth de 44,1 kHz abriu e o autor relatou som limpo. Em Wi-Fi o alvo de 30 ms teve 1 esvaziamento em 4 minutos, e o Wi-Fi travou cerca de 10 s em 2 de 7 corridas, o que nenhum alvo até 200 ms cobre. Cortes ouvidos: só o R1 em Wi-Fi tem relato (sem cortes); nos outros testes o autor não informou. Medido só com um notebook, um PC, um fone com dongle 2,4 GHz e um fone Bluetooth, no Windows 10.0.26300, sem outro roteador ou rede. Resultados e limites em [docs/etapa-3-resultados.md](docs/etapa-3-resultados.md).
- Próxima: Etapa 4 (microfone de retorno), ainda não iniciada.

O que ainda não funciona: microfone de retorno, interface, instalador, pareamento (o receptor aceita qualquer pacote válido na rede local), três ou mais emissores reais (só testados dois) e a escolha automática do alvo de atraso para Wi-Fi.

## Requisitos

- Windows 10 build 20348 ou superior, ou Windows 11. Só o build 10.0.26300 foi testado.
- SDK do .NET 10 (versão fixada em `global.json`).

## Como compilar e testar

```
dotnet build EarMerge.sln -c Release
dotnet test EarMerge.sln -c Release
```

Para ouvir o áudio do notebook no PC, na raiz do repositório e com a regra de firewall de entrada UDP 45555 no PC e no notebook (perfil Privado; o notebook também recebe o eco). Nunca rode o receptor com áudio na mesma máquina do emissor: forma laço.

No PC (receptor). Opções: `[porta] [id da saída] [--sem-audio] [--segundos N] [--alvo-ms N]`; `ReceiverTest.dll list` mostra as saídas. Ele responde ao ping, mostra o RTT de cada emissor e, no fim, o resumo:

```
dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll
```

No notebook (emissor), com o IP do PC. Silencia o notebook; para só devolver um mudo pendente use `--restaurar` no lugar do IP:

```
dotnet tools\SenderTest\bin\Release\net10.0-windows10.0.19041.0\SenderTest.dll <ip do PC> --segundos 600
```

Para simular emissores sem abrir o áudio (tom, perda, jitter, vários ao mesmo tempo, sem o controle ou só com o controle), use o `FakeSender`:

```
dotnet tools\FakeSender\bin\Release\net10.0\FakeSender.dll <ip do PC> --tom 440 --segundos 60
```

Para ver só a captura funcionando (toque algo antes; o WAV é opcional e deve ficar fora do repositório):

```
dotnet tools\CaptureTest\bin\Release\net10.0-windows10.0.19041.0\CaptureTest.dll 10 "$env:TEMP\EarMerge\captura.wav"
```

## Estrutura

- `src/EarMerge.Core`: conversão para PCM 16 bits, blocos de 5 ms, detector de silêncio, medidor de nível, protocolo UDP (cabeçalho, montagem de pacotes, contadores) e a lógica do mudo com arquivo de pendências, sem dependência de Windows. O jitter buffer, o registro de emissores, o mixer e o canal de controle (mensagem, eco, RTT) também estão aqui.
- `src/EarMerge.Audio`: captura do áudio do Windows (NAudio), reprodução puxada pelo mixer e reabertura da saída, identificação da saída padrão, mudo por dispositivo e observação da troca da saída padrão.
- `src/EarMerge.Network`: só soquetes UDP, envio e recepção, e o `ControlPinger` (1 ping por segundo).
- `src/EarMerge.App`: janela WPF (ainda vazia).
- `tests/EarMerge.Tests`: testes automatizados (xUnit).
- `tools/`: consoles de diagnóstico descartáveis (rede, loopback, captura por processo, cabo virtual, captura em console, emissor e receptor, e o `FakeSender` com emissores simulados).
- `docs/`: decisões técnicas e resultados das medições.
- `scripts/`: scripts de apoio (sincronização das ramificações).

## Documentação

Veja a pasta [docs](docs/) e o [CHANGELOG](CHANGELOG.md).
