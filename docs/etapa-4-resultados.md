# Etapa 4, parte 1: microfone de retorno no Core e na rede

Data: 08/12/2026. Máquina: `Notebook-Marcos`. Windows 10.0.26300. Driver de áudio: não se aplica, **sem dispositivo de áudio aberto** (nada desta parte toca em áudio real, e o `SenderTest` não foi rodado). Tudo abaixo vem de comandos rodados nesta máquina em 08/12/2026, em `127.0.0.1`.

## O que foi entregue

| Item do plano | Situação | Arquivos |
|---|---|---|
| 4.1 Captura do microfone (`WasapiCapture`), lista de microfones, reação a entrada e saída de dispositivos | **fica para a parte 2** | |
| 4.1 Conversão para PCM 16 bits em blocos de 5 ms | feito (reaproveita o `PcmBlockFragmenter`, entrada float 48000 Hz estéreo, sem reamostragem nem downmix: D6) | `MicrophoneReturn.cs` |
| 4.1 Medidor de nível e mudo, com teste | feito no Core; o mudo não envia e avança só o timestamp (D5) | `MicrophoneReturn.cs`, `MicrophoneReturnTests.cs` |
| 4.2 Canal 2 com sequência e timestamp próprios | feito, por emissor | `MicrophoneRoute.cs` |
| 4.2 Envio só aos emissores com a chave ligada, chave desligada por padrão, ligar e desligar sem reiniciar | feito | `SenderRegistry.cs`, `MicrophoneReturn.cs` |
| 4.2 Sem chave ligada o microfone não é capturado | o Core expõe `AnyMicrophoneEnabled` e o evento; **abrir ou não o microfone é da parte 2** | `SenderRegistry.cs` |
| 4.2 Indicador visível | no Core: `MicrophoneReturn.IsSending`; no console, uma linha por segundo (ENVIANDO, MUDO ou parado, e para quem). A interface é da Etapa 6 | `MicrophoneReturn.cs`, `tools/ReceiverTest` |
| 4.3 Canal 2 só do IP e da porta do destino, o resto descartado e contado | feito | `UdpAudioSender.cs` |
| 4.3 Jitter buffer do microfone de 20 ms | feito (`UdpAudioSender.Microphone`); **ler o buffer é da parte 2** | `UdpAudioSender.cs` |
| 4.3 "CABLE Input", `WasapiPlayerBuilder`, recusa se for o padrão | **fica para a parte 2** | |
| 4.4, 4.5, 4.6 | fora desta parte | |

## Decisões implementadas

- **D1 (reabre a D5 da Etapa 3, decisão do Marcos em 08/12/2026):** ping válido de chave desconhecida cria a entrada. Ela aparece como Idle, não conta esvaziamento nem perda, ocupa um dos 8 lugares (o 9º é rejeitado e contado em `Rejected`), expira em 10 s sem ping nem áudio e, quando o áudio chega, usa o mesmo `JitterBuffer` com pré-enchimento normal. Conferido no código: o `JitterBuffer` nunca alimentado fica sem âncora e sem pré-enchimento, então `Read` escreve silêncio exato (`WriteFrame` com `_silentRun` inicial igual a `FadeFrames`), não conta esvaziamento (`playing` é falso) e o estado inicial da máquina é Disconnected, que `GetSnapshots` mostra como Idle por causa do ping recente. O `Mixer` soma zeros (provado bit a bit contra um registro sem essa entrada). Eco no lugar de ping, tipo desconhecido e payload de tamanho errado não criam nada.
- **D2:** `MicrophoneRoute` por entrada, desligada ao nascer. Entrada que expira tem a rota desligada na saída e volta como outra entrada, desligada. Sem persistência.
- **D4:** `AnyMicrophoneEnabled` e `AnyMicrophoneEnabledChanged`, também quando a última entrada ligada expira. O aviso sai fora do lock, e avisos de threads diferentes podem chegar fora de ordem: o tratador relê a propriedade.
- **D3:** o `MicrophoneReturn` monta o pacote no Core; o `UdpAudioReceiver.SendTo` só envia, pelo mesmo soquete e porta da escuta, ao IP e à porta de origem do emissor. A verificação da chave e o envio ficam sob o lock da rota, e `SetMicrophone` usa o mesmo lock: quando `SetMicrophone(chave, false)` volta, nenhum bloco novo sai, nem um que a captura já estivesse montando (teste com a captura rodando em outra thread). Erro de envio é contado e nunca lançado, desfaz a sequência (D2 da Etapa 2) e não desfaz o timestamp.
- **D5:** mudo não envia e avança só o timestamp (`SkipBlock`). O `LevelMeter.Measure` é puro, então o medidor segue medindo com o mudo ligado, sem mudança na classe; a interface decide como mostrar.
- **D7:** `UdpAudioSender` aceita o canal 2 só do destino e entrega ao `Microphone` (alvo de 20 ms). Outra origem continua em `DiscardedReceived`.

