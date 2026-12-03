# Etapa 0: resultados

Decisões e medições da Etapa 0 (Viabilidade e Ambiente). Todo resultado de teste real registra data, máquina, versão do Windows e driver de áudio.

## Decisões

| Data | Decisão | Motivo |
|---|---|---|
| 02/12/2026 | .NET 10 em vez de .NET 8. SDK fixado em `global.json` (10.0.404, `rollForward: latestFeature`). | O .NET 8 saiu de suporte em 10/11/2026. |
| 02/12/2026 | Repositório público desde o início. | Decisão do Marcos. |
| 02/12/2026 | LICENSE adiada (decisão aberta). Sem licença, o código fica com todos os direitos reservados. | A nota permite adiar até a Etapa 8. |
| 02/12/2026 | Git Flow, merge só com "Rebase and merge". | Decisão do Marcos. |

## Ambiente

| Item | Valor |
|---|---|
| Notebook (emissor) | `Notebook-Marcos`, Windows 10.0.26300, SDK 10.0.404 e 11.0.100 instalados. Áudio: Realtek High Definition Audio 6.0.9500.1 (29/03/2023) e AMD High Definition Audio 10.0.1.30 (06/08/2025). Qual é a saída padrão fica para a 0.5. |
| PC (receptor) | `PC-Marcos`, Windows 10.0.26300, SDK 10.0.404, clone de `https://github.com/MixuriM/EarMerge.git`. Build e teste da solução passaram. Drivers de áudio em 02/12/2026: Realtek High Definition Audio 6.0.9700.1 (24/06/2024), NVIDIA Virtual Audio Device (Wave Extensible) (WDM) 4.92.0.0 (07/04/2026), High Definition Audio Device (Microsoft) 10.0.26100.9818 (24/10/2026), 2 x USB Audio Device 10.0.26100.10068 (10/11/2026). |

## 0.4 Rede

Máquinas e versões: ver seção Ambiente (Windows 10.0.26300 nas duas). O PC não tem Wi-Fi: ele fica sempre em cabo.

### Procedimento (nas duas máquinas, PowerShell como administrador)

1. Ver o perfil: `Get-NetConnectionProfile`. Se `NetworkCategory` for `Public`: `Set-NetConnectionProfile -InterfaceAlias "<InterfaceAlias>" -NetworkCategory Private`.
2. Liberar a porta, só em rede Privada e só na sub-rede local: `New-NetFirewallRule -DisplayName "EarMerge NetTest UDP 50555" -Direction Inbound -Protocol UDP -LocalPort 50555 -Action Allow -Profile Private -RemoteAddress LocalSubnet`
3. Desfazer: `Remove-NetFirewallRule -DisplayName "EarMerge NetTest UDP 50555"`
4. Compilar: `dotnet build tools\NetTest\NetTest.csproj -c Release`
5. Numa máquina: `dotnet tools\NetTest\bin\Release\net10.0\NetTest.dll echo 50555`. Na outra: `dotnet tools\NetTest\bin\Release\net10.0\NetTest.dll ping <ip> 50555 30`. Depois inverter.

Código: `develop`, commit `f334d88`. A ida e volta é de UDP (`NetTest ping`), não de ICMP.

### Resultados

| Data | Origem | Destino | Meio | Enviados | Recebidos | Perda | Ida e volta (min, média, max) |
|---|---|---|---|---|---|---|---|
| 02/12/2026 | PC `192.168.0.107` | Notebook `192.168.0.162` | PC cabo, notebook cabo USB (100 Mbps) | 30 | 30 | 0,0% | 0,64 ms, 1,55 ms, 15,63 ms |
| 02/12/2026 | Notebook `192.168.0.162` | PC `192.168.0.107` | PC cabo, notebook cabo USB (100 Mbps) | 30 | 30 | 0,0% | 0,48 ms, 1,16 ms, 10,79 ms |
| 02/12/2026 | PC `192.168.0.107` | Notebook `192.168.0.110` | PC cabo, notebook Wi-Fi 5 GHz | 30 | 30 | 0,0% | 1,98 ms, 2,63 ms, 12,12 ms |
| 02/12/2026 | Notebook `192.168.0.110` | PC `192.168.0.107` | PC cabo, notebook Wi-Fi 5 GHz | 30 | 30 | 0,0% | 1,83 ms, 2,81 ms, 11,57 ms |

