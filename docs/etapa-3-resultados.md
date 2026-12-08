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

# Etapa 3, parte 3 (código): canal de controle, RTT e vida do emissor

Data: 08/12/2026. Máquina: `NOTEBOOK-MARCOS`. Windows 10.0.26300. Driver de áudio: não se aplica, **sem dispositivo de áudio aberto** (testes e smoke só em `127.0.0.1` com `--sem-audio`; o `SenderTest` não foi executado). Esta parte entrega só código, ferramentas e o roteiro: **os testes reais são do Marcos** e a calibração de `IdleAfterSeconds`, `DisconnectedAfterSeconds` e `--alvo-ms` depende deles.

## O que foi entregue

| Item do plano | Situação | Arquivos |
|---|---|---|
| 3.6 Vida do emissor pelo canal de controle | feito: ping de emissor já registrado renova a vida e o RTT, sem tocar no `JitterBuffer`; a varredura só remove quem está Disconnected pelo áudio **e** sem ping há 10 s; sem áudio mas com ping aparece como Idle | `SenderControl.cs`, `SenderRegistry.cs`, `SenderKey.cs` |
| 3.7 Canal de controle (ping e eco) | feito: mensagem fixa de 17 bytes, eco do mesmo tamanho com limite de taxa global, ping do emissor pelo soquete do áudio | `ControlMessage.cs`, `ControlEchoResponder.cs`, `TokenBucket.cs`, `UdpAudioReceiver.cs`, `UdpAudioSender.cs`, `ControlPinger.cs` |
| 3.8 RTT real no snapshot e na latência estimada | feito: o RTT de cada emissor é o último que ele informou no ping; a latência estimada soma RTT/2 | `RttTracker.cs`, `SenderRegistry.GetSnapshots`, `SenderSnapshot.cs` (sem mudança) |
| Calibração de Idle, Disconnected e `--alvo-ms` | **fora desta parte**: precisa dos testes reais | |
| `SenderTest`, `FakeSender`, `ReceiverTest` | feitos (D7), `SenderTest` só compilado | `tools/*/Program.cs` |
| Roteiro dos testes reais R1 a R11 | escrito abaixo; conferido contra o código | este arquivo |

Parâmetro `rttMs` de `SenderRegistry.GetSnapshots`: **removido** (eram 7 chamadas, 5 em testes e 2 no `ReceiverTest`: diff pequeno). `JitterBuffer.GetSnapshot` **manteve** o parâmetro `rttMs`: `SenderSnapshotTests` o exercita diretamente (`rttMs: 8`) e o registro passa a ele o RTT da entrada.

## Layout da mensagem de controle

Pacote com o cabeçalho de sempre (20 bytes, versão 1, **canal 3**, 48000 Hz, 2 canais, PCM 16 bits nos campos de formato) e payload fixo de **17 bytes**, tudo little-endian. Sequência e timestamp do cabeçalho de controle não têm significado (o `PacketBuilder` do canal 3 avança o timestamp em 4 por pacote): ninguém os lê.

| Bytes | Campo | Valor |
|---|---|---|
| 0 | tipo | 1 = ping (emissor para receptor), 2 = eco (receptor para emissor) |
| 1-4 | identificador do ping | `uint32`, sobe de 1 em 1 no emissor e dá a volta |
| 5-12 | instante de envio | `int64`, ticks de `Stopwatch.GetTimestamp()` do **emissor**; o receptor só devolve, nunca interpreta |
| 13-16 | último RTT medido pelo emissor | `uint32` em microssegundos; `0xFFFFFFFF` = ainda não medido |

O eco tem exatamente o tamanho do ping (datagrama de 37 bytes nos dois sentidos): copia só os campos, nunca o payload recebido. Payload de tamanho diferente de 17 (maior também) ou tipo desconhecido é **inválido**: não gera resposta e é contado. Eco recebido pelo receptor também é inválido (dois receptores não trocam eco para sempre).

## Fluxo

