# Changelog

## [Não lançado]

Etapa 6, parte 4a (bandeja, 20/12/2026, `docs/etapa-6-resultados.md`): ícone na bandeja do Windows com três estados (inativo, ativo, microfone transmitindo), tema da barra e DPI ao vivo, menu (Abrir, Iniciar ou Parar o papel atual, Sair), notificações discretas de emissor que conecta ou desconecta e de erro (só com a janela escondida), chave "Fechar a janela minimiza para a bandeja" em Configurações (desligada por padrão) e Sair que devolve o mudo antes de encerrar. Host próprio com `Shell_NotifyIcon`, sem pacote novo. Só testes automáticos e um smoke sem "Iniciar": o ícone e o menu não foram vistos (roteiro L1a a L1n no cofre, seção 6L). Testes: 1062 para 1151.

Home, lote de pendências (20/12/2026, `docs/etapa-6-resultados.md`): os cartões Enviar e Receber mostram erro (porta em uso, envio que não iniciou, som que pode ter ficado mudo) em vez de "parado", a Home avisa quando as configurações não foram gravadas, a exceção ao parar na troca de papel vai para o log e, no `settings.json` antigo, só o papel `emissor` migra para o último papel (`receptor` só com "retomar o último papel" ligado). Testes: 1055 para 1062. Não verificado no app real.

Configurações, testes reais G1 (20/12/2026, `docs/etapa-6-resultados.md`): as setas do teclado agora escolhem Escuro, Claro ou Automático (antes só moviam o foco; não verificado a olho). "Trocar a porta" não respondeu no teste real e a causa não foi achada. Testes: 1049 para 1050. Segunda rodada: setas do tema e do alternador pelo `PreviewKeyDown`, "Trocar a porta" por `Click`, atraso sem correção silenciosa pelo controle e versão 0.4.0 no diagnóstico; nada disso verificado no app real. Testes: 1050 para 1053. Terceira rodada: digitar um atraso aceito limpa o aviso de erro sem sair do campo (não verificado no app real). Testes: 1053 para 1054. Quarta rodada: as setinhas do campo do atraso passam o valor ao modelo na hora, então fora de 20 a 40 o aviso aparece (não verificado no app real). Testes: 1054 para 1055. Quinta rodada: o campo do atraso não deixa digitar nem passar pelas setas de um valor fora de 20 a 40 de 5 em 5, e texto incompleto volta ao valor gravado (não verificado no app real). Testes: 1055 para 1080. Sexta rodada, que substitui a quinta: o atraso só muda pelas setinhas e por Cima e Baixo (campo somente leitura; não verificado no app real). Testes: 1080 para 1055.

Home, achados do Marcos (16/12/2026, `docs/etapa-6-resultados.md`): botão com ícone de casa para voltar à tela inicial (ao lado da engrenagem, oculto na Home) e correção do destaque que ficava com a cor do tema anterior no botão principal e na engrenagem depois de alternar Claro e Escuro. Não verificado a olho depois da correção. Testes: 1048 para 1049.

Etapa 6, parte 3c (tela Home, 16/12/2026, `docs/etapa-6-resultados.md`): o app deixa de abrir num papel e abre numa Home com dois cartões clicáveis (Enviar e Receber), a caixa "Mostrar esta tela ao abrir" (mesma opção da linha "Mostrar a tela inicial ao abrir" de Configurações) e conteúdo fixo de ajuda (Como funciona, Antes de começar, Se não conectar e Links). `AppSettings` troca `Role` e `ResumeLastRole` por `LastRole` e `ShowHomeOnStart`, e o `settings.json` antigo (`papel`, `retomarUltimoPapel`) continua abrindo e é regravado no formato novo. `StartupPolicy` decide a abertura (a Home nunca abre sozinha com `--autostart` ou minimizado; a flag é da parte 4). Logo e nome levam à Home, o alternador some na Home e Configurações aberta da Home mostra todas as seções. Com sessão ativa o cartão mostra o estado e trocar de papel reaproveita o diálogo de confirmação. Último texto de tela com "PC" trocado por "computadores", com teste guardião. O botão do site não existe até haver endereço. Só testes automáticos e smoke sem áudio: o roteiro H1a a H1m (cofre, seção 6K) é do Marcos. Testes: 942 para 1048.