Wi-Fi do notebook na hora do teste: Realtek 8821CE 802.11ac, rede `Marcos_5Ghz`, banda 5 GHz, canal 149, 433,3 Mbps, sinal 100% (RSSI -42).

### Observações

- O máximo de cada rodada é o primeiro pacote (partida a frio). Do segundo em diante, os valores impressos ficam entre 0,48 e 1,82 ms em cabo e entre 1,83 e 3,52 ms em Wi-Fi.
- O meio das duas primeiras rodadas foi inferido, não anotado na hora: o IP `192.168.0.162` pertence ao adaptador `Ethernet 2` (NX USB2.0 Fast Ethernet Adapter, 100 Mbps) e o Wi-Fi estava desconectado na leitura feita depois.
- Ao conectar no Wi-Fi, o Windows classificou a rede como Pública. A regra de firewall só vale em Privada, então foi preciso trocar para Privada antes do teste.
- Limites: 30 pacotes por rodada, um pacote a cada 100 ms, com o notebook a poucos metros do roteador (sinal 100%). Não mede rede sob carga contínua nem pior caso de sinal.
- Não foi testado com o firewall sem a regra, então não se sabe se a regra foi necessária.
- Driver de áudio: não se aplica ao teste de rede. Os drivers estão na seção Ambiente.

## 0.5 Loopback e mute

Máquina: notebook (`Notebook-Marcos`). Ferramenta: `tools/LoopbackTest`, que só abre `WasapiLoopbackCapture` no dispositivo de saída padrão e conta eventos. Mudo e volume são só lidos, nunca alterados: quem muda é o Marcos, pelo Windows, antes de cada caso.

Compilar: `dotnet build tools\LoopbackTest\LoopbackTest.csproj -c Release`. Rodar: `dotnet tools\LoopbackTest\bin\Release\net10.0-windows\LoopbackTest.dll 10` (o número é a duração em segundos).

Casos: A (áudio tocando), B (nada tocando), C (dispositivo mudo), D (volume em 0), E (fone Bluetooth ou USB como saída padrão). Em cada um, o que importa é a linha "eventos com sinal" (pico maior que 0) e o estado de mudo e volume.

Observações:
- O NAudio 3.3.0 marca `WasapiLoopbackCapture` como obsoleta (a nova API é `WasapiRecorderBuilder`). A tarefa pede essa classe, então o aviso foi suprimido só neste console. Registrado como risco para as próximas etapas.
- Hipótese da documentação da Microsoft, ainda NÃO testada: em drivers do Windows 11 24H2 em diante, o loopback sem atributos é coletado antes de volume e mudo (`KSPROPERTY_AUDIOLOOPBACK`). O resultado real depende do driver e só vale o que for medido nos casos C, D e E.

### Resultados

Todos em 02/12/2026, no `Notebook-Marcos`, Windows 10.0.26300.0, 10 segundos por caso, com música do Spotify como fonte. Driver de áudio: Realtek High Definition Audio 6.0.9500.1 (29/03/2023) para os alto-falantes; Microsoft Bluetooth A2dp Source 10.0.26100.1 (30/03/2024) para o fone Bluetooth.