- **Receptor**: `UdpAudioReceiver` ganhou um `ControlResponder` opcional. Para todo pacote de canal 3 válido no cabeçalho, chama o responsável **antes** de entregar o pacote ao registro e envia a resposta ao endereço de origem, pelo mesmo soquete, sem alocar. O eco **não depende do registro**: emissor em silêncio, sem entrada, também recebe eco. Erro de envio do eco é contado (`EchoErrors`) e nunca lançado.
- **Emissor**: `UdpAudioSender` agora liga o soquete (`Any:0`) e recebe, em thread própria (`StartReceive`), **só** datagrama vindo do IP e da porta do destino e que seja pacote de canal 3 válido; o resto é contado em `DiscardedReceived`. O `ControlPinger` (thread própria, relógio absoluto, acordada pelo `Dispose`) manda 1 ping por segundo com um `PacketBuilder` do canal 3 e entrega o eco ao `RttTracker`. Ping e áudio saem da **mesma porta**, que é a chave do emissor no registro.
- **Registro**: ping de chave que já está no registro renova `SenderControl` (instante e último RTT informado). Ping de chave desconhecida recebe eco, mas **não cria entrada**, não ocupa um dos 8 lugares e não conta como rejeitado. `IgnoredChannel` conta só o microfone; o controle tem `ControlPings`, `ControlUnknownSender` e `ControlInvalid`.
- **Varredura e estado**: a entrada só é removida se estiver Disconnected pelo áudio **e** sem ping há `DisconnectedAfterSeconds` (as mesmas constantes, nenhum valor novo). Enquanto houver ping recente, o estado mostrado é Idle em vez de Disconnected. Quando o áudio volta o `JitterBuffer` refaz o pré-enchimento (Connecting) e os contadores seguem.

## Constantes e o porquê

| Constante | Valor | Por quê |
|---|---|---|
| `ControlMessage.PayloadSize` | 17 bytes | tamanho fixo e pequeno (limite do prompt: 32), eco igual ao ping |
| `ControlEchoResponder.EchosPerSecond` | 50 (balde cheio de 50) | uso normal é 1 por segundo por emissor, até 8: folga de mais de 6 vezes sem servir de refletor |
| `ControlPinger.DefaultIntervalMs` | 1000 | RTT novo a cada segundo, 37 bytes por ping |
| `RttTracker.MaxRttSeconds` | 10 | RTT acima disto é lixo (eco velho, relógio errado) |
| `RttTracker.MissedPingsBeforeReset` | 5 | 5 pings sem eco (cerca de 5 s) voltam a "não medido" |
| `RttTracker.SmoothingDivisor` | 8 | média móvel exponencial, amostra nova pesa 1/8, sem janela para guardar |
| `SenderControl.RttMaxAgeSeconds` | 5 | RTT informado com mais de 5 s não é mostrado como atual |
| ping "recente" para a vida do emissor | `DisconnectedAfterSeconds` (10) | reaproveita a constante do áudio, nenhum valor novo |

## Testes e avisos

Antes: 267 testes, 0 avisos, 0 erros. Depois: **333 testes aprovados**, 0 avisos, 0 erros (`dotnet build EarMerge.sln -c Release`, `dotnet test EarMerge.sln -c Release`). Testes novos: `ControlMessageTests`, `TokenBucketTests`, `ControlEchoResponderTests`, `RttTrackerTests`, `SenderRegistryControlTests` (tempo virtual, concorrência de 2 s, zero alocação por ping) e `ControlChannelIntegrationTests` (loopback). Testes antigos ajustados: a assinatura de `GetSnapshots`, o teste que contava o controle como "outro canal" e o de integração do registro.

**Instabilidade dos testes de zero alocação (achado, antigo):** em rodadas completas, testes que medem `GC.GetAllocatedBytesForCurrentThread()` falharam sem alocar de verdade, com 5464, 7504 e 8072 bytes (múltiplos de 8, compatíveis com um contexto de alocação). Incluiu `PacketBuilderTests.Build_e_SkipBlock_nao_alocam`, que esta parte não toca. A causa provável, **não provada**, é um GC disparado por outro teste em paralelo no meio da medição. Medida: `AllocationProbe` mede dentro de `GC.TryStartNoGCRegion` e vale para os 5 testes de alocação novos; o teste antigo de `SenderRegistryTests` ganhou mais aquecimento. Depois disso, 20 rodadas completas seguidas passaram (antes: 2 falhas em 14). **Os outros 9 testes de alocação antigos não foram tocados** e podem continuar instáveis.

## Mutações (prova de que os testes não são vacuosos)

Uma por vez, revertida com `git restore`; árvore limpa depois.

