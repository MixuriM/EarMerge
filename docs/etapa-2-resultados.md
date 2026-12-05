# Etapa 2, parte 1: resultados

Áudio do notebook (emissor) chegando por UDP e tocando no PC (receptor). Ferramentas: `tools/SenderTest` (captura por processo, blocos de 5 ms, detector de silêncio, `PacketBuilder`, `UdpAudioSender`) e `tools/ReceiverTest` (`UdpAudioReceiver`, `PcmPlayer` com `WasapiPlayerBuilder` em modo compartilhado, event sync, latência pedida de 30 ms, fila `BufferedWaveProvider` de 100 ms sem pré-enchimento). Mudo do notebook feito pelo app e prova do marco M1 ficam para a parte 2.

Fonte dos dados: prints e saída de terminal enviados pelo Marcos em `Prints parte 1 etapa 2.docx` (fora do repositório). Nada aqui foi medido por mim: tudo vem desse material. O relato de audição veio depois, em uma frase só (04/12/2026, 23:29): "Ouvi música sem cortes no cabo; no Wi-Fi cortou bastante". Ele vale para o cabo e para o Wi-Fi em geral, não caso a caso. Depois (23:33) o Marcos disse que os alto-falantes do notebook ficaram em silêncio. Esse silêncio veio do volume do Windows em 0, ajustado por ele conforme o roteiro: o app não mexe em mudo nem em volume nesta parte, então o resultado não prova nada sobre o mudo do app (parte 2). O volume foi restaurado depois dos testes (23:38, relato do Marcos: som normal).

## Ambiente