Mudo pendente, botão trocado (16/12/2026, `docs/etapa-6-resultados.md`): no teste real o Marcos clicou em "Esquecer pendência" e o fone voltou mudo sem o app devolver o som. O botão e o diálogo saíram (com `ForgetPendingMutes` e `ForgetAll`) e entrou "Ocultar aviso", que só esconde o cartão da tela Enviar: a pendência continua e o som volta quando a saída reaparecer. O cartão volta na próxima abertura do app. Testes: 945 para 942. Não verificado a olho no app real.

Mudo pendente com saída desconectada (15/12/2026, `docs/etapa-6-resultados.md`): o aviso "O som deste dispositivo pode continuar mudo" aparecia em dois lugares e a cada abertura quando o fone da pendência estava desligado. Agora a pendência só de saída desconectada vira um cartão de informação na tela Enviar com o botão "Esquecer pendência" (com confirmação), o alerta amarelo fica para falha de verdade, a faixa do topo só entra no Receptor em falha de verdade e o app tenta devolver o mudo quando o Windows avisa que um dispositivo mudou de estado, com o app parado. Testes: 932 para 945. Não verificado no app real (roteiro G2 no cofre, seção 6J).

Etapa 6, parte 3b (tela Configurações, 14 e 15/12/2026, `docs/etapa-6-resultados.md`): `SettingsPage` e `SettingsViewModel` com gravação automática (porta e atraso depois de 500 ms ou ao perder o foco, inválido nunca grava), tema, dispositivos e atraso do receptor (só no Receptor), chave dos contadores de pacotes da tela Enviar (`ShowPacketCounters`), porta em uso com foco no campo vindo de "Trocar a porta", "Copiar diagnóstico" e "Abrir pasta de logs". Novos no App: log em arquivo (`FileLog`, 1 MB e 7 arquivos), `PrivacyScrubber` (sem IP, usuário, máquina, perfil nem ID de dispositivo), `DiagnosticReport` e troca de papel com sessão ativa pedindo confirmação e devolvendo o mudo antes. As cinco chaves futuras do mockup não aparecem. Só testes automáticos e smoke que só navega, sem áudio: o roteiro G1 (cofre, seção 6I) é do Marcos. Testes: 775 para 932.

Correções dos achados do S1 (14/12/2026): textos neutros sem "PC" e "notebook" nas telas Enviar e Receber, contadores de pacotes ocultos (a opção para mostrá-los fica para a parte 3b), botão "Abrir a janela Som" na faixa do laço (`mmsys.cpl`) e diálogo de saída sem espaço vazio. Testes: 772 para 774.

Etapa 6, parte 3a (tela Enviar, 13/12/2026, `docs/etapa-6-resultados.md`): o App ganha a sessão do emissor (`SenderSession`, que silencia a saída local ao iniciar e devolve o mudo ao parar, ao fechar, ao sair, em falha e na abertura seguinte a uma queda), o `SendViewModel` e a `SendPage` inteira (destino, conexão, áudio capturado, microfone de retorno, faixas e diálogos "Sair do EarMerge?" e "Instalar o VB-Cable?"). No Core, `SenderConnection`. Só testes automáticos e smoke sem áudio: "Iniciar envio" nunca foi acionado no app real (roteiro S1a a S1m no cofre). Testes: 668 para 772.

Aviso de saída desconectada só depois de 2 s sem tocar (era a piscada ao iniciar a recepção) e teste de estresse do jitter buffer sem exigir tempo (13/12/2026).

