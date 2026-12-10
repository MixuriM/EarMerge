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

# Etapa 4, parte 2: captura do microfone e saída no CABLE Input

Data: 09/12/2026. Máquina: `Notebook-Marcos`. Windows 10.0.26300. Driver de áudio: Realtek High Definition Audio 6.0.9500.1 (lido no Windows). **Nenhum microfone nem saída foi aberto** e o `SenderTest` não foi rodado: só `ReceiverTest mics`, `ReceiverTest list`, o smoke local `--sem-audio --mic-tom` da parte 1 e as recusas de uso. Tudo o que depende de dispositivo real está em "Não verificado" e no roteiro M1 a M7, que é do Marcos.

## O que foi entregue (parte 2)

| Item do plano | Situação | Arquivos |
|---|---|---|
| 4.1 Captura do microfone no PC, modo compartilhado | feito no código, **não verificado em microfone real** | `MicrophoneCapture.cs` |
| 4.1 Listar microfones, com o do sistema como padrão | feito e rodado (`ReceiverTest mics`) | `MicrophoneDeviceInfo.cs`, `AudioEndpoints.cs` |
| 4.1 Reagir à entrada e saída de dispositivos | feito no código (observador + política), **não verificado** | `MicrophoneController.cs`, `DefaultOutputWatcher.cs`, `MicrophoneCapturePolicy.cs` |
| 4.2 Sem chave ligada o microfone não é capturado | feito no código e na política (testada); **não verificado com o indicador do Windows** (M4) | `MicrophoneController.cs`, `MicrophoneCapturePolicy.cs` |
| 4.2 Indicador visível | continua só a linha por segundo; a interface é da Etapa 6 | `tools/ReceiverTest` |
| 4.3 Localizar o "CABLE Input" por trecho do nome | feito e testado; `list` mostra os nomes reais desta máquina | `VirtualCable.cs`, `VirtualCableTests.cs` |
| 4.3 Saída compartilhada no "CABLE Input", latência de 20 a 30 ms | feito no código: reaproveita `AudioOutput` e `PcmPlayer` com id fixo (30 ms pedidos); **latência efetiva não verificada** | `MicrophoneReturnPlayback.cs` |
| 4.3 Nunca o padrão; recusar se o "CABLE Input" for o padrão | feito e testado no Core (três papéis); **não verificado com o Windows** (M6) | `VirtualCable.cs`, `MicrophoneReturnPlayback.cs`, `DefaultOutputWatcher.cs` |
| 4.4 Função que informa se Input e Output existem | feito e testado (`VirtualCable.Scan`) | `VirtualCable.cs` |
| 4.4 Página oficial e texto de uma frase | feito (constantes); o console não abre o navegador | `VirtualCable.cs` |
| 4.4 Botão "Ativar microfone", rechecar ao voltar o foco, instruções finais | **Etapa 6** (interface) | |
| Chamada real, eco, laço medido, latência | **parte 3** | |

## Escolhas e decisões implementadas

- **API de captura (D1, D2):** `WasapiRecorderBuilder` (`WithDevice`, `WithSharedMode`, `WithEventSync`, `WithFormat` float 48000 Hz estéreo). Fontes: `Docs/WasapiRecorder.md` do NAudio v3.3.0 (via Context7: "in shared mode engine converts format you request via `WithFormat`") e o XML do pacote restaurado (`WithFormat`: "In shared mode with AutoConvertPcm, the engine will convert to this format"). `WasapiCapture` está obsoleta no 3.3.0: uma sonda de compilação fora do repositório deu `CS0618` ("Use WasapiRecorderBuilder create a WasapiRecorder instead"). O Windows converte; não há reamostrador nem downmix. Se o microfone não aceitar o formato, a abertura falha com mensagem, conta como falha e o app segue.
- **Microfone padrão:** papel Console da entrada, ou um id fixo.
- **Política de abertura (`MicrophoneCapturePolicy`, Core):** abre só com chave ligada e fecha na hora que a última desliga. Falha de abertura não tem temporizador: só o aviso do Windows ou desligar e ligar a chave liberam outra tentativa, nunca antes de 500 ms da falha. Captura que para sozinha depois de 2000 ms de vida reabre depois de 500 ms; antes disso conta como falha. **Os 500 ms e os 2000 ms são escolha minha, sem medição.**
- **Thread:** o laço do `MicrophoneController` é o único que abre e fecha o dispositivo. Os avisos do registro e do Windows só sinalizam e o laço relê `AnyMicrophoneEnabled` (aviso fora de ordem ou repetido dá o mesmo resultado). O `Dispose` espera até 3 s. Com a entrada padrão, uma mudança do padrão fecha e reabre no novo.
- **Silêncio sinalizado pelo Windows:** quando o buffer vem marcado como silencioso o conteúdo não vale, então entram zeros do mesmo tamanho e o tempo segue contínuo.
- **Saída do retorno (D5, D7):** `MicrophoneReturnPlayback` relê saídas, entradas e os três papéis padrão a cada aviso e pede a decisão a `VirtualCable.Decide`. `Play` abre `AudioOutput` com o id fixo do "CABLE Input" e `Microphone.Restart` antes de cada abertura; `RefusedLoop` e `NoCable` fecham a saída. **Falha ao ler os dispositivos fecha a saída** ("não sei" nunca vira "sem padrão"); só o erro "elemento não encontrado" (0x80070490) vira "sem padrão neste papel".
- **`DefaultOutputWatcher`:** agora avisa de qualquer fluxo e papel e também de remoção de dispositivo (antes só saída Multimedia, chegada e mudança de estado). Os outros consumidores (`AudioOutput`, `OutputMuteGuard`) releem o estado e ignoram o aviso que não lhes diz respeito; o guarda já era chamado em qualquer mudança de estado. O nome da classe não mudou.
- **`UdpAudioSender`:** terceiro parâmetro opcional `microphoneTargetMs` (padrão 20, de 5 a 200) para o `--mic-alvo-ms`.
- **Conflito entre o cofre e o prompt:** o item 4.1 do cofre cita `WasapiCapture` (obsoleta); foi usada a `WasapiRecorder`. O item 4.4 do cofre fala em "abrir a página ou o instalador oficial": o código só aponta a página oficial (`https://vb-audio.com/Cable/`), conforme o `CLAUDE.md`; nenhum instalador é baixado, embutido ou executado.

## Testes

| | Total | Observação |
|---|---|---|
| Antes (linha base na `develop`) | 367 | 0 avisos, 0 erros |
| Depois | 407 | +40: 18 em `VirtualCableTests`, 17 em `MicrophoneCapturePolicyTests`, 5 em `MicrophoneNetworkTests` |

A sonda de alocação da parte 1 (`MicrophoneReturnTests.Zero_alocacao_por_bloco_em_regime_com_oito_emissores_ligados`) falhou uma vez numa rodada completa e passou em seguida isolada e em mais três rodadas completas; o comentário do `AllocationProbe` já registra essa instabilidade (causa provável, não provada). O `MicrophoneController` e o `MicrophoneReturnPlayback` não têm teste automatizado porque dependem do Windows e o projeto de testes é `net10.0`: o que é decisão foi para o Core e está testado, o resto é do roteiro abaixo.

## Rodado nesta máquina

- `ReceiverTest mics`: `CABLE Output (VB-Audio Virtual Cable)` (48000 Hz, 2 canais, 32 bits) e `* Grupo de microfones (Realtek(R) Audio)` (48000 Hz, 2 canais, 32 bits, entrada padrão).
- `ReceiverTest list`: `* Alto-falantes (Realtek(R) Audio)`, `CABLE In 16ch (VB-Audio Virtual Cable)` e `CABLE Input (VB-Audio Virtual Cable)`, os três a 48000 Hz, 2 canais, 32 bits IeeeFloat. O `CABLE In 16ch` e o `CABLE Input` convivem aqui, que é o caso do D6.
- Smoke da parte 1 (`ReceiverTest 45601 --sem-audio --segundos 12 --mic-tom 440 --mic-todos` com `FakeSender 127.0.0.1 45601 --segundos 10`): canal 2 com 1991 pacotes recebidos, 0 perdidos pela sequência, 0 descartados, 0 esvaziamentos. Nada quebrou.
- Recusas de uso: `ReceiverTest --mic --mic-tom 440` (código 2) e `SenderTest` com `--mic-alvo-ms` sem IP, com `--restaurar --mic` e com `--mic-alvo-ms 3` imprimem o uso sem abrir dispositivo.

## Revisão (agente `code-reviewer` e `ponytail:ponytail-review`)

Corrigido: (1) `Dispose` que desiste de esperar uma abertura lenta deixava o microfone ou a saída abertos; agora o `finally` do laço fecha o que o laço abriu. (2) `MicrophoneCapture.Dispose` fecha o dispositivo mesmo se o recorder lançar. (3) `Dispose` antes do `Start` completo não faz `Join` em thread não iniciada. (4) O `AudioOutput` do "CABLE Input" reabria sozinho sem consultar o anti-laço; ganhou o predicado `canOpen`, que relê os três papéis antes de cada abertura. (5) Falha ao ler os dispositivos deixava o retorno parado até um aviso novo do Windows; agora tenta de novo a cada 2 s.

