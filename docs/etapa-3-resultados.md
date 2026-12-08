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

**R11 (opcional). Rede degradada.** A ferramenta externa (`clumsy`) não foi usada neste teste (a correção sobre ela está em "Não verificado"). Substituto parcial, só com o `FakeSender`: PC `... ReceiverTest.dll --segundos 60`; notebook `... FakeSender.dll <ip do PC> --segundos 60 --perda 1 --jitter-ms 20 --semente 1` e depois `--perda 5`. Anotar perdidos, esvaziamentos, transbordamentos e se ouviu cortes. **Diferença a registrar:** `--perda` e `--jitter-ms` só afetam os pacotes de áudio, antes do envio, em um sentido; o ping, o eco e o sentido de volta não sofrem perda. O `clumsy` atuaria na rede inteira, nos dois sentidos, também sobre o ping.

**Tabela de resultados (dados do Marcos, 08/12/2026; "não informado" é o que o documento dele não diz):**

| Teste | Data | Máquinas e rede | Windows e driver | Resultado | Aprovado | Observações |
|---|---|---|---|---|---|---|
| R1 cabo | 08/12/2026, 10:54 | Notebook `NOTEBOOK-MARCOS` (192.168.0.162, `SenderTest --sem-mudo`) para o PC `PC-MARCOS` (192.168.0.107, cabo) | Windows 10.0.26300 nas duas; saída do PC: `Headset (L80PRO)`; driver do notebook: não informado | eco 61/61, RTT de 0,33 a 1,50 ms, média 0,64 ms, 0 perdidos | eco voltou (critério de parada do roteiro); critério do plano: não conferido | primeira corrida; ver abaixo |
| R1 cabo, repetição | 08/12/2026, 11:18 | Notebook `NOTEBOOK-MARCOS` (192.168.0.162, cabo, `SenderTest --sem-mudo`, Spotify) para o PC `PC-MARCOS` (192.168.0.107, cabo) | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | eco 61/61, RTT do emissor de 0,34 a 1,02 ms (média 0,46), 11995 recebidos, 0 perdidos | eco voltou; cortes: o Marcos não relatou nesta corrida | ver abaixo |
| R1 Wi-Fi | 08/12/2026, 11:23 | Notebook `NOTEBOOK-MARCOS` no Wi-Fi (192.168.0.108, `SenderTest --sem-mudo`, Spotify) para o PC `PC-MARCOS` (192.168.0.107, cabo); o PC não tem Wi-Fi; banda não informada | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | eco 61/61, RTT do emissor de 1,48 a 5,05 ms (média 1,88), 11995 recebidos, 0 perdidos | eco voltou; "sem nenhum corte" (relato do Marcos) | ver abaixo |
| R2 | 08/12/2026, 11:31 | Notebook `NOTEBOOK-MARCOS` (cabo): `SenderTest` com Spotify e `FakeSender` 440 Hz, 600 s, para o PC `PC-MARCOS` (192.168.0.107, cabo) | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | 2 emissores: 119993 e 120000 recebidos, 0 perdidos, 0 esvaziamentos, 0 transbordamentos, ganho do limitador 1,000, RTT médio 0,44 e 0,42 ms | contadores zerados; cortes ouvidos: não informado, então o critério do plano ("sem cortes") não foi conferido de ouvido | ver abaixo |
| R3a | 08/12/2026, 15:53 | Mesma montagem do R2, 300 s; Ctrl+C no `FakeSender` aos 120,58 s | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | o outro emissor seguiu sem perda nem esvaziamento; o `FakeSender` ficou Idle 2 s depois do último pacote, RTT "não medido" em 4 s e saiu da lista em 10 s | cumpriu o esperado pelo desenho; cortes ouvidos: não informado | ver abaixo |
| R3b | 08/12/2026, 18:31 | Notebook `NOTEBOOK-MARCOS` (cabo): `SenderTest` (Spotify) e `FakeSender` 440 Hz, 300 s; Ctrl+C no `SenderTest` aos 133,76 s; para o PC `PC-MARCOS` (192.168.0.107, cabo) | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | `FakeSender`: 60000 recebidos, 0 perdidos, 0 esvaziamentos antes do fim, RTT médio 0,41 ms; o `SenderTest` ficou Idle em 2 s, "não medido" em 4 s e saiu da lista em 10 s | tempos como o R3a; o apito seguiu sem perda nos contadores; cortes ouvidos: não informado | ver abaixo |
| Escuta de cortes, Wi-Fi, `--alvo-ms` 30 | 08/12/2026, 18:40 | Notebook no Wi-Fi (192.168.0.108, `SenderTest`, Spotify, 240 s) para o PC (cabo); banda não informada | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | 47976 recebidos, 0 perdidos, **1 esvaziamento aos 49 s** (atraso do buffer de 16,1 a 35,7 ms, deriva +3086 repetidos), RTT 1,34 a 12,07 ms | cortes ouvidos: não informado | ver abaixo |
| Escuta de cortes, Wi-Fi, `--alvo-ms` 60 | 08/12/2026, 18:44 | Idem | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | 47995 recebidos, 0 perdidos, **4 esvaziamentos e 438 transbordamentos** num travamento do Wi-Fi de cerca de 10 s (aos 40 a 50 s, RTT até 588,68 ms) | cortes ouvidos: não informado | ver abaixo |
| R4 | 08/12/2026, 16:02 | Notebook `NOTEBOOK-MARCOS` (cabo): `FakeSender` 300 s, para o PC `PC-MARCOS` (192.168.0.107, cabo); dongle 2,4 GHz do fone desconectado | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado; saída seguinte: `Alto-falantes (Realtek(R) Audio)` | troca de dispositivo em t=63 s, saída reaberta nos alto-falantes (aberturas 2), 60000 recebidos, 0 perdidos, 0 esvaziamentos | o som seguiu para os alto-falantes; a volta para o fone não aparece no log | desconectar o dongle é a forma de fazer a saída sumir neste fone (relato do Marcos: desligar pelo botão não troca a saída); ver abaixo |
| R5 | 08/12/2026, 16:10 | Mesma montagem do R4 (sem id da saída), 300 s | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado; saída seguinte: `Alto-falantes (Realtek(R) Audio)` | uma troca de dispositivo em t=62 s, aberturas 2, 60000 recebidos, 0 perdidos, 0 esvaziamentos | Marcos: "autofalante e fone funcionaram como o esperado"; a volta para o fone não aparece no log | ver abaixo |
| R6 | 08/12/2026, 16:19 | Notebook `NOTEBOOK-MARCOS` (cabo): `FakeSender` 120 s, para o PC `PC-MARCOS` (192.168.0.107, cabo) | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | 12495 leituras, 480 a 1440 quadros, <50 us 12483, <200 us 7, <1 ms 4, <5 ms 1, >=5 ms 0, máxima 1033 us | medição registrada; não há critério no roteiro | as outras corridas com o `Headset (L80PRO)` deram a mesma faixa; ver abaixo |
| R7 | 08/12/2026, 16:26 | PC `FakeSender` 60 s para o notebook (receptor com `Fone de Marcos (i2GO Air Buds 400)`, mix de 44100 Hz) | Windows 10.0.26300 nas duas; saída do notebook: Bluetooth `Fone de Marcos (i2GO Air Buds 400 (Air Buds2.0))`; driver não informado | abriu, 12000 recebidos, 0 perdidos, 1 esvaziamento (só no fim), callback máxima 1365 us | Marcos: "som limpo"; o tom certo (440 Hz) não foi dito explicitamente | ver abaixo |
| R8, `--alvo-ms` 30 | 08/12/2026, 16:32 | Notebook `NOTEBOOK-MARCOS` no Wi-Fi (192.168.0.108), `SenderTest`, 180 s, para o PC `PC-MARCOS` (192.168.0.107, cabo) | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | 35995 recebidos, 0 perdidos, 0 esvaziamentos, 0 transbordamentos, atraso do buffer 21,8 a 31,0 ms, RTT 1,48 a 12,66 ms | cortes ouvidos: não informado | o resumo do emissor desta corrida não foi colado (no lugar dele veio uma cópia do log do receptor) |
| R8, `--alvo-ms` 60 | 08/12/2026, 16:46 | Idem | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | 35995 recebidos, 0 perdidos, 0 esvaziamentos, 0 transbordamentos, atraso do buffer 57,3 a 61,0 ms, RTT 1,33 a 6,92 ms | cortes ouvidos: não informado |  |
| R8, `--alvo-ms` 100 | 08/12/2026, 16:49 | Idem | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | 35995 recebidos, 0 perdidos, **4 esvaziamentos, 434 transbordamentos**, atraso do buffer de 98,3 a 489,9 ms, RTT até 626,82 ms | houve um travamento do Wi-Fi de uns 9 s (t=99 a 108 s); cortes ouvidos: não informado | ver abaixo |
| R8, `--alvo-ms` 150 | 08/12/2026, 16:53 | Idem | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | 35995 recebidos, 0 perdidos, 0 esvaziamentos, 0 transbordamentos, atraso do buffer 150,0 a 160,9 ms, RTT 1,42 a 12,71 ms | cortes ouvidos: não informado |  |
| R9 | 08/12/2026, 17:02 | Notebook `NOTEBOOK-MARCOS` (cabo): `SenderTest` com Spotify, 103,23 s (fechado com Ctrl+C), para o PC `PC-MARCOS` (192.168.0.107, cabo) | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | Idle em 2 s depois da pausa, seguiu Idle com RTT válido por 40 s sem sair da lista, voltou a Active com o áudio; depois do Ctrl+C: Idle em 2 s, RTT "não medido" em 4 s, fora da lista em 11 s | tempos medidos; ver abaixo | os horários vêm do log do receptor, não de cronômetro do Marcos |
| R10 | 08/12/2026, 17:08 | Notebook `NOTEBOOK-MARCOS` (cabo): `SenderTest` com Spotify, 1800 s, para o PC `PC-MARCOS` (192.168.0.107, cabo) | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | 359993 recebidos, 0 perdidos, 0 esvaziamentos e 0 transbordamentos durante a corrida; atraso do buffer de 26,9 a 31,0 ms; deriva corrigida -12100 quadros | o atraso não subiu em 30 min (na Etapa 2 chegava a 100 ms em 9,7 min); cortes ouvidos: não informado | ver abaixo |
| R11 | 08/12/2026, 17:41 e 17:43 | Notebook `NOTEBOOK-MARCOS` (cabo): `FakeSender` 60 s com `--perda 1 --jitter-ms 20 --semente 1` e depois `--perda 5 --semente 1`, para o PC `PC-MARCOS` (192.168.0.107, cabo) | Windows 10.0.26300 nas duas; saída do PC `Headset (L80PRO)`; driver não informado | 1%: 138 perdidos (1,150%), 4005 fora de ordem; 5%: 639 perdidos (5,325%); 0 transbordamentos e eco 61/61 nas duas | cortes ouvidos: não informado; `clumsy` não instalado, então só o substituto parcial foi feito | ver abaixo |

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
- **Defeito do `ReceiverTest` visto nesta corrida:** em t=74 s a linha do segundo mostra `recebidos -11995`, porque o total soma os emissores da lista e o emissor saiu. É só a linha do segundo, o resumo está certo. Corrigido depois (PR #50).
- **Continua não verificado:** R1 em Wi-Fi, driver de áudio do notebook (o `SenderTest` não abre saída, só captura), outra rede ou roteador.

### R1, cabo, repetição (08/12/2026, 11:18)

- **Comandos:** PC `ReceiverTest.dll --segundos 75`; notebook `SenderTest.dll 192.168.0.107 --segundos 60 --sem-mudo`, com Spotify tocando. Notebook em cabo (192.168.0.162), saída do PC `Headset (L80PRO)`, latência efetiva 30 ms.
- **Eco:** emissor, 61 pings, 61 ecos, 0 descartados, 0 inválidos; RTT por segundo de 0,34 a 1,02 ms (média 0,46 ms), resumo com último 0,48 ms, média 0,48 ms e metade 0,24 ms. Receptor, ecos enviados 61, descartados 0, controle inválido 0; pings de emissor registrado 60 e de desconhecido 1. O RTT informado ao receptor foi de 0,34 a 5,35 ms (o primeiro foi 5,35 ms).
- **Áudio:** 11995 recebidos (o emissor mandou 12056 pacotes, 61 deles de controle), 0 perdidos, 0 fora de ordem, 0 transbordamentos. Atraso do buffer de 23,8 a 30,6 ms; a correção de deriva começou em t=58 s e fechou em -150 quadros. Erros de envio 0. CPU do `SenderTest`: 1,61% de um núcleo. Cortes: não relatados nesta corrida.
- **Correção de um registro anterior:** o texto do primeiro R1 diz que a correção "só começa 6 ms acima do alvo". Nesta corrida ela começou com o atraso mostrado em cerca de 30 ms, no alvo. A explicação do limiar não bate com os números e fica sem verificação (o código tem `DriftStartFrames` de 6 ms, mas o que a tela mostra como "atraso do buffer" não foi relacionado a ele).
- **Vida do emissor:** último áudio em t=63 s, Idle em t=65 s, RTT informado "não medido" em t=68 s, emissor fora da lista em t=73 s (10 s depois do último áudio).

### R1, Wi-Fi (08/12/2026, 11:23)

- **Montagem:** só o notebook tem Wi-Fi, então o notebook foi para o Wi-Fi (192.168.0.108) e o PC ficou no cabo. Mesmos comandos do R1 cabo, Spotify tocando. Banda do Wi-Fi (2,4 ou 5 GHz): não informada.
- **Eco:** 61 pings e 61 ecos. RTT do emissor por segundo de 1,48 a 5,05 ms (média 1,88 ms), resumo com último 3,31 ms, média 2,05 ms e metade 1,02 ms. No receptor, RTT informado de 1,48 a 7,11 ms (média 1,95 ms). O Wi-Fi custou cerca de 1,4 ms a mais de RTT que o cabo.
- **Áudio:** 11995 recebidos, 0 perdidos, 0 fora de ordem, 0 esvaziamentos, 0 transbordamentos. Atraso do buffer de 25,0 a 30,9 ms, deriva -146. CPU do `SenderTest`: 2,27% de um núcleo. O Marcos relatou: **sem nenhum corte**.
- **Vida do emissor:** os mesmos tempos do cabo (Idle em t=65 s, RTT "não medido" em t=68 s, fora da lista em t=73 s).

### R2, dois emissores por 10 minutos (08/12/2026, 11:31)

- **Comandos:** PC `ReceiverTest.dll --segundos 605`; notebook, terminal 1 `SenderTest.dll 192.168.0.107 --segundos 600 --sem-mudo` com Spotify; terminal 2 `FakeSender.dll 192.168.0.107 --tom 440 --segundos 600`. Os dois emissores vieram do mesmo IP (192.168.0.162), portas diferentes: o registro os tratou como duas entradas.
- **Resultado do receptor:** emissores criados 2, expirados 0, rejeitados 0, inválidos 0, quadros limitados 0, ganho do limitador 1,000 o tempo todo. `SenderTest`: 119993 recebidos; `FakeSender`: 120000 recebidos; os dois com 0 perdidos, 0 fora de ordem, 0 esvaziamentos e 0 transbordamentos. Deriva corrigida: -3913 e -3927 quadros. Os dois emissores derivaram igual, inclusive o `FakeSender`, que não usa placa de áudio: a diferença está entre o relógio de saída do PC e o do notebook, e a causa (qual dos dois) não foi separada. Atraso do buffer: 25,5 a 31,0 ms (`SenderTest`) e 27,1 a 36,4 ms (`FakeSender`). Latência estimada na faixa de 60 a 63 ms.
- **Controle:** receptor, ecos enviados 1201, pings de emissor registrado 1199 e de desconhecido 2, 0 descartados pelo limite. `SenderTest`: 600/600 ecos, RTT médio 0,45 ms; `FakeSender`: 600/600, RTT médio 0,43 ms. RTT informado ao receptor de 0,24 a 5,57 ms e de 0,30 a 2,77 ms. CPU do `SenderTest`: 1,32% de um núcleo.
- **Cortes ouvidos:** não informado. O critério do plano é "sem cortes"; os contadores mostram zero perda, zero esvaziamento e zero transbordamento, mas isso não substitui a escuta.
- **Continua não verificado:** três ou mais emissores reais.

### R3, matar um emissor no meio (08/12/2026, 15:53)

- **R3a feito:** receptor `--segundos 305`; `SenderTest` com Spotify por 300 s e `FakeSender` com Ctrl+C aos 120,58 s (24116 blocos, 121 pings e 121 ecos).
- **O que o receptor mostrou:** o último pacote do `FakeSender` chegou em t=124 s; ele ficou Idle em t=126 s (2 s depois), o RTT informado dele voltou a "não medido" em t=128 s (4 s depois) e ele saiu da lista em t=134 s (10 s depois). Resumo: emissores criados 2, **expirados 1**. O `SenderTest` seguiu em 200 pacotes por segundo sem interrupção, 59993 recebidos, 0 perdidos, 0 esvaziamentos. Os contadores do resumo (criados 2, expirados 1) batem com o que o desenho prevê.
- **Rajada de rede antes da morte:** entre t=101 s e t=106 s os atrasos dos dois buffers subiram a 41,9 e 41,6 ms (RTT até 9,13 ms), sem perda nem esvaziamento, e voltaram sozinhos.
- **Controle:** ecos enviados 422, pings de emissor registrado 420 e de desconhecido 2. O `SenderTest` fechou com 300/300 ecos e RTT médio 0,57 ms.
- **Cortes ouvidos (a pergunta do R3: "o `SenderTest` segue sem cortes?"):** não informado.
- **R3b não está no documento do Marcos** (Ctrl+C no `SenderTest` com o `FakeSender` seguindo, e `--restaurar` se necessário). Fica sem registro.
- **Continua não verificado:** queda de rede no meio (cabo solto).

### R4, saída desaparece com o receptor tocando (08/12/2026, 16:02)

- **O que o Marcos fez e relatou:** o fone é o Attack Shark L80 Pro, por dongle 2,4 GHz. Ao desligar o fone pelo botão a saída continua "ligada" no Windows, então neste teste ele **desconectou o dongle**. Palavras dele: "ele rodou o chiado (como esperado) no alto falante".
- **Comandos:** PC `ReceiverTest.dll --segundos 305`; notebook `FakeSender.dll 192.168.0.107 --segundos 300` (60000 blocos, 60300 enviados, ecos 300/300, RTT médio 0,43 ms).
- **Receptor:** em t=63 s apareceram `[saída] NoOutput: saída fechada: mudança de dispositivo` e, na sequência, `[saída] Playing: Alto-falantes (Realtek(R) Audio), latência efetiva 30 ms`. Resumo: `aberturas 2`, 60000 recebidos, 0 perdidos, 0 esvaziamentos, 0 transbordamentos, 0 erros de recepção. O atraso do buffer foi de 33,1 para 25,0 ms na hora da troca (buffer reiniciado, como o desenho da D9 prevê).
- **Por que o dongle:** relato do Marcos (08/12/2026, depois do teste): neste fone, desligar pelo botão **não troca a saída** no Windows (ela continua "ligada"); só desconectar o dongle faz a saída sumir. Então o R4 com o dongle é a forma de exercer "a saída some", e o caso do botão não tem o que testar em troca de saída. O que o receptor faz com a saída "ligada" e muda (botão) não foi medido.
- **Não coberto por esta corrida:** o log mostra só uma mudança de dispositivo. Não aparece o fone voltando nem a saída religando no fone; o roteiro pedia "desligar, esperar 20 s, ligar". A volta ao fone continua não verificada.

### R5, trocar a saída padrão (08/12/2026, 16:10)

- **Comandos:** os mesmos do R4 (sem id da saída); `FakeSender` com 60000 blocos, ecos 300/300, RTT médio 0,49 ms.
- **O que o Marcos relatou:** "autofalante e fone funcionaram como o esperado".
- **Receptor:** uma troca em t=62 s (`NoOutput: saída fechada: mudança de dispositivo` e `Playing: Alto-falantes (Realtek(R) Audio)`), `aberturas 2`, 60000 recebidos, 0 perdidos, 0 esvaziamentos, 0 transbordamentos. O atraso do buffer foi de 33,2 para 30,0 ms na troca.
- **Não coberto:** o roteiro pedia a volta ao fone aos 120 s; o log mostra uma troca só, então a volta não aparece. Se houve corte audível na troca: não informado.

### R6, histograma do callback (08/12/2026, 16:19)

- **Corrida do R6:** PC com `Headset (L80PRO)`, 125 s, `FakeSender` por 120 s: 12495 leituras, `quadros pedidos de 480 a 1440`, <50 us 12483, <200 us 7, <1 ms 4, <5 ms 1, >=5 ms 0, **máxima 1033 us** (inclui a espera pelo lock dos buffers). Saída `Playing`, 1 abertura.
- **Mesma faixa nas outras corridas com o `Headset (L80PRO)`:** 7496 leituras e máxima 978 us (R1 cabo), 60489 leituras e máxima 955 us (R2), 180178 leituras e máxima 1006 us (R10). Em todas, 0 leituras de 5 ms ou mais e de 0 a 3 entre 1 e 5 ms (R3: 3). Isso responde à medição que a parte 2 deixou aberta, **para este dispositivo e esta máquina**: o callback durou menos de 50 us em mais de 99,9% das leituras, com poucos casos isolados entre 1 e 5 ms por corrida.
- **No fone Bluetooth do notebook (R7):** 6459 leituras, <50 us 6310, <200 us 144, <1 ms 2, <5 ms 3, máxima 1365 us. O Bluetooth teve mais leituras entre 50 e 200 us, ainda sem nenhuma acima de 5 ms. Mesma faixa de quadros pedidos (480 a 1440).
- **Continua não verificado:** outros dispositivos e drivers, sob carga de CPU alta.

### R7, dispositivo de 44100 Hz (08/12/2026, 16:26)

- **Montagem:** o receptor rodou no **notebook** (saída `Fone de Marcos (i2GO Air Buds 400 (Air Buds2.0))`, fixa pelo id; o roteiro o trata como o fone Bluetooth de 44,1 kHz da Etapa 1) e o `FakeSender` rodou no PC (192.168.0.162, `--segundos 60`). O comando `ReceiverTest.dll list` no notebook mostrou o fone com `formato do mix: 44100 Hz, 2 canais, 32 bits IeeeFloat` (e os alto-falantes Realtek, os `CABLE` e o fone marcado como padrão).
- **Resultado:** o dispositivo **abriu** (`Playing`, latência efetiva 30 ms, 1 abertura); o `FakeSender` mandou 12000 blocos e 61 pings (ecos 61/61, RTT médio 0,67 ms); receptor com 12000 recebidos, 0 perdidos, 1 esvaziamento (só no fim, quando o emissor parou), atraso do buffer de 29,9 a 30,0 ms, RTT informado de 0,35 a 6,88 ms. A regra `EarMerge UDP 45555` do notebook deixou o tráfego entrar.
- **O que o Marcos relatou:** "som limpo". Ele não disse explicitamente que o tom saiu em 440 Hz, sem ficar grave nem agudo, que é o que o roteiro pedia; "limpo" não responde isso. O item 3.4 (formato do dispositivo) fica como: abre e soa limpo em 44100 Hz, tom não conferido.
- **Continua não verificado:** a TV LG como saída; outro dispositivo de 44100 Hz.

### R8, Wi-Fi com `--alvo-ms` 30, 60, 100 e 150 (08/12/2026, 16:32 a 16:53)

Notebook no Wi-Fi (192.168.0.108), Spotify tocando, 180 s por corrida, PC no cabo. Em todas: 35995 recebidos, 0 perdidos, 0 fora de ordem, 0 atrasados, 0 ressincronizações, 181 ecos, erros de envio 0, callback com máxima de 949 a 991 us.

| `--alvo-ms` | Esvaziamentos | Transbordamentos | Deriva | Atraso do buffer (mín a máx) | Latência estimada (mín a máx) | RTT informado (mín a máx) | CPU do `SenderTest` |
|---|---|---|---|---|---|---|---|
| 30 | 0 | 0 | -880/+0 | 21,8 a 31,0 ms | 52,7 a 66,5 ms | 1,48 a 12,66 ms | resumo não colado |
| 60 | 0 | 0 | -1299/+0 | 57,3 a 61,0 ms | 88,5 a 92,8 ms | 1,33 a 6,92 ms | 2,43% |
| 100 | **4** | **434** | -1019/+576 | 98,3 a **489,9** ms | 129,4 a **761,8** ms | 1,53 a **626,82** ms | 2,29% |
| 150 | 0 | 0 | -1044/+3 | 150,0 a 160,9 ms | 181,2 a 196,8 ms | 1,42 a 12,71 ms | 2,98% |

- **Corrida de 30 ms:** o Marcos colou duas vezes o log do receptor, no lugar do resumo do `SenderTest`. Os números do emissor dessa corrida não existem; os do receptor estão na tabela.
- **Corrida de 100 ms, o que aconteceu:** entre t=99 s e t=108 s o Wi-Fi travou por cerca de 9 s. O RTT do emissor chegou a 204,62, 163,07, 277,10, 266,24, 182,64 e **626,82 ms**; os pacotes chegaram em rajada (de 85 a 290 por segundo no receptor, contra 200 normais), nenhum se perdeu pela sequência (0 perdidos), o atraso do buffer subiu a 489,9 ms, o buffer descartou o excesso (434 transbordamentos) e voltou a 100 ms em t=109 s. Os 4 esvaziamentos foram desse travamento. Os pings seguiram 181/181 (o ping não se perdeu, só atrasou). O resumo do emissor mostra "média 2,23 ms" no fim, que não carrega o pico.
- **Leitura:** nenhum alvo permitido (o limite do código é 200 ms) cobriria um travamento que levou o buffer a 490 ms, e ele só apareceu em 1 das 4 corridas, a de 100 ms, que não é a causa dele. As três corridas sem travamento (30, 60 e 150 ms) ficaram sem esvaziamento, então o dado **não separa** esses três alvos. O que ele sustenta: 30 ms bastou nesta rede, neste momento, em 3 minutos. Não é conclusão de que 30 ms basta em qualquer Wi-Fi.
- **Cortes ouvidos:** não informado para nenhuma das quatro corridas, inclusive a do travamento.
- **Latência estimada:** a mediana ficou em 59,9 ms (alvo 30), 90,5 ms (60), 135,1 ms (100) e 190,4 ms (150): cada 30 ms de alvo custa 30 ms de latência, mais cerca de 30 ms que não dependem do alvo (saída e metade do RTT).

### R9, Idle e Disconnected (08/12/2026, 17:02)

- **Comandos:** PC `ReceiverTest.dll --segundos 180`; notebook `SenderTest.dll 192.168.0.107 --segundos 180 --sem-mudo`, com Spotify. O `SenderTest` foi fechado com Ctrl+C aos 103,23 s.
- **Tempos medidos (do log do receptor, resolução de 1 s; o Marcos não passou os tempos do cronômetro):**

| Etapa do roteiro | O que aconteceu | Tempo |
|---|---|---|
| (1) Pausa no Spotify | último pacote de áudio em t=25 s; **Idle em t=27 s** | 2 s |
| (2) Silêncio de mais de 10 s | seguiu **Idle por 40 s** (t=27 a t=66 s), com RTT informado válido (0,45 a 1,36 ms) e sem virar Disconnected nem sair da lista; o áudio voltou em t=67 s e o estado voltou a **Active** na hora | 40 s sem sair |
| (3) Ctrl+C no `SenderTest` | último pacote de áudio em t=107 s; Idle em t=109 s; RTT informado "não medido" em t=111 s; lista de emissores vazia em t=118 s | 2 s, 4 s e 11 s |

- **Emissor, resumo:** 20642 blocos capturados, 12517 enviados (12413 de áudio mais 104 pings), **8229 não enviados por ociosidade** (silêncio do Spotify), 0 erros de envio, ecos 104/104, RTT médio 0,71 ms. Receptor: 12413 recebidos, 0 perdidos, emissores criados 1 e expirados 1, ecos enviados 104.
- **O que isso diz para a calibração:** o ping manteve o emissor vivo e visível como Idle durante os 40 s de silêncio, sem Disconnected, e o app não o removeu. Depois do Ctrl+C a saída da lista levou 10 a 11 s depois do último áudio, em linha com `DisconnectedAfterSeconds` de 10 s. O estado `Disconnected` em si nunca apareceu na tela: a entrada sai da lista ao chegar nele.
- **Continua não verificado:** pausas curtas de música (menos de 2 s) para ver se o Idle pisca; o `Idle` com o PC do emissor em silêncio por muito mais que 40 s.

### R10, deriva real de 30 minutos em cabo (08/12/2026, 17:08)

- **Comandos:** PC `ReceiverTest.dll --segundos 1802`; notebook (cabo) `SenderTest.dll 192.168.0.107 --segundos 1800 --sem-mudo` com Spotify, `SenderTest` real (não o `FakeSender`).
- **Resultado do receptor:** 359993 recebidos (359993 capturados no emissor), **0 perdidos**, 0 fora de ordem, 0 atrasados, 0 transbordamentos, 0 ressincronizações, 0 erros de recepção, e **0 esvaziamentos durante a corrida** (o único é o do fim, t=1802 s, quando o emissor parou). Deriva corrigida: -12100/+0 quadros. Atraso do buffer de 26,9 a 31,0 ms ao longo de toda a corrida.

| Tempo | Atraso do buffer | Deriva acumulada | RTT informado | Latência estimada |
|---|---|---|---|---|
| 300 s | 30,0 ms | -1947 | 1,26 ms | 60,6 ms |
| 600 s | 30,2 ms | -3942 | 0,50 ms | 60,4 ms |
| 900 s | 29,1 ms | -6011 | 1,01 ms | 59,6 ms |
| 1200 s | 30,7 ms | -7940 | 1,17 ms | 61,3 ms |
| 1500 s | 29,4 ms | -10025 | 0,39 ms | 59,6 ms |
| 1800 s | 28,2 ms | -12100 | 0,44 ms | 58,4 ms |

- **Leitura:** a taxa de correção ficou estável (cerca de 6,7 quadros por segundo, o que dá cerca de 140 ppm de diferença entre o relógio do notebook e o do PC; conta feita a partir de 12100 quadros em 1800 s). O atraso **não subiu**: na Etapa 2 o atraso crescia cerca de 8 ms por minuto e chegou a 100 ms (o limite) em 9,7 min; aqui ficou entre 26,9 e 31,0 ms durante 30 minutos. O item 3.3 (deriva) deixa de ser só "provado em relógio virtual": em cabo, com este par de máquinas, 30 minutos, ficou estável.
- **Emissor:** 1800 pings e 1800 ecos, RTT por segundo de 0,31 a 1,75 ms (média 0,63 ms); CPU do `SenderTest` 2,56% de um núcleo (46,1 s em 1800 s); callback do receptor com 180178 leituras e máxima 1006 us.
- **Cortes ouvidos:** não informado.
- **Continua não verificado:** deriva em Wi-Fi por 30 minutos, outro par de máquinas, mais de 30 minutos.

### R11 (opcional), rede degradada, substituto parcial (08/12/2026, 17:41 e 17:43)

- **`clumsy` não foi usado.** Só o substituto parcial com o `FakeSender` foi feito, como o roteiro previa; `--perda` e `--jitter-ms` afetam só os pacotes de áudio, num sentido, e o ping e o eco não sofrem perda (eco 61/61 nas duas).
- **Corrida 1, `--perda 1 --jitter-ms 20 --semente 1` (60 s):** o `FakeSender` simulou 138 perdidos e mandou 11923 pacotes; receptor com 11862 recebidos, **138 perdidos (1,150%)**, **4005 fora de ordem** (o jitter de 20 ms reordenou os pacotes), 0 atrasados, 0 transbordamentos, 1 esvaziamento (só no fim), atraso do buffer de 24,8 a 30,9 ms, deriva -152.
- **Corrida 2, `--perda 5 --semente 1` (60 s):** simulou 639 perdidos e mandou 11422; receptor com 11361 recebidos, **639 perdidos (5,325%)**, 0 fora de ordem, 0 transbordamentos, 1 esvaziamento (só no fim), atraso do buffer de 29,1 a 34,8 ms, deriva 0.
- **Leitura:** a perda contada pelo receptor bate com a perda simulada nas duas corridas (138 e 639), e o buffer não esvaziou durante a perda nem durante o jitter de 20 ms.
- **Cortes ouvidos** com 1% e 5% de perda: não informado.

### R3b, matar o `SenderTest` com o `FakeSender` seguindo (08/12/2026, 18:31)

- **Comandos:** PC `ReceiverTest.dll --segundos 305`; notebook, janela 1 `SenderTest.dll 192.168.0.107 --segundos 300 --sem-mudo` (Spotify) e janela 2 `FakeSender.dll 192.168.0.107 --tom 440 --segundos 300`; Ctrl+C na janela 1 aos 133,76 s. Em cabo.
- **O que o receptor mostrou:** o último pacote de áudio do `SenderTest` foi em t=137 s (26745 recebidos, 134 pings e 134 ecos, RTT médio 0,37 ms). **Idle em t=139 s (2 s depois), RTT informado "não medido" em t=141 s (4 s), saída da lista em t=147 s (10 s).** Resumo: emissores criados 2, **expirados 1**. Os mesmos tempos do R3a.
- **O `FakeSender`:** seguiu em 200 pacotes por segundo depois da saída do outro (198 a 203 por segundo até o fim), 60000 recebidos, 0 perdidos, 0 fora de ordem, 0 atrasados, 0 transbordamentos, eco 300/300, RTT médio 0,41 ms. O único esvaziamento (t=304 s) é do fim do `FakeSender`. Atraso do buffer de 24,8 a 31,3 ms.
- **Linha do segundo sem número negativo:** em t=147 s, quando o emissor saiu, a linha do receptor mostrou `recebidos 202`. A correção do PR #50 funcionou numa corrida real.
- **Limitador:** o resumo mostra `quadros limitados 68241` (nos R2 e R3a foi 0). O ganho mostrado a cada segundo ficou em 1,000, exceto 0,999 em t=108 s. Música e apito somados passaram do limite de 16 bits em alguns picos (cerca de 0,5% dos 14,6 milhões de quadros). O resultado depende da música e do volume; se o limitador soou, não foi informado.
- **Cortes ouvidos (a pergunta do teste: "o apito seguiu sem corte?"):** não informado.
- **Fecha o R3.** Continua não verificado: queda de rede no meio (cabo solto).

### Escuta de cortes no Wi-Fi, `--alvo-ms` 30 e 60 (08/12/2026, 18:40 e 18:44)

Notebook no Wi-Fi (192.168.0.108), PC no cabo, Spotify, 240 s por corrida. Banda do Wi-Fi (2,4 ou 5 GHz): não informada. Nas duas: 0 perdidos, 0 fora de ordem, 0 atrasados, 0 ressincronizações, ecos 241/241, erros de envio 0, callback com máxima de 948 e 1107 us (nenhuma leitura de 5 ms ou mais).

| `--alvo-ms` | Recebidos | Esvaziamentos | Transbordamentos | Deriva | Atraso do buffer (mín a máx) | RTT informado (mín a máx, média) | CPU do `SenderTest` |
|---|---|---|---|---|---|---|---|
| 30 | 47976 | 1 (t=49 s, mais 1 no fim) | 0 | -149/+3086 | 16,1 a 35,7 ms | 1,34 a 12,07 ms, média 2,15 ms | 1,84% |
| 60 | 47995 | 4 (t=40 a 46 s, mais 1 no fim) | **438** | -1241/+631 | 52,1 a **597,2** ms | 1,38 a **588,68** ms, média 10,30 ms | 1,83% |

- **Corrida de 30 ms:** o atraso do buffer ficou abaixo do alvo (de 16 a 19 ms) por volta de t=37 a 39 s e de t=48 a 53 s, sem travamento de rede (os pacotes seguiram em 196 a 203 por segundo e o RTT em 1,6 a 4,3 ms). Aos 49 s houve **1 esvaziamento** real, e o buffer recuperou repetindo 3086 quadros ao todo (deriva `+3086`, contra -149). Perto do fim (t=211 a 222 s) o atraso subiu a 35,7 ms. **É o primeiro esvaziamento a 30 ms em Wi-Fi; no R8 e no R1 Wi-Fi tinham sido 0.** Se foi audível: não informado.
- **Corrida de 60 ms:** de t=40 a t=50 s o Wi-Fi travou cerca de 10 s (RTT de 27,42 a 588,68 ms, pacotes em rajada de 107 a 264 por segundo). O buffer foi a 315 ms e a 597,2 ms, descartou o excesso (438 transbordamentos) e voltou a cerca de 54 ms em t=50 s. Nenhum pacote se perdeu pela sequência. É o mesmo tipo de travamento do R8 a 100 ms (aquele em t=99 a 108 s): travamentos de 9 a 10 s apareceram em 2 de 7 corridas de Wi-Fi de alvo diferente, e nenhum alvo até 200 ms os cobriria.
- **Cortes ouvidos nas duas corridas:** não informado. Era a pergunta deste teste e **fica sem resposta**.
- **Continua não verificado:** outra rede ou roteador, banda do Wi-Fi, a escuta nos outros testes.

### Para calibrar (proposta, a decisão é do Marcos)

Nada foi alterado no código: as constantes seguem `IdleAfterSeconds` 2, `DisconnectedAfterSeconds` 10 e `--alvo-ms` 30. O que os dados dizem:

- **`IdleAfterSeconds` (2 s):** nos três testes o Idle apareceu 2 s depois do último pacote de áudio (R1, R3, R9) e o emissor voltou a Active na hora quando o áudio voltou (R9, após 40 s). Os dados não contradizem os 2 s. O que falta: pausa curta de música.
- **`DisconnectedAfterSeconds` (10 s):** a saída da lista levou 10 s (R1, R3) e 11 s (R9) depois do último pacote, e o RTT voltou a "não medido" em 4 a 5 s. Não há dado que peça mudar os 10 s.
- **`--alvo-ms` padrão:** 30 ms ficou sem esvaziamento em cabo (R10, 30 minutos), em Wi-Fi no R1 e no R8 (3 minutos) e com 5% de perda simulada (R11), **mas teve 1 esvaziamento em 4 minutos de Wi-Fi na escuta de cortes (t=49 s)**. Com 60 ms essa mesma corrida teve 4 esvaziamentos, por um travamento do Wi-Fi que nenhum alvo cobre. Os dados continuam sem separar 30 de 60 ms; o 1 esvaziamento a 30 ms só tem peso se foi audível, e isso não foi informado. O único evento ruim (o travamento de 9 s do R8 a 100 ms) não seria coberto por nenhum alvo.
- **Decisões do Marcos (08/12/2026, depois dos dados acima):** (1) manter `IdleAfterSeconds` 2, `DisconnectedAfterSeconds` 10 e `--alvo-ms` 30; (2) o emissor que ficou em silêncio desde antes de o receptor abrir não aparece na lista (item 3 da revisão do PR #47) e fica como limite conhecido, sem mudar a D5; (3) o mixer próprio com limitador está ratificado (ganho 1,000 e 0 quadros limitados nos R2 a R10). Nada disso muda código.
- **Teste de alocação instável, estabilizado (PR #52):** o CI da `develop` falhou uma vez em `SenderRegistryTests.Zero_alocacao_por_pacote_com_emissores_ja_criados` (6560 bytes, esperado 0), sem relação com a mudança do commit. Os 9 testes antigos de alocação passaram a medir dentro do `AllocationProbe`; 10 execuções seguidas verdes e a mutação (`new byte[16]` no laço) ainda falha. A causa da instabilidade continua sem prova.
- **Defeito do `ReceiverTest`, corrigido (PR #50):** a linha do segundo em que o emissor sai da lista mostrava `recebidos` negativo (`-11995` no R1 cabo e Wi-Fi, `-23917` no R3), porque o total por segundo somava só os emissores da lista. Agora o delta sai de cada emissor e o total é acumulado. Verificado só em smoke local, sem rodar os testes reais de novo; as corridas acima são anteriores.

## Não verificado

- Cortes **ouvidos** em R2, R3a, R3b, R8, R9, R10, R11 e na escuta de cortes do Wi-Fi (30 e 60 ms): os documentos do Marcos trazem só a saída dos terminais, sem dizer se houve corte. Só o R1 Wi-Fi tem o relato "sem nenhum corte". Os contadores (perdidos, esvaziamentos, transbordamentos) ficaram em zero, exceto onde está dito, mas isso não substitui a escuta.
- Limitador no R3b: 68241 quadros limitados com música e tom somados; se soou, não foi informado.
- R4 e R5: a **volta ao fone** depois da troca de saída não aparece no log (uma troca só, `aberturas 2`). O R4 foi feito desconectando o dongle: neste fone o botão não troca a saída (relato do Marcos), então o caso do botão não foi medido.
- R7: o tom certo (440 Hz) em 44100 Hz não foi dito explicitamente ("som limpo"). A TV LG como saída não foi testada.
- R8: só uma rede, uma banda não informada e 3 minutos por alvo; o resumo do emissor da corrida de 30 ms não foi colado. O travamento de ~9 s do Wi-Fi na corrida de 100 ms mostra o que acontece com o buffer, mas só apareceu uma vez.
- R9: os tempos vêm do log do receptor (1 s de resolução); pausa curta de música (menos de 2 s) e Idle com mais de 40 s não foram testados.
- R10: deriva só em cabo, 30 minutos, um par de máquinas. Deriva em Wi-Fi por 30 minutos não foi medida.
- R11: o `clumsy` não foi usado; só o substituto parcial (perda e jitter nos pacotes de áudio, num sentido). Perda no ping e no sentido de volta não foi simulada. Correção (08/12/2026, depois dos testes): este documento dizia que o `clumsy` não estava instalado, o que estava errado. Conferido no `NOTEBOOK-MARCOS`: `clumsy` 0.3 instalado (winget `Jagt.Clumsy`, atalho em `%LOCALAPPDATA%\Microsoft\WinGet\Links`). No PC não foi verificado.
- Driver de áudio do notebook e do PC, banda do Wi-Fi (2,4 ou 5 GHz), outra rede ou roteador, perfil de rede Público, três ou mais emissores reais.
- A explicação do primeiro R1 para a correção de deriva começar "6 ms acima do alvo" não bate com a repetição do R1 (a correção começou no alvo): não investigada.
- Se o Windows mostra aviso de firewall quando o `SenderTest` liga o soquete (`Any:0`) pela primeira vez.
- Receptor com várias interfaces respondendo por outro IP; origem não IPv4 (descartada por desenho, sem teste de rede).
- A calibração de `IdleAfterSeconds`, `DisconnectedAfterSeconds` e do `--alvo-ms` padrão: os dados estão em "Para calibrar", a decisão é do Marcos.
- Defeito do `ReceiverTest` (linha do segundo com `recebidos` negativo quando o emissor sai da lista): corrigido em 08/12/2026 (PR #50), com smoke local; as corridas deste documento são anteriores à correção.
- A causa da instabilidade dos testes de alocação antigos (hipótese do GC em paralelo não foi provada).
