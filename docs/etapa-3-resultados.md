# Etapa 3, parte 1: jitter buffer, deriva, estados do emissor e FakeSender

Data: 07/12/2026. Máquina: `NOTEBOOK-MARCOS`. Windows 10.0.26300. Driver de áudio: não se aplica, **sem dispositivo de áudio aberto** (nada desta parte toca em áudio real). Tudo abaixo vem de comandos rodados nesta máquina em 07/12/2026.

## O que foi entregue

| Item do plano | Situação | Arquivos |
|---|---|---|
| 3.2 Jitter buffer por emissor | feito | `src/EarMerge.Core/JitterBuffer.cs` |
| 3.3 Drift de clock | feito | `JitterBuffer.cs` (parte de deriva) |
| 3.6 Emissor ocioso (estados) | feito | `SenderState.cs` |
| 3.8 Estatísticas (parte pura) | feito: contadores, nível, perda em janela de 10 s, latência estimada | `LossWindow.cs`, `SenderSnapshot.cs` |
| 3.9 Simulador de emissor | feito, só tom (leitura de WAV cortada, o tom basta para os testes) | `tools/FakeSender/` |
| 3.1, 3.4, 3.5, 3.7 | fora desta parte (partes 2 e 3) | |

Também: `PacketReceiveStats.Accept(in PacketHeader)`, overload que aceita o cabeçalho já lido (diff de 6 linhas), usado pelo jitter buffer.

## Desenho (D4)

Anel endereçado pelo timestamp, protegido por um `lock` curto. Cada pacote é gravado na posição do seu timestamp e o leitor avança no ritmo da saída; posição não gravada vira silêncio. Assim perda e silêncio intencional saem com o tamanho exato sem contabilidade extra, e a reordenação é só gravar na posição certa. Cada seção do `lock` copia no máximo 1400 bytes (microssegundos); um desenho sem `lock` precisaria de versão por posição para não rasgar quadros. A latência do `lock` sob a thread real do WASAPI só aparece com a integração (parte 2): **não verificado**.

## Constantes

| Constante | Valor | Motivo |
|---|---|---|
| alvo de atraso | 30 ms inicial, 5 a 200 ms no construtor | plano 20 a 40 ms; o Wi-Fi da Etapa 2 entregou rajadas maiores que 100 ms (valor para Wi-Fi decidido na parte 3) |
| anel | 32768 quadros (682 ms) | mínimo de 500 ms, potência de 2 |
| fade | 72 quadros (1,5 ms) | faixa pedida de 1 a 2 ms |
| deriva: média | 1 s | jitter de rede não pode parecer deriva |
| deriva: histerese | começa a 6 ms, para a 3 ms | mais que um pacote; faixa evita vai e vem |
| deriva: intervalo | no máximo 1 correção a cada 10 ms | teto de cerca de 2000 ppm, sem zumbido |
| Idle / Disconnected | 2 s / 10 s | valores iniciais, **a calibrar em teste real na parte 3** |
| salto que ressincroniza | sequência acima de 2000 pacotes, timestamp mais de 1 s para trás ou 5 s à frente | emissor reiniciado ou pacote forjado |

A deriva é medida contra o ponto de operação da primeira leitura depois do pré-enchimento, não contra o alvo: o nível no meio de uma leitura fica meia leitura abaixo do alvo, e isso depende do tamanho da leitura da saída (achado da revisão, com teste para leituras de 240, 960 e 1441 quadros).

`// shortcut:` da deriva: repetir o último quadro de saída ou descartar um quadro é audível se a taxa passar de poucas correções por segundo (acima de cerca de 2000 ppm); evolução: reamostragem adaptativa, pós-1.0.

## Snapshot (3.8)

`JitterBuffer.GetSnapshot(agora, latênciaDaSaída, rtt)` devolve uma **cópia consistente**, tirada dentro do mesmo `lock` do produtor e do consumidor: recebidos, perdidos e fora de ordem são do mesmo instante. Custa uma espera de microssegundos para quem estiver no meio de um `Push` ou `Read`; campos voláteis lidos um a um dariam contadores de instantes diferentes.