Aceito sem correção: um `Stopped` atrasado do stream antigo, durante uma troca de padrão, pode marcar o novo como parado (janela mínima, confiança 35 do revisor); o aviso seguinte do Windows reabre. Janela de até cerca de 500 ms entre o "CABLE Input" virar padrão e a saída fechar, porque o laço da avaliação espera 500 ms entre avaliações (o `canOpen` cobre só as reaberturas).

## Não verificado

Tudo que exige microfone ou saída reais: captura em microfone real (mono, 44100 Hz, 16 bits, Bluetooth), conversão feita pelo Windows, indicador de microfone em uso apagando, acesso negado pela privacidade, remoção e troca do microfone, latência efetiva da saída no "CABLE Input" contra os 20 a 30 ms pedidos, o anti-laço contra o Windows de verdade, blocos em rajada da captura real contra o alvo de 20 ms, tempo de reação do observador, teclas 1 a 8 e M num teclado real, se o `Dispose` da `WasapiRecorder` espera a thread de captura terminar, o filtro do canal 2 com pacotes de outro computador, tráfego real entre as máquinas.

## Roteiro do Marcos (M1 a M7)

Vale para as duas máquinas: na `develop` depois do merge, `git pull` e `dotnet build EarMerge.sln -c Release` (0 avisos, 0 erros). O PC é o receptor (microfone real) e o notebook é o emissor (VB-Cable). Regra de firewall `EarMerge UDP 45555` nas duas. Nunca rode o receptor com áudio na mesma máquina do emissor. **Use fone no notebook nos testes que tocam o retorno:** o microfone do PC pode captar o som do notebook e formar realimentação acústica, que não é problema de código. Para cada teste anote data, máquina, versão do Windows e driver de áudio.

Comandos (na raiz do repo; `<ip do PC>` é o IPv4 do PC):

- PC: `dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll 45555 --sem-audio --mic`
- Notebook: `dotnet tools\SenderTest\bin\Release\net10.0-windows10.0.19041.0\SenderTest.dll <ip do PC> 45555 --sem-mudo --mic --segundos 120`

No receptor, as teclas 1 a 8 ligam e desligam a chave do emissor de mesmo número na lista e M liga o mudo. A chave nasce desligada: sem apertar `1` nada chega ao notebook e o microfone nem é aberto.

**Aviso de laço que o código não detecta:** "Escutar este dispositivo" no "CABLE Output" com o "CABLE Input" escolhido como reprodução, e o "CABLE Input" escolhido como alto-falante dentro de um aplicativo (Meet, Teams). O código só recusa o "CABLE Input" como dispositivo padrão do Windows. Em "Escutar este dispositivo" escolha os alto-falantes ou o fone, nunca o "CABLE Input", e desligue a opção no fim.

### M1 Listar microfones no PC

1. No PC: `dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll mics`
2. Esperado: um bloco por microfone ativo (nome, identificador, formato do mix) e `*` no padrão do sistema.

| Data | Máquina | Windows | Driver | Microfones listados (nome, formato do mix) | `*` está no padrão do Windows? | Observações |
|---|---|---|---|---|---|---|
| 10/12/2026 | PC-MARCOS (receptor) | 10.0.26300.0 | Realtek(R) Audio e L80PRO (versão do driver não reconferida neste dia) | `Microfone (Realtek(R) Audio)`: 192000 Hz, 2 canais, 32 bits. `* Microfone (L80PRO)`: 48000 Hz, 2 canais, 32 bits | `*` no L80PRO. A comparação com Configurações, Som, Entrada não foi informada | Lista ao conectar e desconectar um USB ou Bluetooth: não informado (o `Microfone (USB 2.0 Camera)` só aparece depois, no M5b). O microfone Realtek tem mix de 192000 Hz e não foi usado em nenhum teste |

### M2 Microfone real do PC até o "CABLE Input" do notebook

1. Notebook, antes: abra Configurações, Sistema, Som, Entrada, e escolha o "CABLE Output" para ver a barra de nível; ou use uma chamada de teste com o "CABLE Output" como microfone. Se usar "Escutar este dispositivo", veja o aviso acima.
2. PC: o comando do receptor acima. Notebook: o comando do emissor acima (com `--sem-mudo` nesta primeira vez).
3. Aperte `1` no PC e fale por 30 s.
4. Esperado no PC: `[microfone] microfone aberto: <nome>` só depois da tecla, e `microfone: ENVIANDO, captura aberta (<nome>)`. No notebook: `[retorno] VB-Cable: ... decisão Play` e `[retorno] saída Playing: CABLE Input ..., latência efetiva N ms`, e a linha `retorno:` por segundo com nível pico acima de 0 quando você fala.
5. Aperte `1` de novo no PC, espere 10 s e termine com Ctrl+C nos dois (primeiro o notebook).
6. Variação M2b: repita 30 s sem `--sem-mudo` no notebook: o retorno deve seguir tocando, e no fim deve aparecer o restauro do mudo (`[mudo]`).

| Data | Máquinas | Windows | Driver | Microfone aberto (nome) | Linha de abertura (texto exato; se falhou, a mensagem inteira) | Latência efetiva (ms) | Nível pico ao falar | Voz no "CABLE Output" (sim, não, entrecortada) | Esvaziamentos / transbordamentos / perdidos / atraso do buffer (resumo) | M2b |
|---|---|---|---|---|---|---|---|---|---|---|
| 10/12/2026, 17:24 (relógio do PC) | PC-MARCOS e NOTEBOOK-MARCOS, cabo | 10.0.26300.0 nos dois | PC: Realtek(R) Audio e L80PRO. Notebook: Realtek(R) Audio e VB-Cable (versões não reconferidas) | `Microfone (L80PRO)` | `[microfone] microfone aberto: Microfone (L80PRO), latência informada pelo NAudio 100 ms` | 30 (a pedida era 30) | Parte (a): 0,09 no PC e no notebook. Parte (b): 0,91 no PC e 0,90 no notebook | Sim: o Marcos viu o `CABLE Output` funcionar em Som, Gravação. Voz entrecortada: não avaliado, o Marcos não escutou o retorno | Parte (a), 78 s: aceitos 12016, perdidos 0, esvaziamentos 0, transbordamentos 0, atraso do buffer de 9,2 a 20,0 ms (mediana 14,8), deriva -0/+218. Parte (b), 60 s: aceitos 11610, perdidos 0, esvaziamentos 0, transbordamentos 0, atraso de 9,3 a 20,0 ms (mediana 11,7), deriva -0/+259 | Feito (parte b, 17:33): o retorno seguiu tocando com o notebook mudo, `[mudo] ... silenciado` na abertura e `restaurado (não mudo), entrada apagada` no fim |

### M3 Teclas 1 a 8 e M com teclado real

1. Com o M2 rodando, abra um segundo emissor no PC: `dotnet tools\FakeSender\bin\Release\net10.0\FakeSender.dll 127.0.0.1 45555 --so-controle --segundos 180`. Ele aparece como `[2]` ou `[1]`, conforme a ordem de chegada.
2. Aperte `1`, de novo `1`, depois `2`, depois `3` (não existe) e depois `M` duas vezes, olhando o console do PC.
3. Esperado: `[tecla 1] microfone para <ip:porta>: LIGADO` e depois `desligado`; `[tecla 3] não há emissor 3 na lista`; `[M] mudo do microfone: LIGADO` e `desligado`; com M ligado a linha por segundo diz `MUDO` e o nível continua medindo, e o notebook para de receber.

| Data | Máquina | Teclas apertadas e mensagem de cada uma | Ordem dos emissores na lista | Com M ligado: linha por segundo, nível, o que o notebook mostrou | Observações |
|---|---|---|---|---|---|
| 10/12/2026, 17:43 (relógio do PC) | PC-MARCOS (receptor) | Tecla `1` ligada e desligada 6 vezes, `2` 5 vezes e `3` 4 vezes, cada vez com `[tecla N] microfone para <ip:porta>: LIGADO`, `[microfone] microfone aberto: Microfone (L80PRO), ...` e depois `desligado` e `[microfone] microfone fechado: nenhuma chave de microfone ligada`. Depois dos emissores expirarem: `[tecla 3] não há emissor 3 na lista` (3 vezes), `[tecla 2] não há emissor 2 na lista` (3 vezes), `[tecla 1] não há emissor 1 na lista` (1 vez) | `[1]` `192.168.0.137:64359` (o notebook), `[2]` `127.0.0.1:54886` e `[3]` `127.0.0.1:54887` (os dois `FakeSender --so-controle`) | M ligado sem chave: `[M] mudo do microfone: LIGADO` e `microfone: MUDO, captura fechada`. M ligado com a chave `1` ligada: `microfone: MUDO, captura aberta (Microfone (L80PRO), ...), nível pico 0,00, chave ligada para: 127.0.0.1:49339 (370 pacotes)` e os 370 não subiram nos 2 s de mudo. Nível 0,00: não sei se você falou. O notebook, com M ligado: não informado | Os dois `FakeSender` receberam 1502 e 1564 pacotes de canal 2, perdidos 0, fora de ordem 0, truncados 0, descartados 0. O Marcos avisou que esqueceu o `M` no meio e o fez à parte depois (execuções das 17:47). Depois que os emissores expiraram, `[tecla 1] microfone para 127.0.0.1:54887: LIGADO` apareceu: a tecla 1 passou a apontar para o emissor que sobrou, porque o número é a posição na lista |