Ordem dos locks: `SenderRegistry._gate`, depois `MicrophoneRoute._gate`, depois o envio (`UdpAudioReceiver._sendGate`). A captura nunca pega o lock do registro com o da rota na mão, então não há ciclo. Efeito conhecido: `SetMicrophone` e a varredura esperam o `SendTo` em andamento da captura (um envio UDP, microssegundos); se um envio travasse, a thread de recepção ficaria esperando junto. Não observado.

## Testes

Antes: 334 testes. Depois: **367** (33 novos), build com 0 avisos e 0 erros.

| Arquivo | Testes | Cobre |
|---|---|---|
| `SenderRegistryMicrophoneTests` | 14 | ping cria entrada Idle sem esvaziamento nem perda; mixer em silêncio exato e bit a bit igual ao registro sem a entrada; áudio depois do ping na mesma entrada; expiração aos 10 s e um tick antes; 9º rejeitado; ping inválido não cria; chave nasce desligada; volta desligada depois de expirar; aviso (inclusive por expiração); concorrência entre ligar, expirar e criar |
| `MicrophoneReturnTests` | 12 | sem chave, zero pacotes; só os ligados, com o endereço certo; canal 2, 960 bytes de payload; sequência por emissor sem salto; mudo; erro de envio; medidor; pedaços de qualquer tamanho; zero alocação por bloco (`AllocationProbe`, 10 mil blocos, 8 emissores, e com o mudo); nenhum bloco depois de desligar a chave ou de a entrada expirar, com a captura em outra thread |
| `MicrophoneNetworkTests` | 7 | o canal 2 sai da porta do receptor e chega ao emissor (e o buffer de 20 ms entrega os quadros); sem chave nada chega; só o emissor com a chave ligada recebe; outra origem descartada e contada; payload hostil sem exceção; `Dispose` com envio em andamento; pacote maior que um datagrama |

### Testes antigos alterados de propósito (D1)

Em `SenderRegistryControlTests`:
1. `Ping_de_chave_desconhecida_nao_cria_entrada_nao_ocupa_lugar_e_nao_conta_como_rejeitado` virou `Ping_de_chave_desconhecida_com_o_registro_cheio_e_rejeitado_e_contado_como_o_audio_do_nono`: com o registro cheio o ping do 9º agora conta em `Rejected`, e `ControlUnknownSender` continua em 1.
2. `IgnoredChannel_conta_so_o_microfone_e_o_controle_tem_contadores_proprios`: o ping de chave nova agora devolve verdadeiro e o registro termina com 2 entradas (antes 1).

O teste de concorrência `Recepcao_com_audio_e_ping_criando_e_removendo_...` não precisou mudar.

## Mutações

Uma por vez, `git restore` depois (árvore limpa conferida):

| Mutação | Testes que caíram |
|---|---|
| chave nascendo ligada | 7 |
| envio ignorando a chave | 6 |
| emissor aceitando canal 2 de qualquer origem | 1 (`Canal_2_de_outra_origem_e_descartado_e_contado_...`) |
| ping desconhecido sem criar entrada | 11 |
| mudo enviando | 1 (`Mudo_nao_envia_nada_e_avanca_so_o_timestamp`) |

## Smoke local (não é teste real)

`--sem-audio`, em `127.0.0.1`, portas 45601 a 45603, sem dispositivo de áudio. Comandos (receptor e emissores em paralelo, a partir da raiz do repositório):