| Caso | Hora | Saída padrão | Formato | Estado | Eventos | Eventos com sinal | Pico máximo |
|---|---|---|---|---|---|---|---|
| A: tocando | 19:45:16 | Alto-falantes (Realtek(R) Audio) | 48000 Hz, 2 canais, 32 bits float | mudo=False, volume=50% | 841 | 841 de 841 | 0,2810 |
| B: nada tocando | 19:43:18 | Alto-falantes (Realtek(R) Audio) | 48000 Hz, 2 canais, 32 bits float | mudo=False, volume=50% | 841 | 0 de 841 | 0,0000 |
| C: dispositivo mudo | 19:46:33 | Alto-falantes (Realtek(R) Audio) | 48000 Hz, 2 canais, 32 bits float | mudo=True, volume=50% | 839 | 0 de 839 | 0,0000 |
| D: volume 0 | 19:49:47 | Alto-falantes (Realtek(R) Audio) | 48000 Hz, 2 canais, 32 bits float | mudo=False, volume=0% | 840 | 0 de 840 | 0,0000 |
| E1: Bluetooth, mudo | 19:51:20 | Fone de Marcos (i2GO Air Buds 400 (Air Buds2.0)) | 44100 Hz, 2 canais, 32 bits float | mudo=True, volume=0% | 991 | 991 de 991 | 0,5372 |
| E2: Bluetooth, sem mudo | 19:52:12 | Fone de Marcos (i2GO Air Buds 400 (Air Buds2.0)) | 44100 Hz, 2 canais, 32 bits float | mudo=False, volume=0% | 995 | 995 de 995 | 0,5414 |

Temporização (média de cada caso): alto-falantes, buffer de cerca de 4600 bytes (12,0 ms) e intervalo médio de 11,9 ms; Bluetooth, buffer de cerca de 3560 bytes (10,1 ms) e intervalo médio de 10,0 ms. Em todos os casos o maior intervalo ficou entre 62 e 64 ms.

Rodadas descartadas: 19:41:22 e 19:42:28 (música tocando em outro dispositivo, sem sinal, esperado) e 19:47:17 (mudo e volume 0 ao mesmo tempo, não isola o volume; também sem sinal).

Leitura dos resultados:
- Nos alto-falantes Realtek, o mudo do dispositivo (C) e o volume 0 (D) zeram o sinal do loopback. O loopback continua entregando eventos, só que com zeros.
- No fone Bluetooth (E1 e E2), o loopback manteve sinal com mudo ligado e com volume 0. O comportamento depende do dispositivo de saída.
- Com nada tocando (B), os eventos continuam chegando, com zeros. Não houve silêncio total sem eventos neste driver.
- O formato muda com o dispositivo: 48000 Hz nos alto-falantes e 44100 Hz no Bluetooth.

Confirmado pelo Marcos depois dos testes:
- No E1 e no E2, o fone Bluetooth não ficou audível (mudo e volume 0 funcionaram para quem ouve) e o loopback manteve sinal.
- No caso D, a fonte também era o Spotify tocando.
- Foi usado só o notebook e um único fone, o Bluetooth.

Limites e o que não foi verificado:
- Um driver de áudio de 2023 foi testado nos alto-falantes. A hipótese da Microsoft (loopback antes do volume e do mudo em drivers novos) não apareceu nesse driver, mas não foi testado com outros.
- Por que o Bluetooth mantém o sinal não foi investigado. Hipótese não testada: o volume do fone é aplicado no próprio fone, e não na mistura do Windows.
- A causa do intervalo máximo de 62 a 64 ms não foi investigada. Pode ser a partida da captura (inferência).
- Um único notebook, um único driver Realtek e um único fone.

## 0.6 Decisão sobre silenciar a saída local

**Decisão provisória (02/12/2026, Marcos). Superada pela recomendação no fim da seção "Captura por processo":** como nos alto-falantes Realtek do notebook o mudo e o volume 0 zeram o loopback, silenciar o dispositivo por código não serve como método principal. Pela regra da nota, a saída padrão do notebook passa a ser o VB-Cable, e o VB-Cable passa a ser exigido no emissor. Impacto a registrar no escopo e na Etapa 8.

A decisão fica **condicionada a dois testes ainda não feitos**:
1. Captura por processo (seção abaixo): se ela continuar com sinal com o dispositivo mudo, o VB-Cable deixa de ser necessário na saída e a decisão muda.
2. Teste da 0.7: com o VB-Cable como saída padrão, o `LoopbackTest` precisa receber sinal e o notebook precisa ficar em silêncio.