### M4 Chave desligada: o indicador de microfone em uso do Windows apaga

1. PC, com o receptor rodando e nenhuma chave ligada: o ícone de microfone em uso da bandeja do Windows **não** deve aparecer (Configurações, Privacidade e segurança, Microfone, mostra o último acesso).
2. Aperte `1`: o ícone aparece e sai `microfone aberto`.
3. Aperte `1` de novo: o ícone apaga e sai `[microfone] microfone fechado: nenhuma chave de microfone ligada`. Anote quantos segundos levou, de olho.
4. Variação M4b (expiração): ligue a chave, depois dê Ctrl+C no emissor do notebook. Em cerca de 10 s o emissor expira e o microfone deve fechar sozinho com a mesma mensagem.

| Data | Máquina | Windows | Driver | Ícone sem chave | Ícone com chave | Tempo até apagar (s) | M4b: fechou sozinho em quantos s | Observações |
|---|---|---|---|---|---|---|---|---|
| 10/12/2026, 17:53 e 17:56 (relógio do PC) | PC-MARCOS (receptor) | 10.0.26300.0 | Realtek(R) Audio e L80PRO | Não apareceu (nada na barra de tarefas, no PC nem no notebook) | **Também não apareceu**, mesmo com `captura aberta (Microfone (L80PRO), ...)` no console (partes A e B) | Não se aplica: o ícone nunca acendeu. No console, `microfone fechado: nenhuma chave de microfone ligada` saiu no mesmo segundo da tecla `1` (t=27 e t=40) | **M4b deu certo** (relato do Marcos, 10/12/2026, sem log dele). No console do M4 parte B não há o registro: o receptor foi encerrado com Ctrl+C aos 10 s (`microfone fechado: encerrando`, `expirados 0`). **Visto no M6 parte B:** com a chave ligada, o último eco foi aos 18 s e o microfone fechou sozinho aos 28 s (`nenhuma chave de microfone ligada`), 10 s depois, com `expirados 1` | O ícone do Windows não serve de prova nesta máquina. A prova de que o microfone só abre com chave está no console: `captura fechada` sem chave e `aberturas 2` para duas ligadas. A tela Privacidade e segurança, Microfone, "último acesso" não foi informada |

### M5 Desconectar e reconectar o microfone

1. Receptor com `--mic` (sem id), chave `1` ligada e microfone abrindo. Use um microfone removível (USB ou Bluetooth) como padrão do Windows.
2. Desconecte. Esperado: `[microfone] microfone fechado: a captura parou ...` e, se tentar reabrir, `sem microfone: ...` **sem repetir em rajada**. Anote as mensagens e quantas vezes cada uma saiu.
3. Reconecte. Esperado: `microfone aberto` de novo, sem reiniciar o receptor. Anote quantos segundos levou.
4. M5b: com o microfone aberto, troque o microfone padrão em Configurações, Sistema, Som, Entrada. Esperado: `fechado: o microfone padrão mudou` e `aberto: <novo>`.
5. M5c (opcional): com a chave ligada, desligue Configurações, Privacidade e segurança, Microfone, Acesso ao microfone. **O que acontece não é conhecido**: anote as mensagens e o nível. Religue o acesso no fim.

| Data | Máquina | Microfone usado | Desconectar: mensagens (texto exato) e quantas vezes cada uma saiu | Reconectar: voltou sozinho, em quantos s | M5b | M5c | Observações |
|---|---|---|---|---|---|---|---|
| 10/12/2026, 18:01, 18:08 e 18:09 (relógio do PC) | PC-MARCOS (receptor) | `Microfone (L80PRO)` (USB, 48000 Hz) | `[microfone] microfone fechado: a captura parou com erro: AudioDeviceDisconnectedException: The audio device has been disconnected or the audio hardware has been reconfigured.` (1 vez, t=13). `[microfone] sem microfone: CoreAudioException: Core Audio error 0x80070490` (2 vezes: t=14 e t=28) | Sim, sozinho, sem reiniciar o receptor: `microfone aberto: Microfone (L80PRO), ...` em t=29, 16 s depois do erro de t=13. A hora em que você reconectou não foi informada | `fechado: o microfone padrão mudou` e `aberto: Microfone (USB 2.0 Camera), ...` no mesmo segundo (t=14). Na volta, de novo `fechado: o microfone padrão mudou` e `aberto: Microfone (L80PRO)` (t=28). `aberturas 3` | Com a chave ligada e o acesso desligado: `a captura parou com erro: AudioDeviceDisconnectedException: ...` (t=12) e `sem microfone: CoreAudioException: Core Audio error 0x80070005` (1 vez, t=13), sem repetir. `falhas seguidas no fim 1`, captura fechada até o fim (56 s), só 950 pacotes enviados. Religado o acesso, **o microfone não volta sozinho** (relato do Marcos, 10/12/2026) | Nenhuma rajada de mensagens nos três casos. No notebook, M5a: esvaziamentos 1 (no fim); M5b: 3 (nas duas trocas); M5c: 0. Pelo desenho, depois de uma falha de abertura só um aviso do Windows ou desligar e ligar a chave tentam de novo (sem temporizador): apertar `1` depois de religar o acesso: não informado |

### M6 "CABLE Input" como padrão: o retorno recusa

1. Notebook, com o M2 tocando (use `--sem-mudo`). Abra o painel de som clássico (`mmsys.cpl`), aba Reprodução, clique com o botão direito no "CABLE Input" e escolha "Definir como Dispositivo de Comunicação Padrão".
2. Esperado em até cerca de 1 s: linha com `decisão RefusedLoop` e o texto "O CABLE Input é um dispositivo padrão de reprodução do Windows: o retorno do microfone foi recusado ...", `saída no CABLE Input fechada`, e na linha por segundo `saída fechada`.
3. Devolva o padrão de comunicação aos alto-falantes. Esperado: `decisão Play` e `saída Playing` de novo. Repita com "Definir como Dispositivo Padrão" (papéis Console e Multimedia), **e restaure os alto-falantes no fim**: com o "CABLE Input" padrão o som do notebook some.
4. M6b: pare o emissor, deixe o "CABLE Input" como padrão e inicie o emissor com `--mic`: deve recusar já na partida. Restaure os alto-falantes depois.

| Data | Máquina | Windows | Papel testado (Comunicação, Padrão) | Texto exato da recusa | Tempo até recusar (s) | Voltou a tocar ao restaurar (sim, não, em quantos s) | M6b | Observações |
|---|---|---|---|---|---|---|---|---|
| 10/12/2026, 18:11 e 18:14 (relógio do notebook) | NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Não informado. O log mostra que o app passou a silenciar o `CABLE Input` (`[mudo] 'CABLE Input (VB-Audio Virtual Cable)': silenciado`), o que acompanha a saída padrão que o app segue. Só uma troca por rodada aparece no log, então Comunicação e Padrão não foram separados | `decisão RefusedLoop. O CABLE Input é um dispositivo padrão de reprodução do Windows: o retorno do microfone foi recusado para não formar laço, então escolha outro dispositivo padrão e tente de novo.` Também saíram `[retorno] saída no CABLE Input fechada` e, por segundo, `saída fechada, latência efetiva 0 ms` | O instante em que você mudou o padrão não está no log. A recusa saiu no mesmo segundo do log (t=9) em que o app reagiu à troca. Segundos até recusar: não medido | Sim: `decisão Play` em t=24 e `saída Playing: CABLE Input (VB-Audio Virtual Cable), latência efetiva 30 ms` em t=25. A hora do clique que restaurou o padrão não está no log | Feito: a segunda execução do emissor (18:14:37) foi iniciada com o `CABLE Input` já padrão e saiu `decisão RefusedLoop` e `saída fechada` desde a partida, sem nunca tocar. A primeira execução dessa parte (18:14:17) tinha começado com `decisão Play`, recusou aos 9 s e foi encerrada com Ctrl+C aos 15 s | Enquanto recusado, o PC continuou mandando voz (a chave seguia ligada): os transbordamentos do buffer do microfone subiram até 2595 (parte A) porque ninguém lê o buffer com a saída fechada, e voltaram a ser lidos ao restaurar (`ressincronizações 3`). Os alto-falantes voltaram como padrão: as rodadas do M7 abriram com `decisão Play` |

### M7 Esvaziamentos do buffer com `--mic-alvo-ms` 20, 40 e 60 em Wi-Fi