Diagnóstico opcional `EARMERGE_DIAG=1` da tremida ao iniciar a recepção (`UiTrace`), 13/12/2026, removido no mesmo dia depois que a tremida sumiu.

Listas de saída e microfone não são refeitas quando o aviso de dispositivo não muda nada (hipótese para a piscada ao iniciar a recepção, não verificada), 13/12/2026.

Ícone do dispositivo entende o `IconPath` por posição no `mmres.dll` (L80PRO do PC) e cartão do emissor em uma linha "IP | Porta" (13/12/2026).

Cartão do emissor com IP e Porta UDP rotulados em linhas separadas (13/12/2026) e `scripts/ler-icones-audio.ps1` para ler o `IconPath` dos dispositivos de áudio.

Segundo reteste visual da parte 2b (13/12/2026): o ícone do dispositivo vem do `IconPath` que o Windows usa na janela Som (com o formato físico de reserva) e "Porta" virou "Porta UDP". Não verificado no L80PRO e na LG TV do PC.

Reteste visual da parte 2b (13/12/2026, `docs/etapa-6-resultados.md`): botão Reativar legível, endereço do PC com IP e porta separados, ícone de cada dispositivo pelo tipo que o Windows informa (fone com microfone, fones, alto-falante, tela, microfone) e alto contraste com as cores do Windows em vez dos dicionários HC do WPF UI (testado só com paletas inventadas). Testes: 638 para 651.

Correções dos testes reais R1 da parte 2b (13/12/2026, `docs/etapa-6-resultados.md`): ícones de fone, microfone e microfone cortado nos combos e no botão Silenciar, como no mockup (A1); tema do sistema em alto contraste mesmo com o tema Escuro ou Claro escolhido (A5, não verificado); a opção de animações do Windows é relida ao voltar o foco e na mudança do parâmetro (A3, não verificado). Testes: 637 para 638.

Etapa 6, parte 2b (tela Receber, 11 e 12/12/2026, `docs/etapa-6-resultados.md`): a `ReceivePage` ganha o desenho inteiro, ligado ao `ReceiveViewModel` e ao `SenderCardViewModel`: botão de iniciar e parar, faixas de aviso (porta em uso com "Trocar a porta", silêncio, saída, microfone), endereço com Copiar, saída e microfone com medidor, lista de emissores com cartão que expande, estado vazio e modo estreito. Sem pacote novo e sem mudança no Core. Só smoke local, sem áudio aberto: o roteiro R1 (cofre, seção 6G) é do Marcos.

### Adicionado (parte 2b)
- App: controles `NoticeBanner`, `StartStopButton` e `SenderCard`, cabeçalho de cartão com padrão ExpandCollapse da UI Automation, medidor de 0 a 1 com marca de pico e suavização (`LevelSmoother`), "reduzir movimento" (`MotionWatcher`), modo estreito por largura, temporizador de atualização só com a página visível.
- Testes: 572 para 637 (textos do cartão e da tela, suavização do medidor, render dos estados em PNG, acessibilidade por UI Automation).

Etapa 6, parte 2a (serviço do receptor e lógica da tela Receber, 11/12/2026, `docs/etapa-6-resultados.md`): o App ganha a sessão do receptor, o serviço de configurações editáveis e os view models da tela Receber, sem desenhar a tela (é da parte 2b). Só smoke local, sem dispositivo de áudio aberto: o roteiro N1 é do Marcos.

### Adicionado (parte 2a)
- Core: `MicrophoneFailureReason` e `MicrophoneFailures` (motivo da falha do microfone), `LocalAddresses` (ordem e "provável" da lista de IPs do PC), `SenderName` (nome do emissor no canal 3, limpo e limitado a 32 bytes), `IReceiverOutput` e `IReceiverMicrophone`.
- Network e Audio: o `ControlPinger` manda o nome a cada 5 s; `MicrophoneController.FailureReason`.
- App: `ReceiverSession` (iniciar e parar a recepção, erro de porta em uso ou negada sem exceção), `SettingsService`, `LocalAddressProvider`, `DeviceCatalog`, `ReceiveViewModel` e `SenderCardViewModel` (cartão por `SenderKey`, `Refresh()` para o temporizador da tela).
- Consoles: `FakeSender --nome`; `SenderTest` envia o nome da máquina; `ReceiverTest` mostra o nome.
- Testes: 463 para 571.