### Captura por processo (teste pedido pelo Marcos)

Ferramenta: `tools/ProcessLoopbackTest`. Usa `WasapiRecorderBuilder().WithProcessLoopback(pid, ExcludeTargetProcessTree)` do NAudio 3.3.0 com o próprio PID, para capturar o áudio de todos os outros processos. Mudo e volume do dispositivo padrão são só lidos. Compilar: `dotnet build tools\ProcessLoopbackTest\ProcessLoopbackTest.csproj -c Release`. Rodar: `dotnet tools\ProcessLoopbackTest\bin\Release\net10.0-windows10.0.19041.0\ProcessLoopbackTest.dll 10`.

Casos, nos alto-falantes Realtek e com o Spotify tocando: P1 (normal, mudo=False, volume 50%), P2 (mudo=True, volume 50%), P3 (mudo=False, volume 0%). Se possível, P4 e P5 com o fone Bluetooth (mudo e volume 0).

Requisito de Windows: a documentação da Microsoft diz Windows 10 build 20348 ou posterior; o NAudio diz build 19041. Vale a maior até medir. O Windows do notebook é 10.0.26300.

Teste de fumaça (sem fonte de áudio definida, não vale como resultado): 300 eventos em 3 s, buffer de 10 ms, 48000 Hz pedido, pico 0.

Resultados (02/12/2026, 21:50 a 21:55, `NOTEBOOK-MARCOS`, Windows 10.0.26300, driver Realtek 6.0.9500.1 nos alto-falantes, Spotify tocando, 10 s por rodada, 48000 Hz, 2 canais, 32 bits float pedido):

| Caso | Saída padrão | Estado lido | Eventos | Com sinal | Marcados como silêncio | Pico | Buffer |
|---|---|---|---|---|---|---|---|
| P1 | Alto-falantes (Realtek) | mudo=False, volume 50% | 937 | 934 | 0 | 0,4855 | 4096 bytes (10,67 ms) |
| P2 | Alto-falantes (Realtek) | mudo=True, volume 50% | 938 | 935 | 0 | 0,4889 | 4096 bytes (10,67 ms) |
| P3 | Alto-falantes (Realtek) | mudo=False, volume 0% | 936 | 930 | 0 | 0,4845 | 4096 bytes (10,67 ms) |
| P1 fone | Fone Bluetooth (i2GO Air Buds 400) | mudo=False, volume 50% | 999 | 996 | 0 | 0,4683 | 3840 bytes (10,00 ms) |
| P2 fone | Fone Bluetooth | mudo=True, volume 50% | 1000 | 997 | 0 | 0,4683 | 3840 bytes (10,00 ms) |
| P3 fone | Fone Bluetooth | mudo=False, volume 0% | 999 | 993 | 0 | 0,4679 | 3840 bytes (10,00 ms) |

Leitura:
- A captura por processo manteve sinal em todos os casos, inclusive com o dispositivo mudo e com volume 0, nos alto-falantes Realtek e no Bluetooth. Os 3 a 6 eventos sem sinal por rodada ficam no início da captura (inferência, não medido por evento).
- Com o loopback do sistema (0.5), os mesmos alto-falantes davam zero com mudo e com volume 0. A captura por processo escapa disso.
- O pico fica perto de 0,48 com volume 0%, 50% e mudo. Isso indica que a captura por processo vem antes do volume e do mudo do dispositivo (inferência a partir do pico: as rodadas de P1 a P3 usaram a mesma música nos alto-falantes e outra música no fone).
- O estado de mudo e volume foi mudado pelo Marcos no Windows. O estado lido pelo console confere com o caso. O mudo por código no app não foi testado.