1. Notebook no Wi-Fi, PC no cabo (ou como estiver; anote). No PC: o comando do receptor acima, que fica rodando. O microfone pode ficar em silêncio, porque os blocos saem do mesmo jeito.
2. Notebook, três rodadas de 3 minutos, uma por alvo: `dotnet tools\SenderTest\bin\Release\net10.0-windows10.0.19041.0\SenderTest.dll <ip do PC> 45555 --sem-mudo --mic --mic-alvo-ms 20 --segundos 180`, depois `--mic-alvo-ms 40` e `--mic-alvo-ms 60`.
3. A cada rodada espere 12 s (o emissor antigo expira da lista), inicie o emissor novo, aperte `1` no PC assim que ele aparecer e deixe rodar.
4. Anote a linha `retorno do microfone (canal 2, alvo N ms)` do resumo. Se ouviu cortes no "CABLE Output", anote quando.

| Data | Rede (Wi-Fi 5 GHz, 2,4 GHz, cabo) | `--mic-alvo-ms` | Pacotes aceitos | Perdidos | Fora de ordem | Atrasados | Esvaziamentos | Transbordamentos | Atraso do buffer (ms) | Cortes ouvidos (sim, não, quando) |
|---|---|---|---|---|---|---|---|---|---|---|
| 10/12/2026, 18:19 (relógio do notebook) | Wi-Fi (notebook em `192.168.0.108`, PC no cabo em `192.168.0.107`); banda 5 GHz ou 2,4 GHz: não informada. RTT médio 2,13 ms | 20 | 35142 | 0 | 0 | 0 | 2 | 0 | de 5,1 a 35,4 (mediana 30,5; buffer de 20 ms) | Não avaliado: o Marcos não escutou o retorno |
| 10/12/2026, 18:22 | Wi-Fi, RTT médio 2,14 ms (máximo 267,61 ms) | 40 | 34614 | 102 | 0 | 0 | 5 | 66 | de 29,0 a 299,0 (mediana 32,0) | Não avaliado: o Marcos não escutou o retorno |
| 10/12/2026, 18:26 | Wi-Fi, RTT médio 2,12 ms | 60 | 34964 | 0 | 0 | 0 | 0 | 0 | de 49,0 a 60,0 (mediana 51,8) | Não avaliado: o Marcos não escutou o retorno |

## Resultados reais M1 a M7 (10/12/2026)

Rodados pelo Marcos em 10/12/2026, das 17:23 às 18:29 (relógio do PC; o relógio do notebook estava cerca de 50 s atrás, então as horas das duas máquinas não se comparam). PC-MARCOS (receptor, `192.168.0.107`, cabo) e NOTEBOOK-MARCOS (emissor, `192.168.0.137` no cabo e `192.168.0.108` no Wi-Fi do M7), Windows 10.0.26300.0 nos dois, VB-Cable no notebook (`CABLE Input`, `CABLE Output` e `CABLE In 16ch`), microfone padrão do PC `Microfone (L80PRO)` (USB, 48000 Hz). O registro vem do documento `Testes_Etapa4_pt2.docx` do Marcos (só texto copiado dos consoles e três comentários dele). **Versão do código, driver de áudio e o que ele ouviu ou viu fora dos consoles: só o que está nos comentários dele.** Nenhum teste foi feito por mim.

### O que passou

| Teste | Resultado | Evidência |
|---|---|---|
| M1 | Passou | `mics` listou 2 microfones, `*` no L80PRO |
| M2 (a e b) | Passou | `decisão Play`, `saída Playing`, latência efetiva 30 ms (a pedida), 0 perdidos, 0 esvaziamentos, 0 transbordamentos nas duas partes, voz no `CABLE Output` (comentário do Marcos), retorno tocando com o notebook mudo e mudo restaurado no fim |
| M3 | Passou | teclas `1`, `2`, `3` ligam e desligam a chave de cada emissor, `não há emissor N na lista` para número sem emissor, `M` liga o mudo e com ele ligado o contador de pacotes parou |
| M4 | **Parcial** | M4b deu certo (relato). O console mostra o microfone fechado sem chave e aberto com chave, mas **o ícone de microfone do Windows nunca apareceu**, nem com a captura aberta |
| M5 | Passou; M5c: o microfone não volta ao religar o acesso | desconectar, reconectar, trocar o padrão e acesso negado avisam sem travar e sem rajada de mensagens |
| M6 | Passou | o anti-laço contra o Windows de verdade: recusou com o `CABLE Input` padrão, voltou ao restaurar, e recusou na partida (M6b) |
| M7 | Feito, sem conclusão sobre o padrão | uma rodada por alvo; a de 40 ms pegou uma parada do Wi-Fi |

### Detalhes que importam

1. **M2, nível da voz.** Na parte (a) o pico foi só 0,09 (6 s acima de 0,05) e na parte (b) foi 0,91 (40 s acima de 0,05). A voz chegou nas duas (os pacotes e o `CABLE Output` conferem), mas a parte (a) foi falada baixo ou pouco.
2. **M2, números do buffer do microfone.** Atraso do buffer de 9,2 a 20,0 ms com alvo de 20, latência efetiva da saída 30 ms. A deriva `-0/+218` em 78 s e `-0/+259` em 60 s são correções de 1 quadro do lado `+` (cerca de 3 a 4 por segundo) para acompanhar o relógio do microfone do PC contra o da saída do notebook, sem esvaziar. Qual das duas direções é o `+` (repetir ou descartar quadro) não foi conferido no código.
3. **Esvaziamento 1 que volta a 0.** Quando a chave desliga, o buffer do microfone do emissor esvazia por não chegar mais nada e mostra `esvaziamentos 1`, que volta a 0 duas linhas depois. Pelo que a Etapa 3 viu no emissor que acaba, isso não é corte; no microfone não foi conferido de ouvido.
4. **M3, o número da tecla é a posição na lista.** Depois que os emissores falsos expiraram, a tecla `1` passou a ligar a chave de `127.0.0.1:54887`, o emissor que sobrou. A interface da Etapa 6 não pode contar com o número fixo.
5. **M4, o ícone não acendeu.** Com `captura aberta` no console, o ícone de microfone em uso do Windows não apareceu no PC (partes A e B). Não sei se é o Windows 10.0.26300 escondendo o ícone na área de notificação, o L80PRO, ou outro motivo: **não verificado**. A tela Privacidade e segurança, Microfone, "último acesso" não foi informada e seria a outra prova. Hoje a prova de que o microfone só abre com a chave é o console (`captura fechada` sem chave, `aberturas N` igual ao número de ligadas).
6. **M4b, expiração.** Não foi feita no M4 (o receptor foi encerrado antes dos 10 s). Foi vista sem querer no M6 parte B: com a chave ligada e o notebook parado, o último eco do emissor foi aos 18 s, o emissor saiu da lista aos 28 s e o microfone fechou sozinho no mesmo instante (`nenhuma chave de microfone ligada`, `expirados 1`).
7. **M5, desconexão.** A captura que parou com erro (`AudioDeviceDisconnectedException`) fechou o microfone na hora, a primeira tentativa de reabrir falhou (`0x80070490`, um dispositivo que não existe mais), uma segunda tentativa 14 s depois também falhou e a terceira, 1 s depois, abriu: 16 s do erro até o microfone de volta, sem apertar nada.
8. **M5c, acesso ao microfone desligado.** Com a chave ligada, o erro de captura saiu como `AudioDeviceDisconnectedException` (a mesma mensagem da desconexão) e a tentativa de reabrir deu `Core Audio error 0x80070005` (acesso negado), uma vez só. O microfone ficou fechado até o fim. **Religado o acesso, o microfone não volta** (relato do Marcos): pelo desenho (D4) só um aviso do Windows ou desligar e ligar a chave tentam de novo, então depois de religar o acesso o usuário teria de apertar a tecla duas vezes. A tela da Etapa 6 precisa mostrar esse estado.
9. **M6, o app segue o padrão do Windows.** Quando o `CABLE Input` virou padrão, o app silenciou o `CABLE Input` (decisão D9 da Etapa 2: o mudo vai para o novo padrão), restaurou os alto-falantes e só então fechou a saída do retorno. Ao restaurar os alto-falantes fez o contrário (silenciou os alto-falantes, restaurou o `CABLE Input`) e reabriu a saída. O instante do clique não está no log, então **o tempo até recusar não foi medido**; no log a recusa saiu no mesmo segundo da reação à troca. O papel testado (Comunicação ou Padrão) também não foi informado.
10. **M6, enquanto recusado.** O PC continua mandando voz porque a chave segue ligada, e o buffer do microfone do notebook transborda (2595 transbordamentos em 15 s) porque a saída está fechada e ninguém lê. É só o contador: ao restaurar, o buffer voltou ao normal (`ressincronizações 3`). Vale lembrar na tela da Etapa 6.
11. **M7, três rodadas no Wi-Fi.** O RTT médio foi 2,12 a 2,14 ms nas três.
    - **20 ms:** 2 esvaziamentos (a 37 s e a 42 s da rodada, o atraso do buffer a 35 ms), 0 perdidos. Atraso do buffer de 5,1 a 35,4 ms.
    - **40 ms:** 5 esvaziamentos, 102 perdidos, 66 transbordamentos. **Foi um único evento** a partir de cerca de 86 s: o RTT subiu a 124, 190, 126 e 267 ms (de 88 a 92 s) e o atraso do buffer chegou a 299 ms; depois voltou a cerca de 32 ms. É a mesma parada de Wi-Fi que a Etapa 3 viu no R8 e que nenhum alvo cobre.
    - **60 ms:** 0 esvaziamentos, 0 perdidos, 0 transbordamentos, RTT máximo 4,56 ms. Atraso do buffer de 49,0 a 60,0 ms.
    - **Conclusão honesta:** uma rodada por alvo não separa o efeito do alvo do efeito do Wi-Fi do momento (o 40 ms foi pior que o 20 ms por causa da parada, não por ser maior). **Não há base para mudar o padrão de 20 ms**; se o 20 ms vier a ser incômodo na chamada (C1 e C8), o 60 ms é o único que não esvaziou. Cortes ouvidos: não avaliado, o Marcos não escutou o retorno.