1. `ReceiverTest.dll 45601 --sem-audio --segundos 12 --mic-tom 440 --mic-todos` com dois `FakeSender.dll 127.0.0.1 45601 --segundos 8` (tons 300 e 500 Hz): o receptor criou 2 emissores, enviou 4218 pacotes de canal 2 (2109 a cada um) com 0 erros de envio; cada `FakeSender` recebeu 1599 pacotes de canal 2, 0 perdidos pela sequência (rodou 8 s, o receptor 12 s, por isso os números diferem).
2. `ReceiverTest.dll 45602 --sem-audio --segundos 9 --mic-tom 440 --mic-todos` com um `FakeSender.dll 127.0.0.1 45602 --segundos 6 --so-controle`: a entrada nasceu do ping, ficou Idle com 0 recebidos de áudio, e o `FakeSender` recebeu 1203 pacotes de canal 2, 0 perdidos.
3. `ReceiverTest.dll 45603 --sem-audio --segundos 8 --mic-tom 440` (sem `--mic-todos`) com dois `FakeSender` com áudio: 0 pacotes de canal 2 enviados pelo receptor, 0 recebidos em cada `FakeSender`, e nenhuma linha "ENVIANDO".

## Não verificado

- Tudo que depende de áudio real: captura do microfone, `CABLE Input`, o `JitterBuffer` do microfone sendo lido por uma saída, latência da voz, eco e laço (partes 2 e 3).
- Tráfego do canal 2 entre duas máquinas, em cabo e em Wi-Fi: só `127.0.0.1`.
- O laço de teclas do `ReceiverTest` (1 a 8 e M) com teclado de verdade: as teclas **não foram exercitadas** (o smoke foi disparado por um shell de automação, e não verifiquei se a entrada estava redirecionada). O laço trata `InvalidOperationException` e `IOException` do console e não roda com a entrada redirecionada.
- Lock da rota sob um `SendTo` lento (rede real com o buffer de envio cheio).
- Ritmo de 5 ms do tom sintético do `ReceiverTest`: usa `Thread.Sleep(1)` com relógio absoluto, e o temporizador padrão do Windows (15,6 ms) pode entregar os blocos em rajadas; não medido.

## Riscos

- **Sem pareamento:** quem está na rede e manda um ping válido aparece na lista; se o usuário ligar a chave dele, ele recebe o microfone. A chave nasce desligada, é por emissor e some quando a entrada expira, mas nada prova quem é o emissor além de IP e porta.
- **Lugares:** 8 pings forjados com portas diferentes ocupam os 8 lugares até expirarem (10 s sem ping); enquanto isso um emissor real é rejeitado e contado.
- Ping forjado mantém uma entrada viva (já era assim para entradas com áudio).

## O que a parte 2 precisa saber

- Abrir o microfone só quando `registry.AnyMicrophoneEnabled` for verdadeiro e fechar quando virar falso (assinar `AnyMicrophoneEnabledChanged` e reler a propriedade; o aviso roda na thread que causou a mudança, que pode ser a de recepção, então não bloquear nem abrir dispositivo dentro dele).
- Alimentar `MicrophoneReturn.Write` com float 48000 Hz estéreo entrelaçado, só da thread de captura; se o microfone vier mono ou em outra taxa, a conversão fica antes (D6: o Core não converte).
- Criar `new MicrophoneReturn(registry, receiver.SendTo)`.
- Ler o buffer do emissor: `UdpAudioSender.Microphone.Read(destino, Stopwatch.GetTimestamp())` na thread da saída do `CABLE Input`; ele devolve silêncio quando não há áudio.
- O `JitterBuffer` do microfone nunca é reiniciado pelo `UdpAudioSender`; chamar `Microphone.Restart()` ao reabrir a saída, como o `RestartAll` faz no receptor.
- Linhas para o cofre (Marcos registra, o cofre é só leitura para o Claude): Arquitetura, D5 da Etapa 3 reaberta (ping de chave desconhecida cria entrada Idle); Etapa 4, itens 4.1 (conversão, medidor, mudo), 4.2 (todos menos o indicador visual, que é da Etapa 6) e 4.3 (canal 2 só do destino e jitter buffer de 20 ms) feitos no Core e na rede; Riscos, o ping sem pareamento e os 8 lugares.