Limites e o que não foi verificado:
- Confirmado pelo Marcos: nos alto-falantes, o som não ficou audível em P2 e P3 (resultado esperado), e a captura por processo manteve sinal.
- Um notebook, um driver Realtek, um fone. Outros drivers de áudio não foram testados.
- Windows: o notebook roda 10.0.26300. A Microsoft documenta a captura por processo a partir do build 20348 e o NAudio a partir do 19041. Versões mais antigas não foram testadas, e o Marcos não tem como testá-las.
- O que acontece com o mudo do dispositivo se o app fechar de forma anormal não foi testado. O app terá de devolver o estado original.
- Só o Spotify foi usado como fonte. Outros aplicativos (chamada, navegador) não foram medidos.

**Decisão aprovada pelo Marcos em 02/12/2026:** silenciar a saída local por mudo do dispositivo, capturando por processo (`WithProcessLoopback`, excluindo o próprio processo). O VB-Cable deixa de ser exigido na saída do emissor. Isso substitui a decisão provisória acima, cuja primeira condição foi atendida. A segunda condição (teste da 0.7 com o VB-Cable como saída padrão) deixa de ser necessária para a saída. O VB-Cable continua necessário só para o microfone de retorno da Etapa 4.

## 0.7 VB-Cable

Escopo depois da decisão da 0.6: o VB-Cable só serve ao microfone de retorno (Etapa 4), não à saída do notebook.

Ferramenta: `tools/CableTest`. Lista os dispositivos de reprodução e de gravação com o nome exato do Windows, toca um tom de 440 Hz no "CABLE Input" (ganho 0,25) e mede o sinal no "CABLE Output" por 5 s. Não muda dispositivo padrão nem volume. Sem o VB-Cable, termina com exit 1 e a mensagem "VB-Cable não encontrado" (verificado no notebook em 02/12/2026, que só tinha Alto-falantes e Grupo de microfones Realtek).

Instalação pelo site oficial `https://vb-audio.com/Cable/`, feita pelo Marcos: extrair todos os arquivos do zip, executar o setup como administrador e reiniciar. Compilar: `dotnet build tools\CableTest\CableTest.csproj -c Release`. Rodar: `dotnet tools\CableTest\bin\Release\net10.0-windows10.0.19041.0\CableTest.dll 5`. Passou se o exit for 0 e houver eventos com sinal.

Resultados (02/12/2026, 22:13, `NOTEBOOK-MARCOS`, Windows 10.0.26300, VB-CABLE instalado pelo Marcos com reinício, ramo `feature/etapa-0-cabletest`):

Dispositivos como o Windows os lista:
- Reprodução: `Alto-falantes (Realtek(R) Audio)`, `CABLE In 16ch (VB-Audio Virtual Cable)`, `CABLE Input (VB-Audio Virtual Cable)`.
- Gravação: `CABLE Output (VB-Audio Virtual Cable)`, `Grupo de microfones (Realtek(R) Audio)`.

Tom de 440 Hz, ganho 0,25, 5 s: 998 eventos de dados no "CABLE Output", 492 com sinal, pico máximo 0,2500 (igual ao ganho). O sinal passou do "CABLE Input" para o "CABLE Output".

Limites e o que não foi verificado:
- Só 492 de 998 eventos tiveram sinal. A causa não foi investigada (hipótese não testada: o início da reprodução atrasa em relação ao início da gravação, ou o cabo entrega pacotes vazios entre blocos de áudio).
- O código de saída do processo não aparece no print. O critério "sinal presente" foi atendido.
- A latência do cabo não foi medida.
- O uso do "CABLE Output" como microfone em uma chamada real foi testado em 03/12/2026 (subseção abaixo).
- O pacote instalado criou também o dispositivo `CABLE In 16ch`. Não foi investigado se faz parte do mesmo instalador ou de outro pacote.
- Um notebook, uma versão do driver do VB-Cable (versão não anotada).

Fatos da página do fabricante, lidos em 02/12/2026: tudo que entra no "CABLE input" (dispositivo de reprodução) sai no "CABLE output" (dispositivo de gravação). O VB-CABLE básico é donationware. Os pacotes VB-CABLE A+B e C+D trazem mais dois cabos independentes cada, também donationware, para até 4 cabos. A página não traz o nome exato dos dispositivos no Windows, os valores em dinheiro nem os termos de redistribuição (ela remete à página "About Licensing / Distribution"). Conferir essa página antes da Etapa 8.