| Mutação | Testes que falharam | Primeiros nomes |
|---|---|---|
| a: o eco sai maior que o ping (aceita payload maior e devolve o tamanho recebido) | 7 | `Eco_tem_exatamente_o_tamanho_do_ping_...`, `Resposta_nunca_e_maior_que_o_pedido_...` |
| b: a varredura ignora o controle e remove o emissor em silêncio aos 10 s | 2 | `Com_controle_a_entrada_so_sai_depois_...`, `Emissor_calado_que_manda_ping_...` |
| c: o limite de taxa do eco é desligado | 2 | `Excedente_ao_limite_de_taxa_...` (Core e integração) |
| d: o rastreador aceita RTT negativo | 1 | `RTT_negativo_e_acima_de_10_s_...` |
| e: o emissor aceita eco de qualquer origem | 1 | `Eco_vindo_de_outra_origem_e_ignorado_...` |
| f: o RTT não some depois de 5 s sem ping | 1 | `RTT_some_depois_de_cinco_segundos_...` |

## Smoke local (não é teste real)

Tudo em `127.0.0.1`, `--sem-audio`, portas 45601 a 45604 (não na 45555, para não depender da regra de firewall). Receptor: `ReceiverTest <porta> --sem-audio --segundos N`. Emissor: `FakeSender 127.0.0.1 <porta> ...`. O "pings de desconhecido" de cada emissor é o primeiro ping, que sai antes do primeiro áudio criar a entrada: normal.

| # | Cenário | Resultado |
|---|---|---|
| 1 | `FakeSender --segundos 20`, receptor 25 s (porta 45600) | 4000 recebidos, 0 perdidos; 20 pings e 20 ecos; RTT informado de 0,12 a 0,36 ms (o primeiro, 4,35 ms); receptor: ecos enviados 20, descartados 0, inválido 0, pings de registrado 19 e de desconhecido 1 |
| 2 | 3 instâncias (`--tom 300`, `440`, `880`, `--segundos 20`), receptor 25 s | 3 emissores; em t=15 s recebidos 2586, 2581 e 2578, perdidos 0 nos três; RTT 0,09, 0,08 e 0,10 ms por emissor; ecos enviados 60 (57 de registrado, 3 de desconhecido); cada `FakeSender` 20 pings, 20 ecos |
| 3 | 1 instância com `--sem-controle`, 20 s | áudio normal (2594 recebidos em t=15 s, 0 perdidos); "RTT informado não medido"; receptor: ecos 0, pings 0; `FakeSender` imprime "controle: desligado (--sem-controle)" |
| 4 | `FakeSender --segundos 30 --so-controle-apos 5`, receptor 45 s | Active até t=9 s, Idle de t=10 s a t=42 s (mais de 30 s sem áudio, na lista por causa do ping), removido em t=43 s (cerca de 10 s depois do último ping); expirados 1; 31 pings e 31 ecos. O emissor começou cerca de 2 s depois do receptor |
| 5 | 9 instâncias (8 com `--segundos 12` e `--tom` de 250 a 600, uma com `--tom 1000 --segundos 10`), receptor 16 s | 8 emissores criados, 1859 pacotes de áudio do 9º rejeitados e contados; ecos enviados 105 (87 de registrado, 18 de desconhecido); o 9º recebeu 10 ecos de 11 pings e **não criou entrada**; ganho do limitador 0,731 e 559175 quadros limitados (8 tons somados) |

## Riscos que continuam

- Ping forjado: quem conhece IP e porta de um emissor registrado o mantém na lista com ping forjado, como no áudio forjado (sem pareamento). O RTT que o receptor mostra é o que o emissor informa, então também é forjável.
- Flood de ping válido com origens forjadas esgota o balde global de 50 ecos por segundo e tira o eco dos emissores legítimos. O áudio não depende do eco; só o RTT mostrado some.
- O emissor só aceita eco do **mesmo IP e porta** do destino: um receptor com várias interfaces que responda por outro IP seria descartado. Não observado, mas não testado fora do loopback.
- O ping do emissor sai da mesma porta do áudio, então a porta do emissor passou a ser ligada (`Any:0`) antes do primeiro envio. Se o firewall do emissor barrar a resposta, o RTT fica "não medido" e o áudio segue igual.
- Os 9 testes de alocação antigos podem ter a instabilidade descrita acima.

## Parte 3: roteiro dos testes reais