Etapa 6, parte 1 (base do app e armazenamento das configurações, 11/12/2026, `docs/etapa-6-resultados.md`): o `EarMerge.App` deixa de ser a janela vazia. Janela principal com alternador de papel (Emissor e Receptor) e engrenagem de Configurações, páginas só com o título, tema escuro, claro ou automático com destaque turquesa e cores de estado, Mica no Windows 11 e fundo sólido no Windows 10, instância única e aviso de Windows antigo. Sem áudio nem rede ligados ao app ainda. Não testado em tela real nem no Windows 10: o roteiro P1 a P8 é do Marcos.

### Adicionado (parte 1)
- Core: `AppSettings`, `ISettingsStore` e `FileSettingsStore` (`%APPDATA%\EarMerge\settings.json`, leitura tolerante, arquivo corrompido guardado como `.corrompido-*`, escrita atômica) e `WindowsVersionCheck` (Windows 10 build 20348 ou superior, ou Windows 11).
- App: pacotes WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2 e Microsoft.Extensions.DependencyInjection 11.0.1; `ShellViewModel`, `ThemeService`, `SingleInstance`, tokens e cores de estado em `Resources/`, ícone do executável (`Assets/EarMerge.ico`).
- Testes: 407 para 458 (o projeto de testes passou a `net10.0-windows10.0.19041.0` para alcançar o App).

## [0.4.0] - 2026-12-11

Etapa 5, design da interface (tag `v0.4.0`): só design no Figma e Markdown, sem código de produção. Resumo das partes 1, 2a, 2b e 3 abaixo; aprovação do Marcos em 11/12/2026 em `docs/etapa-5-aprovacao.md`.

Etapa 5, parte 3 (limpeza, tamanho da janela, movimento, acessibilidade e protótipo clicável): só design no Figma e Markdown, sem código de produção. Atraso do receptor trocado de controle deslizante para `NumberBox` (escolha do Marcos), 40 textos "16 px" ligados à variável de cor, janela com mínimo 720 por 440 e modo estreito, tabela de movimento com "reduzir movimento", contraste calculado (nada precisou mudar), nomes e papéis de acessibilidade, quadro "Receber - parado" e protótipo com 20 reações. Design aprovado pelo Marcos em 11/12/2026 (registro em `docs/etapa-5-aprovacao.md`); o teste de usabilidade não foi feito. Itens sem função no Core consolidados para a Etapa 6.

Etapa 5, parte 2b (Enviar, Configurações, bandeja, diálogos, estados do lado Emissor e fallback do Windows 10): só design no Figma e exportação em `docs/design/telas/`, sem código de produção. Mapa elemento para Core, contrastes novos, decisões tomadas sem perguntar e itens sem função no Core em `docs/etapa-5-resultados.md`. Componentização, protótipo, movimento e acessibilidade completa (parte 3) ainda não foram feitos.

Etapa 5, parte 2a (navegação, tela Receber, cartão de emissor e estados do lado Receptor): só design no Figma e exportação em `docs/design/telas/`, sem código de produção. Navegação com alternador de papel no topo e cartão compacto que expande, escolhidos pelo Marcos. Mapa elemento para Core, contrastes novos e itens sem função no Core em `docs/etapa-5-resultados.md`; Enviar, Configurações, bandeja e diálogos ficaram para a parte 2b.

Etapa 5, parte 1 (base visual e identidade): paleta com contraste WCAG calculado, tokens, tipografia, ícones Fluent, logo "Pente EM" e kit exportado em `docs/design/`. Só design, sem código de produção. Registro em `docs/etapa-5-resultados.md`; telas e estados (parte 2) e protótipo e acessibilidade (parte 3) ainda não foram feitos.