### Chamada real (teste 1, 03/12/2026)

Data e máquina: 03/12/2026, 14:12 a 14:15, `NOTEBOOK-MARCOS`, Windows 10.0.26300.0, driver Realtek 6.0.9500.1 nos alto-falantes. Google Meet no Chrome, com dois participantes: o notebook e o PC (`PC-Marcos`). Registrado a partir do documento e dos prints enviados pelo Marcos.

Configuração no Meet do notebook: microfone `CABLE Output (VB-Audio Virtual Cable)` e alto-falante `Alto-falantes (Realtek(R) Audio)`. No seletor de microfone, o `Grupo de microfones (Realtek(R) Audio)` continuou marcado como "Padrão do sistema". Em um PowerShell como administrador, `CableTest.dll 30` (tom de 440 Hz, ganho 0,25, 30 s).

Saída do `CableTest` (14:14:54): 4969 eventos de dados no `CABLE Output` em 30 s, 2990 com sinal, pico máximo 0,2500. Os mesmos cinco dispositivos da instalação (três de reprodução, dois de gravação, incluindo `CABLE In 16ch`) apareceram na listagem.

Observações do Marcos durante os 30 segundos:
- No PC, o tom foi ouvido certinho. Só no final, quando o comando termina, houve um chiado curto com corte. O Marcos acredita que é esperado. A causa não foi investigada.
- No notebook, o tom não saiu nos alto-falantes.
- O indicador de nível do microfone no Meet se mexeu nos dois lados (notebook e PC). Não se mexeu no teste de microfone que fica dentro do menu de três pontinhos do microfone no Meet. O Marcos acha que é normal. Não investigado.

Resultado para o critério "VB-Cable validado como microfone em uma chamada de teste": o outro lado ouviu o tom e o notebook não o tocou. A saída padrão do Windows foi conferida pelo Marcos às 15:12 de 03/12/2026, depois da chamada, na janela Som do Windows (prints enviados). Reprodução: `Alto-falantes (Realtek(R) Audio)` marcado como Dispositivo Padrão, com `CABLE Input` e `CABLE In 16ch` como "Pronta". Gravação: `Grupo de microfones (Realtek(R) Audio)` como Dispositivo Padrão, com `CABLE Output` como "Pronta". O Marcos relata que a troca só valeu dentro da chamada (Meet) e que o padrão do Windows não mudou. Os três pontos do critério foram atendidos.

Limites: um notebook, um PC, uma chamada, um serviço de chamada (Meet). Latência não medida. Os 2990 de 4969 eventos com sinal (60 por cento) e os 492 de 998 da rodada de 02/12 (49 por cento) seguem sem causa investigada.

## Testes opcionais (03/12/2026)

Registrados a partir do documento e dos prints enviados pelo Marcos. Os resultados abaixo valem só para as máquinas, os drivers e as fontes citados.

### Teste 3: loopback e captura por processo no PC

Máquina: `PC-MARCOS`, Windows 10.0.26300.0, 14:29 a 14:47. Driver dos alto-falantes: Realtek High Definition Audio 6.0.9700.1 (24/06/2024), anotado em 02/12/2026. O fone `Headset (L80PRO)` não teve o driver anotado (não verificado). Fonte: Spotify tocando, 10 s por rodada, 48000 Hz, 2 canais, 32 bits float. O mudo e o volume foram mudados pelo Marcos no Windows e conferem com a linha "estado" de cada print. As letras A, B e C abaixo são do documento do Marcos e não são as da seção 0.5 (A: normal, B: mudo, C: volume 0).

Loopback do sistema (`LoopbackTest`):

