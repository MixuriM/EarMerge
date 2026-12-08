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