## [0.3.0] - 2026-12-10

Etapa 4, microfone de retorno: o microfone do PC vai para o notebook por UDP (canal 2), toca no "CABLE Input" do VB-Cable e o aplicativo de chamada o usa como "CABLE Output". A captura só abre com a chave do emissor ligada, há mudo, anti-laço e detecção do VB-Cable, tudo ainda pelos consoles de `tools/` (botão, indicador visual e instalação guiada são da Etapa 6). Testes reais do Marcos em 10/12/2026 (M1 a M7 e C1 a C8, em `docs/etapa-4-resultados.md`); pendentes: o ícone de microfone do Windows (não acendeu), o filtro do canal 2 com outro computador, a medição real da latência, cortes ouvidos e a causa de 21 esvaziamentos a cada cerca de 70 s em 30 minutos (C8). Os detalhes por parte estão abaixo.

Etapa 4, parte 3, testes reais C1 a C8 (Marcos, 10/12/2026): registrados em `docs/etapa-4-resultados.md`. Sem mudança de código. C1 a C4, C5a, C6 e C8 feitos; C5b e C7 não feitos. Achado aberto: 21 esvaziamentos do buffer do microfone a cada cerca de 70 s em 30 minutos de cabo (C8), causa não investigada; no C8 o Marcos não ouviu o retorno da voz e não houve conversa de verdade.

Etapa 4, parte 2, testes reais M1 a M7 (Marcos, 10/12/2026): registrados em `docs/etapa-4-resultados.md`. Sem mudança de código. M1, M2, M3, M5, M6 e M7 feitos; M4 parcial (o ícone de microfone do Windows não acendeu com a captura aberta); C1 a C8 seguem sem teste.

Etapa 4, parte 3 (preparação): roteiro da chamada real, sem abrir microfone, saída nem chamada. Itens 4.5 (laço e eco) e 4.6 (latência da voz) só como roteiro C1 a C8 em `docs/etapa-4-resultados.md`, com tabelas em branco para o Marcos; nada foi medido.

### Adicionado (parte 3)
- `docs/etapa-4-resultados.md`: seção "Parte 3: roteiro da chamada real" (componentes da latência da voz e o que cada console já imprime, configuração recomendada, C1 a C8, limites e o que falta de ferramenta).
- Audio: `MicrophoneCapture.LatencyMilliseconds` e `MicrophoneController.LatencyMilliseconds` (valor que o NAudio informa para a captura, não um atraso medido). `tools/ReceiverTest` mostra o valor na linha de abertura do microfone e na linha por segundo.

Etapa 4, parte 2: captura do microfone no PC, lista de microfones, saída do retorno no "CABLE Input" com anti-laço e detecção do VB-Cable. Escrito sem abrir microfone nem saída: o que depende de dispositivo real está como "não verificado" e no roteiro M1 a M7 de `docs/etapa-4-resultados.md`. Botão, foco da janela e indicador visual são da Etapa 6; chamada real, eco, laço medido e latência são da parte 3.

### Adicionado (parte 2)
- Core: `VirtualCable` (acha o "CABLE Input" nas saídas e o "CABLE Output" nas entradas por trecho do nome, nunca o `CABLE In 16ch`; recusa o retorno se o "CABLE Input" for a saída padrão em qualquer dos três papéis; página oficial `https://vb-audio.com/Cable/` e texto de uma frase, sem instalador) e `MicrophoneCapturePolicy` (abre só com chave ligada, fecha na hora que a última desliga, falha de abertura sem temporizador de nova tentativa).
- Audio: `MicrophoneCapture` (`WasapiRecorderBuilder`, modo compartilhado, float 48000 Hz estéreo pedido ao Windows; `WasapiCapture` está obsoleta no NAudio 3.3.0), `MicrophoneController` (thread própria, ligada a `AnyMicrophoneEnabledChanged` e a `MicrophoneReturn.Write`), `MicrophoneReturnPlayback` (saída no "CABLE Input" por id fixo, reaproveitando `AudioOutput`), `MicrophoneDeviceInfo` e `AudioEndpoints`.
- `tools/ReceiverTest`: `mics` e `--mic [id]`. `tools/SenderTest`: `--mic` e `--mic-alvo-ms N`.
- Testes: 367 para 407.