Latência estimada = atraso do buffer + latência configurada da saída + metade do RTT. É estimativa: soma valores configurados e medidos em momentos diferentes e supõe rede simétrica. Com RTT `null` (canal de controle só na parte 3) a parcela da rede fica de fora e a latência de ponta a ponta é subestimada.

## Testes e avisos

Comando: `dotnet build EarMerge.sln -c Release` e `dotnet test EarMerge.sln -c Release`.

| | Antes (develop em `ec5d83c`) | Depois |
|---|---|---|
| Testes | 146 | 212 |
| Avisos / erros | 0 / 0 | 0 / 0 |

Novos testes: 66, em `JitterBufferTests`, `JitterBufferDriftTests`, `SenderStateMachineTests`, `LossWindowTests` e `SenderSnapshotTests` (esta com `JitterBufferStateTests`). Deriva com tempo virtual, 30 minutos simulados, valores medidos nesta máquina:

| ppm | descartes | repetições | esperado | nível antes da leitura (quadros) |
|---|---|---|---|---|
| +133 | 11367 | 0 | 11491 (6,38 por s) | 1590 a 1920 |
| +300 | 25767 | 0 | 25920 (14,4 por s) | 1593 a 1833 |
| -133 | 0 | 11367 | 11491 | 1047 a 1290 |
| 0 com jitter de 3 ms | 0 | 0 | 0 | 1680 a 1920 |

Nenhum esvaziamento nem transbordamento depois dos primeiros 60 s simulados. Isto é simulação com relógio virtual: o cabo real subiu cerca de 8 ms por minuto na Etapa 2, e aqui o teste prova que a lógica segura esse nível, não que o hardware se comporta assim.

## Mutações (prova de que os testes não são vacuosos)

Cada mutação foi aplicada uma por vez e revertida com `git restore`; nenhuma ficou no working tree.

| Mutação | Testes que falharam | Primeiro teste que falhou |
|---|---|---|
| a: inverter "chegou tarde" | 25 | `Deriva_de_30_minutos_...` |
| b: sem silêncio na perda | 2 | `Perda_por_salto_de_sequencia_vira_silencio_...` |
| c: trocar repetir por descartar no drift | 4 | `Deriva_de_30_minutos_...` |
| d: tirar a histerese | 1 | `Excesso_pontual_e_drenado_ate_a_faixa_de_parada_e_depois_para` |
| e: `>=` por `>` no limiar de Idle | 5 | `Sem_pacotes_vira_Idle_aos_2_s_e_...` |
| f: tirar o fade | 4 | `Antes_do_alvo_devolve_silencio_...` |

A mutação d escapou depois da correção de referência da deriva; o teste da parada foi apertado e passou a pegá-la.

## Smoke local do FakeSender (não é teste real)

Receptor: `dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll 50600 --sem-audio --segundos 12`. Emissor: `dotnet tools\FakeSender\bin\Release\net10.0\FakeSender.dll 127.0.0.1 50600 <opções>`. Tudo em `127.0.0.1`, sem áudio, 10 s por cenário.

| Opções | Enviados | Recebidos | Perdidos | Fora de ordem | Observação |
|---|---|---|---|---|---|
| (padrão) | 2000 | 2000 | 0 | 0 | ritmo medido 200,000 por s |
| `--perda 5 --semente 1` | 1906 | 1906 | 94 | 0 | 4,7% |
| `--reordenar 5 --semente 1` | 2000 | 2000 | 0 | 90 | |
| `--seq-inicial 4294967000` | 2000 | 2000 | 0 | 0 | a sequência dá a volta sem perda |
| `--ppm 5000` | 2000 | 2000 | 0 | 0 | ritmo medido 201,000 por s (nominal 201,000) |
| `--rajada 100 --semente 1` | 2000 | 2000 | 0 | 0 | |