12. **Latência.** O NAudio informa `latência informada pelo NAudio 100 ms` para a captura do L80PRO (o tamanho do buffer configurado, não um atraso medido). Somada à saída de 30 ms, ao buffer de 9 a 20 ms, ao bloco de 5 ms e à metade do RTT (0,2 a 0,4 ms em cabo), a estimativa do C5 já passa de cerca de 145 ms, e a captura é a maior parcela. Continua só estimativa: o atraso real da captura não foi medido.

### Não verificado depois destes testes

Microfone mono, a 44100 Hz ou Bluetooth, e o microfone Realtek de 192000 Hz (o Windows converte, mas só o L80PRO e a `USB 2.0 Camera` foram abertos); o ícone de microfone do Windows; a tela Privacidade, Microfone, "último acesso"; religar o acesso ao microfone e voltar; separar os papéis Comunicação e Padrão no M6 e o tempo até recusar; a janela de até cerca de 500 ms entre o Windows tornar o `CABLE Input` padrão e a saída fechar; os cortes ouvidos no M2 e no M7; Wi-Fi de 2,4 GHz e outro roteador; "Escutar este dispositivo" e o `CABLE Input` como alto-falante de um app; se o `Dispose` da `WasapiRecorder` espera a thread de captura terminar.

## Linhas para o Marcos registrar no cofre

- **Etapa 4, 4.1:** captura feita no código com `WasapiRecorder` (a `WasapiCapture` está obsoleta no NAudio 3.3.0), modo compartilhado, formato float 48000 Hz estéreo pedido ao Windows; lista de microfones (`ReceiverTest mics`) feita e rodada; reação a entrada e saída feita no código. Não verificado em microfone real.
- **Etapa 4, 4.2:** microfone só aberto com chave ligada e fechado quando a última desliga (`MicrophoneController` e `MicrophoneCapturePolicy`). Não verificado com o indicador do Windows (M4). Indicador visual continua na Etapa 6.
- **Etapa 4, 4.3:** "CABLE Input" achado por trecho do nome (nunca o `CABLE In 16ch`), saída por id fixo, três papéis padrão observados, recusa se for padrão e volta quando deixa de ser. Latência pedida de 30 ms; efetiva não verificada.
- **Etapa 4, 4.4:** função de detecção feita (`VirtualCable.Scan`); a página oficial é só uma constante. Botão, foco e instruções finais ficam na Etapa 6.
- **Arquitetura:** `DefaultOutputWatcher` agora avisa de qualquer fluxo e papel; anti-laço falha para o lado seguro (sem saber o estado, não toca); política de abertura sem temporizador de nova tentativa.
- **Riscos:** o anti-laço não cobre "Escutar este dispositivo" no "CABLE Output" com o "CABLE Input" como reprodução, nem o "CABLE Input" como alto-falante dentro de um app; microfone do PC pode captar o som do notebook (realimentação acústica); 500 ms e 2000 ms da política são escolha sem medição.
- **`Testes Opcionais Pendentes` e `Como Fazer os Testes`:** M1 a M7 acima. O cofre é só leitura para o Claude: o Marcos decide se quer que eu edite as notas.

# Etapa 4, parte 3: roteiro da chamada real

Data: 09/12/2026. Máquina de preparação: `Notebook-Marcos`, Windows 10.0.26300. **Esta seção é só roteiro: nenhum microfone, saída, chamada nem `SenderTest` foi aberto ao prepará-la, e nenhum número abaixo é resultado.** Todas as tabelas ficam em branco para o Marcos. Cobre os itens 4.5 (laço e eco) e 4.6 (latência da voz) e a parte de chamada de "Testes e verificação" da nota da Etapa 4. Só vale depois de M1 a M7 (as tabelas M1 a M7 acima seguem em branco em 09/12/2026).

## O que o app já informa da latência e o que falta (D2)

A latência da voz é uma **estimativa por soma de componentes**: o PC e o notebook não têm relógio comum, então nada aqui mede o atraso de ponta a ponta.

| Componente | De onde sai | Situação |
|---|---|---|
| Captura no PC | `ReceiverTest`: linha `[microfone] microfone aberto: <nome>, latência informada pelo NAudio N ms` e, por segundo, `captura aberta (<nome>, latência informada pelo NAudio N ms)` (`WasapiRecorder.LatencyMilliseconds`, adicionada na parte 3) | O NAudio 3.3.0 documenta o valor como o tamanho do buffer configurado em modo padrão (e o período concedido em baixa latência, que não usamos): **é uma informação do NAudio, não um atraso medido**. 0 quer dizer captura fechada |
| Fragmentação em blocos | 5 ms (`PcmBlockFragmenter`, 240 quadros a 48000 Hz), constante do código | Fonte: o código. No pior caso a voz espera um bloco inteiro |
| Rede | `SenderTest`: `RTT N ms (metade N ms, estimativa da rede)` por segundo; `ReceiverTest`: `RTT informado` por emissor | Já impresso. Metade do RTT supõe caminho simétrico (não verificado) |
| Jitter buffer do microfone | `SenderTest`: `atraso do buffer N ms` na linha `retorno:` | Já impresso (alvo 20 ms por padrão, `--mic-alvo-ms`) |
| Saída no "CABLE Input" | `SenderTest`: `latência efetiva N ms (pedida 30)` | Já impresso |
| Interior do VB-Cable e motor de áudio do Windows | | **Não medido**, sem API |
| Aplicativo de chamada (Meet, Teams) | | **Não medido aqui**, depende do app e da rede dele |

Nenhuma linha de soma foi acrescentada aos consoles: a soma é feita à mão na tabela do C5, com os valores impressos.

## Configuração recomendada (D5)

Só o que o cofre (item 4.5) e o código sustentam; o que não foi testado fica marcado:

1. **PC:** fone de ouvido como saída padrão, para o som do notebook que o `ReceiverTest` toca não voltar pelo microfone do PC. Com alto-falante o eco é limitação conhecida (C4).
2. **Notebook, aplicativo de chamada:** microfone = `CABLE Output (VB-Audio Virtual Cable)`; saída (alto-falante) do aplicativo = dispositivo padrão do notebook, que o `SenderTest` deixa mudo, e a captura por processo continua pegando o som (medido na 0.6, não verificado com Meet ou Teams até o C1).
3. **Nunca** "Escutar este dispositivo" no "CABLE Output" com o "CABLE Input" como reprodução, **nunca** o "CABLE Input" como alto-falante do aplicativo de chamada e **nunca** o "CABLE Input" como dispositivo padrão do Windows (a recusa do código só cobre este último: o resto forma laço que o app não detecta).
4. Chave do microfone ligada só durante a conversa (tecla do emissor no `ReceiverTest`).
5. Não verificado: qualquer promessa de "sem eco" ou "sem realimentação" (é o que C1, C3 e C4 vão dizer), Teams ou outro aplicativo além do Meet, e o comportamento com a supressão de ruído do aplicativo (C8).

## Roteiro C1 a C8

Vale o que está no roteiro M1 a M7 (build, firewall `EarMerge UDP 45555`, uma instância do `SenderTest` por vez, nunca receptor com áudio na máquina do emissor). Em cada teste anote data, máquina, versão do Windows e driver de áudio. **Papéis:** PC = receptor, com o microfone real e o fone; notebook = emissor, com o VB-Cable e o aplicativo de chamada. `<ip do PC>` é o IPv4 do PC.

Comandos base (na raiz do repositório):

- PC (com áudio no fone, que é a saída padrão do Windows): `dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll 45555 --mic`
- Notebook (com mudo do notebook, que é o padrão do `SenderTest`): `dotnet tools\SenderTest\bin\Release\net10.0-windows10.0.19041.0\SenderTest.dll <ip do PC> 45555 --mic --segundos 600`
- Se o notebook ficar mudo depois de uma queda: `... SenderTest.dll --restaurar`.
- No PC, a tecla `1` liga e desliga a chave do primeiro emissor da lista e `M` liga o mudo do microfone.

### C1 Chamada real no Meet

Critério do plano (item "Critério de pronto"): o interlocutor ouve o microfone do PC, o PC ouve o interlocutor no fone, sem eco nem realimentação.