| Saída padrão | Caso | Hora | Estado | Eventos | Com sinal | Pico | Buffer médio | Intervalo médio / máximo |
|---|---|---|---|---|---|---|---|---|
| Headset (L80PRO) | A | 14:29:31 | mudo=False, volume 50% | 860 | 860 | 0,3418 | 4510 bytes (11,74 ms) | 11,67 / 64,07 ms |
| Headset (L80PRO) | B | 14:34:30 | mudo=True, volume 50% | 863 | 863 | 0,3921 | 4490 bytes (11,69 ms) | 11,64 / 64,07 ms |
| Headset (L80PRO) | C | 14:35:38 | mudo=False, volume 0% | 859 | 859 | 0,3757 | 4511 bytes (11,75 ms) | 11,68 / 64,08 ms |
| Alto-falantes (Realtek(R) Audio) | A | 14:41:39 | mudo=False, volume 50% | 868 | 868 | 0,4757 | 4464 bytes (11,62 ms) | 11,57 / 64,16 ms |
| Alto-falantes (Realtek(R) Audio) | B | 14:42:59 | mudo=True, volume 50% | 869 | 869 | 0,4720 | 4454 bytes (11,60 ms) | 11,55 / 64,16 ms |
| Alto-falantes (Realtek(R) Audio) | C | 14:44:10 | mudo=False, volume 0% | 867 | 867 | 0,5218 | 4469 bytes (11,64 ms) | 11,59 / 64,09 ms |

Captura por processo (`ProcessLoopbackTest`, excluindo o próprio PID):

| Saída padrão | Caso | Hora | Estado | Eventos | Com sinal | Marcados como silêncio | Pico | Buffer |
|---|---|---|---|---|---|---|---|---|
| Headset (L80PRO) | P1 | 14:36:47 | mudo=False, volume 50% | 1000 | 997 | 0 | 0,3567 | 3840 bytes (10,00 ms) |
| Headset (L80PRO) | P2 | 14:39:08 | mudo=True, volume 50% | 1000 | 997 | 0 | 0,3547 | 3840 bytes (10,00 ms) |
| Headset (L80PRO) | P3 | 14:39:51 | mudo=False, volume 0% | 999 | 993 | 0 | 0,3599 | 3840 bytes (10,00 ms) |
| Alto-falantes (Realtek(R) Audio) | P1 | 14:45:28 | mudo=False, volume 50% | 1000 | 997 | 0 | 0,5175 | 3840 bytes (10,00 ms) |
| Alto-falantes (Realtek(R) Audio) | P2 | 14:46:28 | mudo=True, volume 50% | 999 | 996 | 0 | 0,5219 | 3840 bytes (10,00 ms) |
| Alto-falantes (Realtek(R) Audio) | P3 | 14:47:19 | mudo=False, volume 0% | 999 | 993 | 0 | 0,6148 | 3840 bytes (10,00 ms) |

Leitura:
- No PC, o loopback do sistema **manteve sinal** com o dispositivo mudo e com volume 0, tanto no Realtek quanto no fone `Headset (L80PRO)`. No notebook (0.5) o mesmo teste zerou o sinal nos alto-falantes Realtek. O comportamento muda de máquina para máquina. É compatível com a hipótese da Microsoft sobre drivers mais novos (seção 0.5), mas a causa não foi isolada: os dois Realtek diferem na versão (6.0.9500.1 no notebook, 6.0.9700.1 no PC) e também na máquina.
- A captura por processo manteve sinal em todos os casos, com 0 eventos marcados como silêncio e 3 a 6 eventos sem sinal por rodada, como no notebook (que esses eventos fiquem no início da captura é inferência, não medido por evento).
- O maior intervalo entre eventos do loopback ficou em 64,07 a 64,16 ms, igual à faixa de 62 a 64 ms do notebook. Causa continua não investigada.
- A decisão da 0.6 não muda: a captura por processo funcionou nas duas máquinas e nos dois drivers, e o loopback do sistema não é confiável com o dispositivo mudo (zera no notebook).

