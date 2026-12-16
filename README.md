# EarMerge

Junta o áudio de vários computadores Windows em um único fone, ligado ao computador receptor, via UDP na rede local.

## Estado do projeto

Versão 0.4.0 (Etapa 5, design da interface, sem mudança de código), sobre a 0.3.0 (Etapa 4, microfone de retorno), a 0.2.0 (Etapa 3, núcleo do receptor) e a 0.1.0 (marco M1, prova de conceito). Funciona só pelos consoles de teste em `tools/`: ainda não há janela nem instalador. A Etapa 5 (design da interface) está concluída e aprovada, mas é só design: não mudou o código.

- Etapa 0 (viabilidade e ambiente): concluída em 03/12/2026. Resultados em [docs/etapa-0-resultados.md](docs/etapa-0-resultados.md).
- Etapa 1 (captura em console): concluída em 04/12/2026. O projeto captura o áudio do sistema por processo (48000 Hz, 2 canais, float 32 bits), converte para PCM 16 bits, divide em blocos de 5 ms, detecta silêncio e mede o nível. Medido só em um computador do autor, com um driver Realtek e um fone Bluetooth. Resultados e limites em [docs/etapa-1-resultados.md](docs/etapa-1-resultados.md).
- Etapa 2 (envio e reprodução com um emissor): concluída em 07/12/2026. O áudio do computador emissor sai por UDP (porta 50555 na época e 45555 desde a Etapa 3, 48000 Hz, 2 canais, PCM 16 bits) e toca no computador receptor. O `SenderTest` silencia a saída do computador emissor pelo mudo do dispositivo, grava o estado original em `%LOCALAPPDATA%\EarMerge\mudo-pendente.json` antes de silenciar e restaura ao parar, no Ctrl+C, ao fechar a janela e na próxima abertura depois de uma queda; `--restaurar` devolve o mudo pendente e `--sem-mudo` não toca no mudo. Em cabo: 10 minutos sem perda pela sequência e sem cortes ouvidos (relato do autor). Em Wi-Fi 5 GHz o áudio corta muito, e a fila de 100 ms do receptor sobe cerca de 8 ms por minuto e estoura depois de cerca de 10 minutos: o jitter buffer e a correção de deriva vieram na Etapa 3. Medido só com um computador emissor, um computador receptor, um fone Bluetooth e um driver Realtek, no Windows 10.0.26300. Resultados e limites em [docs/etapa-2-resultados.md](docs/etapa-2-resultados.md).
- Etapa 3 (núcleo do receptor): concluída em 08/12/2026. O receptor passou a ter jitter buffer por emissor (alvo de atraso de 30 ms por padrão, `--alvo-ms` de 5 a 200) com correção de deriva, até 8 emissores ao mesmo tempo (cada um identificado por IP e porta de origem), mixer com limitador, saída que segue a saída padrão do Windows (ou um dispositivo fixo) e um canal de controle com ping, eco e RTT por emissor, que também mantém o emissor vivo (Idle depois de 2 s sem áudio, removido depois de 10 s sem áudio e sem ping). Testes reais do autor (R1 a R11, 08/12/2026): eco 61/61 em cabo (RTT médio 0,46 ms) e em Wi-Fi (1,88 ms); dois emissores por 10 minutos sem perda e sem esvaziamento; 30 minutos em cabo com o atraso do buffer estável entre 26,9 e 31,0 ms e sem esvaziamento; troca e perda da saída de áudio seguidas pelo receptor; fone Bluetooth de 44,1 kHz abriu e o autor relatou som limpo. Em Wi-Fi o alvo de 30 ms teve 1 esvaziamento em 4 minutos, e o Wi-Fi travou cerca de 10 s em 2 de 7 corridas, o que nenhum alvo até 200 ms cobre. Cortes ouvidos: só o R1 em Wi-Fi tem relato (sem cortes); nos outros testes o autor não informou. Medido só com um computador emissor, um computador receptor, um fone com dongle 2,4 GHz e um fone Bluetooth, no Windows 10.0.26300, sem outro roteador ou rede. Resultados e limites em [docs/etapa-3-resultados.md](docs/etapa-3-resultados.md).
- Etapa 4 (microfone de retorno): concluída em 10/12/2026 no código e nos consoles. O microfone do computador receptor é capturado só enquanto alguma chave de emissor está ligada (teclas 1 a 8 no `ReceiverTest`, `M` liga o mudo), vai por UDP (canal 2, PCM 16 bits, blocos de 5 ms) ao computador emissor e toca no "CABLE Input" do VB-Cable por um jitter buffer próprio de 20 ms; o aplicativo de chamada usa o "CABLE Output" como microfone. O app recusa o retorno se o "CABLE Input" for o dispositivo padrão do Windows (anti-laço), segue sem o VB-Cable (só o retorno do microfone fica desligado e o console mostra a página oficial da VB-Audio) e reabre o microfone quando ele some e volta. Testes reais do autor (10/12/2026): a voz do computador receptor chegou ao "CABLE Output" com 0 perdidos e 0 esvaziamentos; as teclas, o mudo, a desconexão do microfone, o acesso negado e o anti-laço funcionaram; no Meet o autor ouviu a conversa inteligível, desligar a chave parou o áudio do microfone e religar o trouxe de volta, e o computador receptor não ouviu a própria voz com ele fora da chamada. Com alto-falante no computador receptor houve eco e microfonia (limitação conhecida: não há cancelamento de eco). A latência da voz é só uma estimativa por soma, de 145,5 a 150,2 ms, e deixa de fora o VB-Cable, o Windows e o Meet, então o atraso real é maior e não foi medido; o autor não sabe dizer se atrapalha. Em 30 minutos em cabo o buffer do microfone esvaziou 21 vezes, a cada cerca de 70 s, por causa ainda não investigada; se foi audível, não foi avaliado. Não verificado: o ícone de microfone em uso do Windows (não acendeu com a captura aberta), o filtro do canal 2 com pacote de outro computador, a medição real da latência, cortes ouvidos, Teams e outros aplicativos de chamada, e microfone mono, de 44,1 kHz ou Bluetooth. Medido só com um computador emissor, um computador receptor, um microfone USB L80PRO e o Windows 10.0.26300. Resultados e limites em [docs/etapa-4-resultados.md](docs/etapa-4-resultados.md).
- Etapa 5 (design da interface): concluída e aprovada pelo Marcos em 11/12/2026. É só design no Figma e em Markdown, sem código de produção. Definiu os tokens, a identidade, as telas Receber, Enviar e Configurações, a bandeja e os diálogos (escuro, claro e fallback do Windows 10), o alternador de papel no topo, o cartão de emissor que expande, o tamanho mínimo da janela (720 por 440, com modo estreito), a tabela de movimento, a acessibilidade e um protótipo clicável com 20 reações. Nada disso foi aberto em WPF, e o teste de usabilidade não foi feito. As telas exportadas estão em [docs/design/telas/](docs/design/telas/), os resultados em [docs/etapa-5-resultados.md](docs/etapa-5-resultados.md) e a aprovação, a lista do que não tem função no Core e o roteiro do teste em [docs/etapa-5-aprovacao.md](docs/etapa-5-aprovacao.md).
- Próxima: Etapa 6 (janela WPF e configurações), ainda não iniciada.