### Alterado (parte 2)
- Audio: `DefaultOutputWatcher` avisa de qualquer fluxo e papel e da remoção de dispositivo. `AudioOutput` aceita um predicado `canOpen` consultado antes de cada abertura. Network: `UdpAudioSender` aceita `microphoneTargetMs` (padrão 20).

Etapa 4, parte 1: microfone de retorno no Core e na rede, ainda sem microfone real nem dispositivo de áudio (captura, saída no "CABLE Input" e VB-Cable são da parte 2).

### Adicionado
- Core: `MicrophoneRoute` (chave do microfone por emissor, desligada ao nascer, com sequência e timestamp próprios do canal 2) e `MicrophoneReturn` (float 48000 Hz estéreo em blocos PCM 16 bits de 5 ms, medidor de nível, mudo, envio só aos emissores com a chave ligada, sem alocação por bloco).
- Core: `SenderRegistry.SetMicrophone`, `IsMicrophoneEnabled`, `AnyMicrophoneEnabled` e o evento `AnyMicrophoneEnabledChanged`; `SenderEntry` ganhou o quarto membro `Microphone`.
- Network: `UdpAudioReceiver.SendTo` (envia pelo soquete da escuta, `DatagramsSent`, `SendErrors`); `UdpAudioSender` aceita o canal 2 só do destino e o entrega ao `Microphone`, um `JitterBuffer` de 20 ms (`MicrophoneReceivedCount`).
- `tools/ReceiverTest`: `--mic-tom HZ`, `--mic-todos`, teclas 1 a 8 e M. `tools/FakeSender`: `--so-controle` e contagem do canal 2 no resumo.
- `docs/etapa-4-resultados.md`.

### Alterado
- Core: o ping válido de uma chave que não está no registro agora cria a entrada, que aparece como Idle (reabre a D5 da Etapa 3, decisão do Marcos em 08/12/2026); com os 8 lugares ocupados o 9º é rejeitado e contado. `ControlUnknownSender` passa a contar os pings de chave nova, criados ou rejeitados.

## [0.2.0] - 2026-12-08

Etapa 3, núcleo do receptor: jitter buffer, vários emissores, mixer, saída puxada e canal de controle com RTT, ainda só pelos consoles de `tools/`.