O maior atraso do agendador do `FakeSender` ficou entre 0,03 e 0,43 ms nos cenários acima.

**Duas instâncias ao mesmo tempo** (440 Hz e 880 Hz, portas locais 50868 e 50869): cada uma enviou 2000 pacotes, 0 erros. O receptor atual, que é de um emissor só, alternou a origem 3997 vezes (linhas `emissor reiniciado ou trocado`) e zerou os contadores a cada troca. É o esperado: vários emissores são da parte 2, e `UdpAudioReceiver` não foi alterado.

## Achado fora do escopo: porta 50555

A primeira tentativa do smoke falhou com `AccessDenied` ao escutar a porta 50555. O intervalo UDP 50484 a 50583 está excluído pelo Windows nesta máquina (`netsh interface ipv4 show excludedportrange protocol=udp`). Na Etapa 2 a 50555 funcionou, então o intervalo mudou. O smoke usou a 50600. A porta fixa precisava de decisão do Marcos (registrado no `CLAUDE.md`).

Decisão em 08/12/2026: porta padrão 45555 (`PacketHeader.DefaultPort`). Medições em 08/12/2026, `netsh interface ipv4 show excludedportrange protocol=udp`: no notebook (`NOTEBOOK-MARCOS`, Windows 10.0.26300) depois de reiniciar, 49152-49251, 50000-50059 (administrada), 50134-50233, 50234-50333, 55310-55409, 55410-55509, 55610-55709 e 55710-55809, diferentes da medição de 07/12/2026; no PC (`PC-MARCOS`, sem reiniciar), 50000-50059 (administrada), 57234-57333, 57434-57533 e 61369-61468. Nenhum abaixo de 49152. `netstat -ano -p UDP | findstr ":45555"` não devolveu linha nas duas máquinas. Não verificado: reinício do PC, e se algum intervalo excluído aparece abaixo de 49152 no futuro. 

Regra de firewall em 08/12/2026, criada nas duas máquinas, com o OK do Marcos, em PowerShell como administrador: `New-NetFirewallRule -DisplayName "EarMerge UDP 45555" -Direction Inbound -Protocol UDP -LocalPort 45555 -Action Allow -Profile Private -RemoteAddress LocalSubnet`. No notebook, conferida pelos filtros de porta (UDP, 45555) e de endereço (`LocalSubnet`). No PC, a saída do `New-NetFirewallRule` e do `Get-NetFirewallRule` mostrou `Enabled True`, `Inbound`, `Allow`, `Private`. Para remover: `Remove-NetFirewallRule -DisplayName "EarMerge UDP 45555"`. A regra antiga `EarMerge NetTest UDP 50555` foi removida no PC (existia, `Enabled True, Inbound, Private`); no notebook já não existia. Não verificado: tráfego real na 45555 entre as duas máquinas, e o perfil de rede de cada máquina na hora do teste.

## Revisão independente

O agente `feature-dev:code-reviewer` e o `ponytail:ponytail-review` rodaram sobre o diff. Corrigido: lacuna longa durante pré-enchimento parcial estourava o anel até o salto de 5 s; deriva medida contra o alvo em vez do ponto de operação; `LossWindow` sem validar a frequência; testes que afirmavam pouco (relógio para trás, invariantes do snapshot, piso do teste de threads). O teste de entrada hostil aleatória usa tempo 0 e timestamps uniformes em uint32, então exercita quase só a ressincronização; os caminhos de atrasado parcial, estouro e perdão são cobertos por testes dirigidos, não pelo aleatório.

## Pendências da parte 1 fechadas depois (07/12/2026)