**Preparação (as duas máquinas, uma vez):** `git switch develop`, `git pull --ff-only` (depois do merge desta parte) e `dotnet build EarMerge.sln -c Release`. A regra de firewall `EarMerge UDP 45555` (entrada, UDP) já existe nas duas máquinas desde 08/12/2026. Os comandos abaixo são na raiz do repositório, em PowerShell. `<ip do PC>` e `<ip do notebook>` são os IPs de cada máquina. Em todos os testes: o `ReceiverTest` **nunca** roda com áudio na mesma máquina do `SenderTest`. Guarde o texto da tela de cada teste (o resumo final do `ReceiverTest` e do `SenderTest` ou `FakeSender`) com prints.

Comandos de referência (conferidos contra o código em 08/12/2026):
- Receptor: `dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll [porta] [id da saída] [--sem-audio] [--segundos N] [--alvo-ms N]`; `... ReceiverTest.dll list` lista as saídas e o formato do mix de cada uma.
- Emissor real: `dotnet tools\SenderTest\bin\Release\net10.0-windows10.0.19041.0\SenderTest.dll <ip do PC> [porta] [--segundos N] [--sem-mudo]` (sem `--sem-mudo` ele muda o notebook); `... SenderTest.dll --restaurar` devolve o mudo se algo morrer.
- Emissor simulado (tom, não abre áudio): `dotnet tools\FakeSender\bin\Release\net10.0\FakeSender.dll <ip> [porta] [--tom HZ] [--segundos N] [--perda PERCENT] [--jitter-ms N] [--semente N] [--sem-controle] [--so-controle-apos N]`.
- O que ler: no `SenderTest`, em cada segundo, `RTT x ms (metade y ms, estimativa da rede), ecos recebidos/pings`; no `ReceiverTest`, por emissor, `RTT informado`, `esvaziamentos`, `transbordamentos`, `latência estimada`, e no resumo a linha `controle:` e a linha `callback (WASAPI)`.

**R1. Eco pelo firewall e RTT, em cabo e em Wi-Fi.** PC: `... ReceiverTest.dll --segundos 75`. Notebook: `... SenderTest.dll <ip do PC> --segundos 60 --sem-mudo`, com som tocando. Anotar: ecos recebidos/pings e o RTT por segundo (mínimo, típico, máximo), a linha `controle:` do receptor. **Se após 10 s o notebook mostra `ecos 0/N` (N maior que 0) e no PC `pings de emissor registrado` ou `de desconhecido` está subindo, o eco não volta: pare, avise e não crie regra de firewall.** Repetir com o notebook em Wi-Fi 5 GHz, como nos testes da Etapa 2 (`docs/etapa-2-resultados.md`). Critério do plano: não consta neste roteiro (conferir na nota da Etapa 3). Continua não verificado: outro roteador ou rede, perfil de rede Público.

**R2. Dois emissores por 10 minutos.** PC com o fone: `... ReceiverTest.dll --segundos 600`. Notebook, terminal 1: `... SenderTest.dll <ip do PC> --segundos 600` (muda o notebook; deixe música tocando). Notebook, terminal 2: `... FakeSender.dll <ip do PC> --tom 440 --segundos 600`. Anotar: se houve cortes ouvidos, por emissor perdidos, esvaziamentos, transbordamentos, deriva, ganho do limitador e quadros limitados, e o RTT dos dois. **Critério do plano: sem cortes.** Continua não verificado: três ou mais emissores reais.

**R3. Matar um emissor no meio.** Mesma montagem do R2, 600 s. (a) Aos 2 minutos, Ctrl+C no `FakeSender`: o `SenderTest` segue sem cortes? Anotar quando o `FakeSender` saiu da lista (esperado pelo desenho: Idle e depois removido cerca de 10 s depois do último ping; só o smoke local confirmou isso). (b) Repetir com Ctrl+C no `SenderTest` e o `FakeSender` seguindo. Se o `SenderTest` morrer à força, rode `... SenderTest.dll --restaurar` no notebook. Continua não verificado: queda de rede no meio (cabo solto).

**R4. Desligar o fone com o receptor tocando e ligar de novo.** PC: `... ReceiverTest.dll --segundos 300`. Notebook: `... FakeSender.dll <ip do PC> --segundos 300`. Aos 60 s desligue o fone do PC, espere 20 s, ligue. Anotar as linhas `[saída]` e `aberturas` do resumo, se o som voltou sozinho e quanto tempo levou. Continua não verificado: outro fone, fone Bluetooth no PC.

**R5. Trocar a saída padrão com o receptor seguindo a padrão.** Mesma montagem do R4 (sem passar o id da saída). Aos 60 s troque a saída padrão do Windows para outro dispositivo e, aos 120 s, volte. Anotar as linhas `[saída]`, se o som mudou junto e se houve corte. Continua não verificado: dispositivo fixo (com id) que some.