### Adicionado
- Core: canal de controle (Etapa 3, parte 3): `ControlMessage` (payload fixo de 17 bytes, ping e eco), `ControlEchoResponder` com `TokenBucket` (limite global de 50 ecos por segundo), `RttTracker` (RTT pelo relógio do emissor, média móvel, volta a "não medido" depois de 5 pings sem eco) e `SenderControl` (vida e RTT informado de cada emissor).
- Network: `ControlPinger` (1 ping por segundo pelo soquete do áudio); `UdpAudioSender` recebe o eco no mesmo soquete, só do destino; `UdpAudioReceiver` responde ao ping com eco do mesmo tamanho, sem alocar.
- `tools/FakeSender`: pinga por padrão; `--sem-controle` desliga e `--so-controle-apos N` para o áudio depois de N s e segue só pingando. `tools/SenderTest` imprime RTT, metade do RTT e ecos. `tools/ReceiverTest` mostra o RTT informado por emissor e, no resumo, ecos enviados, descartados e controle inválido.
- `docs/etapa-3-resultados.md`: parte 3 (código), com o roteiro dos testes reais R1 a R11.
- Core: `SenderKey` (IP e porta de origem) e `SenderRegistry` (até 8 emissores, um `JitterBuffer` cada, lista copy-on-write lida sem lock pela thread de áudio, expiração em Disconnected após 10 s, `GetSnapshots`, `RestartAll`) (Etapa 3, parte 2).
- Core: `JitterBuffer.Restart()` (refaz o pré-enchimento e mantém os contadores), `Mixer` (soma em PCM 16 bits com limitador de ataque imediato e liberação de 200 ms), `CallbackMeter` e `OutputReopenPolicy` (Etapa 3, parte 2).
- Audio: `AudioOutput` (segue a saída padrão ou fica em dispositivo fixo e reabre em outra thread, sem laço quente) (Etapa 3, parte 2).
- `tools/ReceiverTest`: `--alvo-ms N` (5 a 200, padrão 30), um bloco por emissor a cada segundo e puxador simulado em `--sem-audio`.
- Core: `JitterBuffer` por emissor (anel endereçado pelo timestamp, pré-enchimento, reordenação, perda e silêncio intencional com o tamanho exato, fade de 1,5 ms nas bordas, esvaziamento e transbordamento contados à parte, entrada hostil sem exceção nem alocação) e correção de deriva de um quadro por vez com média móvel e histerese (Etapa 3, parte 1).
- Core: `SenderStateMachine` (Connecting, Active, Idle, Disconnected, com o tempo por parâmetro), `LossWindow` (perda em janela deslizante de cerca de 10 s) e `SenderSnapshot` (leitura consistente com a latência estimada) (Etapa 3, parte 1).
- Core: `PacketReceiveStats.Accept` aceita um cabeçalho já lido.
- `tools/FakeSender`: emissor simulado com tom, `--ppm`, `--perda`, `--atraso-ms`, `--jitter-ms`, `--reordenar`, `--rajada`, `--seq-inicial` e `--semente`; cada instância usa a própria porta local (Etapa 3, parte 1).
- `docs/etapa-3-resultados.md`: resultados da Etapa 3, parte 1.

### Alterado
- Core: o ping de um emissor já registrado mantém a entrada viva: sem áudio ele aparece como Idle e só sai da lista depois de 10 s sem áudio **e** sem ping. `SenderRegistry.IgnoredChannel` passa a contar só o microfone; o controle tem `ControlPings`, `ControlUnknownSender` e `ControlInvalid`. `SenderRegistry.GetSnapshots` perdeu o parâmetro `rttMs` e usa o RTT que cada emissor informou (sem ping com RTT há mais de 5 s, `null`).
- Network: `UdpAudioSender` agora liga o soquete (`Any:0`) antes do primeiro envio; `UdpAudioReceiver` ganhou o `ControlResponder` opcional.
- Network: `UdpAudioReceiver` entrega todo datagrama válido, também o fora de ordem e o duplicado, com a chave de origem e o instante; a contagem e a reordenação são do `JitterBuffer`. Saem `SourceChanged`, `SourceChanges`, a zerada de contadores e `Stats` (a D8 da Etapa 2: agora duas origens são dois emissores).
- Audio: `PcmPlayer` virou saída puxada (o mixer preenche o buffer do WASAPI). Saem `AddSamples`, `TakeQueueRange`, `Underruns`, `Overflows`, `MaxQueueMilliseconds` e a fila `BufferedWaveProvider`.
- `tools/ReceiverTest` reescrito sobre registro, mixer e `AudioOutput`.
- Porta UDP padrão de 50555 para 45555: o Windows exclui intervalos UDP da faixa dinâmica (49152 a 65535), que mudam a cada reinício, e a 50555 já deu `AccessDenied`. Ainda dá para escolher outra porta por argumento nos consoles. A regra de firewall passa a ser `EarMerge UDP 45555`.

### Corrigido
- Core: o `JitterBuffer` não conta mais um esvaziamento falso quando um pacote atrasado, descartado, chega entre o esvaziamento e a volta de um emissor em silêncio digital (Etapa 3, parte 1).