Máquina `NOTEBOOK-MARCOS`, Windows 10.0.26300, sem dispositivo de áudio aberto. Build com 0 avisos e 0 erros; 214 testes aprovados (212 mais 2 novos).
- Esvaziamento falso: um pacote atrasado e descartado limpava o sinalizador do perdão, e o esvaziamento causado por silêncio digital do emissor continuava contado. Teste novo (`Pacote_atrasado_descartado_nao_consome_o_perdao_do_esvaziamento_falso`) falhou antes da correção (esperado 0, veio 1) e passou depois.
- Entrada hostil: teste novo com timestamps perto da linha do tempo (`Entrada_hostil_perto_da_linha_do_tempo_exercita_atrasado_e_estouro_sem_alocar`), que alcança os caminhos de atrasado e de transbordamento e confere zero alocação em 50000 ciclos.
- Teste de threads: `Produtor_e_consumidor_em_threads_nao_rasgam_quadros_e_mantem_a_ordem` passou 12 vezes seguidas neste notebook. Isso não prova estabilidade no runner do CI.
- Já coberto antes: leitura de 960 quadros sem deriva (`Sem_deriva_a_leitura_de_qualquer_tamanho_nao_dispara_correcao`, 240, 960 e 1441). O CI roda `dotnet test` no passo "Testar" do job `build`.

## Não verificado

- Qualquer comportamento com áudio real, WASAPI, fone ou Wi-Fi: nada desta parte abre dispositivo.
- Latência do `lock` sob contenção com a thread do WASAPI (só com a integração, parte 2).
- Tamanho real das leituras do WASAPI no `PcmPlayer` (a deriva foi testada com leituras de 240, 960 e 1441 quadros simulados).
- Limiares de Idle (2 s) e Disconnected (10 s) e o alvo de atraso para Wi-Fi: valores iniciais a calibrar na parte 3.
- Estabilidade do teste de threads em runner de CI lento: o piso foi relaxado, mas só o CI confirma.
- Dois emissores reais tocando juntos e o `FakeSender` com várias instâncias contra um receptor de vários emissores (parte 2).
- Leitura de WAV no `FakeSender`: cortada, só tom.

# Etapa 3, parte 2: vários emissores, mixer com limitador e saída puxada

Data: 08/12/2026. Máquina: `NOTEBOOK-MARCOS`. Windows 10.0.26300. Driver de áudio: não se aplica, **sem dispositivo de áudio aberto** (testes e smoke só com `--sem-audio`). Os números abaixo vêm de comandos rodados nesta máquina em 08/12/2026.

## O que foi entregue

| Item do plano | Situação | Arquivos |
|---|---|---|
| 3.1 Vários emissores | feito: chave IP e porta (`SenderKey`), registro de até 8 (`SenderRegistry`), receptor que entrega todo datagrama válido | `SenderKey.cs`, `SenderRegistry.cs`, `UdpAudioReceiver.cs` |
| 3.4 Formato | reduzido (D8): sem conversão no emissor nem reamostrador, formato fixo | nada novo; ver abaixo |
| 3.5 Mixer, limitador e saída | feito no código, **não verificado com dispositivo**: `Mixer` com limitador, `PcmPlayer` puxado, `AudioOutput` com seguir-padrão, dispositivo fixo e reabertura | `Mixer.cs`, `CallbackMeter.cs`, `OutputReopenPolicy.cs`, `PcmPlayer.cs`, `AudioOutput.cs` |
| 3.6 Estado do emissor ligado ao receptor | feito: expiração em Disconnected (10 s), `GetSnapshots`, refazer pré-enchimento ao voltar | `SenderRegistry.cs`, `JitterBuffer.Restart` |
| 3.7 Canal de controle, RTT, calibração | fora desta parte (parte 3) | |

Também: `tools/ReceiverTest` reescrito (`--alvo-ms N`, uma linha por segundo com um bloco por emissor, puxador simulado em `--sem-audio`). Saíram do receptor `SourceChanged`, `SourceChanges`, a zerada de contadores e `Stats` (a D8 da Etapa 2); saíram do `PcmPlayer` `AddSamples`, `TakeQueueRange`, `Underruns`, `Overflows`, `MaxQueueMilliseconds` e a fila `BufferedWaveProvider`.