**R6. Histograma do callback e tamanho das leituras do WASAPI.** Qualquer corrida com áudio no PC serve (use a do R2 ou uma de 120 s: `... ReceiverTest.dll --segundos 120` com o `FakeSender`). Anotar a linha `callback (WASAPI)` inteira: leituras, `quadros pedidos de X a Y`, faixas de duração e máxima. É a medição que a parte 2 deixou aberta.

**R7. Dispositivo de 44100 Hz.** No **notebook**, `... ReceiverTest.dll list` e anote o id do fone Bluetooth (medido a 44,1 kHz na Etapa 1) e o `formato do mix`. Notebook: `... ReceiverTest.dll 45555 "<id do fone>" --segundos 60`. PC: `... FakeSender.dll <ip do notebook> --segundos 60` (nunca o `SenderTest` junto do receptor com áudio). Anotar se abriu, a mensagem de erro se não abriu, e se o som saiu no tom certo (440 Hz, sem ficar grave ou agudo). Se a TV LG estiver disponível como saída, repetir; ela só foi citada, não verificada.

**R8. Wi-Fi com `--alvo-ms` 30, 60, 100 e 150.** Quatro corridas de uns 3 minutos, uma por valor, com o notebook no Wi-Fi: PC `... ReceiverTest.dll --alvo-ms N --segundos 180`; notebook `... SenderTest.dll <ip do PC> --segundos 180 --sem-mudo` com música contínua. Anotar por valor: esvaziamentos, transbordamentos, perdidos, `latência estimada`, RTT e se ouviu cortes. Serve para escolher o `--alvo-ms` padrão para Wi-Fi.

**R9. Idle e Disconnected.** PC: `... ReceiverTest.dll --segundos 180`. Notebook: `... SenderTest.dll <ip do PC> --segundos 180 --sem-mudo`. (1) Música tocando; pause e cronometre até o emissor aparecer como `Idle`. (2) Deixe mais de 10 s em silêncio e confira que o emissor **segue na lista como Idle** por causa do ping, sem virar `Disconnected` nem sair. (3) Feche o `SenderTest` (Ctrl+C) e cronometre até ele sair da lista. Anotar os três tempos. Servem para calibrar `IdleAfterSeconds` (hoje 2) e `DisconnectedAfterSeconds` (hoje 10).

**R10. Deriva real de 30 minutos em cabo.** PC: `... ReceiverTest.dll --segundos 1800`. Notebook (cabo): `... SenderTest.dll <ip do PC> --segundos 1800 --sem-mudo` com música contínua (use o `SenderTest` real, não o `FakeSender`: a deriva vem do relógio da placa de áudio, que o `FakeSender` não usa). Anotar a cada 5 minutos o `atraso do buffer` e `deriva -x/+y`, e no fim esvaziamentos e transbordamentos. O item 3.3 ficou provado só em relógio virtual.

**R11 (opcional). Rede degradada.** A ferramenta externa (`clumsy`) **não está instalada**; o Marcos decide se instala (instalação precisa de aprovação). Substituto parcial, só com o `FakeSender`: PC `... ReceiverTest.dll --segundos 60`; notebook `... FakeSender.dll <ip do PC> --segundos 60 --perda 1 --jitter-ms 20 --semente 1` e depois `--perda 5`. Anotar perdidos, esvaziamentos, transbordamentos e se ouviu cortes. **Diferença a registrar:** `--perda` e `--jitter-ms` só afetam os pacotes de áudio, antes do envio, em um sentido; o ping, o eco e o sentido de volta não sofrem perda. O `clumsy` atuaria na rede inteira, nos dois sentidos, também sobre o ping.

**Tabela de resultados (a preencher com os prints do Marcos; nenhum número foi registrado ainda):**