## [0.1.0] - 2026-12-07

Marco M1, prova de conceito: o áudio do notebook toca no fone do PC por UDP com o notebook mudo, só pelos consoles de `tools/`.

### Adicionado
- Estrutura inicial da solução, testes de exemplo e integração contínua.
- Core: conversor float para PCM 16 bits, fragmentador em blocos de 5 ms, detector de silêncio e medidor de nível (Etapa 1, parte 1).
- Audio: `SystemAudioCapture` (captura por processo em formato fixo de 48000 Hz, 2 canais, float 32 bits) e `OutputDeviceInfo` (saída padrão ou por identificador, só leitura) (Etapa 1, parte 2).
- `tools/CaptureTest`: mede ritmo, silêncio, nível e CPU da captura e grava WAV opcional (Etapa 1, parte 2).
- `tools/StartupGapTest`: compara os primeiros pacotes zerados da captura por processo com o loopback do sistema no mesmo relógio (QPC).
- `docs/etapa-1-resultados.md`: resultados dos testes T1 a T7 de 04/12/2026.
- Core: protocolo UDP (`PacketHeader` de 20 bytes little-endian, `PacketBuilder`, `PacketReceiveStats` com janela de 64 pacotes) e porta padrão 50555 (Etapa 2, parte 1).
- Network: `UdpAudioSender` (soquete não conectado, sem fragmentação IP, erros contados) e `UdpAudioReceiver` (thread própria, troca de origem zera contadores) (Etapa 2, parte 1).
- Audio: `PcmPlayer` (`WasapiPlayerBuilder`, modo compartilhado, event sync, 30 ms) com fila `BufferedWaveProvider`, e `OutputDeviceInfo.ListActive()` (Etapa 2, parte 1).
- `tools/SenderTest` e `tools/ReceiverTest`: emissor e receptor de teste com `--segundos N`; o receptor tem o modo `list` e `--sem-audio` (Etapa 2, parte 1).
- `docs/etapa-2-resultados.md`: resultados dos testes T1 a T6 de 04/12/2026 e, na parte 2, dos testes T1 a T8 do mudo de 07/12/2026.
- Core: `OutputMuteGuard` (grava o estado original antes de silenciar e só apaga a entrada depois de restaurar), `FilePendingMuteStore` (arquivo atômico em `%LOCALAPPDATA%\EarMerge\mudo-pendente.json`) e as interfaces `IMuteDevices` e `IPendingMuteStore` (Etapa 2, parte 2).
- Audio: `CoreAudioMuteDevices` (mudo por dispositivo, só em dispositivo ativo) e `DefaultOutputWatcher` (observa troca da saída padrão e chegada de dispositivo) (Etapa 2, parte 2).
- `tools/SenderTest`: silencia a saída padrão do notebook por padrão e restaura ao parar, no Ctrl+C, ao fechar a janela e na próxima abertura; novas opções `--sem-mudo` e `--restaurar`, e uma instância por vez (Etapa 2, parte 2).

### Corrigido
- Troca da saída padrão com o mudo ativo: o novo dispositivo é silenciado antes de o antigo ser restaurado e o observador age no primeiro sinal, para o som do notebook não vazar por cerca de meio segundo (PR #35).
- `CoreAudioMuteDevices` só lê e escreve o mudo de dispositivo ativo e confere a leitura depois de escrever: um fone Bluetooth desligado aceitou a restauração sem efeito e voltou mudo ao reconectar (PR #36).
- Core: `PacketBuilder.UndoSequence()` e `SenderTest`: a sequência passa a avançar só em pacote enviado (D2); antes um envio que falhava virava perda falsa no receptor.
- Network: `UdpAudioSender.LastError` guarda o código do último erro de soquete; `SenderTest` o imprime.

### Alterado
- `EarMerge.Audio` e `EarMerge.App` passam para `net10.0-windows10.0.19041.0`.
- `.gitignore` ignora `*.wav`.