1. Notebook: no Meet (ou outro aplicativo de reunião) escolha o microfone `CABLE Output (VB-Audio Virtual Cable)` e deixe o alto-falante no padrão do Windows. Confira no `mmsys.cpl` que o "CABLE Input" não é padrão em nenhum papel.
2. Suba o PC e depois o notebook (comandos base). Entre numa chamada com um interlocutor em **outro dispositivo** (celular, outra pessoa), nunca na mesma sala sem fone.
3. Aperte `1` no PC e fale 30 s; peça ao interlocutor que fale 30 s; depois falem juntos por 20 s.
4. Anote o que o interlocutor ouviu (voz do PC: inteligível, entrecortada, com eco, com chiado) e o que o PC ouviu no fone (voz do interlocutor, e se ouviu a própria voz).

| Data | Máquinas, Windows, drivers | Aplicativo e navegador | Microfone do PC | Interlocutor ouviu a voz do PC | PC ouviu o interlocutor no fone | Eco para o interlocutor (sim, não) | Realimentação (sim, não) | Observações |
|---|---|---|---|---|---|---|---|---|
| 10/12/2026, 19:00 (relógio do PC) | PC-MARCOS (receptor) e NOTEBOOK-MARCOS (emissor), Windows 10.0.26300.0 nos dois, driver não informado | Meet, navegador não informado | `Microfone (L80PRO)` | Inteligível (relato do Marcos) | Sim, inteligível (relato) | Não relatado | Não relatado | Duas contas do próprio Marcos na mesma chamada (uma no PC, outra no notebook), então a voz que ele ouviu no PC é a dele pelo caminho do teste. Com os dois falando juntos o Meet ficou alternando quem falava. Com outra pessoa na chamada: "dá tudo certo" (relato) |

Não verificado até o Marcos rodar: tudo acima, Teams e outros aplicativos, e a conversa com os dois falando juntos.

### C2 Desligar e religar a chave no meio da chamada

1. Com o C1 rodando, aperte `1` no PC (desliga) por 20 s, com o interlocutor falando e você tentando falar. Depois `1` de novo (religa) por 20 s.
2. Esperado no PC: `[tecla 1] ... desligado` e, em seguida, `[microfone] microfone fechado: nenhuma chave de microfone ligada`; ao religar, `LIGADO` e `microfone aberto`. O Meet no notebook continua na chamada, e o interlocutor ouve silêncio com a chave desligada.
3. Anote como o Meet reagiu (marcou o microfone como mudo, desconectou, ignorou) e em quanto tempo a voz voltou depois de religar. O comportamento do aplicativo com o microfone virtual silencioso **não é conhecido**.

| Data | Máquina | Mensagens do PC ao desligar e religar (texto exato) | O interlocutor ouviu silêncio com a chave desligada (sim, não) | Voz voltou em quantos s | Reação do Meet | Observações |
|---|---|---|---|---|---|---|
| 10/12/2026, 19:08 | PC-MARCOS e NOTEBOOK-MARCOS | Ao desligar: `[tecla 1] microfone para 192.168.0.137:61638: desligado` e `[microfone] microfone fechado: nenhuma chave de microfone ligada`. Ao religar: `[tecla 1] ... LIGADO` e `[microfone] microfone aberto: Microfone (L80PRO), latência informada pelo NAudio 100 ms` | Sim, "parou de sair o áudio do mic" (relato) | Não informado ("voltou certinho") | O Meet **não marcou mudo**, o áudio é que parou de sair; ao religar a chave voltou sozinho | Dois ciclos desligar e religar (3 aberturas). 0 perdidos, 0 esvaziamentos no resumo | |

### C3 O PC não ouve a própria voz

Critério do plano (item 4.5): o retorno do microfone não pode aparecer no canal 1 do loopback; com o retorno ativo, o PC não ouve a própria voz. Use fone no PC.

1. Com o C1 rodando e o **interlocutor em silêncio** (microfone dele mudo), fale 30 s no microfone do PC, com a chave `1` ligada.
2. Esperado: no fone do PC você não ouve a própria voz depois de um atraso. No notebook, a linha por segundo `SenderTest` mostra `ocioso` (nada tocando no sistema, fora o aplicativo de chamada calado), e no `ReceiverTest` o emissor aparece Idle ou sem pacotes novos de canal 1 enquanto você fala.
3. Se ouvir a própria voz, anote o atraso aproximado e interrompa: provavelmente há laço de configuração (aviso do M2).

| Data | Máquina | Ouviu a própria voz no fone (sim, não, com que atraso) | Linha por segundo do `SenderTest` enquanto falava (ocioso ou ativo) | Estado do emissor no `ReceiverTest` | Observações |
|---|---|---|---|---|---|
| 10/12/2026, 19:19 | PC-MARCOS e NOTEBOOK-MARCOS | **Não** (relato do Marcos) | `ocioso` na maior parte: 9645 de 12627 blocos não enviados por ociosidade; 3046 blocos enviados (som do sistema, provavelmente o áudio do Meet; não conferido) | `Idle` no resumo do receptor (recebidos 2982) | O PC saiu da chamada e o interlocutor foi uma conta no celular do Marcos. 12438 pacotes de microfone enviados, 12214 aceitos, 0 perdidos, 2 esvaziamentos (aos 50 s e 54 s), atraso do buffer 9,0 a 21,3 ms |

### C4 Eco com alto-falante no PC (limitação conhecida)

Só para documentar, não para corrigir: cancelamento de eco está fora do escopo (item 4.5).

1. Tire o fone do PC e use alto-falante como saída padrão do Windows. Repita o C1 por 30 s com o interlocutor falando e você em silêncio, e peça que ele diga se ouve a voz dele de volta.
2. **Volume baixo no começo:** com alto-falante e microfone abertos pode haver realimentação acústica forte. Tenha a tecla `1` à mão para cortar.

| Data | Máquina | Saída do PC (alto-falante) e volume | Interlocutor ouviu a própria voz de volta (sim, não, atraso) | Realimentação crescente (sim, não) | A supressão de eco do aplicativo ajudou (sim, não, não sei) | Observações |
|---|---|---|---|---|---|---|
| 10/12/2026, 19:25 | PC-MARCOS e NOTEBOOK-MARCOS | Soundbar Redragon Orpheus GS550 nos `Alto-falantes (Realtek(R) Audio)`, volume não informado | Sim: "deu muito eco e microfonia" (relato); atraso não informado | Sim (microfonia, relato); onde ela se formou não foi separado | Não informado | Microfone aberto no PC: `Microfone (Realtek(R) Audio)`, não o L80PRO. O Marcos "colocou um mic na caixa". Encerrado com Ctrl+C aos 83 s (nenhuma tecla `1` de desligar). Pico de nível 0,37 no PC e 0,30 no notebook; 8891 enviados, 8599 aceitos, 0 perdidos, 0 esvaziamentos | |

### C5 Estimativa da latência da voz (item 4.6)

**C5a: soma de componentes.** Com o C1 rodando e a chave ligada, copie dos consoles, em 3 instantes separados (por exemplo aos 60 s, 120 s e 180 s):

| Instante | Captura no PC, informada pelo NAudio (ms) | Bloco (ms) | Metade do RTT (ms) | Atraso do buffer do microfone (ms) | Latência efetiva da saída no "CABLE Input" (ms) | Soma (ms) | VB-Cable e Windows | Aplicativo de chamada |
|---|---|---|---|---|---|---|---|---|
| 60 s | 100 (informado pelo NAudio, é o tamanho do buffer configurado) | 5 | 0,19 | 11,3 | 30 | **146,5** | não medido | não medido |
| 120 s | 100 | 5 | 0,18 | 15,0 | 30 | **150,2** | não medido | não medido |
| 180 s | 100 | 5 | 0,20 | 10,3 | 30 | **145,5** | não medido | não medido |

Registre também se o RTT estava "não medido" (sem eco do receptor) e se a conversa teve incômodo (item 4.6: "registrar o valor esperado em chamada real e se há incômodo"): sim, não, quando.

**C5b: medição prática do clique (D3).** Com as ferramentas de hoje **só dá para uma conferência grosseira**, e só em duas formas:

- *Um gravador com duas entradas no notebook (recomendado, não verificado):* o notebook fica ao lado do microfone do PC. Um gravador que grave ao mesmo tempo o microfone do notebook e o `CABLE Output` num mesmo arquivo (programa fora do repositório; o repositório não tem esse gravador) registra o clique batido perto dos dois microfones: o atraso entre o clique no microfone do notebook e o clique no `CABLE Output` é a latência do microfone do PC até o `CABLE Output`, **mais** a latência do próprio microfone do notebook, que não é medida. As duas entradas têm relógios de dispositivo diferentes (erro de alguns ms, não verificado).
- *Segundo gravador independente (o celular):* **não dá o atraso**. Duas gravações de aparelhos diferentes não têm relógio comum, então comparar o clique de uma com o clique da outra não mede nada. Serve só para conferir que o mesmo clique saiu nos dois lados.