| Teste | Data | Máquinas e rede | Windows e driver | Resultado | Aprovado | Observações |
|---|---|---|---|---|---|---|
| R1 cabo | 08/12/2026, 10:54 | Notebook `NOTEBOOK-MARCOS` (192.168.0.162, `SenderTest --sem-mudo`) para o PC `PC-MARCOS` (192.168.0.107, `ReceiverTest`), cabo | Windows 10.0.26300 nas duas; saída do PC: `Headset (L80PRO)`; driver do notebook: não informado | eco 61/61, RTT de 0,33 a 1,50 ms, média 0,64 ms, 0 perdidos | eco voltou (critério de parada do roteiro); critério do plano: não conferido | ver abaixo |
| R1 Wi-Fi | | | | | | |
| R2 | | | | | | |
| R3a | | | | | | |
| R3b | | | | | | |
| R4 | | | | | | |
| R5 | | | | | | |
| R6 | | | | | | |
| R7 | | | | | | |
| R8, `--alvo-ms` 30 | | | | | | |
| R8, `--alvo-ms` 60 | | | | | | |
| R8, `--alvo-ms` 100 | | | | | | |
| R8, `--alvo-ms` 150 | | | | | | |
| R9 | | | | | | |
| R10 | | | | | | |
| R11 | | | | | | |

## Resultados dos testes reais

Dados do Marcos, colados dos terminais em 08/12/2026. Quem rodou foi o Marcos; aqui só se registra o que os prints mostram.

### R1, cabo (08/12/2026, 10:54)

- **Comandos:** PC `ReceiverTest.dll --segundos 75`; notebook `SenderTest.dll 192.168.0.107 --segundos 60 --sem-mudo`, com som tocando. Porta 45555, regra de firewall `EarMerge UDP 45555`.
- **Eco:** emissor, 61 pings, 61 ecos, 0 descartados, 0 inválidos. Receptor, ecos enviados 61, descartados pelo limite 0, controle inválido 0, erros de envio do eco 0; pings de emissor registrado 60 e de desconhecido 1 (o primeiro, antes do áudio criar a entrada).
- **RTT por segundo (emissor):** mínimo 0,33 ms, máximo 1,50 ms, média 0,64 ms (último 0,46 ms). O primeiro eco medido no receptor foi 5,34 ms.
- **Áudio:** 11995 blocos capturados e 11995 recebidos, 0 perdidos, 0 fora de ordem, 0 duplicados, 0 transbordamentos, 0 ressincronizações; o único esvaziamento (t=64 s) é do fim do emissor e foi desfeito ao virar Idle. O Marcos relatou **nenhum corte**. Erros de envio 0. CPU do `SenderTest`: 2,89% de um núcleo.
- **Latência estimada no receptor:** de 53,8 ms a 60,3 ms ao longo dos 60 s. O atraso do buffer subiu de 22,2 ms para 30,0 ms (cerca de 8 ms por minuto), sem correção de deriva (`-0/+0`), porque a correção só começa 6 ms acima do alvo de 30 ms. É a mesma subida vista em cabo na Etapa 2; quem mede isso de verdade é o R10.
- **Vida do emissor (observação, não é o R9):** o último pacote foi em t=64 s. Idle em t=66 s, RTT informado voltou a "não medido" em t=69 s, emissor removido da lista em t=74 s.
- **Dado parcial do R6, vindo desta corrida (saída `Headset (L80PRO)`, latência efetiva 30 ms, 1 abertura):** 7494 leituras, quadros pedidos de 480 a 1440, duração <50 us 7482, <200 us 7, <1 ms 4, <5 ms 1, >=5 ms 0, máxima 1024 us. O R6 em si não foi marcado como feito.
- **Defeito do `ReceiverTest` visto nesta corrida:** em t=74 s a linha do segundo mostra `recebidos -11995`, porque o total soma os emissores da lista e o emissor saiu. É só a linha do segundo, o resumo está certo. Ainda não corrigido.
- **Continua não verificado:** R1 em Wi-Fi, driver de áudio do notebook (o `SenderTest` não abre saída, só captura), outra rede ou roteador.

## Não verificado

- O eco pelo firewall do Windows entre as duas máquinas e o RTT real em cabo e em Wi-Fi (R1).
- Tudo que depende de dispositivo de áudio: R2 a R7 e R10 (a parte 2 já deixou o WASAPI sem verificar).
- A calibração de `IdleAfterSeconds`, `DisconnectedAfterSeconds` e do `--alvo-ms` padrão para Wi-Fi.
- Se o Windows mostra aviso de firewall quando o `SenderTest` liga o soquete (`Any:0`) pela primeira vez.
- Receptor com várias interfaces respondendo por outro IP; origem não IPv4 (descartada por desenho, sem teste de rede).
- O `SenderTest` só foi compilado, nunca executado nesta parte.
- A causa da instabilidade dos testes de alocação antigos (hipótese do GC em paralelo não foi provada).