O que ainda não funciona: a interface desenhada na Etapa 5 ainda não foi construída (a janela WPF é a Etapa 6; botão "Ativar microfone", indicador visual de microfone em uso e instalação guiada do VB-Cable são da Etapa 6), instalador, pareamento (o receptor aceita qualquer pacote válido na rede local), três ou mais emissores reais (só testados dois) e a escolha automática do alvo de atraso para Wi-Fi.

## Requisitos

- Windows 10 build 20348 ou superior, ou Windows 11. Só o build 10.0.26300 foi testado.
- SDK do .NET 10 (versão fixada em `global.json`).
- Para o microfone de retorno, o VB-Cable instalado no computador emissor (`CABLE Input` e `CABLE Output`). O app não o redistribui: a instalação é pela página oficial `https://vb-audio.com/Cable/`, com permissão de administrador e talvez reinício do Windows.

## Como compilar e testar

```
dotnet build EarMerge.sln -c Release
dotnet test EarMerge.sln -c Release
```

Para ouvir o áudio do computador emissor no receptor, na raiz do repositório e com a regra de firewall de entrada UDP 45555 nos dois computadores (perfil Privado; o emissor também recebe o eco). Nunca rode o receptor com áudio na mesma máquina do emissor: forma laço.

No computador receptor. Opções: `[porta] [id da saída] [--sem-audio] [--segundos N] [--alvo-ms N]`; `ReceiverTest.dll list` mostra as saídas. Ele responde ao ping, mostra o RTT de cada emissor e, no fim, o resumo:

```
dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll
```

No computador emissor, com o IP do receptor. Silencia o computador emissor; para só devolver um mudo pendente use `--restaurar` no lugar do IP:

```
dotnet tools\SenderTest\bin\Release\net10.0-windows10.0.19041.0\SenderTest.dll <ip do receptor> --segundos 600
```

Para simular emissores sem abrir o áudio (tom, perda, jitter, vários ao mesmo tempo, sem o controle ou só com o controle), use o `FakeSender`:

```
dotnet tools\FakeSender\bin\Release\net10.0\FakeSender.dll <ip do receptor> --tom 440 --segundos 60
```

Microfone de retorno (precisa do VB-Cable no computador emissor): no receptor acrescente `--mic` (`ReceiverTest.dll mics` lista os microfones) e, no emissor, `--mic`; no receptor aperte `1` para ligar a chave do emissor e `M` para o mudo. No aplicativo de chamada do emissor escolha `CABLE Output` como microfone, e nunca deixe o `CABLE Input` como dispositivo padrão do Windows:

```
dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll 45555 --mic
dotnet tools\SenderTest\bin\Release\net10.0-windows10.0.19041.0\SenderTest.dll <ip do receptor> 45555 --mic
```

Para ver só a captura funcionando (toque algo antes; o WAV é opcional e deve ficar fora do repositório):

```
dotnet tools\CaptureTest\bin\Release\net10.0-windows10.0.19041.0\CaptureTest.dll 10 "$env:TEMP\EarMerge\captura.wav"
```

## Estrutura

- `src/EarMerge.Core`: conversão para PCM 16 bits, blocos de 5 ms, detector de silêncio, medidor de nível, protocolo UDP (cabeçalho, montagem de pacotes, contadores) e a lógica do mudo com arquivo de pendências, sem dependência de Windows. O jitter buffer, o registro de emissores, o mixer e o canal de controle (mensagem, eco, RTT) também estão aqui, e o microfone de retorno (rota por emissor, `MicrophoneReturn`, política de captura e detecção do VB-Cable).
- `src/EarMerge.Audio`: captura do áudio do Windows (NAudio), reprodução puxada pelo mixer e reabertura da saída, identificação da saída padrão, mudo por dispositivo e observação da troca da saída padrão, captura do microfone (`WasapiRecorder`) e saída do retorno no "CABLE Input".
- `src/EarMerge.Network`: só soquetes UDP, envio e recepção, e o `ControlPinger` (1 ping por segundo).
- `src/EarMerge.App`: janela WPF (ainda vazia).
- `tests/EarMerge.Tests`: testes automatizados (xUnit).
- `tools/`: consoles de diagnóstico descartáveis (rede, loopback, captura por processo, cabo virtual, captura em console, emissor e receptor, e o `FakeSender` com emissores simulados).
- `docs/`: decisões técnicas, resultados das medições e o design da interface (`docs/design/`, com os tokens, o logo, os ícones e as telas exportadas).
- `scripts/`: scripts de apoio (sincronização das ramificações).

## Documentação

Veja a pasta [docs](docs/) e o [CHANGELOG](CHANGELOG.md).