## D5: mixer próprio, sem `MixingSampleProvider`

Conferido no Context7 (NAudio 3.3.0): o `MixingSampleProvider` mistura em float, aceita só `ISampleProvider` (PCM entra por `ToSampleProvider()`) e tem entradas dinâmicas e `ReadFully`. O que as páginas consultadas **não dizem**: se ele tem limitador, e como trava a lista de entradas na thread de leitura. Esses dois pontos ficam **não confirmados**; não afirmo nenhum.
Decisão: mixer próprio em PCM 16 bits. A lista de emissores já é o registro (copy-on-write, lida sem lock), então usar o `MixingSampleProvider` exigiria uma segunda lista em sincronia com a expiração e a conversão PCM 16 para float e de volta. Divergência do texto do item 3.5 do plano: a ratificar pelo Marcos.

Constantes do limitador (`Mixer.cs`): rascunho de 960 quadros (20 ms), liberação de 200 ms (constante de tempo exponencial), ganho volta a 1 de uma vez abaixo de 1e-4 de diferença (cerca de 0,0009 dB), ataque imediato, sem lookahead. Com ganho 1 a saída é a soma, bit a bit; -32768 ainda cabe.

## D8: formato do dispositivo

Context7 (NAudio 3.3.0, `WasapiPlayer`): em modo compartilhado o NAudio usa `AutoConvertPcm`, e o WASAPI converte taxa e canais para o formato de mix do dispositivo. Microsoft Learn (`AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM`): "a channel matrixer and a sample rate converter are inserted as necessary". Portanto 48000 Hz, 16 bits, estéreo deve abrir num dispositivo de mix diferente e nada se escreve além do registro. **Não verificado em dispositivo real de 44100 Hz.** Se `Create` falhar, a mensagem diz o formato pedido (48000 Hz, 16 bits, 2 canais) e a exceção do WASAPI; sem reamostrador. O item 3.4 do plano fica "reduzido".

## Testes e avisos

Antes: 214 testes, 0 avisos, 0 erros. Depois: 267 testes aprovados, 0 avisos, 0 erros (`dotnet build EarMerge.sln -c Release`, `dotnet test EarMerge.sln -c Release`). Testes novos: `JitterBufferRestartTests`, `SenderRegistryTests` (inclui entrada hostil de 20000 pacotes, zero alocação em 10000 pacotes, concorrência de 2 s sem quadro rasgado), `MixerTests` (soma exata, volta de sinal, degrau, constante de liberação, leituras de 1 a 4096 quadros, emissor que cala e volta, zero alocação em 10000 leituras com 8 emissores, duração das leituras), `CallbackMeterTests`, `OutputReopenPolicyTests`, e `UdpIntegrationTests` reescrito. A duração das leituras do mixer com produtor e consumidor em threads (2 s, 4 emissores) é só informativa: 202 leituras, mediana 15,6 us, p99 391,8 us, máxima 850,8 us nessa rodada, sem limite afirmado.

## Mutações (prova de que os testes não são vacuosos)

Uma por vez, revertida com `git restore`; árvore limpa depois.

| Mutação | Testes que falharam | Primeiros nomes |
|---|---|---|
| a: a chave ignora a porta | 11 | `Mesmo_ip_com_porta_diferente_...`, `Dois_emissores_no_mesmo_ip_...` |
| b: `>=` vira `>` no limite de 8 | 3 | `Limite_de_oito_...`, `Entrada_hostil_...` |
| c: a varredura não remove Disconnected | 6 | `Expiracao_com_tempo_virtual_...`, `GetSnapshots_...` |
| d: `Restart` não refaz o pré-enchimento | 1 | `Restart_volta_a_pre_encher_...` |
| e: limitador sem ataque imediato | 3 | `Tons_a_08_da_escala_cheia_...` (2 e 8), `Depois_do_pico_...` |
| f: o mixer lê só o primeiro emissor | 6 | `Dois_emissores_baixos_somam_exatamente`, `Zero_alocacao_com_oito_...` |