O que falta e o código não oferece (D3): `CaptureTest` grava **só a captura por processo do áudio do sistema** em WAV; o identificador de dispositivo que ele aceita é "só registro" e não escolhe entrada, então **não grava o `CABLE Output`**. O `CableTest` lê o `CABLE Output` mas só mede o nível, sem WAV. Faltam: (1) gravar um dispositivo de entrada em WAV; (2) gravar dois dispositivos no mesmo arquivo. Não foram criados (D6).

| Data | Gravador usado | Entradas gravadas | Atraso medido entre os cliques (ms) | Atraso do microfone do notebook (não medido) | Observações |
|---|---|---|---|---|---|
| 10/12/2026 | **Não feito** ("não sei como fazer", relato do Marcos) | | | | O repositório não tem o gravador de duas entradas que a medição pedia (D3) |

### C6 Sem VB-Cable instalado

Critério do plano: o resto do app funciona. O botão guiado é da Etapa 6 e **não existe ainda**: o console só mostra a mensagem. Só o Marcos decide se desinstala o VB-Cable.

1. Desinstale o VB-Cable pelo instalador da própria VB-Audio, como administrador, seguindo a página oficial `https://vb-audio.com/Cable/` (o nome exato do botão de remoção não foi conferido aqui). Reinicie se o instalador pedir. Confira com `dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll list` que não há `CABLE`.
2. Notebook: `... SenderTest.dll <ip do PC> 45555 --mic --segundos 60`. PC: `... ReceiverTest.dll 45555 --mic`, chave `1` ligada.
3. Esperado no notebook: linha `[retorno] VB-Cable: CABLE Input ausente, CABLE Output ausente; nomes com CABLE: nenhum; decisão ...` seguida do texto de `VirtualCable.MissingMessage`; o envio do áudio do sistema e o ping seguem normais (RTT medido), e a linha por segundo mostra `saída fechada`. Anote o texto exato.
4. Para reinstalar: baixe o instalador na página oficial (o app não o redistribui), rode como administrador e **reinicie o Windows**. Depois confira de novo com `list` e `mics`.

| Data | Máquina | Windows | O que o `list` mostrou sem o cabo | Texto exato da recusa | O áudio do sistema e o RTT seguiram normais (sim, não) | Observações |
|---|---|---|---|---|---|---|
| 10/12/2026, 20:21 | NOTEBOOK-MARCOS (emissor) e PC-MARCOS | 10.0.26300.0 | `list`: só `* Alto-falantes (Realtek(R) Audio)`. `mics`: só `* Grupo de microfones (Realtek(R) Audio)`. Nenhum `CABLE` | `[retorno] VB-Cable: CABLE Input ausente, CABLE Output ausente; nomes com CABLE: nenhum; decisão NoCable. O VB-Cable não está instalado: o retorno do microfone fica desativado até você instalá-lo pela página oficial da VB-Audio (https://vb-audio.com/Cable/), que pede permissão de administrador e pode exigir reiniciar o Windows.` | Sim: 60 de 60 ecos, RTT médio 0,67 ms, o áudio do sistema seguiu (159 blocos enviados, o resto ocioso), mudo restaurado no fim | Linha por segundo: `decisão NoCable, saída fechada, latência efetiva 0 ms (pedida 30)`. O PC seguiu mandando voz (chave ligada 10 vezes, `aberturas 10`) e o buffer do notebook transbordou (6282 transbordamentos, 7506 aceitos, 6 ressincronizações), como no M6. VB-Cable já reinstalado (relato do Marcos, depois); reinício do Windows: não informado | |

Não verificado: o botão "Ativar microfone" e as instruções finais (Etapa 6), e a reinstalação depois do teste.

### C7 Filtro do canal 2 com pacote de outro computador

Critério do plano: pacotes de canal 2 de outro computador são ignorados. O teste automatizado existe (`MicrophoneNetworkTests`, origem diferente descartada e contada em `DiscardedReceived`), mas **o teste real não é possível com as ferramentas de hoje**:

- O `FakeSender` só envia o canal 1 e o ping (canal 3); não gera canal 2.
- O destino é a **porta local do soquete do emissor** (`UdpAudioSender`, ligado em `Any:0`, porta dada pelo sistema), que o `SenderTest` **não imprime** (a propriedade `LocalPort` existe no código, mas nenhuma linha a mostra). Pelo Windows dá para ver com `netstat -ano -p UDP` filtrando pelo PID do `SenderTest`.

Falta, portanto, um gerador de pacote de canal 2 em outra máquina da rede, apontado para essa porta. Não foi criado (D6). Se o Marcos quiser fazer o teste, o resultado a olhar é o resumo do `SenderTest`: `descartados de outra origem ou inválidos` sobe e o `buffer do microfone` não recebe o pacote estranho.

| Data | Máquina que enviou o pacote | Porta de destino (como foi descoberta) | `descartados de outra origem ou inválidos` antes e depois | `recebidos` do buffer do microfone antes e depois | Observações |
|---|---|---|---|---|---|
| 10/12/2026 | **Não feito.** Sem gerador de canal 2 nem impressão da porta local, não é executável hoje (como o roteiro já dizia) | | | | |

### C8 Chamada longa de 30 minutos com a chave ligada

1. Repita o C1 por 30 min: notebook `... SenderTest.dll <ip do PC> 45555 --mic --segundos 1800`, PC `... ReceiverTest.dll 45555 --mic`, chave `1` ligada o tempo todo, com conversa de verdade (com pausas, para ver a supressão de ruído do aplicativo de chamada).
2. No fim copie o resumo do `SenderTest` (`retorno do microfone (canal 2, alvo N ms)`) e o do `ReceiverTest`.
3. Peça ao interlocutor que anote cortes na voz, principalmente no começo das frases e em sílabas curtas (hipótese do cofre: o aplicativo corta o que considera ruído; **não testada**).

| Data | Máquinas, rede | Alvo (ms) | Perdidos | Fora de ordem | Atrasados | Esvaziamentos | Transbordamentos | Deriva do buffer do microfone (`-/+`) | Atraso do buffer no começo e no fim (ms) | A voz foi cortada (sim, não, onde, quando) | Observações |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 10/12/2026, 19:42 (relógio do notebook) | PC-MARCOS e NOTEBOOK-MARCOS, cabo, RTT médio 0,42 ms | 20 | 0 | 0 | 0 | **21** | 0 | -173/+5204 | 20,0 no começo e 20,5 no fim (9,0 a 24,5 no meio, mediana 13,3) | Não avaliado: o Marcos não ouviu o retorno da voz | 359496 aceitos de 360236 enviados pelo PC (o PC seguiu 5 s depois do notebook). Esvaziamentos a cada cerca de 70 s (ver os detalhes abaixo). Log do PC colado só a partir de t=518 s | |

Não verificado: 30 min seguidos, a deriva entre o relógio do microfone do PC e o da saída do notebook (a captura do microfone e a saída do cabo têm relógios diferentes; o buffer corrige um quadro por vez com a média móvel de 1 s, como nos emissores), e se a supressão de ruído é a causa de qualquer corte.

## Resultados reais C1 a C8 (10/12/2026)

Rodados pelo Marcos em 10/12/2026, das 19:00 às 20:22 (relógio do PC; o do notebook estava cerca de 50 s atrás). Mesmas máquinas do M1 a M7 (PC-MARCOS, `192.168.0.107`, e NOTEBOOK-MARCOS, `192.168.0.137`, os dois em cabo, Windows 10.0.26300.0), com o VB-Cable no notebook e o L80PRO como microfone do PC, exceto no C4 (microfone Realtek) e no C6 (sem VB-Cable). O registro vem do documento `Testes_Etapa4_pt3.docx` do Marcos (texto copiado dos consoles e comentários dele em letras maiúsculas). **Versão do código, driver de áudio, navegador, volume e o que ele ouviu ou viu fora dos consoles: só o que está nos comentários dele.** Nenhum teste foi feito por mim.

### O que passou

| Teste | Resultado | Evidência |
|---|---|---|
| C1 | Passou, com a ressalva do desenho do teste | "Tudo que escutei foi inteligível" (relato); duas contas do próprio Marcos na chamada |
| C2 | Passou | desligar a chave parou o áudio do microfone no Meet (sem marcar mudo) e religar voltou sozinho |
| C3 | Passou | com o PC fora da chamada e o interlocutor no celular, o Marcos não ouviu o retorno da própria voz (relato) |
| C4 | Feito: **eco e microfonia** | "deu muito eco e microfonia" com alto-falante no PC, como o cofre já dizia (limitação conhecida) |
| C5a | Feito: estimativa de 145,5 a 150,2 ms | soma de componentes, sem VB-Cable, Windows e Meet |
| C5b | **Não feito** | "não sei como fazer"; o roteiro já dizia que as ferramentas de hoje não medem |
| C6 | Passou | `NoCable`, texto exato registrado, áudio do sistema e RTT seguiram normais |
| C7 | **Não feito** | não executável com as ferramentas de hoje |
| C8 | Feito: 0 perdidos, mas **21 esvaziamentos** | cortes na voz: não informado |

### Detalhes que importam