Confirmado pelo Marcos depois dos testes: nas rodadas do PC com mudo e com volume 0, o som não ficou audível (resultado esperado), e a captura manteve sinal.

Não verificado: o driver do `Headset (L80PRO)` (o Marcos não informou); o PC com outras fontes além do Spotify.

### Teste 4: captura por processo com outro aplicativo

Máquina: `NOTEBOOK-MARCOS`, Windows 10.0.26300.0, 14:56 e 14:57, driver Realtek 6.0.9500.1, saída padrão `Alto-falantes (Realtek(R) Audio)`. Fonte: vídeo do YouTube no Chrome (aba "BRANDÃO85 - D&G"), 10 s por rodada, 48000 Hz, 2 canais, 32 bits float pedido.

| Caso | Hora | PID excluído | Estado | Eventos | Com sinal | Marcados como silêncio | Pico | Buffer |
|---|---|---|---|---|---|---|---|---|
| P1 | 14:56:56 | 13700 | mudo=False, volume 50% | 938 | 935 | 0 | 0,6414 | 4096 bytes (10,67 ms) |
| P2 | 14:57:25 | 10152 | mudo=True, volume 50% | 937 | 934 | 0 | 0,5248 | 4096 bytes (10,67 ms) |

Leitura: com o Chrome tocando, a captura por processo manteve sinal com o dispositivo normal e com o dispositivo mudo, como com o Spotify. O caso de volume 0 (P3) não foi feito neste teste.

Limites: o `ProcessLoopbackTest` captura tudo, menos o próprio processo, então este teste não isola o Chrome como única fonte. O Spotify aparece na barra de tarefas dos prints e não foi verificado se estava parado. Só o navegador foi medido além do Spotify. Teste de chamada (Meet) com captura por processo não foi feito.

## Decisão aberta: microfone com o VB-Cable na saída

O mesmo cabo não pode servir às duas funções ao mesmo tempo:
- **Saída:** se a saída padrão do notebook for o "CABLE Input" (decisão provisória da 0.6), todo som do notebook, incluindo a voz de quem está na chamada, aparece no "CABLE output".
- **Microfone:** se o aplicativo de chamada usar o "CABLE output" como microfone, quem está na chamada ouviria a música e a própria voz de volta.

Caminhos, em ordem de preferência, a decidir pelos testes:
1. **Captura por processo funciona com o dispositivo mudo (confirmado nos casos P1 a P3).** O VB-Cable sai da saída. O app muta o dispositivo e captura por processo, excluindo o próprio processo. O VB-Cable fica só para o microfone, sem conflito, e a Etapa 4 segue como está. Depende de a captura por processo manter sinal com o dispositivo mudo e com volume 0 (casos P2 e P3).
2. **Captura por processo não funciona.** A saída padrão vai para um cabo e o microfone usa outro. Isso exige dois cabos virtuais (o pacote A+B, donationware) e documentar isso na Etapa 8.
3. **Dois cabos inaceitáveis.** O microfone de retorno sai do MVP da versão 1.0, que já o trata como opcional.

Estado (atualizado em 02/12/2026 com os casos P1 a P3): o caminho 1 está viável. A captura por processo manteve sinal com o dispositivo mudo e com volume 0 (seção da 0.6), então o VB-Cable fica só para o microfone e o conflito deixa de existir no desenho. O que continua não verificado: o teste do VB-Cable na 0.7 (tom no "CABLE Input", leitura no "CABLE output") e o uso do "CABLE output" como microfone em uma chamada real, que é da Etapa 4. Os caminhos 2 e 3 só voltam se a 0.7 ou a Etapa 4 mostrarem problema. Decisão aprovada pelo Marcos em 02/12/2026.

Atualização de 03/12/2026: a chamada real da 0.7 foi feita (subseção "Chamada real"). O outro lado ouviu o tom e o notebook não o tocou. A saída padrão do Windows depois do teste foi conferida e não mudou. O caminho 1 segue de pé. O mic de retorno completo (aplicativo, perfil de saída e laço de retorno) continua sendo da Etapa 4.