## Smoke local (não é teste real)

Tudo em `127.0.0.1`, `--sem-audio`, receptor `ReceiverTest <porta> --sem-audio --segundos N` e `FakeSender 127.0.0.1 <porta> ...` (portas 45600 a 45606, na `45555` não, para não depender da regra de firewall). O puxador simulado lê 480 quadros a cada 10 ms. O "esvaziamento 1" que aparece nos emissores que terminam no fim do cenário é do próprio fim do emissor (o esvaziamento se desfaz quando ele vira Idle); nos que seguem enviando até o fim não há esvaziamento.

| # | Cenário (FakeSender) | Resultado |
|---|---|---|
| 1 | 1 instância, 20 s | 4000 recebidos, 0 perdidos, 0 esvaziamentos no resumo, 1 emissor |
| 2 | 3 instâncias, `--tom 300`, `440`, `880`, 20 s | 3 emissores, 4000 recebidos cada, 0 perdidos, sem troca de origem |
| 3 | 3 instâncias, uma com `--segundos 6` e duas com 22 s | a encerrada: 1200 recebidos, Idle, e saiu do registro (expirados 1); as outras 4382 e 4376 recebidos, 0 perdidos, 0 esvaziamentos |
| 4 | 9 instâncias, 10 s | 8 emissores criados, 1811 pacotes do 9º rejeitados e contados, os 8 sem perda; quadros limitados 503694 (8 tons somados passam do limite); o primeiro emissor teve 150 repetições de deriva, causa não investigada (9 processos na mesma máquina) |
| 5 | 2 instâncias, uma com `--ppm 1500`, 20 s | deriva só nela: 1288 descartes, 0 na outra. Com `--ppm 300` a primeira tentativa não corrigiu nada (6 ms em 20 s não passa a histerese), então a prova é a de 1500 |
| 6 | 2 instâncias, uma com `--perda 5 --semente 7`, 20 s | perda 5,326% (213 de 3999 esperados) só no emissor certo; 0 na outra |

Duração do callback do puxador simulado, por cenário (máxima): 1258 us, 1742 us, 1753 us, 2277 us, 1768 us (5, 300 ppm), 1808 us (5, 1500 ppm), 1666 us. Nenhuma leitura chegou a 5 ms. Isso é com puxador simulado em thread normal, não com o WASAPI.

## Riscos que continuam

- Pacote forjado com cabeçalho válido e portas diferentes ocupa os 8 lugares até expirar (10 s); não há pareamento.
- Criar e remover emissor aloca um anel de cerca de 160 KB (heap de objetos grandes); o ritmo é limitado pelo teto de 8 e pelos 10 s de expiração.
- O contador de rejeitados conta pacotes, não emissores distintos.

## Não verificado

- Qualquer coisa com dispositivo real: abrir o WASAPI com o mixer, tamanho real das leituras, duração do callback com o WASAPI, formato de 44100 Hz, `Create` falhando com mensagem clara.
- `AudioOutput`: desligar o fone com o receptor tocando, ligar de novo, trocar a saída padrão, dispositivo fixo que some, `RestartAll` antes de reabrir com o buffer cheio. Só a política de reabertura (`OutputReopenPolicy`) é testada.
- `Dispose` do player dentro do callback de parada do WASAPI: a reabertura roda em outra thread por desenho, mas isso não foi exercitado com dispositivo.
- Dois emissores reais por 10 min, Wi-Fi, matar um emissor real, calibração de Idle, Disconnected e do alvo (parte 3).
- A causa das 150 repetições de deriva do cenário 4.
- `MixingSampleProvider`: limitador e trava da lista, não confirmados nas páginas consultadas.