1. **C1, o desenho do teste.** O roteiro pedia um interlocutor em outro dispositivo. O Marcos usou duas contas dele (PC e notebook) na mesma chamada, então a voz que ele ouviu no PC é a dele voltando pelo caminho do teste, e isso não é o eco que o critério procura. Com os dois falando ao mesmo tempo o Meet ficou alternando quem era ouvido, o que ele atribui às duas contas serem dele. Ele diz que numa chamada com outra pessoa "dá tudo certo" e que o notebook ficou mudo. Isso **não prova a ausência de eco para um terceiro**: quem prova é o C3.
2. **C1, números.** O receptor do PC rodou 140 s, enviou 16916 pacotes de microfone (0 erros de envio) e abriu o microfone 2 vezes (chave ligada, desligada, ligada). O notebook aceitou 16916 pacotes, 0 perdidos, 0 esvaziamentos no resumo, atraso do buffer de 9,1 a 20,0 ms, deriva -0/+224, RTT médio 0,39 ms, CPU 1,61% de um núcleo. Pico de nível 1,00 no PC e 0,84 no notebook (provavelmente voz alta; não conferido).
3. **Esvaziamento 1 que volta a 0 (C1, C2).** Aparece por 2 s quando a chave é desligada e volta a 0, como no M2: não é corte e não entra no resumo final.
4. **C2, o Meet.** O que o Marcos viu: com a chave desligada o Meet **não mostrou o microfone como mudo**, mas o áudio do microfone parou de sair ("tecnicamente mutou"); ao religar, voltou sozinho no Meet. Em quantos segundos a voz voltou: não informado.
5. **C3, o critério do plano.** Com o PC desconectado da chamada e uma conta no celular, o Marcos não ouviu o retorno da própria voz. O que o notebook mostrou (3046 blocos enviados em 63 s, o resto ocioso) é compatível com o som do Meet do celular tocando e o retorno do microfone não entrando no canal 1, mas isso não foi conferido bloco a bloco. 2 esvaziamentos (aos 50 s e 54 s), sem perda.
6. **C4, o que o console mostra.** Microfone aberto: `Microfone (Realtek(R) Audio)`, 83 s, saída nos `Alto-falantes (Realtek(R) Audio)`. Pico de nível 0,37 no PC e 0,30 no notebook, 0 perdidos, 0 esvaziamentos. Os níveis não mostram a realimentação crescendo; onde a microfonia se formou (no retorno, no Meet do PC ou na soundbar) não foi separado. Volume, atraso e se o interlocutor ouviu a própria voz: não informados. Não houve tecla `1` de cortar: terminou com Ctrl+C.
7. **C5a, a estimativa.** Soma = captura (100 ms, que o NAudio informa e é o tamanho do buffer configurado, não um atraso medido) + bloco (5 ms) + metade do RTT (0,18 a 0,20 ms) + atraso do buffer do microfone (10,3 a 15,0 ms) + latência efetiva da saída (30 ms): 146,5, 150,2 e 145,5 ms. RTT medido nos três instantes (0,36 a 0,39 ms). **O VB-Cable, o motor de áudio do Windows e o Meet não entram na soma**, então o atraso real que o interlocutor sente é maior que essa estimativa e não foi medido. O pico de nível ficou entre 0,00 e 0,01 nos três instantes (pouca voz). Se a conversa teve incômodo: o Marcos não sabe dizer se os cerca de 150 ms atrapalham (relato), e a conversa não foi de verdade. A nota da Etapa 4 não define um limite aceitável, então se cerca de 150 ms incomoda fica **não avaliado** (o Marcos não sabe dizer, e nenhuma conversa foi de verdade).
8. **C6, sem o VB-Cable.** O app não falhou: recusou o retorno com o texto da `MissingMessage`, o áudio do sistema e o ping seguiram (RTT 0,67 ms), o mudo foi restaurado no fim e o microfone do PC abriu 10 vezes sem erro. Igual ao M6, enquanto a saída está fechada o PC continua mandando e o buffer do notebook transborda (6282); é só o contador. **VB-Cable já reinstalado** (relato do Marcos, depois do teste); reinício do Windows: não informado. O botão guiado e as instruções finais são da Etapa 6 e não foram avaliados.
9. **C8, os 21 esvaziamentos.** Em 1800 s em cabo (RTT médio 0,42 ms, 0 perdidos, 0 fora de ordem, 0 atrasados, 0 transbordamentos) o buffer do microfone esvaziou 21 vezes: aos 63, 133, 234, 304, 373, 447, 518, 587, 662, 732, 802, 872, 942, 1015, 1088, 1159, 1227, 1298, 1371, 1444 e 1512 s. É **um padrão regular de cerca de 70 s** (68 a 75 s entre todos menos um, que levou 101 s) e nenhum nos últimos 288 s. Em cabo, com RTT de 0,4 ms, isso não parece rede; combina com a diferença de relógio entre a captura do microfone do PC e a saída do notebook (a deriva corrigida somou +5204 quadros), mas **a causa não foi investigada** e a direção da deriva não foi conferida no código. Se cada esvaziamento foi audível e se o interlocutor ouviu cortes: **não avaliado**, o Marcos não estava ouvindo o retorno da voz no C8.
10. **C8, o log do PC.** O Marcos avisou que o PC "não tem completo": o log colado começa em t=518 s de 1805 s (o começo se perdeu, provavelmente o limite de linhas do terminal; não verificado). O resumo do PC está inteiro: 360236 pacotes de microfone enviados, 0 erros de envio, 1 abertura, 0 falhas, callback máxima 1090 us e nenhuma de 5 ms ou mais. Nos 1288 s com chave ligada visíveis o pico de nível foi no máximo 0,24 e a mediana 0,00, então o microfone esteve quase sempre em silêncio; o áudio do sistema ficou ocioso (2192 blocos de 359990). **Não houve conversa de verdade** (relato do Marcos): a chamada foi entre os dois dispositivos dele, sem outra pessoa.

### Não verificado depois destes testes

Eco para um terceiro com a chave ligada e a voz do PC (só o C3 indica que o PC não ouve a si mesmo); o atraso real da voz (VB-Cable, Windows e Meet fora da soma, e o 100 ms do NAudio é só o buffer configurado); se a latência de cerca de 150 ms incomodou; se os esvaziamentos do C8 foram audíveis e a causa do padrão de 70 s; a supressão de ruído do aplicativo cortando começo de frases (hipótese do cofre); Teams ou outro aplicativo; o botão guiado; o filtro do canal 2 com pacote de outro computador (C7); a medição por clique (C5b); o volume e a atenuação do C4.

## Conflitos e limites desta preparação

- **D3 e D5:** a nota e o prompt pedem comparar o clique gravado no notebook com um segundo gravador independente. Sem relógio comum isso não dá o atraso (ver C5b). O que sustenta alguma medida é um gravador de duas entradas, que o repositório não tem.
- **`CaptureTest` não grava o "CABLE Output"** (só a captura por processo do sistema).
- **C7** não é executável hoje (sem gerador de canal 2 nem impressão da porta local).
- O botão guiado do item 4.4 (C6) e o indicador visível do item 4.2 são da Etapa 6.

## Linhas para o Marcos registrar no cofre

- **Etapa 4, 4.5 e 4.6 (preparação, 09/12/2026):** roteiro C1 a C8 em `docs/etapa-4-resultados.md`, só roteiro, nada medido; configuração recomendada documentada (fone no PC, "CABLE Output" como microfone no aplicativo de chamada, saída do aplicativo no padrão do notebook, nunca "Escutar" nem o "CABLE Input" como alto-falante). A latência da voz é estimativa por soma (captura informada pelo NAudio, bloco de 5 ms, metade do RTT, atraso do buffer, latência efetiva da saída); VB-Cable, Windows e aplicativo de chamada ficam "não medido".
- **Riscos:** a medição por clique entre dois aparelhos não dá o atraso (sem relógio comum); o filtro do canal 2 com outro computador não é testável sem um gerador; o eco com alto-falante no PC é limitação conhecida.
- **`Testes Opcionais Pendentes` e `Como Fazer os Testes`:** C1 a C8 acima. O cofre é só leitura para o Claude: o Marcos decide se quer que eu edite as notas.

## O que o fechamento precisa (prints e saídas a trazer)

- **M1:** saída do `mics`. **M2:** linhas `microfone aberto` e `[retorno]` (com a latência efetiva) e o resumo. **M3:** console do PC com as teclas. **M4:** foto ou print do ícone de microfone em uso com e sem chave. **M5:** mensagens ao desconectar e reconectar. **M6:** texto da recusa e o painel `mmsys.cpl`. **M7:** a linha `retorno do microfone` de cada alvo.
- **C1:** print do Meet e do console do `ReceiverTest` e do `SenderTest` durante a chamada, e o relato do interlocutor. **C2:** linhas do console ao desligar e religar. **C3:** linha por segundo do `SenderTest` enquanto você falava. **C4:** relato do interlocutor. **C5:** as 3 linhas de componentes e, se houver gravador, o WAV ou o print da medição. **C6:** saída do `list` sem o cabo e o texto da recusa. **C7:** só se houver gerador. **C8:** os dois resumos e o relato do interlocutor.