| Item | Valor |
|---|---|
| Data dos testes | 04/12/2026, de 20:23 a 23:16 (relógio do PC) |
| Receptor | `PC-MARCOS`, Windows 10.0.26300.0, cabo, 192.168.0.107, saída padrão `Headset (L80PRO)`, mix 48000 Hz, 2 canais, 32 bits IeeeFloat |
| Emissor | `NOTEBOOK-MARCOS`, Windows 10.0.26300.0, 192.168.0.162 (cabo) e 192.168.0.110 (Wi-Fi) |
| Driver de áudio do PC | Realtek 6.0.9700.1 (registrado nos testes de 03/12/2026, não reconferido hoje). Driver do `Headset (L80PRO)`: não verificado |
| Driver de áudio do notebook | Realtek 6.0.9500.1 (registrado na Etapa 1, não reconferido hoje). A captura por processo não depende do dispositivo de saída |
| Wi-Fi do notebook | `netsh wlan show interfaces` às 21:03: Realtek 8821CE 802.11ac, 5 GHz, canal 149, 433,3 Mbps de recepção e transmissão, sinal 100%, RSSI -48, rede `Marcos_5Ghz` |
| Rede | `Get-NetConnectionProfile` no PC: `Marcos_5Ghz`, categoria Private. Regra de firewall `EarMerge NetTest UDP 50555` já existia (Enabled True, Inbound, Private), nenhuma regra foi criada nesta etapa |
| Código | `develop` em `de0290f` (PR #26), build Release com 0 avisos e 0 erros, 111 testes verdes |
| Saídas listadas no PC | `Headset (L80PRO)` (padrão, 48000 Hz), `Alto-falantes (Realtek(R) Audio)` (48000 Hz), `LG TV (High Definition Audio Device)` (44100 Hz) |
| Origem da música | Spotify no notebook |

O relógio do notebook estava cerca de 27 s fora do relógio do PC (comparando o início do emissor com a primeira origem vista no receptor no T3), então horários dos dois lados não se comparam diretamente.

## Resultados por caso

Lado do receptor, valores do resumo final. "Perdidos" é a contagem pela sequência. "Esvaziamentos" são vezes em que a fila secou com o emissor ativo e voltou em até 500 ms. "Estouros" são pacotes de 5 ms que não couberam inteiros na fila de 100 ms e foram descartados.

| Caso | Meio | Duração (receptor) | Recebidos | Perdidos | Fora de ordem | Esvaziamentos | Estouros | Fila (mín a máx) |
|---|---|---|---|---|---|---|---|---|
| T1 | Cabo | 135,30 s | 23995 | 0 | 0 | 0 | 0 | 5 a 25 ms no início, 20 a 40 ms aos 2 min |
| T1 | Wi-Fi 5 GHz | 133,96 s | 23978 | 0 | 0 | 79 | 5090 | 0 a 100 ms |
| T2 | Wi-Fi 5 GHz, 10 min | 609,20 s | 119797 | 0 | 0 | 497 | 31859 | 0 a 25 ms nos primeiros 17 s, depois 0 a 100 ms |
| T3 | Cabo, 10 min | 607,27 s | 119790 | 203 (0,169%) | 0 | 2 | 0 | 0 a 20 ms no início, 40 a 60 ms no fim |
| T3 repetido (após a correção da D2) | Cabo, 10 min | 604,90 s | 119993 | 0 | 0 | 0 | 0 | 0 a 20 ms no início, 80 a 100 ms no fim |
| T4 | Cabo | 125,31 s | 21766 | 0 | 0 | 2 | 0 | 0 a 25 ms, 15 a 35 ms no fim |
| T5 | Cabo, 3 sessões | 55,76 s | 8007 (2282 + 2647 + 3078) | 0 | 0 | 0 | 0 | não resumido |
| T6 | Cabo | 60,83 s | 11953 | 0 | 0 | 0 | 0 | 0 a 20 ms |

Em todos os casos: 0 duplicados, 0 inválidos, 0 erros de recepção.

Lado do emissor:

| Caso | Blocos capturados | Enviados | Não enviados por ociosidade | Erros de envio | CPU do processo |
|---|---|---|---|---|---|
| T1 cabo (120 s) | 23995 | 23995 | 0 | 0 | 1,68% |
| T1 Wi-Fi (120 s) | 23978 | 23978 | 0 | 0 | 1,80% |
| T2 (600 s) | 119797 | 119797 | 0 | 0 | 1,76% |
| T3 (600 s) | 119993 | 119790 | 0 | 203 | 1,61% |
| T3 repetido (600 s) | 119993 | 119993 | 0 | 0 | 1,50% |
| T4 (120 s) | 23995 | 21766 | 2229 | 0 | 1,68% |
| T5 (três execuções de 11,43 s, 13,27 s e 15,42 s) | 2282, 2647, 3078 | iguais aos capturados | 0 | 0 | 2,60%, 2,36%, 1,42% |
| T6 (90 s) | 17994 | 17994 | 0 | 0 | 2,93% |

A latência efetiva informada pelo `WasapiPlayer` foi de 30 ms em todas as execuções (igual ao pedido).

### T1, música por 2 minutos

Com cabo: 23995 pacotes enviados e 23995 recebidos, sem perda, sem esvaziamento e sem estouro. Com Wi-Fi: também sem perda pela sequência, mas a fila oscilou entre 0 e 100 ms, com 79 esvaziamentos e 5090 estouros em 134 s. Mesmo padrão do T2 (abaixo). Ouvido (relato geral do Wi-Fi): cortou bastante.

### T2, música por 10 minutos em Wi-Fi 5 GHz

Nenhum pacote perdido nem fora de ordem pela sequência, mas a entrega ficou em rajadas. Os primeiros 17 s foram limpos (fila 0 a 25 ms, 1 esvaziamento). A partir de cerca de 18 s o receptor passou a ver segundos com 100 a 300 pacotes, fila indo de 0 a 100 ms, esvaziamentos e estouros em sequência. Ao fim: 497 esvaziamentos e 31859 estouros. Os 31859 estouros equivalem a cerca de 26,6% dos pacotes recebidos (31859 de 119797) que não couberam na fila, ou seja, áudio descartado no receptor mesmo sem perda na rede. Nos trechos entre rajadas a fila ficou parada em 75 a 100 ms. O T1 em Wi-Fi mostrou o mesmo comportamento, também começando por volta de 17 a 18 s. A causa (economia de energia do adaptador, varredura do Windows, agregação de quadros) não foi investigada. Ouvido (relato geral do Wi-Fi): cortou bastante, coerente com os esvaziamentos e estouros contados, apesar de 0 perdidos pela sequência.

### T3, música por 10 minutos em cabo

203 pacotes perdidos (0,169%, acima da meta de 0,1% do Plano para cabo), todos em um único intervalo. O emissor registrou 203 erros de envio em dois segundos seguidos (105 no primeiro e 98 no segundo, com cerca de metade dos blocos enviados em cada um), nenhum outro erro na sessão. Logo a perda nasceu no envio e não na rede, e o receptor mostrou o salto na sequência (149 pacotes e depois 49 em dois segundos). O código do erro do soquete não é registrado pelo `SenderTest`, então a causa não é conhecida. Houve ainda 1 esvaziamento aos 56 s sem perda associada, cuja causa também não é conhecida. Ouvido (relato geral do cabo): sem cortes. Os 203 pacotes perdidos somam cerca de 1 s de áudio faltando e o relato não os menciona: não sei se passaram sem ser notados ou se o relato não os cobre.

### T3 repetido (cabo, 10 min, depois da correção da D2)

Repetido em 04/12/2026, 23:55 (emissor 23:55:34, receptor 23:55:56), mesmas duas máquinas, mesmo cabo, código da `develop` em `8495df4`. Emissor: 119993 blocos capturados, 119993 enviados, 0 erros de envio, CPU 1,50%. Receptor: 119993 recebidos, 0 perdidos, 0 fora de ordem, 0 duplicados, 0 inválidos, 0 esvaziamentos, 0 estouros, 604,90 s.

Os 203 erros de envio do primeiro T3 não voltaram. Isso não mostra a causa nem prova que a correção da D2 funciona na prática: como nenhum envio falhou, o `UndoSequence()` nunca foi exercido neste teste (ele só tem teste automático). A causa do primeiro episódio continua desconhecida e pode ser intermitente; o código do soquete não foi capturado porque o erro não ocorreu. Esvaziamento isolado aos 56 s do primeiro T3 também não apareceu. Ouvido neste teste (relato do Marcos, 00:11 de 05/12/2026): zero cortes nos 10 min.

### T4, pausar a música e voltar (cabo)

Com a música pausada o emissor mostrou `ocioso` e 0 enviados por segundo (2229 blocos não enviados, cerca de 11,1 s). O receptor ficou 10 s sem pacotes (fila 0 a 0 ms) e, ao retomar, 0 perdidos: o detector de silêncio e a sequência retomaram sem perda falsa. Ao retomar apareceram 2 esvaziamentos, coerentes com a fila vazia e sem pré-enchimento (D7). Ouvido (relato geral do cabo): sem cortes.

### T5, reiniciar o emissor (cabo)

Duas reinicializações do emissor com o receptor aberto. O receptor imprimiu `emissor reiniciado ou trocado` nas duas, com a nova origem (porta diferente a cada execução) e a contagem da sessão anterior (recebidos 2282 e depois 2647, perdidos 0). Os contadores recomeçaram, o resumo final somou as três sessões (8007) e a perda ficou em 0. Passou.

### T6, receptor desligado e depois ligado (cabo)

Com o emissor rodando por 90 s, o receptor foi aberto cerca de 29 s depois (estimado: 90 s do emissor menos os 60,83 s do receptor). O emissor mostrou 0 erros de envio nos 90 s inteiros, inclusive enquanto não havia receptor: o envio não devolveu erro para a porta sem ninguém escutando. O receptor, ao ligar, tomou o primeiro pacote como base e mostrou 0 perdidos, sem perda falsa.

## O que os números indicam

- Deriva de relógio (cabo): a fila sobe cerca de 8 ms por minuto. No T3 repetido, sem nenhuma lacuna de envio, o mínimo da fila foi de 0 aos 30 s a 80 ms aos 600 s e o máximo foi de 20 ms (aos 5 s) a 100 ms (aos 579 s), ou seja, bateu no limite da fila de 100 ms em cerca de 9,7 min, sem estouro registrado até o fim. O primeiro T3 mostrou a mesma subida (10 a 30 ms aos 60 s, 45 a 65 ms aos 300 s) e a lacuna de envio derrubou a fila para 5 a 25 ms. No T1 em cabo passou de 5 a 25 ms para 20 a 40 ms em 2 min. O relógio de captura do notebook é um pouco mais rápido que o de saída do PC e a D7 não corrige isso. Numa sessão mais longa que cerca de 10 min a fila estoura (medido que chegou ao limite; o estouro depois disso é conta, não medição). Uma estimativa anterior deste documento, de 17 min, estava errada e foi corrigida aqui.
- Wi-Fi: "perdidos 0" esconde o problema. As rajadas fazem a fila secar e depois estourar, e `Estouros` e `Esvaziamentos` são os contadores que mostram o dano. A rede entregou todos os pacotes, mas fora de ritmo.
- CPU do emissor ficou entre 1,42% e 2,93%, dentro da meta de até 3% do Plano (T6, o pior caso, ficou a 0,07 ponto da meta).
- Com o receptor ausente o envio não devolveu erro (T6: 0 erros em 90 s). Alocação por pacote no emissor não foi medida nesta etapa.

## Divergências e achados

- D2 (sequência avança só em pacote enviado): no `SenderTest` o `PacketBuilder.Build` avança a sequência antes do `Send`, então um envio que falha consome um número de sequência e vira "perdido" no receptor (foi o que aconteceu no T3: 203 erros de envio e 203 perdidos). Isso diferia da D2. Corrigido depois (ramo `fix/sequencia-so-em-envio-ok`): o `SenderTest` chama `PacketBuilder.UndoSequence()` quando o `Send` falha, então a sequência avança só em pacote enviado e o `UdpAudioSender` guarda o último código de erro do soquete (`LastError`). Os resultados das tabelas, exceto o T3 repetido, são de antes da correção. O T3 foi repetido e não teve erro de envio, então a causa dos 203 erros segue desconhecida e a correção só tem teste automático.
- O cofre (nota da Etapa 2 e Arquitetura) fala em `WasapiOut`. O código usa `WasapiPlayerBuilder`, conforme a D6, porque `WasapiOut` está obsoleto no NAudio 3.3.0.
- O Plano (3.7) lista o cabeçalho de 20 bytes na mesma ordem da D1 e chama o timestamp de "em amostras"; o código usa quadros por canal e little-endian, que o cofre não define.
- `--segundos N` nos dois consoles não estava na especificação; foi adicionado para parar sozinho nos testes.
- Segurança: o receptor escuta em qualquer interface e troca de origem com qualquer pacote válido (D8), sem pareamento nem autenticação. Um pacote forjado na rede local pode assumir a origem. A regra de firewall limita a rede privada e a sub-rede local. Fica como risco conhecido até o pareamento do Plano (pós 1.0).

## Limites e não verificado

- Relato de audição só em geral (cabo sem cortes, Wi-Fi com muitos cortes), sem horário nem caso. Silêncio do notebook veio do volume em 0 feito à mão, não do app. Volume restaurado ao fim (relato). Os números acima não provam que se ouviu corte nem que não se ouviu.
- Não verificado: T3 em outra mídia, outro roteador ou outro adaptador Wi-Fi; dispositivo de saída a 44100 Hz (o `LG TV` do PC; o `WasapiPlayer` não reamostra); `Headset (L80PRO)` com outro driver; qualquer teste de 30 minutos; mudo e restauração do notebook (parte 2).
- Um PC, um notebook, uma rede, um driver de cada. Só o Windows 10.0.26300.0.
- `PcmPlayer` não tem teste automático por depender de hardware. O resultado dele aqui vem só dos contadores do `ReceiverTest`.
- Os contadores `Esvaziamentos` e `Estouros` medem a fila do `ReceiverTest`, não o áudio ouvido.
