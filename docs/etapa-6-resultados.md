# Etapa 6: resultados

Registro da Etapa 6. Esta página cobre a parte 1 (base do app e armazenamento das configurações) e a parte 2a (serviço do receptor e lógica da tela Receber, no fim do arquivo). As partes 2b (tela Receber), 3 (Enviar e Configurações) e 4 (iniciar com o Windows, bandeja, erros e fidelidade ao mockup) ainda não foram feitas.

## Parte 1: base do app

- Data: 11/12/2026.
- Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300.
- Driver de áudio: não se aplica. Nenhum áudio foi aberto nesta parte e o App ainda não usa Core, Audio nem Network além das configurações.
- Ramo: `feature/etapa-6-parte-1-base-app`.
- O que entrou: esqueleto do app (6.1) e só o armazenamento do 6.4 (`settings.json`, Load e Save). A gravação automática com atraso é da parte 3.

### Pacotes (D2)

| Pacote | Versão | Fonte da confirmação (11/12/2026) |
|---|---|---|
| WPF-UI | 4.3.0 | Lista de versões e `.nuspec` na API do NuGet: última estável, com grupo `net10.0-windows7.0`. API conferida no Context7 (`/lepoco/wpfui`) |
| CommunityToolkit.Mvvm | 8.4.2 | API do NuGet: última estável. O `.nuspec` não tem alvo `net10.0` próprio (tem `net8.0`, `net8.0-windows10.0.17763` e `netstandard`), então vale o alvo compatível. Atributos conferidos no Context7 (`/communitytoolkit/dotnet`) |
| Microsoft.Extensions.DependencyInjection | 11.0.1 | API do NuGet: última estável, com grupo `net10.0`. A 10.0.16 (linha do .NET 10) também serve; vale a mais recente, como pedido |

Todos em `Directory.Packages.props`. O WPF UI funcionou com o .NET 10: compilou com 0 avisos e a janela abriu no smoke. `WPF-UI.Tray` fica para a parte 4.

### Decisões e como ficaram

- D1 navegação: `ShellViewModel` (papel e página, sem serviço de navegação separado: ele já é a navegação). O alternador é um `RadioButton` com modelo próprio (`SegmentRadioButton`, `Resources/Controls.xaml`), `AutomationProperties.Name`, anel de foco de 2 px e área mínima de 32 px de altura. A engrenagem alterna entre Configurações e a página do papel. As três páginas só têm o título.
- D3 tema: `ThemeService`. Escuro e claro fixos, ou automático (`ApplicationThemeManager.ApplySystemTheme` mais `SystemThemeWatcher.Watch` com `updateAccents: false`). O evento `ApplicationThemeManager.Changed` reaplica o destaque turquesa (`#2DD4BF` no escuro, `#0F766E` no claro) e troca o dicionário de cores de estado. Em alto contraste o destaque do projeto não é aplicado.
- D3 Mica: só se `WindowsVersionCheck.IsWindows11`; senão `WindowBackdropType.None`, e o `FluentWindow` cai no fundo sólido do tema (`ApplicationBackgroundColor`).
- D4 tokens: `Resources/Tokens.xaml` (espaçamento 4 a 48, raios 4 e 8, estilos `Text.Caption`, `Text.Body`, `Text.BodyStrong`, `Text.Subtitle`, `Text.Title`). Os valores batem com a lista do prompt: não houve divergência com `docs/etapa-5-resultados.md`.
- D5 janela: 1000 por 720 (90% da área útil se a tela for menor), mínimo 720 por 440.
- D6 DI: `ServiceCollection` no `App`, com `ISettingsStore`, `AppSettings`, `ThemeService`, `ShellViewModel` e `MainWindow`.
- D7 instância única: mutex `Local\EarMerge-<SID do usuário>` e evento nomeado `Local\EarMerge-<SID>-mostrar`. A segunda execução chama `AllowSetForegroundWindow`, sinaliza o evento e encerra com código 0; a primeira restaura a janela se estiver minimizada e a ativa.
- D8 configurações (Core): `AppSettings`, `ISettingsStore`, `FileSettingsStore`. Arquivo em `%APPDATA%\EarMerge\settings.json`, nomes em português para editar à mão. Leitura tolerante: campo desconhecido é ignorado, valor inválido volta ao padrão só daquele campo com aviso, arquivo que não é JSON de objeto vai para `settings.json.corrompido-AAAAMMDDHHMMSS` e a leitura devolve os padrões com aviso. Escrita atômica (temporário vizinho, descarga para o disco e troca), como o `FilePendingMuteStore`.
- D9 ícone: `src/EarMerge.App/Assets/EarMerge.ico` com 7 imagens PNG (16, 24, 32, 48, 64, 128 e 256 px) dos arquivos de `docs/design/icones/app/`, montado por script descartável fora do repositório. Ligado por `ApplicationIcon` e usado também como ícone da janela e da barra de título. Os ícones de interface (laptop, fone, engrenagem) são do `SymbolIcon` do WPF UI (fonte Fluent): nenhum SVG foi copiado.
- D10 Windows mínimo: `WindowsVersionCheck.IsSupported` (Core, testada). Abaixo do mínimo, um `InfoBar` de aviso aparece no alto da janela e o app segue.

### Escolhas minhas sem fonte (o Marcos confirma na parte 3)

| Item | Valor | Motivo |
|---|---|---|
| Papel inicial na primeira abertura | Receptor | O Receptor só abre uma porta; o Emissor muda o mudo do dispositivo local |
| Iniciar minimizado | desligado | Conservador |
| Retomar o último papel e começar a operar | desligado | Nada começa a operar sozinho |
| Fechar a janela minimiza para a bandeja | desligado | Fechar encerra de verdade e restaura o mudo |
| Atualização automática | desligada | Fica para a Etapa 9 |
| Faixa válida da porta | 1024 a 65535 | Acima das portas reservadas, como diz o plano (3.7). O padrão 45555 continua. Não verificado contra intervalos excluídos do Windows |
| Atraso do receptor | 20, 25, 30, 35 ou 40 ms | Faixa e passo do D8; outro valor volta a 30 |
| IP do PC | vazio ou IPv4 com 4 partes | O protocolo é só IPv4 |
| Ids de dispositivo | nulo ou vazio segue o padrão do Windows | Igual ao `AudioOutput` |
| Cores de estado | chaves próprias (`StateActiveBrush` etc., um dicionário por tema) | Ver conflitos |
| Fonte | `Segoe UI Variable, Segoe UI` | A reserva cobre o Windows 10 |
| Fundo sólido claro no Windows 10 | `#FAFAFA` (`ApplicationBackgroundColor`) | Ver conflitos |
| Projeto de testes | passou a `net10.0-windows10.0.19041.0` e referencia o App | O `ShellViewModel` está no App, que é `net10.0-windows`; é a menor solução. O CI roda em `windows-latest` |

### Conflitos e divergências

- Reserva do Windows 10 no tema claro: `docs/etapa-5-resultados.md` cita `#F3F3F3` (base) ou `#FAFAFA` (`ApplicationBackgroundColor`) e não decide, e o cofre cita os dois. Segui o prompt: `#FAFAFA`. Na prática o valor vem do próprio WPF UI, não de uma cor escrita no projeto.
- "Cores de estado sobrescrevem as do WPF UI": não encontrei chave documentada do WPF UI para esses seis estados, então criei chaves do projeto (`StateConnectingBrush` etc.). Elas só existem no projeto; as telas das partes 2 e 3 devem usar essas. Não verificado: se algum controle do WPF UI usa a cor própria dele para esses estados.
- Cofre (6.1) pede "copiar só os Fluent System Icons usados": nesta parte nenhum SVG foi copiado, porque o `SymbolIcon` do WPF UI já traz a fonte Fluent. Se faltar algum ícone nas partes 2 e 3, copiar o SVG com a licença MIT.
- Cofre (6.1) pede DI para Core, Audio e Network: só entra o que uma tela usa (D6), nas partes 2 e 3.

### Verificação (11/12/2026)

- `dotnet build EarMerge.sln -c Release`: 0 avisos e 0 erros.
- `dotnet test EarMerge.sln -c Release`: 458 aprovados (linha base 407; 42 do Core e 9 do `ShellViewModel`). Nenhum teste grava no `%APPDATA%` real: os do Core usam pasta temporária.
- Smoke (não é teste real): sem `settings.json`, o App abriu e a janela "EarMerge" existiu depois de 6 s; a segunda execução encerrou com código 0 e a primeira seguiu viva; só os dois processos iniciados por mim foram encerrados. O App não criou `%APPDATA%\EarMerge` (ainda não grava nada).
- Smoke com `settings.json` corrompido: não feito. O App não oferece outro caminho de arquivo e o Windows ignora a variável `APPDATA` para a pasta conhecida. Fica para o P6.

### Correções visuais depois do reteste (13/12/2026)

Prints do Marcos de 13/12/2026 (00:57 a 00:59 e a janela com "Reativar"), depois das correções A1, A3 e A5. Nada abaixo foi aberto no app real por mim; conferido só nos PNGs dos testes de tela.

- **Reativar ilegível.** Com o mudo ligado o botão fica no destaque, e o texto novo (dentro de um `StackPanel`) saía claro sobre o turquesa. O conteúdo agora tem a cor "texto sobre o destaque" quando o mudo está ligado (e a cor normal quando não), sem o estilo implícito do `TextBlock`. Conferido nos PNGs escuro e claro.
- **Endereço do PC.** O bloco passou de "192.168.0.107:45555" numa linha só para IP e Porta lado a lado, cada um com rótulo e separados por um traço vertical. A linha das outras redes segue o mesmo desenho ("Outra rede: Ethernet 2", IP, traço, "Porta" e o número). O botão virou "Copiar IP" (copia só o IP, como antes). O texto de `AddressLine` e `OtherAddress.Text` não mudou (a UI Automation continua lendo o endereço inteiro). Escolha minha: tamanho do traço e espaçamentos, sem fonte.
- **Ícones dos dispositivos.** A lista de saída mostrava fone em tudo. Agora o ícone vem do tipo físico do dispositivo (`PKEY_AudioEndpoint_FormFactor`, valores de `EndpointFormFactor` da documentação da Microsoft, lido em `AudioEndpoints.ListActive`): fone com microfone (Headset) ou fones (Headphones) com ícone de fone, alto-falantes, entrada de linha e monofone com alto-falante, HDMI com tela, microfone com microfone (o Headset na lista de microfones usa o ícone de fone com microfone). "Padrão do Windows" leva o ícone do dispositivo que é o padrão agora (saída: papel Multimedia; entrada: papel Console, como o app abre). Segui a janela Som do Windows (reprodução e gravação), não o menu rápido de som do Windows 11, que desenha alto-falante em tudo. Tipos que o Windows não informa (rede, S/PDIF, digital, desconhecido) ficam com o ícone de alto-falante. Medido na sonda só-leitura deste notebook (NOTEBOOK-MARCOS): "Alto-falantes (Realtek(R) Audio)" veio como Speakers e o "Grupo de microfones (Realtek(R) Audio)" como Microphone; o CABLE Input e o CABLE Output vieram como Speakers, tipo que o driver virtual declara. O Headset L80PRO e a LG TV do PC não foram lidos por mim: não verificado se vêm como Headset e HDMI. Trocar o ícone nas Configurações, como o Marcos sugeriu para depois, não foi feito.
- **Alto contraste (R1m, de novo).** Com o alto contraste ligado o app já seguia o Windows, mas nos prints de Aquáticos, Céu noturno, Deserto e Entardecer a aba "Receptor" e o "Iniciar recepção" ficaram com texto claro sobre destaque claro, e no Deserto o fundo da janela ficou escuro com texto escuro. Causa: os dicionários HC1, HC2, HCBlack e HCWhite do WPF UI trazem cores fixas das paletas padrão e não as do Windows. Agora o app não usa mais esses dicionários: com alto contraste ligado usa o tema Claro ou Escuro (pela cor da janela do sistema) e escreve por cima as cores e pincéis base (fundo, texto, bordas, destaque, texto sobre o destaque, texto desabilitado) com as cores do sistema (`HighContrastColors`), o par Highlight e HighlightText, o par Window e WindowText e o GrayText que o Windows garante legíveis. Refaz ao ligar, desligar e ao trocar de tema de contraste (`SystemEvents.UserPreferenceChanged`, categorias Color e General). Testado só com paletas inventadas (`HighContrastTests`, 3 paletas, PNGs `receber-alto-contraste-*`): o Windows de verdade não foi ligado por mim. Não verificado nas 4 paletas reais; o Marcos precisa repetir o R1m. O `Transmitindo` laranja e os estados verde e azul seguem com as cores do app, também em alto contraste.
- Os testes de tela (`HighContrastTests`, `ReceivePageAutomationTests` e `ReceivePageRenderTests`) entraram na coleção xUnit "Interface": um deles falhou uma vez porque outro mudava o tema global no meio, já que usam um `Application` só.
- Testes: 638 para 651.

### Segundo reteste visual (13/12/2026, 01:25 a 01:30)

Prints do Marcos no PC (Headset L80PRO, LG TV, Alto-falantes Realtek) depois do PR #93.

- **Ícones ainda diferentes.** Na lista de saídas o Headset (L80PRO) saiu com ícone de alto-falante, e a janela Som do Windows mostra fone com microfone. Causa: o formato físico (`PKEY_AudioEndpoint_FormFactor`) que o driver informa não é o que o Windows desenha. O Windows desenha o ícone da propriedade `IconPath` do dispositivo (`%windir%\system32\mmres.dll,-NNNN`). Agora `AudioEndpoints` lê primeiro o `IconPath` (`EndpointKinds.FromIconPath`) e, se não reconhecer, o formato físico. Números do `mmres.dll` conferidos a olho nos ícones extraídos neste notebook (NOTEBOOK-MARCOS): 3010, 3019 e 3030 alto-falante, 3011 fones, 3014 e 3021 microfone, 3015 fone com microfone, 3017 tela. Os outros (3012 RCA, 3013 digital, 3016 monofone, 3018 placa, 3020 grupo de microfones) não entram: caem no formato físico. Neste notebook a leitura crua do `IconPath` foi conferida (Realtek 3010, grupo de microfones 3020, CABLE com ícone do próprio driver). **Não verificado:** o `IconPath` real do L80PRO e da LG TV, que só existem no PC. Se o L80PRO usar um ícone do driver dele e não o 3015, ele continua como alto-falante; nesse caso o Marcos precisa me passar o valor da propriedade `{259abffc-50a7-47ce-af08-68c9a7d73366},12` do dispositivo (chave `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\<id>\Properties`, só leitura). Trocar o ícone nas Configurações foi anotado no cofre (Etapa 6, tarefa 6.4), não implementado.
- **"Porta" virou "Porta UDP"**, no endereço principal e nas outras redes (pedido do Marcos).
- **"Outras redes".** Pergunta do Marcos: por que existe e a porta é de quê. Existe porque o PC pode estar em mais de uma rede e o emissor precisa do IP da rede em que ele está (ordem em `LocalAddresses.Order`, gateway primeiro, decisão da parte 2a). Neste PC as duas outras são adaptadores virtuais (VirtualBox "Ethernet 2" e Hyper-V "vEthernet (Default Switch)"), inúteis para um notebook. Não alterei a lista: esconder adaptador sem gateway esconderia também uma ligação direta por cabo entre os dois PCs. Decisão do Marcos em 13/12/2026: deixar como está.
- **Alto contraste com as 4 paletas reais (R1m).** Prints de Aquáticos, Céu noturno, Deserto e Entardecer: aba "Receptor" com texto escuro legível sobre o destaque claro (Aquáticos, Céu noturno, Entardecer) e texto branco sobre marrom (Deserto), fundo e texto da janela de acordo com cada tema. Leitura minha a olho nos prints, não é resultado de um teste do roteiro R1m (itens do roteiro ainda sem registro). Nada alterado.

### Cartão do emissor e leitura dos ícones no PC (13/12/2026, 01:45)

- **IP e porta do emissor separados.** O cabeçalho do cartão mostrava "192.168.0.14:51715". Agora, com nome, a segunda e a terceira linha mostram "IP" e "Porta UDP" rotulados, como o endereço do PC. Duas linhas e não uma com traço porque a coluna do nome é estreita (as outras colunas têm largura fixa) e a porta saía cortada. Sem nome o título continua "IP:porta" e a segunda linha "Nome não informado". Conferido só nos PNGs de 720 e 1000 de largura.
- **Microfone.** A lista de microfones usa a mesma regra dos ícones da saída (`IconPath` e, se não reconhecer, o formato físico). Vale o mesmo limite: o `IconPath` do microfone do L80PRO no PC não foi lido.
- **Leitura do `IconPath` no PC.** O Marcos relatou que os ícones continuaram como antes. Não sei se o app do PC foi recompilado depois do PR #94. Para ver o que o Windows informa de cada dispositivo ativo (só leitura do registro, não grava nada) existe `scripts/ler-icones-audio.ps1`: `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\ler-icones-audio.ps1`. Testado neste notebook (NOTEBOOK-MARCOS). Não verificado no PC.

### Ícones do L80PRO no PC e cartão em uma linha (13/12/2026, 01:58)

- **Leitura do PC (`scripts/ler-icones-audio.ps1`, PC-MARCOS, Windows 10.0.26300).** Headset (L80PRO): `IconPath` `C:\WINDOWS\system32\mmres.dll,6`, formato físico 1. Alto-falantes (Realtek): `mmres.dll,10`, formato 1. Microfone (L80PRO): `mmres.dll,6`, formato 4. Microfone (Realtek): `%windir%\system32\mmres.dll,-3014`, formato 4. A LG TV não apareceu na saída (o script filtrava só estado 1; agora lista todos e mostra o `Estado`). Causa dos ícones errados: o driver do L80PRO grava o ícone como **posição** no arquivo (número positivo) e não como id de recurso (negativo), e o formato físico dele é 1 (alto-falante). `FromIconPath` agora entende a posição: a posição 0 a 13 é a ordem crescente dos ids 3004, 3010 a 3021 e 3030 do `mmres.dll` (conferido a olho extraindo os ícones por posição no notebook: 6 é o fone com microfone, 10 o alto-falante). Vale para o `mmres.dll` do build 10.0.26300; outro build pode ter outra ordem (não verificado). Posições acima de 13 ficam Unknown e caem no formato físico. Não verificado no app do PC.
- **Cartão do emissor em uma linha**, pedido do Marcos: "IP 192.168.0.14 | Porta 50412". Aqui o rótulo é "Porta" (não "Porta UDP"): com o selo "Microfone transmitindo" a coluna do nome é estreita e, com "Porta UDP", a porta saía cortada (visto no PNG de 1000 de largura). A dica e o nome para leitor de tela levam "IP 192.168.0.14, Porta UDP 50412". Isto substitui o formato de duas linhas da seção anterior.
- **Microfone sem passar áudio ao notebook (relato do Marcos, print das 01:57).** No print a chave do emissor estava desligada ("Fechado: nenhuma chave ligada"), o emissor aparecia Ocioso e o microfone escolhido era "Microfone (Realtek(R) Audio)", não o do L80PRO. Causa não determinada: falta saber se a chave foi ligada, se o `SenderTest` do notebook rodou com `--mic` e qual dispositivo tocou o canal 2 no notebook. É o mesmo ponto aberto do A2 (R1e e R1f). Nada alterado no código.

### Microfone no notebook e ícones no PC (13/12/2026, 02:08 a 02:11)

Máquinas: PC-MARCOS (app) e NOTEBOOK-MARCOS (`SenderTest ... --sem-mudo --mic`), Windows 10.0.26300.0.

- **Ícones, conferidos pelo Marcos no PC (prints das 02:10 e 02:11).** Na lista de saídas o "Headset (L80PRO)" e o "Padrão do Windows" saíram com o ícone de fone com microfone, o "Alto-falantes (Realtek(R) Audio)" com alto-falante e a "LG TV" com tela. O "Padrão do Windows" do microfone também saiu com fone com microfone. Resolvido pelo `IconPath` por posição (`mmres.dll,6`). Ícone do microfone na lista aberta não foi visto em print.
- **Microfone que "não pega" no notebook.** No app do PC a chave do emissor estava ligada, o selo "Microfone transmitindo" apareceu e o "Capturando (chave de algum emissor ligada)" também (print das 02:10). No notebook o `SenderTest` recebeu o canal 2 (6338 pacotes aceitos, 0 perdidos, 0 fora de ordem, 0 descartados de outra origem), mas a decisão do anti-laço foi `RefusedLoop` e a saída ficou fechada: "O CABLE Input é um dispositivo padrão de reprodução do Windows". Por isso o Gravador de Som, gravando o "CABLE Output" no notebook, ficou sem onda (print das 02:10). Os "transbordamentos" altos são esperados com a saída fechada. Causa conferida, só leitura, neste notebook: o dispositivo padrão de reprodução para o papel **Comunicações** é o "CABLE Input"; Console e Multimedia são os Alto-falantes Realtek. O anti-laço recusa o CABLE Input como padrão em qualquer papel (D7 da Etapa 4). Para o retorno tocar, o "CABLE Input" não pode ser o padrão de nenhum papel: Som, aba Reprodução, clicar com o botão direito nos Alto-falantes e escolher "Definir como Dispositivo de Comunicação Padrão". Ação do Marcos no Windows do notebook, não feita por mim. Depois disso o retorno ainda **não foi testado**: voz chegando ao "CABLE Output" no notebook continua não verificado (A2 segue aberto).
- **Observação.** No mesmo notebook o microfone padrão (os três papéis) é o "CABLE Output". Quem grava o microfone padrão do notebook recebe o retorno do PC, que é o desejado para chamada, mas o app de chamada não pode usar o "CABLE Input" como saída padrão de comunicação, senão forma laço.

### Microfone sem chegar ao notebook e tremida ao iniciar (13/12/2026, 02:08 a 02:12)

- **Voz não saía no notebook (A2, agora com `SenderTest --mic`).** Rodada de 45 s do Marcos no NOTEBOOK-MARCOS (Windows 10.0.26300.0) contra o app do PC (192.168.0.107:45555, chave ligada, selo "Microfone transmitindo", ícone de microfone do Windows ligado no PC): o canal 2 chegou ao notebook (6338 pacotes aceitos, 0 perdidos, 0 fora de ordem, buffer em Active), mas a decisão foi `RefusedLoop` e a saída ficou fechada, então nada tocou no "CABLE Input" e o Gravador de Som no "CABLE Output" gravou silêncio. RTT de 0,40 a 4,45 ms. **Causa (medida, só leitura, neste notebook às 02:15):** o dispositivo de comunicação padrão de reprodução é o "CABLE Input" (Render Communications = CABLE Input; Console e Multimedia = Alto-falantes Realtek). O anti-laço (D7 da Etapa 4) recusa quando o "CABLE Input" é padrão em qualquer papel, de propósito: um app de chamada que use o dispositivo de comunicação padrão tocaria a voz de volta no cabo. Não é defeito do app do PC. Para liberar: na janela Som do notebook, aba Reprodução, escolher outro dispositivo (Alto-falantes) como "Dispositivo de Comunicação Padrão". Depois disso o retorno deve abrir (não verificado). A conferência da voz chegando ao "CABLE Output" (A2) continua pendente. O app não mostra esse motivo na tela do PC: quem recusa é o notebook (a tela Enviar é da parte 3).
- **Tremida ao clicar em "Iniciar recepção" (relato do Marcos).** Não reproduzido. Medi no teste de tela, com janela de 440 de altura e rolagem em 60, que ao iniciar a recepção a altura do conteúdo, a posição da rolagem e a barra de rolagem não mudam (extensão 653, deslocamento 60, nos 8 instantes de 0 a 280 ms). Então a causa não é o reposicionamento da rolagem. Suspeita, **não verificada**: `ToggleReception` chama `_session.Start()` na thread da interface e a abertura real da saída (WASAPI) pode segurar a janela por alguns instantes. Não abri dispositivo para medir. Para medir de verdade seria preciso cronometrar `Start()` no app real (feito só pelo Marcos).

### Voz chegou ao notebook e piscada ao iniciar (13/12/2026, 02:21)

- **Voz no notebook (A2).** O Marcos relatou "agora foi certinho o mic" depois de trocar o dispositivo de comunicação padrão de reprodução do notebook. Saída do `SenderTest ... --sem-mudo --mic` enviada por ele (NOTEBOOK-MARCOS, Windows 10.0.26300.0, 13/12/2026 02:19, 27 s, contra o app do PC): decisão `Play`, saída `Playing` no CABLE Input com latência efetiva 30 ms (pedida 30); canal 2: 4586 pacotes aceitos, 0 perdidos, 0 fora de ordem, 0 atrasados, 0 esvaziamentos, 0 transbordamentos, 0 ressincronizações, deriva -0/+330; atraso do buffer do microfone entre 8,5 e 15,0 ms (alvo 20); RTT médio 0,56 ms; 0 erros de envio. O nível de pico na saída ficou em 0,00 a 0,02 (escala de 0 a 1): chegou som, mas baixo, e se a voz ficou audível no "CABLE Output" foi o relato do Marcos ("certinho"), sem gravação conferida por mim. Isto fecha o A2 para a captura no cabo, não verifica chamada nem latência da voz.
- **Piscada ao clicar em "Iniciar recepção".** Causa não confirmada. Hipótese mais provável: iniciar abre a saída e o microfone, o Windows avisa de dispositivos (`DeviceCatalog.Changed`) e `RebuildDevices` fazia `Clear` e `Add` nas duas listas, o que esvazia as caixas de saída e microfone por um quadro. `Fill` agora só refaz a lista se ela de fato mudou (comparação por `DeviceChoice`). Teste `Aviso_de_dispositivo_sem_mudanca_nao_refaz_as_listas`. Não vi a piscada acontecer e não abri dispositivo: **não verificado se era essa a causa**. A outra suspeita (a abertura da saída na thread da interface segurar a janela) continua sem medida. Se a piscada continuar, o próximo passo é cronometrar o `Start()` no app real, feito só pelo Marcos.

### Tremida ao iniciar a recepção: o que se sabe e o diagnóstico (13/12/2026, 02:33)

- **O `ReceiverTest` (mesma abertura de saída, sem a janela) não fez a tela tremer** (PC-MARCOS, Windows 10.0.26300.0, saída Headset (L80PRO), latência efetiva 30 ms, 649 leituras do WASAPI, máxima 980 us). O Marcos disse que a tremida é só na janela do app, não no monitor. Então não é abrir a saída em si: é algo da janela.
- **Medido no teste de tela (dispositivos falsos, janela 1000 por 720):** ao iniciar, a posição e a altura de cada bloco, a altura total do conteúdo e a barra de rolagem não mudam, quadro a quadro por 400 ms. A causa não aparece sem dispositivo real.
- **Diagnóstico, só com `EARMERGE_DIAG=1`** (`Services/UiTrace.cs`, descartável): depois do clique grava por 2,5 s em `%TEMP%\EarMerge\tremida.txt` quanto o `Start()` levou, cada mudança de propriedade da tela (menos os medidores), tamanho e posição da janela, largura da página, rolagem e travadas da interface acima de 40 ms. Não grava texto da tela. Sem a variável nada é gravado (teste `Sem_EARMERGE_DIAG_nada_e_gravado`). Para rodar: no PowerShell `$env:EARMERGE_DIAG="1"`, abrir `EarMerge.App.exe` desse mesmo PowerShell, clicar em Iniciar recepção e mandar o arquivo. Resultado: não feito.

### Causa da piscada ao iniciar a recepção (13/12/2026, 02:44)

- **Relato do Marcos (PC-MARCOS, app com `EARMERGE_DIAG=1`):** ao clicar em "Iniciar recepção", por cerca de meio segundo aparece uma caixa com borda vermelha, a de "Escolher outra saída", e some. Ele não enviou o `tremida.txt`.
- **Causa (lida no código, não medida no app):** `AudioOutput.Start()` só acorda a thread de abertura; o estado da saída fica `NoOutput` até ela abrir o dispositivo. Nesse intervalo o `Refresh` (a cada 34 ms) via recepção rodando e saída sem tocar e mostrava "Saída de áudio desconectada". A hipótese anterior (refazer as listas de dispositivos) estava errada para esta piscada; a correção dela ficou, porque evita um esvaziamento real das caixas, mas não era a causa.
- **Correção:** o aviso só aparece depois de `ReceiveViewModel.OutputGraceSeconds` (2 s, escolha minha: a abertura leva cerca de meio segundo e a de um fone Bluetooth pode levar mais) sem tocar. Durante a carência o texto da saída diz "Abrindo a saída". Consequência: uma desconexão de verdade (fone removido com a recepção rodando) passa a mostrar o aviso 2 s depois e não na hora. Teste `Saida_sem_dispositivo_avisa_e_diz_onde_toca_quando_toca` ajustado. **Confirmado pelo Marcos às 02:52: a tremida sumiu** (relato dele, sem número). O diagnóstico `EARMERGE_DIAG` (`UiTrace`) foi removido depois disso.
- **Teste instável do CI.** `Snapshot_e_consistente_com_produtor_e_consumidor_rodando` falhou uma vez no CI do PR #102 (todas as 20000 leituras inconsistentes) e passou nas repetições. Exigia perda, troca e ressincronização iguais a zero, o que depende de tempo (duas threads e `SpinWait`, poucos núcleos). Agora confere que os contadores só crescem e que o tamanho do buffer fica dentro do anel. Passou 3 de 3 e na suíte completa aqui; no CI não verificado.

### Não verificado

Lista de antes dos testes do Marcos. O que ele verificou em 11/12/2026 está no roteiro e nos achados, no fim deste arquivo.

- Tudo que é visual: Mica, destaque turquesa, cores de estado, tema claro, tamanho da janela e mínimo 720 por 440 (não sei se o mínimo vale para a janela inteira ou só para a área de conteúdo).
- Tema automático e a reação à troca do tema do Windows com o app aberto: o código usa a API documentada, mas nunca vi acontecer.
- Se a segunda execução realmente traz a primeira para a frente (o Windows pode só piscar o botão na barra).
- Enter no alternador (uso `KeyboardNavigation.AcceptsReturn`; Espaço e setas são do `RadioButton`).
- Segoe UI Variable resolvida pelo nome `Segoe UI Variable` em WPF.
- Escalas de tela 125% e 150%, monitor secundário (o app não declara DPI por monitor), alto contraste.
- Windows 10: nada foi testado.
- O `InfoBar` de aviso com várias mensagens e a barra de título com o ícone.

## Roteiro do Marcos (parte 1)

Quem faz: o Marcos. Feito por ele em 11/12/2026 no PC (`PC-MARCOS`, tela de 1920 por 1080, Windows 11), com prints em `Testes_Etapa6_pt1.docx`; as anotações dele estão no cofre, em `05 - Testes`, seção 6E. O app não usa áudio, então driver de áudio não se aplica. Abrir o app: `src\EarMerge.App\bin\Release\net10.0-windows10.0.19041.0\EarMerge.App.exe` (depois de `dotnet build EarMerge.sln -c Release`). O app só lê o `settings.json` ao abrir, então depois de editar o arquivo é preciso fechar e abrir de novo. O arquivo fica em `%APPDATA%\EarMerge\settings.json`; ele não existe até você criá-lo, porque nesta parte o app ainda não grava.

Arquivo de exemplo, com os valores aceitos (o `tema` aceita `escuro`, `claro` ou `automatico`, e o `papel` aceita `receptor` ou `emissor`):

```json
{
  "versao": 1,
  "papel": "receptor",
  "tema": "claro"
}
```

| Teste | O que fazer | Esperado | Resultado | Data | Observação |
|---|---|---|---|---|---|
| P1 | Abrir o app sem `settings.json` | Tema escuro, destaque turquesa no segmento "Receptor", fundo Mica (se o papel de parede aparece levemente no fundo), título "Receber" | Passou, com 1 defeito (F1) | 11/12/2026 | Abriu em menos de 1 s, escuro, destaque turquesa no segmento Receptor, título Receber, Mica visível (tonalidade do papel de parede), ícone e texto na barra de título, nada cortado. Janela um pouco mais alta que o mockup, aprovada pelo Marcos. **Defeito:** com Configurações aberta a engrenagem não ganha o fundo turquesa (o mockup `janela-configuracoes-720.png` mostra a engrenagem turquesa) |
| P2 | Clicar em Emissor, Receptor e na engrenagem. Depois usar só o teclado: Tab até o alternador, setas, Enter e Espaço; Tab até a engrenagem, Enter e Espaço | Emissor mostra "Enviar", Receptor mostra "Receber", a engrenagem mostra "Configurações" e, de novo, volta à página do papel. O anel de foco de 2 px aparece em cada controle | Passou, com 1 achado (F2) | 11/12/2026 | Emissor mostra Enviar, Receptor mostra Receber, engrenagem alterna, dica "Configurações" aparece, anel de foco de 2 px em cada controle, ordem Tab certa, Espaço e Enter funcionam. Clicar no papel atual dentro de Configurações sai de Configurações. **Relato sobre as setas:** a seleção muda, mas a página só troca depois de Espaço ou Enter; segurar Espaço, ir para o outro campo e soltar também troca a página (causa não investigada) |
| P3 | Arrastar a borda até o menor tamanho possível | Para em 720 por 440 e o alternador e a engrenagem seguem visíveis | Passou, com 1 achado (F3) | 11/12/2026 | Parou no mínimo (medida no print, não anotada em números), alternador e engrenagem visíveis, nada cortado. Maximizar e restaurar funcionam, mas o Marcos disse que **em tela cheia não ficou bom e precisa ser corrigido** (o que não ficou bom não foi dito). PC, 100%, 1920 por 1080 |
| P4 | Com o app aberto, abrir uma segunda vez (pelo mesmo `.exe`); repetir com a janela minimizada | A segunda execução não abre outra janela e a primeira vem para a frente, também a minimizada. Dizer se só piscou na barra | Passou | 11/12/2026 | A segunda execução não abriu janela nova e trouxe a primeira para a frente (coberta por outra janela: veio de verdade, não só piscou; minimizada: foi restaurada). Um único `EarMerge.App.exe`. Depois de fechar, abre de novo |
| P5 | Gravar `"tema": "claro"` e abrir; depois `"tema": "automatico"` e abrir; com o automático aberto, trocar o modo do Windows (Configurações, Personalização, Cores, Escolha seu modo) | Claro: fundo claro e destaque `#0F766E`. Automático: segue o Windows e muda sozinho na troca, sem fechar o app | Passou | 11/12/2026 | `claro`: fundo claro e destaque turquesa escuro. `escuro`: voltou ao escuro, mas só depois de fechar e abrir (esperado: o arquivo é lido só ao abrir). `automatico`: segue o Windows ao abrir e **muda na hora, sem fechar o app**, nos dois sentidos. Destaque continua turquesa depois da troca (cor de destaque do Windows do Marcos: azul). Nada ilegível |
| P6 | Escrever `isto nao e json` no `settings.json` e abrir | Padrões (escuro, Receptor), um aviso amarelo no alto da janela, e ao lado o arquivo `settings.json.corrompido-AAAAMMDDHHMMSS` com o texto antigo. O `settings.json` deixa de existir | Passou (P6b e P6c também) | 11/12/2026 | Abriu escuro e Receptor, com o aviso amarelo (texto no print) que fecha pelo botão. `settings.json` sumiu e o `.corrompido-*` existe com o texto original. P6b (porta 80 e tema claro): abriu claro com o aviso da porta. P6c (arquivo travado): abriu com os padrões e o aviso "Não consegui abrir" |
| P7 | Escala de tela em 125% e depois em 150% (Configurações, Sistema, Tela, Escala) | Nada cortado nem sobreposto. Dizer se o texto fica embaçado | Falhou em 150% (F4); segundo monitor (F5) | 11/12/2026 | 125%: texto nítido, nada cortado no que ficou à vista; o Marcos anotou "janela abre inteira: não" sem dizer o que faltava. 150%: **o alto da janela, com a barra de título e o botão de fechar, ficou fora da tela** (print: a janela passa da área útil; o topo fica acima da tela). Segundo monitor com outra escala: a janela volta à escala de 100%, quase imperceptível em 125% e com um engasgo em 150% (o app não declara DPI por monitor) |
| P8 | Ligar um tema de alto contraste do Windows e abrir | Só ver se quebra: texto legível, nada invisível. O destaque turquesa não é aplicado de propósito | Passou em legibilidade, com 1 defeito (F6) | 11/12/2026 | Com alto contraste todo o texto ficou legível, o papel marcado e o anel de foco visíveis, em todos os temas de contraste. **Defeito:** aparecem duas barras de título (a do Windows e a do app), e ao desligar o alto contraste com o app aberto a barra extra continua. Trocar o tema de contraste com o app aberto acompanha "mais ou menos" (prints) |

Depois do teste: voltar o tema do Windows, a escala e o contraste ao que estava, e apagar o `settings.json` e os `.corrompido-*` de teste. Registrar os resultados nesta tabela.

### Achados dos testes de 11/12/2026

| # | Teste | Achado | Correção e reteste |
|---|---|---|---|
| F1 | P1 | Em Configurações a engrenagem não fica turquesa, como no mockup | 1ª correção (gatilho em `Appearance`) **não funcionou** (reteste do Marcos, 11/12/2026): o `Appearance="Transparent"` escrito no botão vencia o gatilho, e Emissor ou Receptor seguia turquesa em Configurações. 2ª correção: `Appearance` passou para o estilo, e os segmentos são marcados pela página (em Configurações nenhum fica marcado, como no mockup `janela-configuracoes-720.png`). Vi o print (notebook): engrenagem turquesa e nenhum segmento marcado. Reteste do Marcos pendente |
| F2 | P2 | Setas moviam o foco, mas a página só trocava com Espaço ou Enter | Reteste do Marcos: funcionava só entre Emissor e Receptor; ao ir para a engrenagem por seta não abria Configurações. Agora a engrenagem por seta também abre Configurações (Tab não conta). Smoke por UI Automation: da engrenagem, seta esquerda leva ao Receptor, outra ao Emissor ("Enviar"), direita volta; seta até a engrenagem mostra "Configurações". Reteste do Marcos pendente |
| F3 | P3 | Em tela cheia fica "estranho" | 1ª correção (coluna de 1000 só para o conteúdo, 11/12/2026) **não resolveu** (reteste do Marcos: "ainda está estranho"). Pesquisa e causas prováveis (fontes abaixo): (a) a coluna de 1000 deixava faixas vazias de 355 px de cada lado numa tela de 1920 (37% da largura), o que o NN/g aponta como desperdício e a Fluent 2 trata com "resize" e "reposition" em janela grande, não com uma coluna fixa estreita; (b) o alternador e a engrenagem ficavam presos à coluna, mas a barra de título vai de ponta a ponta; (c) o alternador no canto e o conteúdo em coluna de 1000 não compartilhavam a borda esquerda (testei isso: variante com alternador e engrenagem nas bordas da janela e conteúdo centralizado, pior, porque as bordas não se alinham). 2ª correção: coluna de até 1280 (faixas de 320 px de cada lado em 1920, 17% da largura) com alternador, conteúdo e engrenagem na mesma coluna, então as bordas esquerda e direita se alinham; a 1000 (tamanho padrão) nada muda. Avaliado com cartões provisórios que não foram commitados (as páginas ainda só têm o título). Os 1280 são escolha minha, sem fonte: nem a Fluent 2 nem a Microsoft dão largura máxima. **Reteste do Marcos (11/12/2026): ficou bom em tela cheia, mas alternador e engrenagem ficaram "muito para cima"**. 3ª correção: a linha de navegação desceu de 8 para 24 px do topo e passou a ter 32 px de margem lateral, a mesma do conteúdo (a V3 tinha 16, então a borda não alinhava de verdade). Marcos comparou os prints e escolheu essa variante (V6). O desenho da Etapa 5 usa 16 px na lateral, então isto se afasta dele. Reteste do Marcos pendente; julgamento final com a tela Receber real (parte 2) |
| F4 | P7 | A 150% a janela passava da área útil e o topo sumia | **Passou** (prints do Marcos, 125% e 150%, trocando com o app aberto, voltando a 100% e reiniciando): a janela fica inteira e à vista nos três casos, com a barra de título e o botão de fechar visíveis |
| F5 | P7 | Segundo monitor com outra escala: volta a 100% (engasgo em 150%) | **Passou** ("deu certinho", Marcos) com o app por monitor (`PerMonitorV2`) |
| F6 | P8 | Alto contraste: barra de título duplicada, que fica ao desligar | **Passou** (prints do Marcos: contraste ligado com o app aberto, app reiniciado com o contraste e contraste desligado): uma só barra de título nos três casos. Observação minha: em alto contraste o app mantém o tema escuro e o turquesa (a decisão D3 só deixa de aplicar o acento quando o tema do WPF UI reconhece alto contraste); o texto segue legível |

Não verificado depois dos testes: o 125% ("não abre inteira", sem detalhe), o Windows 10 e o claro no Windows 10, as cores de estado (ainda sem tela), leitor de tela, 175% e 200%.

### Fontes da pesquisa do F3 (consultadas em 11/12/2026)

- Nielsen, 10 heurísticas de usabilidade (nngroup.com/articles/ten-usability-heuristics): usadas a 4 (consistência e padrões: alinhar bordas, seguir o padrão das telas da Microsoft), 8 (design estético e minimalista: o que não ajuda a tarefa compete com o que ajuda) e 1 (visibilidade do estado: a lista de emissores é o centro da tela e não pode sumir em faixas vazias).
- NN/g, "Horizontal Attention Leans Left" (nngroup.com/articles/horizontal-attention-leans-left): cerca de 80% das fixações ficam na metade esquerda; layouts responsivos com faixas vazias ao redor de conteúdo centralizado desperdiçam tela; conteúdo principal na frente e no centro.
- NN/g, "Variable Fonts and Wide-Screen Layouts" (nngroup.com/articles/variable-fonts-wide-screen-layout): 77% das sessões em janelas acima de 1100 px; recomenda usar o espaço extra em vez de deixar faixas vazias.
- Fluent 2, Layout (fluent2.microsoft.design/layout): margens fixas ou proporcionais, "resize", "reposition", "reflow", "show/hide" e "re-architect" para janelas grandes; não dá largura máxima de conteúdo.
- Microsoft Learn, "Windows app silhouettes": margens de conteúdo de 12 a 56 epx conforme o app, sem coluna centralizada; no NavigationView, 24 px de margem fora do modo mínimo.
- Não verificado: se a coluna de 1280 resolve o incômodo do Marcos (ele não soube dizer o que está estranho), e como a tela Receber real se comporta em tela cheia.

## Parte 2a: serviço do receptor e lógica da tela Receber

- Data: 11/12/2026.
- Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300.
- Driver de áudio: não se aplica. Nenhum microfone nem saída de áudio foi aberto nesta parte (os testes usam saída e microfone falsos e o smoke usou `--sem-audio`).
- Ramo: `feature/etapa-6-parte-2a-servico-receptor`.
- O que entrou: só lógica, sem tela desenhada (a tela é da parte 2b). O `ReceivePage` ganhou apenas o `DataContext`.

### Os 4 itens que o Core não tinha (escolhas do Marcos, 11/12/2026)

1. Lista de IPs do PC: `LocalAddresses.Order` (Core, função pura) mais `LocalAddressProvider` (App), atualizada por `NetworkChange.NetworkAddressChanged` (cobre também o item 6.7, mudança de IP).
2. Parar e iniciar a recepção: `ReceiverSession` no App (o `UdpAudioReceiver` continua sem `Stop()`: parar descarta tudo e libera a porta, iniciar cria instâncias novas).
3. Nome do emissor: mensagem nova no canal 3 (tipo 3, tamanho variável, UTF-8 de 1 a 32 bytes), reenviada a cada 5 s pelo `ControlPinger`; o receptor nunca responde a ela. Sem nome (emissor antigo) o cartão mostra IP e porta.
4. Motivo da falha do microfone: `MicrophoneFailureReason` (Core: `None`, `AccessDenied`, `DeviceUnavailable`, `Other`), preenchido no Audio a partir da exceção. `MicrophoneCapturePolicy` e o texto do `Log` não mudaram.

### Decisões e como ficaram

- Sessão (`ReceiverSession`, D3 a D5): espelha o `tools/ReceiverTest`. Iniciar cria registro (atraso de `ReceiverDelayMs`), mixer, `UdpAudioReceiver` na porta das configurações com o `ControlEchoResponder`, saída, retorno do microfone e controlador. Parar descarta o microfone, o soquete e a saída, nessa ordem. Iniciar e parar são idempotentes. Porta em uso (`SocketError.AddressAlreadyInUse`, 10048) ou negada (`AccessDenied`, 10013) vira estado de erro com motivo, nunca exceção para a tela; qualquer outra falha na montagem vira `Other`, e o que já foi criado é descartado. Saída e microfone entram por fábricas (`ReceiverOutputFactory`, `ReceiverMicrophoneFactory`), por isso os testes não abrem dispositivo. Com a sessão rodando, trocar a saída ou o microfone nas configurações troca só aquele componente, descartando o antigo antes de criar o novo (o mixer aceita um leitor só); porta e atraso só valem na próxima vez que iniciar.
- Configurações (`SettingsService`, D6): guarda as configurações em uso, avisa a mudança e grava pelo `ISettingsStore` na hora em que o usuário escolhe saída ou microfone. Falha ao gravar mantém o valor na memória, expõe `LastSaveError` e dispara `SaveFailed`. A gravação automática com atraso continua sendo da parte 3.
- Nome do emissor (D7): texto não confiável da rede. Limite de 32 bytes, UTF-8 válido, sem caracteres de controle, de formato (inclui marcas de direção do texto), separadores de linha e parágrafo, uso privado e não atribuídos; espaços das pontas cortados; nome vazio depois da limpeza é rejeitado e o nome antigo fica. Nunca lança, não gera resposta (sem amplificação), só vale para chave já registrada (nome sozinho não cria entrada), não renova a vida do emissor, e o mesmo nome repetido não é reprocessado. Mudança de nome mais de uma vez por segundo é descartada.
- Falha do microfone (D8): 0x80070005 (`E_ACCESSDENIED`, tabela "Common HRESULT values" da Microsoft e visto ao vivo no M5c da Etapa 4) vira `AccessDenied`; 0x80070490 (`ERROR_NOT_FOUND`, visto ao vivo no M5) e a exceção `AudioDeviceDisconnectedException` do NAudio viram `DeviceUnavailable`; o resto vira `Other`. O valor numérico de `AUDCLNT_E_DEVICE_INVALIDATED` não foi confirmado (a página de valores de retorno do Core Audio devolveu 404), então não foi mapeado por número.
- IPs (D9): só IPv4, sem loopback nem link-local (169.254), sem 0.0.0.0, só interfaces ativas. A interface com gateway IPv4 vem primeiro e o primeiro endereço dela é marcado como o provável; sem gateway ninguém é marcado. A leitura do Windows fica fora do Core (`LocalAddressProvider.ReadSystemInterfaces`).
- View models (D10): `ReceiveViewModel` e `SenderCardViewModel` com CommunityToolkit.Mvvm. O cartão se liga ao emissor pela `SenderKey`, nunca pela posição na lista (teste com o emissor da frente expirando). Os avisos de mudança de rede, de dispositivo e de configuração vêm de outras threads e só levantam uma bandeira; a reconstrução das listas acontece dentro do `Refresh()`, na thread da interface. `Refresh()` repetido sem mudança não dispara nenhum `PropertyChanged` (teste com 100 chamadas).
- DI (D11): `SettingsService`, `ReceiverSession`, `LocalAddressProvider`, `DeviceCatalog` e `ReceiveViewModel`. O `MainWindow` recebe o `ReceiveViewModel` e entrega ao `ReceivePage` como `DataContext`. O `tools/ReceiverTest` segue funcionando (imprime o nome do emissor quando ele informa); `FakeSender` ganhou `--nome` e o `SenderTest` envia `Environment.MachineName`.

### Escolhas minhas sem fonte (o Marcos confirma)

- Limite do nome em 32 bytes e reenvio do nome a cada 5 s.
- Ordem da lista de IPs e a regra do "provável" (gateway IPv4 do adaptador, uma aproximação da rota padrão, não a tabela de rotas). Não verificado com VPN nem com várias placas com gateway.
- Mapeamento dos motivos da falha do microfone (acima).
- Textos de estado e de erro do `ReceiveViewModel` ("Iniciar recepção", "Parar recepção", "Recepção parada", "Escutando na porta N, nenhum emissor ainda", "Recebendo de N emissores", "A porta N já está em uso por outro programa.", "O Windows não deixou o EarMerge usar a porta N.", "Não consegui iniciar a recepção.", "Dispositivo indisponível", "Padrão do Windows"): a parte 2b confere com o mockup.
- "Copiar endereço" copia só o IP, sem a porta, porque `AppSettings.PcAddress` é IPv4 sem porta.

### Conflitos e divergências

- O prompt da parte 2a dizia que o cofre era somente leitura, mas a regra fixa do Marcos é que todo teste novo vai para `Como Fazer os Testes`. Na entrega o roteiro N1 ficou só neste arquivo, o que foi erro meu. Depois do aviso do Marcos (11/12/2026) o N1 (N1a a N1d) entrou no cofre, em `05 - Testes/Como Fazer os Testes`, seção 6F, com índice.
- A lista de tarefas pedida (TaskCreate e TaskUpdate) não estava disponível nesta sessão e não foi criada.

### Verificação (11/12/2026)

- `dotnet build EarMerge.sln -c Release`: 0 avisos e 0 erros.
- `dotnet test EarMerge.sln -c Release`: 571 aprovados (linha base 463). Nenhum teste abre microfone ou saída, e nenhum grava no `%APPDATA%` real (repositório de configurações falso). Os de UDP usam 127.0.0.1 e porta livre achada pelo sistema.
- Smoke (não é teste real): `ReceiverTest 47001 --sem-audio --segundos 12` com `FakeSender 127.0.0.1 47001 --segundos 8 --nome PC-TESTE`: a linha do emissor saiu com o nome `"PC-TESTE"`, 1592 pacotes recebidos, 0 perdidos, ecos respondidos. O App abriu (janela "EarMerge" depois de 6 s), a segunda execução encerrou e a primeira seguiu viva; só os processos iniciados por mim foram encerrados e a conferência com `tasklist` não achou sobra. O botão "Iniciar recepção" não foi acionado (não há tela ainda, e a regra é não abrir áudio).

### Não verificado

- Tudo que depende de dispositivo real: saída e microfone abertos pela sessão no app, troca de saída ou microfone com a recepção rodando, `Dispose` da saída esperando a thread (até 3 s na thread da interface).
- Mudança real de rede (cabo, Wi-Fi, VPN) atualizando a lista; o que o `NetworkChange` entrega no Windows 10.
- Clipboard (`Clipboard.SetText`) ocupado por outro programa.
- Nome com caracteres exóticos vindo de um emissor real (os testes cobrem controle, direção de texto, UTF-8 inválido e tamanho).
- Visual: nada foi desenhado.

### Achados do Marcos depois da 2a (11/12/2026) e correção

- A página Receber ficava sempre visível, sobreposta a Enviar e a Configurações (textos misturados). Causa: eu defini `ReceiveView.DataContext` na 2a e o `Visibility` da própria `ReceivePage` passou a procurar `Page` no `ReceiveViewModel`, onde não existe, então o padrão (visível) valeu. Correção: o `Visibility` ficou num `Grid` em volta da página. O smoke da 2a só conferiu que a janela abria e não trocou de página, por isso não pegou.
- Clicar na engrenagem dentro de Configurações saía de Configurações. Agora a engrenagem só abre (`OpenSettingsCommand`) e há um botão **Voltar** em Configurações (`CloseSettingsCommand`), que volta à página do papel atual. Sair também continua possível clicando em Emissor ou Receptor.
- Verificação (11/12/2026, Notebook-Marcos, Windows 11 Pro 10.0.26300, sem áudio): com o app real, cliques de mouse por script e leitura dos textos pela UI Automation: Emissor mostra só "Enviar", Receptor só "Receber", engrenagem mostra só "Configurações", segundo clique na engrenagem continua em Configurações, Voltar volta a "Receber", Configurações para Receptor volta a "Receber". Visual (cor, alinhamento do botão Voltar): não verificado. 572 testes aprovados.

## Roteiro do Marcos (parte 2a, N1)

Quem faz: o Marcos. Para ver o nome do emissor chegando de ponta a ponta com dois PCs. Nada de áudio do app: o receptor roda com `--sem-audio` se você quiser só conferir o nome. Não rodar o receptor com áudio na mesma máquina do emissor.

Antes de começar: `dotnet build EarMerge.sln -c Release` nas duas máquinas e a regra de firewall `EarMerge UDP 45555` (já criada nas duas em 08/12/2026).

1. No PC (receptor): `dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll 45555 --sem-audio`.
2. No notebook (emissor): `dotnet tools\SenderTest\bin\Release\net10.0-windows10.0.19041.0\SenderTest.dll <ip do PC> 45555 --sem-mudo` (na primeira vez use `--sem-mudo`, para não mexer no mudo do notebook).
3. No PC, olhar a linha do emissor: deve trazer o nome da máquina do notebook entre aspas, até 5 s depois do primeiro pacote.
4. Repetir com um emissor sem nome, o `FakeSender` sem `--nome`: `dotnet tools\FakeSender\bin\Release\net10.0\FakeSender.dll <ip do PC> 45555 --segundos 10`. A linha deve mostrar só IP e porta, sem nome.

| Teste | O que fazer | Esperado | Resultado | Data | Observação |
|---|---|---|---|---|---|
| N1a | `SenderTest` real com `--sem-mudo` | Linha do emissor com o nome do notebook entre aspas | **Passou**: `"NOTEBOOK-MARCOS"` na linha do emissor, já na primeira linha em que ele aparece | 11/12/2026 | 99 recebidos, 0 perdidos; `SenderTest` terminou com 0 erros de envio |
| N1b | `FakeSender` sem `--nome` | Linha só com IP e porta | **Passou**: só `192.168.0.137:53924`, sem nome | 11/12/2026 | 2000 recebidos, 0 perdidos |
| N1c | `FakeSender` com `--nome "Meu Notebook Sala"` | Linha com o nome entre aspas | **Passou** com `"Meu Notebook Sala"` e, em nova rodada às 22:44, com acento: `"Cozinha ção"` chegou igual ao digitado (2000 recebidos, 0 perdidos, `FakeSender` com 0 erros de envio) | 11/12/2026 | 2000 recebidos, 0 perdidos |
| N1d | `FakeSender` com nome de 44 letras A | 32 letras A entre aspas e o `FakeSender` termina sem erro | **Passou**: 32 letras A entre aspas, e o `FakeSender` terminou (2013 enviados, 0 erros no print) | 11/12/2026 | 2000 recebidos, 0 perdidos |

O passo a passo detalhado (com a tabela de anotações de cada teste) está no cofre, em `05 - Testes/Como Fazer os Testes`, seção 6F.

Depois do teste: fechar os consoles com Ctrl+C. Registrar os resultados nesta tabela, com data, máquina, Windows e driver de áudio.

### Resultados do N1 e do N2 (11/12/2026)

Quem fez: o Marcos, com prints e saídas dos consoles em `Testes_etapa6_pt2a.docx`. N1: receptor `ReceiverTest` com `--sem-audio` no `PC-MARCOS` (Windows 10.0.26300.0, relógio do PC das 22:19 às 22:30), emissor no `NOTEBOOK-MARCOS` (192.168.0.137) enviando a 192.168.0.107:45555. Nenhuma saída nem microfone foi aberto, então driver de áudio não se aplica. Os relógios das duas máquinas não batem entre si.

- **N1a a N1d passaram** (tabela acima). O nome chegou do `SenderTest` real e do `FakeSender`, o `FakeSender` sem `--nome` aparece só com IP e porta, e o nome de 44 letras A chegou cortado em 32. É a primeira vez que o nome foi visto em rede real, e o N1d confirma em rede real a correção do buffer do `ControlPinger`.
- No N1a o receptor recebeu 99 pacotes de áudio e depois o emissor ficou Idle com o ping mantendo ele vivo (RTT de 0,47 ms). O documento não diz o que tocava no notebook, então a causa do Idle não foi registrada. Também apareceu um esvaziamento na linha do t=18 s que não consta no resumo final (0 esvaziamentos): não investigado.
- Nova rodada do N1c com acento (11/12/2026, 22:43 no notebook e 22:44 no PC, mesmas máquinas): `192.168.0.137:57579 "Cozinha ção"`, Active em 3 s, 2000 recebidos, 0 perdidos. Nessa rodada o atraso do buffer subiu a 37,4 ms (deriva -0/+271) e houve 1 esvaziamento no fim do envio (t=13 s); o resumo final mostra 0. Não investigado.
- **Não verificado:** o passo 5 do N1a (emissor sair da lista 12 s depois de parar), porque o receptor foi parado logo depois do emissor (resumo com `expirados 0`; a expiração já foi medida nos R3a, R3b e R9 da Etapa 3); nome de um emissor com caracteres exóticos; o app com a tela Receber (ainda não existe, é a parte 2b).

N2 (navegação, no app real): o documento traz só a tabela de anotações, sem print e sem data, hora ou máquina (a data do arquivo é 11/12/2026, 22:33).

| Item | Anotação do Marcos |
|---|---|
| Algum texto misturado ao trocar de página? | sem texto misturado |
| Engrenagem repetida mantém Configurações? | sim |
| Voltar volta para a página certa (Emissor e Receptor)? | "volta para a pagina que estava antes de clicar na engrenagem" |
| Botão Voltar: posição, ícone e anel de foco estão bons? | sim |

**N2 passou.** Não verificado: tema claro e o Voltar em outras escalas de tela; o Voltar não está no mockup da Etapa 5 e o Marcos aprovou o visual atual ("sim").

## Parte 2b: tela Receber

- Data: 11 e 12/12/2026.
- Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300.
- Driver de áudio: não se aplica. Nenhum teste nem o smoke abriu microfone ou saída de áudio, e o botão "Iniciar recepção" nunca foi acionado no app real (D12 do prompt).
- Ramo: `feature/etapa-6-parte-2b-tela-receber`.
- O que entrou: a `ReceivePage` inteira, ligada ao `ReceiveViewModel` e ao `SenderCardViewModel` da 2a. Sem pacote novo e sem mudança no Core (a ETAPA 1 não achou lacuna: o `SenderSnapshot` já traz tudo o que o cartão expandido do mockup mostra).

### Decisões e como ficaram

- Cartão (D2, D3): modelo próprio (`SenderCardExpander` em `Resources/Controls.xaml`, aplicado ao `ui:CardExpander`). Motivo: o `CardExpander` do WPF-UI 4.3.0 (conferido no código-fonte da tag 4.3.0) tem tempos de animação fixos e não respeita "reduzir movimento". O cabeçalho é um `ExpanderToggleButton` (`ToggleButton` que também responde ao padrão ExpandCollapse da UI Automation, para o leitor dizer "expandido" ou "recolhido"). A chave do microfone fica dentro do cabeçalho e não expande o cartão: o `ToggleSwitch` de dentro marca o clique como tratado (teste automático) e, pela UI Automation, ligar a chave não muda o estado do cartão.
- Medidor (D4): `ProgressBar` de 0 a 1 com modelo em `Resources/Controls.xaml` (`LevelMeter`), nunca em dB; a marca de pico é uma propriedade anexada (`Meter.Peak`). Suavização no `LevelSmoother` (App, testável com tempo injetado): sobe na hora, desce em 150 ms, o pico segura 1 s e cai em 500 ms; com "reduzir movimento" mostra cada leitura como veio. Os 150, 1000 e 500 ms são escolha do projeto, sem fonte.
- Temporizador (D5): um `DispatcherTimer` por página (não por cartão), intervalo de 34 ms (29,4 por segundo, abaixo do limite de 30), roda só com a página carregada e visível (para ao trocar de página, de papel ou ir a Configurações, e ao descarregar) e chama `ReceiveViewModel.Refresh()`. A página chama `Refresh()` uma vez ao ficar visível.
- Faixa de erro (D6): `NoticeBanner` com o texto do mockup e o botão "Trocar a porta", que abre Configurações pelo `OpenSettingsCommand` do `ShellViewModel` (a janela liga a propriedade `OpenSettingsCommand` da página). O erro de iniciar anuncia como assertivo; os outros avisos como educados.
- Modo estreito (D7): a página escreve `Layout.IsNarrow` por largura (menor que 900): Saída e Microfone empilham, o cartão perde Perda e RTT, o medidor do cabeçalho encolhe para 60 e o selo vira "Transmitindo". Escolha minha, sem fonte: o selo curto também vale abaixo de 1000 (`Layout.IsCompact`), porque a 900 a linha com o selo longo cortava o nome do emissor.
- Movimento (D8): `Motion.IsReduced` (propriedade anexada herdada) e `MotionWatcher`, que lê `UISettings.AnimationsEnabled` e `AnimationsEnabledChanged` (Microsoft Learn, "Tailoring effects"; o evento vale a partir do build 19041). Tabela usada: chevron 167 ms (0,55, 0,55, 0, 1), expandir 250 ms (0, 0, 0, 1), recolher 167 ms (1, 0, 1, 1); com "reduzir movimento" o cartão abre e fecha na hora e o chevron troca sem girar.
- Acessibilidade (D9): nome do cartão "{nome}, {estado}, latência {n} milissegundos, perda {n} por cento"; chave "Microfone de {nome}, ligado ou desligado"; medidores "Nível do áudio de {nome}" e "Nível do microfone" sem região viva; botões "Copiar endereço principal", "Copiar endereço da outra rede" e "Silenciar microfone"; listas "Saída de áudio" e "Microfone deste PC"; cabeçalhos (nível 1 "Receber", nível 2 "Saída de áudio", "Microfone deste PC" e "Emissores (n)"); regiões vivas educadas no estado do emissor, no selo do microfone, no estado do microfone, no estado vazio e em "Endereço copiado" (que some em 3 s); alto contraste troca o preenchimento do medidor por `SystemColors.HighlightBrushKey`; foco visível em todos os controles novos (`FocusRing`).
- Estilos (D10): tudo em `Resources/` (`Controls.xaml`, `StateColors.*.xaml`, `AppResources.xaml` para os conversores), sem cor, fonte nem raio literais nas páginas. Os únicos tamanhos literais são o `FontSize` dos ícones (16, 20 e 48).
- Textos (D11): conferidos com os PNGs de `docs/design/telas/`. O mockup vence em conflito.
- D12: nenhum teste abre áudio nem grava no `%APPDATA%` real; o smoke do app real não acionou o botão de iniciar.

### Mapa estado para propriedade

| O que a tela mostra | Propriedade |
|---|---|
| Botão Iniciar ou Parar recepção | `ButtonText`, `IsRunning`, `ToggleReceptionCommand` |
| Faixa de erro de porta | `ErrorText`, `ErrorHelp` (botão "Trocar a porta": `OpenSettingsCommand` do `ShellViewModel`) |
| Aviso de configuração não gravada | `SettingsWarning` |
| Aviso de silêncio ou sem sinal | `Notice`, `NoticeTitle`, `NoticeText` |
| Endereço principal, rótulo e Copiar | `AddressLine`, `AddressLabel`, `CopyAddressCommand`; aviso "Endereço copiado": `Announcement` |
| Outras redes | `OtherAddresses`, `CopyOtherAddressCommand` |
| Saída de áudio | `Outputs`, `SelectedOutput`, `OutputStatusText`; aviso de saída: `OutputNoticeTitle`, `OutputNoticeText` |
| Microfone deste PC | `Microphones`, `SelectedMicrophone`, `MicrophoneStatusText`, `MicrophoneLevelUnit`, `MicrophonePeakUnit`, `MicrophoneMuted`; aviso: `MicrophoneNoticeTitle`, `MicrophoneNoticeText`, `OpenMicrophonePrivacySettingsCommand` |
| Título da lista e estado vazio | `SendersTitle`, `IsEmpty`, `EmptyTitle`, `EmptyText` |
| Cartão: nome, endereço, estado | `DisplayName`, `SecondaryName`, `State`, `StateText` |
| Cartão: nível | `LevelRmsUnit`, `LevelPeakUnit` |
| Cartão: latência, perda, RTT e detalhes | `LatencyText`, `LossText`, `RttText`, `LatencyDetail`, `LossDetail` |
| Cartão: chave e selo do microfone | `MicrophoneEnabled`, `MicrophoneBadge`, `MicrophoneBadgeText`, `MicrophoneBadgeShortText`, `MicrophoneSwitchName` |
| Cartão aberto ou fechado | `IsExpanded` |

### Escolhas minhas sem fonte (o Marcos confirma)

- Estados 5 e 6 do microfone da galeria da Etapa 5 (retorno recusado por laço e sem VB-Cable) não aparecem no Receptor: a decisão é do lado Emissor e o PC não tem essa informação. A tela mostra os 4 selos que o PC conhece (transmitindo, mudo, sem acesso, desconectado) mais "Falha no microfone".
- O estado "carregando" do mockup não existe no Core (`ReceiverState` só tem parado, rodando e erro, e o início é síncrono): não há indicador de carregamento.
- Textos sem fonte: a ajuda do erro de porta negada e de "outro erro", "Abrindo o microfone", "Mudo: nenhum áudio sai", "Não consegui abrir o microfone", "Reativar" (o mockup só tem "Silenciar") e "Escolher outra saída".
- Título "Saída de áudio desconectada" no lugar de "Fone desconectado" do mockup, porque a saída nem sempre é um fone.
- Linha "Tocando em {saída}" sob o seletor (D1 pede, o mockup não mostra).
- Botão "Abrir configurações de privacidade" usa o endereço `ms-settings:privacy-microphone` (não verificado numa página da Microsoft nesta sessão).
- Os tempos do medidor (150 ms, 1 s e 500 ms) e o limite de 1000 para o selo curto.
- O nome da chave segue a parte 3 da Etapa 5 ("Microfone de {nome}, ligado") e não o da 2a ("Microfone para {nome}").
- O texto "Toque em Iniciar recepção" foi mantido (D11), embora no desktop seja um clique.

### Conflitos e divergências

- O mockup traz "Abrir Configurações" na faixa de erro de porta; o prompt (D6) pede "Trocar a porta". Ficou "Trocar a porta"; o "Tentar de novo" do mockup não foi criado (iniciar de novo é o próprio botão do topo).
- O prompt chama o roteiro de R1, mas os testes R1 a R11 já existem na Etapa 3. Os itens daqui são R1a a R1p e a seção do cofre é a 6G; o prefixo repete o da Etapa 3 e o Marcos pode pedir outro.
- A lista de tarefas pedida (TaskCreate e TaskUpdate) não estava disponível nesta sessão e não foi criada.
- O Core tira o emissor da lista ao chegar em Desconectado (10 s), então o cartão desconectado do mockup quase nunca aparece na tela real; o render dele foi forçado no teste.

### Achados durante o trabalho

- Smoke do app real (UI Automation): o nome de cada item de "Outra rede" saía como o texto de depuração do record (`OtherAddress { Address = ..., Text = ... }`), que o Narrador leria. Corrigido com `ToString()` no record e um teste.
- Revisão (agente `code-reviewer` e `ponytail:ponytail-review`, 12/12/2026), corrigido: (a) `TextBlock` com `LiveSetting` não levanta `LiveRegionChanged` sozinho, então `Controls/Live.cs` levanta o evento quando o texto muda (não confirmado no Narrador); (b) animação do cartão retida ganhava do Setter se "reduzir movimento" mudasse com o app aberto: as animações agora só cobrem a transição (`FillBehavior="Stop"`) e o estado final fica nos Setters (sem teste em execução); (c) o nome do cabeçalho do cartão mudava a cada leitura: agora é "{nome}, {estado}" e latência e perda vão no `HelpText`; (d) o nome do botão de mudo acompanha o texto visível (Silenciar ou Reativar); (e) o botão "Trocar a porta" tem teste que o aciona; (f) o temporizador para com a janela minimizada (sem teste: o harness não tem janela). Não corrigido: o nome da chave inclui "ligado ou desligado" (vem da parte 3 da Etapa 5, e o Narrador pode dizer o estado duas vezes); `HeadingH2` e `FontWeight` fora de `Tokens.xaml`; alto contraste só vale ao abrir o app; `UpdateTexts` formata texto a cada tique.
- O teste `MixerTests.Zero_alocacao_com_oito_emissores_depois_do_aquecimento` falhou uma vez numa rodada completa e passou nas seguintes (sensível a carga, anterior a esta parte, não investigado).
- O `ToggleSwitch` do WPF-UI tem área de clique menor que 24 px; o estilo `AccessibleToggleSwitch` garante 44 por 24.

### Verificação (11 e 12/12/2026)

- `dotnet build EarMerge.sln -c Release`: 0 avisos e 0 erros.
- `dotnet test EarMerge.sln -c Release`: 637 aprovados (linha base da parte 2b: 572). Novos: textos do cartão e do `ReceiveViewModel`, `LevelSmoother`, render dos 11 estados em 720, 900 e 1000 nos temas escuro e claro (66 PNGs, só se `EARMERGE_RENDER_DIR` estiver definida, fora do git), UI Automation (nome, papel e estado expandido do cartão, chave que não expande o cartão, nomes e regiões vivas, cabeçalhos, ordem de tabulação, temporizador só com a página visível).
- Os testes de tela criam um `Application` só com os recursos (nunca o `App.OnStartup`), então não abrem janela real, áudio, instância única nem o `%APPDATA%`.
- Smoke do app real (sem áudio, `EarMerge.App.exe` da Release): Emissor mostra só "Enviar", Receptor só "Receber" sem texto misturado, engrenagem abre "Configurações" com Voltar, Receptor volta a "Receber"; a segunda execução encerrou com a primeira viva; fechei a primeira pela UI Automation e a contagem de processos `EarMerge.App` ficou em 0. Trocar o papel foi feito com a tecla Espaço no botão (o botão usa `Command`, que a UI Automation sozinha não aciona).
- Imagens de conferência em `%TEMP%\EarMerge-conferencia\` (fora do git). Comparadas a olho com `docs/design/telas/`, não por pixel: vistas ativo (escuro 720 e 1000, claro 900), erro (escuro 900), ocioso (escuro 1000), desconectado (escuro 720 e 1000), sem acesso ao microfone (escuro 1000), oito emissores (claro 720) e falha no microfone (claro 720). Os demais PNGs foram gerados e não olhados um a um.

### Não verificado

- Tudo que depende de dispositivo real: recepção com emissor real, saída e microfone abertos pela tela, troca de saída e de microfone com a recepção rodando, medidor com sinal real.
- Visual pixel a pixel contra o mockup, o Windows 10 (fundo sólido), o reteste F3 em 1920 por 1080 (coluna de até 1280, navegação a 24 px do topo e 32 px da lateral), escalas 125% e 150%, alto contraste.
- Se o leitor de tela (Narrador) anuncia as regiões vivas: no .NET 10 não confirmei se um `TextBlock` com `LiveSetting` dispara `LiveRegionChanged` sozinho. O Narrador também não foi usado.
- A decisão de qual fonte vale para "reduzir movimento": usei `UISettings.AnimationsEnabled`, sem comparar com `SystemParameters.ClientAreaAnimation` em execução. Se a configuração mudar com um cartão já aberto, as animações de entrada não são refeitas.
- A chave do microfone dentro do cabeçalho tratando o próprio clique foi verificada por evento em teste, não por clique de mouse real.
- O `ms-settings:privacy-microphone` abrindo a página certa.

## Roteiro do Marcos (parte 2b, R1)

Quem faz: o Marcos. Aqui o app abre microfone e saída de áudio de verdade (só quando você aperta Iniciar recepção e liga a chave de um emissor). Nunca rodar o receptor e o emissor com áudio na mesma máquina. O passo a passo detalhado, com tabela de anotações de cada teste, está no cofre, em `05 - Testes/Como Fazer os Testes`, seção 6G.

Antes de começar: `git pull` na `develop`, `dotnet build EarMerge.sln -c Release` (0 avisos e 0 erros), abrir `src\EarMerge.App\bin\Release\net10.0-windows10.0.19041.0\EarMerge.App.exe` no PC. Emissores: o `SenderTest` do notebook com `--sem-mudo` e, para o segundo, o `FakeSender`.

| Teste | O que fazer | Esperado | Resultado | Data | Máquina | Windows | Driver de áudio | Observação |
|---|---|---|---|---|---|---|---|---|
| R1a | Abrir o app, papel Receptor, sem iniciar, nos temas escuro e claro | Tela "parado" como no mockup, "Recepção parada", endereço do PC | Passou, com 1 divergência | 12/12/2026 21:54 a 22:01 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | nada aberto | Faltam os ícones de fone, microfone e microfone cortado (Silenciar) do mockup (A1). Janela abre com rolagem (A7). |
| R1b | Iniciar recepção com 1 emissor real (`SenderTest --sem-mudo`) | Cartão com nome da máquina, Ativo, nível se mexendo, latência | Passou | 12/12/2026 22:11 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | Cartão em menos de 1 s, nome NOTEBOOK-MARCOS, barra acompanhou o som, latência visível, áudio no fone do PC. |
| R1c | Segundo emissor (`FakeSender`) | Dois cartões com colunas alinhadas | Passou | 12/12/2026 22:19 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | Dois cartões, colunas alinhadas, "Emissor 2". |
| R1d | Expandir e recolher o cartão com mouse e teclado; clicar na chave do microfone | Detalhes aparecem; a chave não abre nem fecha o cartão | Passou | 12/12/2026 22:25 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | Cartão abre e fecha, anel de foco, animação suave. A resposta "sim" a "clicar na chave mexe no cartão?" é ambígua (o esperado era "não"); os prints mostram a chave trocando com o cartão no mesmo estado (A8). |
| R1e | Ligar a chave do microfone de um emissor com o outro presente | Selo laranja só no emissor certo; só ele recebe o microfone | Parcial | 12/12/2026 23:40 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | Selo e borda só no emissor certo; a voz no notebook NÃO foi verificada: o `SenderTest` rodou sem `--mic` (A2). |
| R1f | Silenciar e Reativar | Selo "Microfone mudo" e nenhum áudio sai; ao reativar volta | Parcial | 12/12/2026 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | Botão e selo trocaram; nada chegar ao notebook não foi verificado (A2). Com mudo o microfone continua aberto (A6). |
| R1g | Parar e iniciar de novo | Lista zera ao parar; ao iniciar a porta é liberada | Passou | 12/12/2026 23:44 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | Lista zerou, 45555 livre ("acredito que sim"), iniciar de novo sem erro. |
| R1h | Trocar a saída e o microfone com a recepção rodando | O áudio passa a sair no novo dispositivo, sem travar | Passou | 12/12/2026 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | Áudio trocou na hora, sem travar, escolha lembrada ao reabrir. Só tabela, sem print; dispositivos usados não informados. |
| R1i | Abrir o `ReceiverTest` na 45555 antes e apertar Iniciar | Faixa "A porta 45555 está em uso" e "Trocar a porta" abre Configurações | Passou | 12/12/2026 23:51 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | nada aberto | Faixa com o texto certo, "Trocar a porta" levou a Configurações, iniciou depois de liberar a porta. |
| R1j | Diminuir a janela abaixo de 900 e até 720 | Saída e Microfone empilham; cartão sem Perda e RTT | Passou | 12/12/2026 23:54 a 23:56 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | nada aberto | Saída e Microfone empilham, nada cortado no mínimo, lista rolou na vertical. |
| R1k | Escalas de tela 100%, 125% e 150% | Nada cortado nem sobreposto | Passou | 12/12/2026 23:58 a 13/12/2026 00:00 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | nada aberto | 125% e 150% sem corte, texto legível. 100% está nos prints. |
| R1l | Tema escuro, claro e automático | Cores certas, nada ilegível | Passou | 12/12/2026 a 13/12/2026 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | Claro legível, selo laranja legível nos dois, automático seguiu o Windows. |
| R1m | Alto contraste ligado | Nada some; medidor e foco visíveis | Passou pelo critério, com dúvida | 13/12/2026 00:07 a 00:09 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | Medidor, selo e foco visíveis, mas os prints mostram o app com a paleta normal (A5). |
| R1n | Narrador ligado: Tab pela tela | Nomes e estados certos, cartão "expandido" ou "recolhido" | Passou | 13/12/2026 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | O Narrador leu nome, estado, latência e perda, "expandido" e "recolhido", ligado e desligado, a mudança de estado e "Endereço copiado". |
| R1o | Efeitos de animação do Windows desligados | Cartão abre e fecha na hora | Falhou em parte | 13/12/2026 00:20 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | Efeitos desligados: abriu na hora. Efeitos religados com o app aberto: NÃO animou (A3). Ícone do app sumiu da barra de tarefas (A4). |
| R1p | Tela cheia em 1920 por 1080 | Conteúdo em coluna de até 1280, navegação a 24 px do topo e 32 px da lateral | Passou | 13/12/2026 | PC-MARCOS (app) e NOTEBOOK-MARCOS (emissor) | 10.0.26300.0 | Headset (L80PRO); Realtek 6.0.9700.1 de 03/12, não reconferido | Coluna centralizada, "esta perfeito" (reteste F3 em 1920 por 1080 feito). |

### Resultados do R1 (12 e 13/12/2026)

Quem fez: o Marcos, com 91 prints e as saídas dos consoles em `Testes_Etapa6_pt2b.docx`. Relógio do PC: de 12/12/2026 21:54 a 13/12/2026 00:20. App no `PC-MARCOS` (192.168.0.107:45555, Windows 10.0.26300.0 como registrado no N1), emissores no `NOTEBOOK-MARCOS` (192.168.0.137, Windows 10.0.26300.0 pela saída do `SenderTest`): o `SenderTest --sem-mudo` real e o `FakeSender --nome "Emissor 2"`. Saída de áudio vista nos prints: `Headset (L80PRO)`. O driver Realtek 6.0.9700.1 é o registrado em 03/12/2026 e não foi reconferido nesta rodada. Primeira vez que a tela Receber abriu saída e microfone de verdade.

Passaram: R1a (com a divergência A1), R1b, R1c, R1d, R1g, R1h, R1i, R1j, R1k, R1l, R1n e R1p. Parciais ou com achado: R1e, R1f, R1m e R1o.

Números dos consoles (nada comparado a outra rodada):

- R1b, `SenderTest` 215,23 s: 31373 blocos enviados, 0 erros de envio, 216 pings e 216 ecos, RTT médio 0,58 ms, CPU 1,05% de um núcleo.
- R1c, `SenderTest` 110,18 s: 16757 enviados, 0 erros, 111 de 111 ecos. `FakeSender` "Emissor 2", 60 s: 12072 enviados, 0 erros, 61 de 61 ecos e 2094 pacotes do canal 2 (microfone) recebidos, 0 perdidos pela sequência. O documento não diz em qual teste a chave desse emissor foi ligada.
- R1g, `SenderTest` com o app parado: 49,24 s, 35 ecos para 50 pings (o receptor estava parado); depois de iniciar de novo, 44,77 s com 45 de 45 ecos.
- R1i, `ReceiverTest 45555 --sem-audio` ocupando a porta por 57,01 s: 0 emissores criados, puxador simulado com máxima de 927 us.
- Nos prints do cartão aberto: latência 53 a 60 ms ("buffer 30 ms + saída 30 ms + rede 0 ms" no print de 60 ms), perda 0,0%, 0 esvaziamentos, RTT de 0 a 1 ms. Cartão "Ocioso" com `SenderTest` sem som tocando e "Ativo" com som, como na Etapa 3.

Achados:

- **A1, ícones faltando (R1a). CORRIGIDO em 13/12/2026.** O mockup `docs/design/telas/receber-parado-escuro.png` tem um ícone de fone na caixa "Saída de áudio", de microfone na "Microfone deste PC" e de microfone cortado no botão "Silenciar". No app real não aparecem. Causa: o modelo do botão de mudo do WPF UI ignora o `ContentTemplate`, então o ícone do Silenciar nunca era desenhado (os PNGs de teste já mostravam isso e passou batido), e os combos não tinham ícone nenhum. Agora o ícone fica no conteúdo do botão, os combos têm `ItemTemplate` com fone (saída) e microfone, e o item do combo ganhou nome de UI Automation pelo `DeviceItem`. Conferido nos PNGs, a olho, contra o mockup; teste `Mudo_e_combos_mostram_o_icone_do_mockup`.
- **A2, voz no notebook não verificada (R1e e R1f).** Os dois `SenderTest` das saídas dos consoles dizem "retorno do microfone: desligado (use --mic)": o notebook não tinha onde tocar o canal 2. O roteiro do R1b ao R1f não mandava usar `--mic`, falha minha. O app abriu o microfone com a chave (ícone de microfone do Windows na bandeja nos prints de 22:25 e 23:40) e mostrou "Capturando (chave de algum emissor ligada)" e "Microfone transmitindo". Chegada da voz no "CABLE Output" e mudo cortando o áudio no notebook: não verificado.
- **A3, animação não voltou (R1o). MITIGADO em 13/12/2026, não verificado.** Com os efeitos de animação religados e o app aberto, o cartão não animou. Causa não investigada. Hipóteses, nenhuma testada: o evento `UISettings.AnimationsEnabledChanged` não chega ao app (a fonte nunca foi conferida em execução, ver "Não verificado" da parte 2b), ou o cartão testado não existia (o print do R1o mostra "Recepção parada", sem emissor). Mitigação sem prova da causa: a janela relê a opção ao voltar o foco (`Activated`) e quando `SystemParameters.ClientAreaAnimation` muda, além do evento do `UISettings`. O Marcos precisa repetir o R1o com um emissor conectado.
- **A4, ícone na barra de tarefas (R1o). Não é do app.** Com as animações do Windows desligadas o botão do app ficou sem ícone na barra (print das 00:20). Provavelmente comportamento do Windows 11, não verificado se é do app.
- **A5, alto contraste (R1m). CORRIGIDO em 13/12/2026, não verificado.** Nos prints das 00:07 a 00:09 o Explorer e as Configurações estão em alto contraste (tema "Aquáticos") e o app aparece com a paleta normal (fundo cinza e turquesa). Não sei se o app foi aberto depois de ligar o alto contraste (só vale ao abrir, limite conhecido) nem se o tema do app estava em Automático. Se foi, o app não segue as cores do alto contraste. Pelo critério do roteiro ("nada some") passou. Causa provável: o tema padrão é Escuro e só o Automático seguia o alto contraste. Agora, com alto contraste ligado, o `ThemeService` aplica o tema do sistema qualquer que seja a escolha, e refaz o tema quando o alto contraste liga ou desliga com o app aberto. Sem teste automático (depende do Windows); o Marcos precisa repetir o R1m.
- **A6, mudo mantém o microfone aberto (R1f).** Com "Mudo: nenhum áudio sai" o ícone de microfone do Windows continua na bandeja. É a decisão D5 da Etapa 4 (mudo não envia, a captura segue e o medidor mede). Se o Marcos preferir fechar o microfone no mudo, é mudança de decisão.
- **A7, rolagem na abertura (R1a).** A janela abre em 1000 por 720 (D5) e, com 3 endereços na caixa (a rede e duas virtuais do PC), o "Recepção parada" fica cortado e é preciso rolar. Não é erro; o conteúdo tem 1 endereço no mockup. Não alterado.

- **A8, resposta ambígua no R1d.** A pergunta "Clicar na chave mexe no cartão?" saiu mal escrita no roteiro (o esperado era "não") e o Marcos respondeu "sim". Os prints de 22:25 a 22:29 mostram a chave ligada com o cartão aberto (22:25 e 22:26) e com o cartão fechado (22:27 a 22:29, a chave passou de desligada a ligada sem abrir o cartão), então registrei como passou. A pergunta foi reescrita no cofre em 13/12/2026; falta o Marcos reconfirmar a resposta. Não foi informado se o clique foi de mouse ou de teclado.

Confirmado agora: o Narrador anuncia a mudança de estado e o "Endereço copiado" (R1n), então `Controls/Live.cs` funciona; o retorno de 1920 por 1080 (F3) está bom (R1p); 125% e 150% sem corte (R1k).

Continua não verificado: chegada da voz do microfone no notebook (A2); alto contraste com o app aberto depois de ligar (A5); animação com o app aberto ao religar os efeitos (A3); Windows 10; o botão "Iniciar recepção" com um microfone diferente do padrão; os temas de contraste que não foram o "Aquáticos".


## Parte 3a: tela Enviar

- Data: 13/12/2026.
- Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300. Driver de áudio: não se aplica. Nenhum teste nem o smoke abriu captura, saída ou microfone, e o botão "Iniciar envio" nunca foi acionado no app real. Nada foi silenciado.
- Ramo: `feature/etapa-6-parte-3a-tela-enviar`. Sem pacote novo.
- Lacunas (ETAPA 1): nenhuma em Core ou Audio além do estado único de conexão (D3). O caminho captura para pacote só existia em `tools/SenderTest` e virou `SenderPipeline` no App.
- Ferramenta de tarefas: `TaskCreate` e `TaskUpdate` não existem nesta sessão (a busca não achou); o plano foi seguido sem elas.

### O que entrou

- Core: `SenderConnection` (função pura: conectado, tentando, sem resposta, pela regra de 5 pings sem eco da Etapa 3).
- App: `SenderSession` (espelha o `SenderTest`), `SenderPipeline` (captura para pacote, nível e silêncio), adaptadores reais (`SenderAdapters`), `SendViewModel`, `SendPage`, `StatusLine`, `ConfirmDialog`, `NoticeBanner` com o modo estreito e a ligação em `App` e `MainWindow`.
- Testes: 668 para 772 (sessão com falsos, conexão, view model, acessibilidade, render dos estados).

### Como o mudo é restaurado em cada caminho

| Caminho | Como | Teste |
| --- | --- | --- |
| Parar | `Stop()` chama `OutputMuteGuard.Release()` primeiro, antes de qualquer descarte | `Parar_devolve_o_mudo_descarta_tudo_e_apaga_a_pendencia`, `O_mudo_volta_antes_de_qualquer_descarte` |
| Parar duas vezes | idempotente, não mexe no mudo de novo | `Parar_duas_vezes_nao_lanca_e_nao_mexe_no_mudo_de_novo` |
| `Dispose` | igual ao parar, também sem execução (lê o arquivo) | `Dispose_devolve_o_mudo_e_pode_ser_chamado_duas_vezes` |
| Falha no meio de iniciar | o que existia é descartado e o mudo devolvido | `Falha_no_meio_de_iniciar_depois_de_silenciar_restaura_o_mudo`, `Falha_ao_iniciar_a_captura_...` |
| Parar durante a abertura da captura | descarta sem silenciar (nada foi silenciado ainda) | `Parar_enquanto_a_captura_abre_descarta_sem_silenciar` |
| Captura que cai sozinha | `Poll()` na thread da interface devolve o mudo | `Captura_que_cai_sozinha_e_percebida_no_Poll_e_devolve_o_mudo` |
| Fechar a janela | diálogo "Sair do EarMerge?"; "Sair e devolver o som" para o envio | `Dialogo_tem_o_foco_inicial_...` (o fechar real não tem teste automático) |
| Sair do app | `OnExit`, exceção não tratada, `ProcessExit` e `SessionEnding` chamam `EmergencyRestore()` | `Restauracao_de_emergencia_...` (a ligação em `App` não tem teste automático) |
| App morto à força | `RestorePendingOnStartup()` na abertura seguinte, e também no iniciar | `Pendencia_de_uma_queda_anterior_e_restaurada_na_abertura` e `..._ao_iniciar_antes_de_silenciar` |
| Falha ao devolver | a pendência fica no arquivo, `UnrestoredMutes` conta e a tela avisa | `Restauracao_que_falha_conta_a_pendencia_e_nao_lanca` |

### Mapa estado do mockup para propriedade

| Estado do mockup | Propriedades |
| --- | --- |
| Vazio | `ShowHowTo`, `ConnectionText` "Sem destino", `AudioDetailText` "O áudio só é capturado..." |
| Carregando | `State` Starting, `ConnectionText` "Tentando conectar", `AudioStatusText` "Iniciando a captura" |
| Ativo | `Connection` Connected, `RttText`, `AudioStatusText` "Enviando áudio", `PacketsSent`, `SendErrors` |
| Ocioso | `AudioIdle`, `AudioStatusText` "Silêncio no notebook", `AudioDetailText` "Sem som há N s..." |
| Desconectado | `Connection` NoResponse, `NoResponseTitle`, `AudioDetailText` "O envio continua mesmo sem resposta do PC." |
| Erro | `State` Error, `ErrorTitle`, `ErrorOffersSound`, `AudioStatusText` "Captura parada" |
| Microfone | `Microphone` (Disabled, Waiting, Transmitting, Refused, NoCable, OutputFailed), `MicrophoneNoticeTitle`, `CableText` |

### Escolhas minhas sem fonte (o Marcos confirma)

- Estado `Starting` na sessão, além dos mínimos do pedido, porque a abertura da captura é assíncrona.
- Ordem de parada com o mudo devolvido PRIMEIRO (o `SenderTest` devolve por último): o som volta na hora mesmo que um descarte demore ou falhe.
- Nível do medidor: o maior pico e RMS desde a leitura anterior (o pedido dizia "último valor"), para o medidor não tremer com blocos de 5 ms contra 34 ms de atualização.
- `flaggedSilent` não é usado (como no `SenderTest`), apesar de o pedido citar.
- "Sem som há N s" soma 500 ms do detector ao tempo desde que a tela viu o silêncio. Carência de 2 s para "saída do cabo parada" e de 1 s sem pacote para sair de "transmitindo".
- Diálogos em janela própria (`ConfirmDialog`), não `ContentDialog`: o Esc do `ContentDialog` do WPF UI 4.3.0 não é documentado, e com `IsCancel` e `FocusedElement` o foco e o Esc ficam garantidos e testados.
- Textos sem fonte no mockup: "Retorno do microfone parado" (rótulo quando o retorno está recusado, sem cabo ou com a saída parada, com o motivo na faixa); "Não consegui abrir a captura de áudio", "Não consegui abrir o envio", "Não consegui iniciar o envio"; "O som deste notebook pode continuar mudo" e o aviso de mudo pendente na abertura; a nota "A saída deste notebook não foi silenciada pelo EarMerge..."; "Não consegui gravar as configurações...". O texto do laço (A2) foi reescrito para citar o dispositivo padrão de comunicação e a janela Som.
- O "Sair do EarMerge?" vale só para o envio (o mockup não tem versão para a recepção).

### Conflitos e divergências

- O mockup mostra "dBFS" ao lado do medidor; o pedido manda 0 a 1, nunca dB. Segui o pedido.
- O mockup habilita "Ativar microfone" no estado erro; aqui só vale com o envio rodando (sem emissor não há buffer de retorno).
- O mockup diz porta "1 a 65535"; o Core exige 1024 a 65535. Segui o Core.
- "Como liberar a porta" (mockup) foi omitido: não há detecção nem diálogo de firewall (D4); a dica é só texto.
- O pedido dizia "Sair"; o mockup diz "Sair e devolver o som". O mockup vence.
- Achado do smoke: com `Visibility` direto na `SendPage` (que tem DataContext próprio) o binding de `Page` não resolvia e a página aparecia sobre as outras. Corrigido com o `Grid` em volta, como na Receber.

### Verificação (13/12/2026)

- `dotnet build EarMerge.sln -c Release`: 0 avisos, 0 erros.
- `dotnet test EarMerge.sln -c Release`: 772 testes, 0 falhas.
- Imagens renderizadas dos 11 estados, em escuro e claro, em 720, 900 e 1000 (fora do repositório, em `%TEMP%\earmerge-render`), comparadas a olho com os PNG da Etapa 5. Diferenças: faixas do modo estreito ajustadas (texto na largura toda e botões embaixo); medidor sem dBFS; Windows 10 não renderizado.
- Smoke do app real sem áudio, por UI Automation: no Emissor aparecem "Iniciar envio" (desabilitado sem IP), IP, Porta e "Ativar microfone" (desabilitado); no Receptor e em Configurações o texto da Enviar não aparece; a segunda execução encerra com a primeira viva; nenhum processo meu ficou vivo.
- Revisão de acessibilidade (nomes, regiões vivas, foco do diálogo, ordem de tabulação, cor com ícone e texto): sem defeito novo; o que depende de leitor de tela real fica no S1l.

### Revisão (13/12/2026) e o que mudou por ela

- Corrigido: a captura que cai com a tela Enviar fora de vista (minimizada, outro papel, Configurações) só seria percebida ao voltar à tela, deixando o mudo preso; a sessão agora agenda o `Poll` na thread da interface (`post`). Fim de sessão do Windows agora chama `Stop()` (não só devolve o mudo), para a sessão não ficar "rodando" sem guarda se o fim for cancelado.
- Corrigido: "Parar envio" ficava desabilitado enquanto a captura abria (comando assíncrono sem concorrência); falha ao ativar o retorno do microfone não mostrava nada; `MuteEngaged` falso é falha da guarda (saída já muda conta como verdadeiro) e agora vira faixa "Não consegui silenciar a saída deste notebook"; erro e falha de descarte vão para o `Log`; o IP lembrado só é gravado se for o destino dos campos.
- Risco que fica, sem correção: trocar para o papel Receptor com o envio ativo esconde a tela mas o envio e o mudo continuam (o mockup não define; mudar pede decisão do Marcos); falha do observador da saída padrão ao silenciar o novo dispositivo só vai para o `Log` (`OutputMuteGuard.OnDefaultChanged` não devolve resultado); fechar com mudo não devolvido só avisa na abertura seguinte.

### Não verificado

- Tudo que depende de áudio real: iniciar o envio, o mudo do notebook, a devolução em cada caminho, captura que cai, troca da saída padrão, microfone de retorno, laço e VB-Cable. Roteiro S1a a S1m na seção 6H do cofre.
- Logoff e desligamento com o envio ativo (`SessionEnding`), fechar a janela real e o diálogo no app real, e a ligação em `App` das saídas de emergência (sem teste automático).
- Windows 10 (fundo sólido), alto contraste e escalas na tela Enviar, e o Narrador real.
- Latência da voz de ponta a ponta e o esvaziamento do microfone de 70 em 70 s do C8 da Etapa 4.

### Para a parte 3b

Tela Configurações e gravação automática, detecção e aviso de firewall, bandeja e "fechar minimiza para a bandeja" (que muda o diálogo de saída), iniciar com o Windows e irmãos.

## Roteiro do Marcos (parte 3a, S1)

Está na seção 6H de `05 - Testes/Como Fazer os Testes` do cofre (S1a a S1m, com tabela de resultados em branco e o aviso de que "Iniciar envio" silencia a saída do notebook). Resumo: S1a tela parada e validação (sem áudio); S1b iniciar com o PC ouvindo; S1c parar devolve o som; S1d PC sem responder; S1e silêncio; S1f fechar com o envio ativo; S1g app morto à força; S1h trocar a saída padrão; S1i captura que cai; S1j microfone de retorno; S1k laço e VB-Cable ausente; S1l estreito, temas e Narrador; S1m reconfirmar o A8 (a chave mexe no cartão? esperado: não).

### Resultados do S1 (13 e 14/12/2026)

Quem fez: o Marcos, com 38 prints em `Testes_Etapa6_pt3a.docx` (fora do repositório). Relógio: 13/12/2026 de 17:30 a 17:44 (S1a, S1b, S1f) e 14/12/2026 de 20:26 a 21:10 (S1f de novo, S1g a S1m). Emissor: notebook (`NOTEBOOK-MARCOS`, 192.168.0.137), receptor: `PC-MARCOS` (192.168.0.107:45555), Windows 11 Pro 10.0.26300 nas duas máquinas, driver de áudio: Realtek no notebook ("Alto-falantes (Realtek(R) Audio)", versão não lida nos prints) e Headset (L80PRO) no PC. Só o que está nos prints e nas anotações dele; nada medido por mim.

Passaram: S1a (com pedido de mudança), S1b (com pedido de mudança), S1c, S1d, S1e (com observação), S1f, S1g, S1h, S1j, S1l e S1m. Parciais: S1k. Não conclusivo: S1i.

- S1a: mensagens de IP inválido (`192.168.0`) e de porta inválida (`70000` e `1023`) apareceram, o botão só ficou ativo com IP e porta válidos e o cartão "Como conectar" sumiu. Pedido do Marcos: os textos alternam entre "PC" e "notebook", mas os dois lados podem ser 2 PCs ou 2 notebooks; trocar por textos neutros, também no Receptor.
- S1b: sem som no notebook ao iniciar, "Conectado" em menos de 1 s, RTT "menos de 1 ms", nível acompanhando o som, som no fone do PC. Contador na tela: 7 847, 12 217 e 19 713 pacotes com 0 erros de envio em três prints. Pedido do Marcos: "Enviados: N pacotes, 0 erros de envio" deve vir oculto por padrão, com opção nas Configurações para ligar.
- S1c: som voltou na hora, ícone do alto-falante sem corte, nas 3 vezes.
- S1d: "Sem resposta do PC" em 5 s, faixa e dica do firewall apareceram, pacotes continuaram subindo, voltou a Conectado com o PC.
- S1e: "Silêncio no notebook" com o N subindo (9 s e 15 s nos prints), o PC mostrou Ocioso, áudio voltou sozinho. Observação dele: no PC o emissor nunca aparece como Desconectado, ele só some da lista (é o que o registro faz: sai depois de 10 s sem áudio e sem ping).
- S1f: foco inicial em "Continuar enviando", Esc e Enter mantiveram o envio, "Sair e devolver o som" fechou e devolveu o som. Nos prints o diálogo tem uma área vazia grande abaixo dos botões (vi nos prints, ele não comentou).
- S1g: o notebook ficou mudo depois de finalizar a tarefa, o som voltou ao abrir o app de novo, sem aviso de mudo pendente.
- S1h: nada vazou no dispositivo novo, o envio continuou, o antigo e o novo voltaram ao normal.
- S1i: a faixa "A captura de áudio parou" não apareceu no emissor: ele relata que no emissor o Windows muda a saída sozinho (a captura por processo continua, D3 da Etapa 1) e que a faixa só apareceu "quando deixo uma saída de áudio específica e desconecto na parte do receptor". O print é da tela Receber do PC com "Saída de áudio desconectada" e "Escolher outra saída". Mudo devolvido: "não sei". "Tentar de novo": "não apareceu isso". A faixa do emissor continua não verificada.
- S1j: "Aguardando o PC enviar o microfone", "Microfone transmitindo", voz no CABLE Output, e de volta a "Aguardando" ao desligar a chave no PC.
- S1k: o "Retorno do microfone recusado" apareceu com o texto novo do laço, mas o botão "Abrir configurações de som" abre as configurações novas do Windows, onde se muda o padrão e não o padrão de comunicação; ele precisou do painel de controle (janela Som clássica) para resolver, e o retorno abriu depois ("sim, pelo painel de controle"). O diálogo "Instalar o VB-Cable?" abriu com o foco em "Agora não" e "Abrir página da VB-Audio" abriu a página da VB-Audio. Nos prints sem o VB-Cable aparece a faixa "VB-Cable não instalado".
- S1l: nada cortado ou sobreposto em 720, os temas legíveis e o Narrador leu os nomes e as mudanças de estado. Os prints do 720 são no tema claro.
- S1m: clicar só na chave do microfone não mexe no cartão ("não"): o A8 está respondido, sem ambiguidade.

Máquinas no S1k e no S1l (correção do Marcos, 14/12/2026): o 192.168.0.137 é do notebook. Esses prints foram tirados no PC, então nesses dois testes a tela Enviar rodou no PC, com o notebook como receptor (papéis trocados em relação ao S1b). O PC continua em 192.168.0.107. O que vale para o "notebook" no cabeçalho do S1 vale, nesses dois testes, para o PC.

Achados (B1, B2 (só ocultar), B3 e B5 corrigidos em 14/12/2026, ver abaixo; B4 e B6 continuam abertos):

- B1: textos fixos "PC" e "notebook" nas telas Enviar e Receber. Pedido: neutros (por exemplo "outro dispositivo", "este dispositivo"), nos dois lados.
- B2: contadores de pacotes e erros de envio ocultos por padrão, ligáveis nas Configurações (precisa do campo em `AppSettings` e da tela Configurações da 3b).
- B3: o botão da faixa do laço deve abrir a janela Som clássica (aba Reprodução, onde está o padrão de comunicação) em vez de `ms-settings:sound`.
- B4: o Receptor nunca mostra "Desconectado": a decisão da Etapa 3 faz a entrada sair da lista; se o Marcos quiser ver o estado, muda o registro.
- B5: altura do `ConfirmDialog` com espaço vazio embaixo dos botões.
- B6: S1i não reproduzível pelo caminho previsto, porque a captura por processo segue a troca de saída. A faixa só aparece se a captura realmente parar; falta um jeito de provar.

Continua não verificado: Windows 10 (fundo sólido), alto contraste e escalas na tela Enviar, logoff e desligamento com o envio ativo, e latência da voz de ponta a ponta.

### Correções dos achados do S1 (14/12/2026)

- B1: textos neutros, sem "PC" nem "notebook", nas telas Enviar e Receber e nos avisos: "deste dispositivo", "outro dispositivo", "receptor" (por exemplo "Sem resposta do receptor", "Silêncio neste dispositivo", "Microfone do receptor neste dispositivo", "Endereço deste dispositivo na rede ..."). Nomes de emissor vindos da rede não mudam. Não verificado a olho no app real.
- B2: contadores de pacotes ocultos na tela Enviar. Erro de envio acima de zero aparece mesmo oculto (escolha minha sem fonte, para uma falha não passar calada). A opção em Configurações para mostrá-los é da parte 3b: uma primeira versão dela entrou no PR #107 e foi retirada em seguida, a pedido do Marcos (era só para anotar no Obsidian). Até a 3b os contadores não podem ser ligados.
- B3: a faixa do laço ganhou o botão "Abrir a janela Som", que abre o `mmsys.cpl` da pasta do sistema, com caminho completo (janela Som clássica, onde está o padrão de comunicação; o nome vem da documentação da Microsoft). O botão "Abrir configurações de som" segue nas outras faixas. O texto do laço manda usar esse botão. Não verificado: o que o `mmsys.cpl` abre no Windows 11 10.0.26300 ao ser iniciado pelo app (só os testes automáticos com o endereço passado).
- B5: o `ConfirmDialog` tinha altura mínima herdada do `FluentWindow` (320 contra 184 de conteúdo); com `MinHeight="0"` a janela mede o conteúdo (teste novo). Não visto a olho no app real.
- B4 não mudou: a saída do emissor da lista depois de 10 s sem áudio e sem ping é decisão fechada da Etapa 3. Se o Marcos quiser mostrar "Desconectado", é decisão dele e mexe no `SenderRegistry`.
- B6 não mudou: não achei um jeito de fazer a captura por processo parar de verdade com a saída padrão trocada, então a faixa do emissor continua só com teste automático.
- Testes: 772 para 774, 0 falhas; build com 0 avisos e 0 erros.

## Parte 3b: tela Configurações

- Data: 14 e 15/12/2026. Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300. Driver de áudio: não se aplica, nenhum áudio foi aberto.
- Ramo: `feature/etapa-6-parte-3b-tela-configuracoes`. Sem pacote novo.
- Só testes automáticos (armazenamento falso, sessões com falsos, página montada fora da tela) e um smoke do app real que só navega: abrir, ir a Configurações por UI Automation, segunda execução e fechar a janela. "Iniciar recepção" e "Iniciar envio" nunca foram acionados, o `settings.json` real não mudou (13/12/2026 17:39:23, 336 bytes) e nenhum processo ficou vivo. O smoke criou a pasta `%APPDATA%\EarMerge\logs` com um arquivo de log (o app agora grava log ao abrir).

### O que entrou

- Core: `AppSettings.ShowPacketCounters` (arquivo `mostrarContadoresEnvio`, padrão desligado, arquivo antigo carrega sem aviso). A tela Enviar mostra "Enviados: N pacotes" só com a chave; o erro de envio acima de zero aparece mesmo com a chave desligada (escolha minha sem fonte, mantida do B2).
- Log em arquivo (`FileLog`): `%APPDATA%\EarMerge\logs\earmerge-AAAAMMDD.log`, 1 MB por arquivo (depois `-2`, `-3`), 7 arquivos, fila e thread própria (nunca na thread da interface), nunca lança, 200 linhas em memória para o diagnóstico. Recebe as linhas das duas sessões, do microfone, da falha ao gravar configurações e da exceção não tratada.
- Privacidade (`PrivacyScrubber`): tira de todo log e do diagnóstico perfil, nome do usuário (e cada palavra dele), nome da máquina, identificador de dispositivo e IP (v4 e v6). Ordem: perfil, nome completo, máquina, ID, IP, e só por último as palavras soltas do usuário (uma revisão de segurança apontou que antes elas podiam quebrar o nome da máquina).
- "Copiar diagnóstico" (`DiagnosticSnapshot` e `DiagnosticReport`): versão do app e do Windows (3 partes), papel, porta, atraso, tema, estado das sessões, contadores e as últimas 20 linhas do log. "Abrir pasta de logs" (`LogFolderOpener`) chama o `explorer.exe` pelo caminho completo da pasta do Windows, sem shell.
- `SettingsViewModel` e `SettingsPage`: grupos Geral (só a chave dos contadores), Rede (porta), Tema, Dispositivos e Atraso (só no Receptor) e Diagnóstico. Gravação automática: chave, seleção e tema na hora; porta e atraso depois de 500 ms parados ou ao perder o foco; valor inválido nunca grava, mostra a mensagem em região viva assertiva e volta ao salvo ao sair da tela. Reaproveita `SettingsService`, `DeviceCatalog` e a lista de `DeviceChoices` (extraída da tela Receber), então as duas telas se refletem.
- Porta em uso: `ReceiverSession.ErrorPort` guarda a porta que falhou; a tela mostra "A porta N está em uso..." só enquanto a porta salva for essa. "Trocar a porta" da tela Receber agora abre Configurações com o foco no campo da porta (`OpenPortSettingsCommand`).
- Troca de papel com sessão ativa (`IRoleSession`, `SenderRoleSession`, `ReceiverRoleSession`): diálogo com foco em Cancelar; confirmar para a sessão (o envio devolve o mudo primeiro) e só então troca; se o mudo não voltar, o papel não troca e aparece o aviso. Cancelar devolve o alternador ao papel atual.
- Porta e atraso só valem no próximo Iniciar (a sessão os lê em `Start()`); a tela avisa com a nota "Vale na próxima vez que você iniciar." Teste confirma que o registro não é refeito.

### Conflitos e divergências com o mockup

- O mockup tem cinco chaves em Geral (iniciar com o Windows, minimizado, retomar papel, fechar minimiza, atualização automática). Por decisão do Marcos elas não aparecem nesta parte; no lugar entrou a chave dos contadores, que não está no mockup.
- Porta: o mockup diz "1 a 65535", o Core aceita 1024 a 65535 e a mensagem diz isso (Core vence).
- Botão "Voltar" não está no mockup; foi aprovado no N2 e foi mantido.
- Atraso alvo: o `NumberBox` do WPF-UI 4.3.0 não tem sufixo, então o campo mostra "30" (o mockup mostra "30 ms") e a unidade está no rótulo da ajuda e no nome acessível. O mockup também mostra botões "-" e "+" soltos; o app usa os botões de passo do próprio controle.
- "Seguir o padrão do Windows" nas Configurações (mockup) e "Padrão do Windows" na tela Receber (já existia).

### Escolhas minhas sem fonte (o Marcos confirma)

- Diálogos de troca de papel: "Parar o envio e trocar para Receptor?" e "Parar a recepção e trocar para Emissor?", com botões "Parar o envio e trocar", "Parar a recepção e trocar" e "Cancelar"; aviso de falha: "Não consegui devolver o som deste dispositivo, então o papel não foi trocado. Tire o mudo da saída na janela Som do Windows e tente de novo."
- Chave: "Mostrar contadores de pacotes na tela Enviar", com a descrição "Mostra quantos pacotes foram enviados e quantos tiveram erro. Erros de envio aparecem mesmo com a chave desligada."
- Notas "Vale na próxima vez que você iniciar." e "...iniciar a recepção."; "Diagnóstico copiado" (some em 3 s); falhas de copiar e de abrir a pasta; "A porta N está em uso/negada..."; "Atraso inválido. Use um valor de 20 a 40 ms, de 5 em 5."
- Valores de 500 ms (gravação), 3 s (anúncio) e 250 ms (temporizador da página): escolha sem medição. Log de 1 MB e 7 arquivos, 20 linhas no diagnóstico: escolha sem fonte.
- Valores da parte 1 que seguem sem fonte: papel inicial Receptor, os quatro booleanos futuros desligados, fundo claro do Windows 10 `#FAFAFA` (as telas aprovadas do Windows 10, `docs/design/telas/*windows10-fundo-solido-claro.png`, usam esse valor; `#F3F3F3` é a estimativa do Mica do Windows 11, não da reserva), fonte `Segoe UI Variable, Segoe UI`, faixa de porta 1024 a 65535. Atualização de 16/12/2026: a fonte e a faixa de porta foram confirmadas pelo Marcos e o papel inicial saiu (ver "Decisões do Marcos em 16/12/2026").

### Não verificado

- Tudo a olho no app real: a tela só foi vista em imagens renderizadas fora da tela (escuro e claro, 720, 900 e 1000, os dois papéis, erros). O `NumberBox` do WPF-UI não teve o comportamento de limite e validação verificado (a validação é do view model).
- O que o `explorer.exe` abre de fato, a área de transferência com outro programa a segurando, o diálogo de troca de papel com sessão real, o Narrador, alto contraste e a gravação em disco do `settings.json` real.
- Ícone por dispositivo configurável (item opcional): não feito, fica para a parte 4.
- Roteiro G1a a G1n e reteste dos achados da 3a (B1, B3, B5): seção 6I do cofre, do Marcos.

### Verificação (14 e 15/12/2026)

- `dotnet build EarMerge.sln -c Release`: 0 avisos, 0 erros. `dotnet test EarMerge.sln -c Release`: 932 aprovados, 0 falhas (775 antes da parte).
- Imagens dos estados renderizadas fora da tela (escuro e claro, 720, 900 e 1000, os dois papéis, porta inválida, atraso inválido, diagnóstico copiado, falha ao copiar, não gravou, recepção rodando), comparadas a olho com `docs/design/telas/configuracoes-*.png`. As imagens ficaram fora do repositório.

### Revisão (15/12/2026) e o que mudou por ela

- Caçador de falhas silenciosas: o mudo que não voltou deixava o segundo clique na troca de papel passar sem confirmar e sem tentar de novo (e uma sessão em Error trocava de papel sem aviso). Agora `SenderRoleSession.IsActive` conta mudo não devolvido e `Stop()` tenta o `EmergencyRestore` outra vez. Exceção ao parar vira o aviso de falha (papel não troca). O log da exceção fatal grava depois de devolver o mudo e com `Flush`, com a pilha completa (o scrubber limpa). As linhas da restauração na abertura passaram a ir para o log. Falha ao montar o diagnóstico tem texto próprio (antes dizia que a área de transferência estava presa).
- Não mudei, por escolha: linhas descartadas com a fila do log cheia (1000) não são contadas; `FileLog.LastWriteError` não aparece na tela nem no diagnóstico; `LogFolderOpener` e a cópia não registram o motivo da falha; porta ou atraso inválido some em silêncio ao sair da tela (decisão D2); nomes de usuário ou de máquina com menos de 3 letras não são trocados pelo scrubber.

## Mudo pendente com saída desconectada (15/12/2026)

- Data: 15/12/2026. Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300. Driver de áudio: não se aplica, nenhum áudio foi aberto. Ramo: `fix/mudo-pendente-aviso-fone-ausente`. Sem pacote novo.
- Origem: o Marcos abriu o app com o fone i2GO Air Buds desligado e o aviso "O som deste dispositivo pode continuar mudo" apareceu duas vezes (faixa do topo e cartão da tela Enviar), toda vez que abria, sem saída: o `mudo-pendente.json` só é apagado depois de devolver o som, e o Windows só deixa mexer no mudo de dispositivo ativo.
- O mudo fica gravado na própria saída, no Windows: um fone que reconecta pode voltar mudo. Por isso a pendência continua; o que mudou foi o tratamento.
- Core: `DeviceNotActiveException` (o `CoreAudioMuteDevices` a lança para dispositivo desligado ou ausente; outra falha continua como antes), `PendingMute` (nome legível, vazio se o Windows só tem o identificador, e se está ausente), `OutputMuteGuard.Unrestored()` e `OutputMuteGuard.ForgetAll()` (apaga a entrada sem tocar no mudo; falha ao gravar mantém a pendência).
- App: `SenderSession.UnrestoredDevices`, `RetryPendingMutes()` (só parado; roda na thread da interface quando o `DeviceCatalog` avisa mudança de dispositivo) e `ForgetPendingMutes()` (recusa com envio em curso, porque aquela entrada é a do dispositivo silenciado agora).
- Tela Enviar: pendência só de saída desconectada vira cartão de informação "Uma saída está desconectada e ficou muda" (com o nome, se houver) e o botão "Esquecer pendência", com diálogo que tem o foco em "Cancelar". O alerta amarelo fica só para falha de verdade (dispositivo presente e a devolução falhou, ou arquivo ilegível). A faixa do topo só entra para quem abre como Receptor e só em falha de verdade, porque o Emissor já vê o cartão.
- Escolhas minhas sem fonte (o Marcos confirma): os textos do cartão e do diálogo "Esquecer a pendência do mudo?"; "Esquecer" apaga todas as pendências juntas, não uma por dispositivo; sem prazo para a pendência expirar sozinha (se o fone voltar depois, voltaria mudo sem o app saber).
- Testes: 932 para 945 (4 na guarda, 4 na sessão, 5 na tela Enviar), nenhum abre áudio, mexe no mudo real nem grava no `%LOCALAPPDATA%` real.
- Não verificado: tudo no app real. Em especial, que o Windows avisa o estado do fone (`DeviceStateChanged`) a tempo de o app devolver o som sozinho com ele aberto e parado (só o T5 da Etapa 2 viu a devolução, e durante um envio), o nome que o Windows dá a um fone desligado, e o alerta com o dispositivo presente. Roteiro G2a a G2d na seção 6J do cofre.

### Teste real do G2 e troca do botão (16/12/2026)

- Data: 16/12/2026. Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300. Saída do notebook: Alto-falantes (Realtek), driver não verificado. Fone: i2GO Air Buds 400 (Bluetooth), driver não verificado. Ramo: `fix/mudo-pendente-ocultar-aviso`. O Marcos fez os testes; eu li o log do app (`%APPDATA%\EarMerge\logs`, só no disco dele).
- G2a: passou, pelo print. O cartão "Uma saída está desconectada e ficou muda" apareceu na tela Enviar com o fone desligado, com o nome do fone, sem faixa amarela.
- G2b: o app devolveu o som sozinho. No log, às 12:32:49 a tentativa falhou (fone ainda ausente) e às 12:32:50 saiu `restaurado (não mudo), entrada apagada`; o `mudo-pendente.json` sumiu e o cartão também. Foi cerca de 1 s depois de o fone conectar, com o app aberto e parado. Se o som voltou de ouvido: o Marcos não informou.
- G2c: o Marcos criou a pendência de novo (log 12:44:49), clicou em "Esquecer pendência" (log 12:46:40, `pendência esquecida a pedido do usuário`) e ligou o fone. Ele voltou mudo e o app não devolveu, que é o que o diálogo avisava, mas mostrou que o botão é uma armadilha: depois do "Esquecer" o app nunca mais mexe naquela saída.
- G2d: não feito pelo Marcos (a pendência já tinha sumido). Eu só vi, em 15/12/2026, que abrir como Receptor com o fone desligado não mostrou a faixa amarela; o veredito é dele.
- Decisão do Marcos (16/12/2026): trocar o botão. Saiu "Esquecer pendência" com o diálogo, `SenderSession.ForgetPendingMutes()` e `OutputMuteGuard.ForgetAll()`. Entrou "Ocultar aviso" (`SendViewModel.HideMuteAbsentCommand`), sem diálogo: só esconde o cartão. A pendência continua gravada e o app devolve o som quando o fone reaparecer, igual a antes. O cartão fica escondido até o app abrir de novo, ou até a pendência acabar ou virar falha de verdade; uma pendência nova mostra o cartão outra vez. O texto do cartão agora diz que dá para ocultar o aviso.
- Limite conhecido: um fone que nunca mais volta deixa a pendência no arquivo para sempre, e o cartão reaparece a cada abertura do app. Não há expiração (decisão mantida). Se isso incomodar, o ajuste é guardar o "oculto" em disco.
- Testes: 945 para 942 (5 removidos, 2 novos: ocultar mantém a pendência e o retry; o aviso ocultado volta com pendência nova). Nenhum abre áudio, mexe no mudo real nem grava no `%LOCALAPPDATA%` real.
- Não verificado nesta rodada: o botão "Ocultar aviso" a olho no app real, e o som do G2b de ouvido (os dois foram vistos depois, na subseção seguinte).

### Reteste do G2 com o botão "Ocultar aviso" (16/12/2026)

- Data: 16/12/2026, a partir das 17:59. Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300. Saída do notebook: Alto-falantes (Realtek), driver não verificado. Fone: i2GO Air Buds 400 (Bluetooth), desligado no começo (estado `Unplugged` no Windows), driver não verificado. Build Release de 13:24, mais novo que o último commit em `src` (13:02). O Marcos pediu que eu testasse o que não precisa de áudio; o passo 4 e o som de ouvido foram dele.
- Montagem: o fone não tinha pendência no disco, e criar uma de verdade exige "Iniciar envio" (abre áudio). Com a autorização do Marcos, gravei à mão o `%LOCALAPPDATA%\EarMerge\mudo-pendente.json` com o identificador do i2GO (lido do registro do Windows, sem mexer no som) e mudo original "não". Abri o `EarMerge.App.exe` e li a tela por automação de interface (sem usar o mouse dele); as capturas e os scripts ficaram fora do repositório. Fechei só os processos que abri.
- G2d: passou. Aberto como Receptor com o fone desligado, a tela Receber veio sem faixa amarela, e o log registrou `não restaurei, dispositivo ausente (dispositivo não está ativo (Unplugged)); continua pendente até ele voltar`.
- G2c passo 1: passou. "Ocultar aviso" fez o cartão sumir na hora, sem diálogo.
- G2c passo 2: passou. Trocar para Receptor e voltar para Emissor manteve o cartão escondido.
- G2c passo 3: passou. O `mudo-pendente.json` continuou existindo depois de ocultar.
- G2c passo 5: passou. Depois de fechar e abrir o app, ir para Emissor mostrou o cartão de novo.
- G2c passo 4: passou, feito pelo Marcos com o app aberto e parado. Ao ligar o fone, o cartão sumiu e o som saiu sem mudo (relato dele, passos 1 a 3 da conferência). No log, às 25:01.099 e 25:01.405 houve duas tentativas que falharam (fone ainda ausente) e às 25:01.725 saiu `restaurado (não mudo), entrada apagada`; o arquivo sumiu e o estado do i2GO no Windows passou a ativo. Tempo entre o fone ficar ativo e a devolução: não medido (só sei que a devolução veio cerca de 0,6 s depois da primeira tentativa).
- G2b, som de ouvido: o Marcos respondeu "sim" (tocou algo no fone e ouviu, sem mudo).
- Continua não verificado: a pendência criada por mim à mão tem o mesmo formato do app, mas não nasceu de um envio real; outro fone Bluetooth; fone que nunca volta; o volume zerado do i2GO (observação da seção acima, sem teste, decisão do Marcos de não investigar agora). A faixa amarela com o fone ligado e a devolução falhando só tem teste automático.

### Reteste dos achados B1, B3 e B5 da parte 3a (16/12/2026)

- Data: 16/12/2026. Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300, driver de áudio não verificado. O Marcos fez os testes (roteiro na seção 6I do cofre) e relatou só "tudo certo" (B1) e "deu certo" (B3 e B5), sem prints. Eu não vi as telas.
- B1: passou. Não apareceu "PC" nem "notebook" nas telas Enviar e Receber.
- B3: passou. O botão "Abrir a janela Som" da faixa do laço abriu a janela Som clássica (`mmsys.cpl`), onde se muda o dispositivo padrão de comunicação. Isso fecha o achado do S1k de 14/12/2026.
- B5: passou. O diálogo "Sair do EarMerge?" ficou do tamanho do conteúdo, sem espaço vazio embaixo dos botões.
- Não verificado: os textos exatos e as medidas do diálogo, Windows 10, alto contraste e escalas na tela Enviar.

### Volume do fone zerado depois do G2c (16/12/2026, não investigado)

- Relato do Marcos (prints das 13:35): com o botão "Ocultar aviso" o cartão sumiu e depois o fone voltou sem mudo, "porém com o volume zerado, visto que antes estava em 100%". O controle rápido do Windows mostrou o volume do i2GO em 0, sem mudo.
- O que se sabe: o código só grava `AudioEndpointVolume.Mute` e confere o resultado (`CoreAudioMuteDevices`); uma busca por volume em `src` não acha escrita de volume. O log só tem linhas de mudo ("silenciado", "restaurado (não mudo), entrada apagada"). A devolução desse dia saiu às 13:35:52, na abertura seguinte do app, e não com o app aberto e parado, então o passo 4 do G2c (fone ligado com o app aberto) não foi exercitado.
- O que o Marcos testou sem o app: desligar e ligar o fone devolve o estado do jeito que ele deixou antes de desligar, inclusive o volume. Isso enfraquece a hipótese de volume absoluto do Bluetooth (AVRCP) zerando na reconexão. Uma busca superficial na web (só fóruns, sem fonte oficial) achou relatos parecidos, mas nenhum com o caso exato.
- Causa: **não determinada**. Não se sabe quando o volume virou 0 (possíveis momentos: o período mudo e desconectado entre 12:46 e 13:35, ação manual ou dos botões do fone, ou o app). Não há prova de que o EarMerge alterou o volume, nem de que não alterou.
- Decisão do Marcos (16/12/2026): não fazer o teste de isolamento agora; se o problema atrapalhar no uso, ele testa e tenta resolver. Nada foi alterado no código.
- Teste que separaria as causas, se for retomado: com o i2GO em 100% e sem mudo, iniciar o envio com ele como saída, anotar o volume durante o envio, parar o envio e anotar o volume de novo. Se fechar em 0, é do app ou da interação do mudo com o fone; se fechar em 100%, não reproduziu. A decisão D1 ("nunca volume") só seria reaberta com esse resultado em mãos.

### Decisões do Marcos em 16/12/2026

- **Sem papel inicial, com uma Home.** O app não abre mais em Receptor nem em Emissor: abre numa tela inicial, pensada como uma página de boas-vindas curta (referência citada por ele: a do VS Code), de onde ele escolhe o que fazer. Depois o Marcos pediu uma Home mais elaborada, com a opção de não mostrá-la ao abrir, na própria Home e nas Configurações, e aprovou o formato descrito em seguida. Substitui a escolha minha "papel inicial Receptor".
- **Formato aprovado:** primeira tela sem rolagem com logo, nome, uma frase, dois cartões (Enviar e Receber) e a caixa "Mostrar esta tela ao abrir"; abaixo, rolando, três passos, requisitos e dicas e links. Desligada, o app abre direto no último papel; sem último papel, a Home aparece mesmo assim. Com sessão rodando, o cartão mostra o estado e a troca de papel reaproveita o diálogo atual. Sem conteúdo remoto. A Home nunca abre sozinha com `--autostart` nem minimizado (tarefas 6.5 e 6.6 do cofre).
- **Decidido depois, no mockup aprovado (seção abaixo):** clicar no logo e no nome leva à Home (nome acessível "Início"); na Home o alternador fica oculto (e não sem seleção, como se propôs aqui); as Configurações abertas da Home mostram todas as seções, rotuladas pelo papel (e não só as opções dos dois papéis).
- **Processo:** primeiro o mockup em `docs/design/telas/`, que o Marcos aprova antes de qualquer código; depois uma parte própria (3c), antes do ícone configurável por dispositivo (parte 4). O roteiro G1 inteiro espera a Home, porque inclui a troca de papel. Os retestes B1, B3 e B5, o G2c e o G2d não dependem dela.
- **Arquivo de configuração:** o campo `papel` sai; entram o último papel e "mostrar a Home ao abrir" (a opção "retomar o último papel" vira o oposto da caixa). Não verificado: que um `settings.json` antigo com `papel` continua abrindo (o leitor ignora campo desconhecido, conforme o comentário do `FileSettingsStore`, mas não rodei esse caso). Avaliar tirar do `AppSettings` os booleanos futuros que não aparecem na tela.
- **Valores confirmados por recomendação minha:** fonte `Segoe UI Variable, Segoe UI`, faixa de porta 1024 a 65535 (o app já mostra erro se o Windows negar a porta), tempos de 500 ms, 250 ms e 3 s, textos dos diálogos e do cartão do mudo, e sem prazo para a pendência do mudo expirar.
- **Fundo claro do Windows 10:** o Marcos confirmou **manter `#FAFAFA`** (16/12/2026). Minha recomendação anterior, `#F3F3F3`, estava errada: esse valor é a estimativa do Mica (Windows 11), e a reserva do Windows 10 que ele aprovou nas telas é `#FAFAFA`. O valor vem do próprio WPF UI (`ApplicationBackgroundColor`), não de uma cor escrita no projeto. Não verificado a olho no Windows 10.
- **Fora da etapa:** um site para baixar o instalador e recomendações de monetização foram anotados no cofre (`04 - Distribuição`, notas "Site de Download" e "Monetização"), sem decisão. Nada mudou no código por causa delas.

### Mockup da Home (16/12/2026, aprovado pelo Marcos no Figma)

**Onde está:** arquivo Figma "EarMerge - Design", página "Navegação", seção "Home". O link não entra no repositório, que é público. Uma primeira tentativa minha em HTML e PNG foi descartada a pedido dele e apagada (`docs/design/telas/home-*.png` e `docs/design/telas/fonte/`); só existe no histórico do git. Em 16/12/2026, na parte 3c, os cinco PNG aprovados voltaram a `docs/design/telas/home-*.png`, copiados dos prints que o Marcos colou (não são exportações do Figma).

**Telas, cada uma em escuro e claro:** Home completa (1000 px), janela mínima 720 por 440, com a recepção ativa, com a caixa "Mostrar esta tela ao abrir" desmarcada, fundo sólido do Windows 10 (claro `#FAFAFA`), estados do cartão (normal, passar o mouse, foco do teclado, pressionado) e Configurações aberta da Home (só o cartão Geral, com a linha "Mostrar a tela inicial ao abrir"). Uma "Nota Home" no Figma resume as decisões.

**Aprovação:** o Marcos aprovou em 16/12/2026, depois de quatro rodadas de ajuste a partir dos prints dele. A implementação (parte 3c) só começou depois de um "sim" dele e está descrita na seção "Parte 3c: tela Home" abaixo.

**Decisões do Marcos no mockup**
- **Cartão inteiro clicável, sem botão "Escolher".** Pistas de que é clicável: seta (›) à direita, realce ao passar o mouse, anel de foco no teclado e estado pressionado. Nome acessível "Escolher Enviar" e "Escolher Receber".
- **Alternador Emissor e Receptor oculto na Home**, só a engrenagem de Configurações fica; ele volta ao escolher um papel. Com uma sessão ativa, clicar no cartão do outro papel abre o diálogo de troca que já existe (a sessão para e o mudo é devolvido primeiro).
- **Logo e nome levam à Home** (nome acessível "Início"). Não há pista visual disso no mockup.
- **Configurações abertas da Home** mostram todas as seções, cada uma rotulada pelo papel (o mockup só desenha o cartão Geral). **Caixa na Home, interruptor nas Configurações.**
- **Frase:** "Junta o som de vários computadores em um único fone." O README usa outra frase e só muda na release.
- **Palavras neutras:** "computador emissor" e "computador receptor" no lugar de PC e notebook. Já feito no README (PR #119) e nos textos do mockup.
- **"Antes de começar" (itens 1 a 5 aprovados):** sai a linha do Windows (o app já checa a versão ao abrir); ficam a rede e o microfone de retorno, com a etiqueta "Opcional" e o botão "Abrir página do VB-Cable" (o app só abre a página oficial, nunca instala); ícone diferente por linha. Novo bloco **"Se não conectar"**: firewall do computador que recebe (porta que aparece na tela Receber, 45555 por padrão, perfil Privado, o EarMerge não cria a regra porque ela pede administrador) e a mesma porta nos dois computadores.
- **Links:** "Abrir o site do EarMerge", "Abrir o GitHub" e "Relatar um problema". Ícones: Fluent System Icons (globo, inseto e seta de abrir) e Octicons (logo do GitHub). O site **ainda não existe**: o botão só aparece quando o endereço estiver definido, nunca desativado e nunca com endereço inventado. O endereço entra no repositório público só quando o Marcos decidir.

**Escolhas minhas que ele aprovou junto, sem discutir**
- Os três passos do "Como funciona" ficam sem fundo e sem contorno, para não parecerem clicáveis como os cartões de papel.
- Realce do cartão: ao passar o mouse, o fundo clareia 6% no escuro e escurece 4% no claro, com contorno turquesa de 1 px; pressionado escurece 22% no escuro e 10% no claro; foco com anel turquesa de 2 px por fora. Os percentuais não têm fonte nem medição.
- Na tela Configurações aberta da Home, o alternador aparece sem seleção.
- Os textos de "Como funciona", requisitos e dicas são rascunho meu.
- O mockup só desenha a recepção ativa; o Enviar ativo não foi desenhado (a simetria é suposição).

**Não verificado:** contraste da seta e do contorno do cartão no tema claro; anel de foco no alto contraste do Windows; leitor de tela e teclado; o visual em WPF (o Figma é referência); licença dos ícones e regras de uso do logo do GitHub; o texto "Escolher aqui encerra a recepção (pede confirmação)." no cartão Enviar com a recepção ativa, que ainda depende da regra real do diálogo de troca. A medida de que cartões e caixa cabem em 440 px vem do Figma (404 px sem sessão), não do app.

**Feito na parte 3c (16/12/2026):** os textos de tela do app não têm mais "PC" nem "notebook" (o último, "os dois PCs" no aviso de emissores sem sinal, foi trocado), com um teste que falha se voltarem.

**Como foi feito:** o limite mensal de chamadas do Figma MCP no plano Starter acabou no meio. As últimas edições foram feitas por um plugin de desenvolvimento local, escrito por mim e executado pelo Marcos no app do Figma para computador. O código do plugin fica fora do repositório.

## Parte 3c: tela Home (16/12/2026)

**Estado:** feita no código e nos testes automáticos (testes: 942 para 1048). **Nada foi aberto em áudio**: o "Iniciar recepção" e o "Iniciar envio" nunca foram acionados no app real, o `settings.json` real não foi alterado e o roteiro H1a a H1m (cofre, seção 6K) é do Marcos. Máquina: a de desenvolvimento do Marcos, Windows 11 Pro 10.0.26300; driver de áudio: não se aplica (nenhum dispositivo foi aberto). Visual conferido só a olho em imagens renderizadas fora da tela e comparadas com as cinco imagens aprovadas.

### O que entrou

- **Core:** `AppSettings` perdeu `Role` e `ResumeLastRole` e ganhou `LastRole` (`AppRole?`) e `ShowHomeOnStart` (padrão ligado). `FileSettingsStore` grava `ultimoPapel` e `mostrarTelaInicial` e **lê o formato antigo**: `papel` vira `LastRole` e `retomarUltimoPapel` vira o oposto de `ShowHomeOnStart`; campo desconhecido segue ignorado; ao gravar, sai só o formato novo. Os campos novos vencem os antigos quando os dois existem. `StartupPolicy.RoleToOpen` (função pura) e `ProjectLinks` (constantes https).
- **App:** `HomeViewModel`, `HomePage`, estilo `HomeRoleCard` (cartão inteiro clicável, modelo próprio), recursos de tema da Home (`HomeLogo`, três pincéis de realce e o quadrado do ícone). `ShellViewModel` ganhou a página Home, papel nulo, `GoHomeCommand`, `RoleChosen` e a origem de Configurações (volta à Home ou à tela do papel). `MainWindow`: logo e nome viraram um botão "Início" na barra de título, e o alternador some na Home. `SettingsViewModel` e `SettingsPage`: linha "Mostrar a tela inicial ao abrir" (uma só opção com a caixa da Home, pelo `SettingsService.Changed`) e todas as seções quando Configurações abre da Home.
- **Sessão ativa (D7):** o cartão do papel ativo mostra só o estado ("Recebendo: N emissores" ou "Enviando áudio"); clicar no cartão do outro papel abre o diálogo de troca que já existia (a sessão para e o mudo é devolvido primeiro); clicar no cartão do papel ativo só volta à tela dele.
- **Textos neutros (D5):** o único texto de tela com "PC" que restava no código era o aviso "Emissores sem sinal" da tela Receber ("os dois PCs"), agora "os dois computadores". Os outros textos (como "IP do PC receptor") já tinham sido trocados na correção dos achados do S1 de 14/12/2026. Entrou um teste que lê o código do App e do Core e falha se "PC" ou "notebook" voltar a um literal de texto ou a um atributo de XAML (`NeutralWordsTests`), e a `HomePageTests` confere a Home montada. Mudaram 1 texto de tela e nenhum nome acessível.

### Função de abertura (`StartupPolicy.RoleToOpen`)

| autostart ou minimizado | mostrar a Home | último papel | a função devolve | o app mostra |
| --- | --- | --- | --- | --- |
| sim | qualquer | Enviar ou Receber | o último papel | a tela do último papel |
| sim | qualquer | nenhum | nulo | **em aberto** (ver abaixo) |
| não | ligada | qualquer | nulo | a Home |
| não | desligada | Enviar ou Receber | o último papel | a tela do último papel |
| não | desligada | nenhum | nulo | a Home (não há para onde ir) |

Os 24 casos (2 por 2 por 2 por 3) estão em `StartupPolicyTests`. **Ponto aberto:** com `--autostart` ou minimizado e sem último papel, a função devolve nulo, e o `ShellViewModel` com papel nulo mostra a Home. Hoje isso não acontece, porque o app passa `false` e `false` (a flag `--autostart` e "iniciar minimizado" são da parte 4), mas a parte 4 precisa decidir o que aparece nesse caso (provavelmente só a bandeja) e **não** ligar a flag sem tratar nulo.

### Avaliação das opções que existem no `AppSettings` (D1)

- `ShowPacketCounters`: coerente, tem a chave em Configurações e age na tela Enviar.
- `StartWithWindows`, `StartMinimized`, `CloseToTray` e `AutoUpdate`: **sem tela e sem efeito** até a parte 4 (as cinco chaves do mockup de Configurações continuam fora da tela). Deixei como estão; nada além de `Role` e `ResumeLastRole` foi removido.
- `IpDoPc` e `LastRole`: gravados na hora, coerentes.

### Mapa: elemento do mockup para código

| Elemento | Onde está |
| --- | --- |
| Cartões Enviar e Receber (inteiros clicáveis, seta ›, nomes "Escolher Enviar" e "Escolher Receber") | `HomePage.xaml` com o estilo `HomeRoleCard`; comando `HomeViewModel.SelectRoleCommand` |
| Estado e dica de cada cartão ("Recebendo: N emissores", "Enviando áudio", "Escolher aqui encerra ...") | `HomeViewModel.SendStateText`, `ReceiveStateText`, `SendHintText`, `ReceiveHintText`, atualizados por `Refresh()` |
| Mouse em cima, pressionado, foco | `HomeRoleCard` e `HomeCardFocusRing` (`Controls.xaml`), pincéis `HomeCardHoverOverlayBrush` e `HomeCardPressedOverlayBrush` |
| Caixa "Mostrar esta tela ao abrir" | `HomeViewModel.ShowOnStart` ligado a `AppSettings.ShowHomeOnStart` |
| Linha "Mostrar a tela inicial ao abrir" | `SettingsViewModel.ShowHomeOnStart`, `SettingsPage.xaml` (grupo Geral) |
| Logo e nome levam à Home ("Início") | `MainWindow.xaml` (`HomeButton` no cabeçalho da barra de título), `ShellViewModel.GoHomeCommand` |
| Alternador oculto na Home e sem seleção em Configurações da Home | `ShellViewModel.IsAlternatorVisible` e `Page` |
| Configurações da Home com todas as seções | `ShellViewModel.SettingsFromHome` e `SettingsViewModel.ShowReceiverSections` |
| Como funciona, Antes de começar, Se não conectar | `HomePage.xaml` (texto fixo; o texto da porta usa `PacketHeader.DefaultPort` por `HomeViewModel.FirewallText`) |
| Botão "Abrir página do VB-Cable" | `HomeViewModel.OpenCablePageCommand`, só `VirtualCable.OfficialPage` |
| Links (GitHub, problemas, site) | `HomeViewModel.OpenGitHubCommand`, `OpenIssuesCommand`, `OpenSiteCommand`, `ProjectLinks` |

Links: constantes no código, só https (`ProjectLinks.IsOpenable`), abertos pelo lançador injetado (no app, o `Process.Start` com `UseShellExecute` que já existia). As issues do repositório estão habilitadas (conferido com `gh repo view MixuriM/EarMerge`).

### Conflitos e divergências com o mockup

- **Botão "Abrir o site do EarMerge" não existe no código.** O mockup o desenha, mas o site ainda não existe e não há endereço no repositório; `ProjectLinks.Site` é nulo e o botão só aparece quando um endereço https for definido. Para ligá-lo, basta preencher a constante.
- **Logo do GitHub:** usei o `mark-github-16` dos Octicons (licença MIT, © GitHub Inc.), **a pedido do Marcos**, contra a minha recomendação de um ícone Fluent genérico. A página de marca do GitHub permite o Invertocat como link para o GitHub em preto, branco, cinza ou verde sem alterar cor ou proporção, mas também diz para não usar marcas e logos sem permissão por escrito. **Não confirmei que este caso está coberto**; a atribuição MIT precisa acompanhar o ícone no repositório (ainda não foi acrescentada, fica para a release). Se o Marcos preferir o ícone genérico, a troca é de uma linha.
- **Estado de envio ativo:** o mockup só desenha a recepção ativa. "Enviando áudio" no cartão Enviar e "Escolher aqui encerra o envio (pede confirmação)." no cartão Receber são suposição minha por simetria (o Marcos confirmou "Enviando áudio" numa pergunta; o texto do outro cartão não).
- **Layout de 900 px:** não foi desenhado (só 720 e 1000). Há um só layout de 720 a 1280, com os cartões lado a lado; sem fonte.
- **Percentuais de realce:** o mockup diz 6% e 4% (mouse) e 22% e 10% (pressionado). Implementei como sobreposição com transparência (`#0FFFFFFF`, `#0A000000`, `#38000000` e `#1A000000`, que dão 5,9%, 3,9%, 22% e 10,2%), uma aproximação. O quadrado do ícone usa `#2E` de transparência sobre o turquesa (sem fonte).
- **Nome do papel na barra:** o título da janela ("EarMerge") continua o mesmo; a logo no cabeçalho da barra é um botão com o nome acessível "Início".
- **Imagens do mockup:** os cinco PNG de `docs/design/telas/home-*.png` foram copiados dos prints colados pelo Marcos (as imagens originais do Figma não estavam no repositório nem acessíveis: a cota do Figma MCP acabou). Têm menos fidelidade que uma exportação: usei as medidas de texto do documento, não medi pixels.

### Verificação (16/12/2026)

- `dotnet build EarMerge.sln -c Release`: 0 avisos e 0 erros. `dotnet test EarMerge.sln -c Release`: **1048 aprovados, 0 com falha** (linha de base de 942).
- Testes novos: migração do `settings.json`, `StartupPolicy` (24 combinações), `HomeViewModel`, `ShellViewModel` com a Home, `HomePageTests` (conteúdo, primeira tela sem rolagem em 720 por 440, nomes acessíveis, regiões vivas, ordem de tabulação, links só pelo lançador, caixa grava) e `NeutralWordsTests`. Três testes da `SettingsPageTests` foram ajustados (agora há duas chaves em Geral).
- Smoke do app real, **sem áudio e sem acionar "Iniciar"**: abri `EarMerge.App.exe`, li a Home por UI Automation (cartões, caixa, botões, "Início"), fui a Configurações (alternador Emissor e Receptor presente e **sem seleção**), voltei com **Voltar** e depois com **Início**, abri uma segunda instância (encerrou sozinha, a primeira ficou viva) e fechei a primeira pela janela. O `settings.json` real (372 bytes) teve o mesmo tamanho, a mesma data de modificação e o mesmo hash SHA-256 antes e depois. Nenhum processo do EarMerge sobrou.
- Imagens renderizadas (escuro e claro, 720, 900 e 1000, sem sessão e com recepção ativa, e o envio ativo em 1000) ficam em `%TEMP%\EarMerge\home`, fora do repositório. Comparadas a olho com as imagens aprovadas: o mesmo conteúdo e a mesma ordem; diferenças só nas listadas acima.

### Revisão e o que mudou por ela

Duas revisões (code-reviewer e silent-failure-hunter, 16/12/2026). **Corrigido:** erro ao abrir link vira aviso na Home (antes sumia); `SettingsService.Update` captura qualquer exceção de gravação (a troca de papel grava `LastRole` depois de parar a sessão e uma exceção derrubaria o app); o timer da Home para em vez de derrubar a janela se `Refresh` falhar; campos antigos `papel` e `retomarUltimoPapel` só são lidos sem o campo novo (aviso falso a cada abertura); a contagem de emissores da Home varre o registro antes (com a Home aberta a tela Receber não roda e o emissor que sumiu nunca expirava); cartões ganham descrição acessível com estado e aviso; nome acessível da logo virou "EarMerge, Início" (rótulo visível dentro do nome); o teste de palavras neutras corta comentário só fora de aspas. Testes: 1042 para 1048.

**Não corrigido, por decisão ou por escopo:** (1) a migração transforma o `papel` antigo (quase sempre o padrão "receptor", porque a `develop` nunca gravava a troca) em `LastRole`, como manda a D2; com a caixa desligada antes de escolher um papel o app abre no Receber em vez da Home. Alternativa: migrar só "emissor". (2) Estados `Error` de envio e recepção e mudo pendente aparecem como "parado" nos cartões da Home. (3) Falha ao gravar `ShowHomeOnStart` e `LastRole` só vai ao log, sem aviso na Home. (4) `TryStop` não registra a exceção. (5) Os pincéis novos da Home não têm versão própria de alto contraste (não verificado).

### Não verificado

Visual a olho no app real e no Windows 10; contraste da seta e do contorno no tema claro; anel de foco no alto contraste; Narrador (só a árvore de acessibilidade); o clique na logo da barra de título (o arrastar da janela por cima dela, H1i); o comportamento dos estados com sessão real (H1j e H1k); `--autostart` e minimizado (não existem); as regras de marca do logo do GitHub; que o `settings.json` antigo do Marcos abre (os testes automáticos cobrem; o caso real é o H1e).

### Para a parte 4

- Criar `--autostart` e "iniciar minimizado" e **decidir o que mostrar quando `RoleToOpen` devolve nulo** (autostart ou minimizado sem último papel), antes de ligá-los em `App.xaml.cs`.
- As cinco chaves futuras de Configurações (e o ícone configurável por dispositivo) seguem fora da tela.
- Site de download: quando houver endereço, preencher `ProjectLinks.Site`.
- Acrescentar a atribuição MIT dos Octicons e resolver a regra de marca do GitHub (ou trocar o ícone) antes da release.

### Achados do Marcos na primeira abertura da Home (16/12/2026)

- **Botão para a Home:** a logo já levava à Home, mas sem aparência de botão, e o Marcos pediu um botão. Entrou um botão com ícone de casa ("Voltar para a tela inicial", dica "Tela inicial") ao lado da engrenagem, visível em Enviar, Receber e Configurações e oculto na Home. A logo continua levando à Home. O foco por setas só abre Configurações quando cai na engrenagem (antes, qualquer botão abria, o que o novo botão quebraria).
- **Tema claro e escuro "cagado":** prints do Marcos mostraram, depois de alternar o tema em Configurações, o botão principal ("Iniciar envio", "Iniciar recepção") e a engrenagem selecionada com o destaque do tema anterior (claro com destaque pálido e texto branco, escuro com destaque escuro). Reproduzido em teste: o WPF UI monta `AccentButtonBackground` e irmãs com o destaque que está nos recursos no momento da troca de tema, e o `ThemeService` aplicava o destaque só depois. Corrigido aplicando o destaque do tema de destino antes da troca (`ThemeServiceTests`). O que o Marcos viu nas outras telas não foi verificado a olho depois da correção; o alto contraste e o tema Automático usam o mesmo caminho e não foram vistos no app real. Testes: 1048 para 1049.

### Parte 3c: testes reais H1a a H1l (Marcos, 20/12/2026)

Máquina: notebook do Marcos, Windows 11 Pro 10.0.26300, app compilado em Release de 16/12/2026 (com a correção do tema e o botão de casa). Driver de áudio não anotado. Fonte: `Testes_H1.docx` (prints e tabelas preenchidas no Obsidian). Eu li as tabelas e vi os prints reduzidos, sem ampliar cada um.

| Teste | Resultado anotado pelo Marcos |
|---|---|
| H1a primeira abertura | Passou (Home, alternador oculto, caixa marcada, igual à imagem aprovada) |
| H1b cartões (mouse, foco, pressionado, soltar fora, Enter e Espaço) | Passou, todas "sim" |
| H1c caixa da Home e Configurações | Passou (muda na hora nos dois sentidos e continua depois de reabrir) |
| H1d opção desligada | Passou (abre em Receber, depois em Enviar, e na Home sem último papel) |
| H1e `settings.json` antigo com `papel` | Passou: sem aviso, sem `.corrompido-*`, formato novo depois de escolher um papel, variação `retomarUltimoPapel: true` abriu em Enviar |
| H1f conteúdo fixo e rolagem | Passou: sem botão do site, nenhum "PC" ou "notebook" |
| H1g links | Passou: VB-Cable, GitHub e issues abriram, nenhuma aba extra |
| H1h Configurações aberta da Home | Passou com uma observação (abaixo) |
| H1i logo e nome | Passou com uma observação (abaixo) |
| H1j recepção ativa | Passou, todas "sim" (diálogo com foco em Cancelar, Esc mantém a recepção) |
| H1k envio ativo | Passou, todas "sim" (som do notebook voltou, sem aviso de mudo pendente) |
| H1l janela mínima, escalas, alto contraste, teclado, Narrador | Passou, todas "sim"; Narrador confirmado depois |
| H1m `--autostart` e minimizado | Não feito, só depois da parte 4 |

Observações do Marcos:
- **H1h, "Voltar":** abrindo Configurações a partir de um papel, o Voltar volta ao papel, não à Home. É o comportamento programado (`_settingsReturn`: volta à tela de onde veio). A linha da tabela esperava a Home porque o roteiro pede abrir a partir da Home, então não é defeito, mas o roteiro não deixava claro. O botão de casa, que veio depois, é o caminho direto para a Home.
- **H1i, arrastar pela logo:** clicando e segurando na logo não dá para arrastar a janela, e o Marcos acredita que isso não atrapalha. Arrastar pelo resto da barra de título funciona. É consequência de a logo ser um botão na barra de título.

Confirmado depois pelo Marcos (20/12/2026, por mensagem, sem prints novos): o Narrador falou todos os nomes como estavam no roteiro ("Escolher Enviar", "Escolher Receber", "Início") e o restante do H1l (alto contraste, escalas, Tab) está certo.

Não verificado: as frases exatas do Narrador (a confirmação é "como no plano", sem transcrição); as quatro paletas de alto contraste, que só passaram por essa confirmação geral (os pincéis novos da Home não têm versão própria de alto contraste, risco já registrado); Windows 10; escalas acima de 150% (o print de 175% existe, sem anotação); o "som volta" do H1k é só o que o Marcos ouviu.

### Parte 3b: testes reais G1a a G1n (Marcos, 20/12/2026)

Máquina: notebook do Marcos, Windows 11 Pro 10.0.26300, app em Release de 20/12/2026. Driver de áudio não anotado. Fonte: `Testes_G1.docx` (prints e tabelas do Obsidian). Não existe G1k no roteiro. Eu li as tabelas e vi os prints reduzidos.

| Teste | Resultado anotado pelo Marcos |
|---|---|
| G1a tela aberta nos dois papéis | Passou |
| G1b chave dos contadores | Passou (liga e desliga na hora, persiste nos dois estados) |
| G1c porta inválida | Passou com uma observação (abaixo) |
| G1d porta válida e persistência | Passou (46000 e 46001 persistem, voltou a 45555) |
| G1e porta em uso e foco no campo | **Falhou em 1 de 4:** "Trocar a porta" não fez nada. As outras 3 passaram (mensagem com o número certo, some ao trocar a porta, recepção inicia na nova) |
| G1f tema | **Falhou em 1 de 4:** as setas do teclado não trocaram a opção. Troca na hora, Automático e persistência passaram |
| G1g saída e microfone | Passou |
| G1h atraso | Passou nas setas, 25 e nota; **divergiu do roteiro em 19, 41, abc e vazio** (abaixo) |
| G1i copiar diagnóstico | Passou, sem dado pessoal |
| G1j pasta de logs | Passou, sem dado pessoal |
| G1l trocar de papel com a recepção ativa | Passou |
| G1m trocar de papel com o envio ativo | Passou |
| G1n janela estreita, teclado, Narrador, alto contraste | Passou, todas "sim" (as paletas testadas não foram anotadas) |

Achados:
- **G1f, setas no tema (corrigido, não verificado):** Escuro, Claro e Automático são `RadioButton` e a seta só movia o foco, sem escolher, o mesmo defeito do alternador de papel que já tinha tratamento na janela. A página de Configurações ganhou o mesmo tratamento (`OnThemeFocus`: a opção que recebe o foco por seta vira a escolhida, Tab não conta). Sem teste automático, porque o estado das teclas (`Keyboard.IsKeyDown`) não é simulável nos testes; falta o Marcos repetir o G1f.
- **G1e, "Trocar a porta" (causa não encontrada):** o botão existe e a tela mostra o aviso certo. Os testes automáticos passam, inclusive um novo em que o aviso aparece depois de a página abrir (a primeira dúvida). Não consegui montar a janela real num teste (o ícone `Assets/EarMerge.ico` não resolve no processo de teste), então a ligação da janela não foi reproduzida. Não corrigido. Para o Marcos repetir: dizer se Configurações chegou a aparecer, se o botão mudou de aparência ao clicar e se a engrenagem do mesmo momento funciona.
- **G1h, atraso (comportamento do controle, decisão pendente):** o campo é um `NumberBox` com mínimo 20 e máximo 40, que corrige sozinho ao perder o foco (19 vira 20, 41 vira 40, `abc` volta ao valor anterior) e grava o valor corrigido. O roteiro esperava mensagem de erro e nada gravado; só 33 (e vazio) chega ao modelo e dá o erro. Testei os dois modos de validação do controle em teste: os dois corrigem do mesmo jeito. Para a tela mostrar o erro nesses casos seria preciso tirar mínimo e máximo do controle. Além disso, clicar num título como "Saída de áudio" não tira o foco do campo, então o texto digitado (por exemplo 19) fica na tela sem ser validado nem gravado até o foco sair de verdade; é como o WPF funciona. Recomendação minha: manter a correção automática e mudar o roteiro.
- **G1c, porta:** o Marcos anotou que, com valor inválido, ao reiniciar o app a porta volta ao padrão 45555. Isso confere com o esperado (nada é gravado) se a porta salva antes era 45555; não sei qual era.
- **Versão no diagnóstico:** o texto copiado mostra "Versão do app: 1.0.0", mas o projeto não passou da 0.4.0. Vem do padrão do SDK (nenhuma `Version` definida). Não corrigido; fica para a Etapa 9 (empacotamento).

Não verificado: a correção do G1f; a causa do G1e; as paletas de alto contraste do G1n; o que o Narrador falou no G1n (anotado só como "sim").

#### Correções depois do G1 (20/12/2026, segunda rodada)

Tudo abaixo **não foi verificado no app real**: o Marcos precisa repetir G1e, G1f e G1h.
- **G1f, setas no tema:** a primeira correção (escolher a opção no `GotKeyboardFocus`) não funcionou no teste real do Marcos. Foi trocada por um tratamento no `PreviewKeyDown` (`SegmentKeys`): a seta passa para a opção vizinha, executa o comando dela e dá a volta no grupo, sem depender do estado das teclas. O alternador Emissor e Receptor da janela passou a usar o mesmo código. Dois testes novos levantam o evento de tecla no grupo (setas escolhem e dão a volta, Tab não é tratado).
- **G1e, "Trocar a porta":** não reproduzi o defeito. Com a janela real montada em teste, o botão aparece, tem comando, o ponto central acerta o próprio botão e o `Invoke` abre Configurações; só não consegui simular o clique de mouse (nem na engrenagem). O botão passou a usar `Click`, o mesmo caminho do "Escolher outra saída", em vez do `Binding` por ancestral. É palpite: se o clique continuar sem efeito, a causa é outra. O teste montou a janela real com o `ResourceAssembly` apontado para o App (só no host de teste).
- **G1h, atraso:** o `NumberBox` do atraso perdeu `Minimum` e `Maximum`, porque eles corrigiam o valor antes de o modelo ver (19 virava 20 e 41 virava 40, gravados em silêncio). Agora 19, 33, 41 e vazio chegam ao modelo, mostram "Atraso inválido..." e não gravam. Duas coisas continuam: `abc` o controle troca de volta para o valor anterior sem mensagem (nada é gravado), e as setinhas do campo passam de 40 (45, 50) e dão o erro, em vez de parar em 40.
- **Versão:** `Directory.Build.props` passou a ter `Version` 0.4.0 (última tag), porque o SDK usava 1.0.0 e isso aparecia no diagnóstico. A versão da próxima release é decisão da Etapa 9.

Alto contraste do G1n (prints do Word): as quatro paletas aparecem nos prints. Pelos nomes visíveis na janela do Windows são "Céu noturno", "Deserto" e "Entardecer"; a primeira (destaque ciano) não tem o nome legível no print e não confirmei qual é. O app ficou legível nas quatro (contorno e anel de foco aparecem), conferido a olho nos prints reduzidos.

#### Terceira rodada do G1 (20/12/2026)

Reteste do Marcos depois da segunda rodada, com prints: "Trocar a porta" agora funciona (G1e), as setas do tema funcionam (G1f) e o atraso está certo, com 19 e 41 mostrando o aviso de erro (G1h). Isso confirma a troca do `Binding` por `Click` e o `PreviewKeyDown`, mas a causa real do G1e continua sem explicação (palpite que funcionou).

Defeito novo achado no G1h: depois de um valor inválido, digitar um valor aceito (30) não tirava o aviso de erro da tela; só reiniciar o app tirava. Causa: o `NumberBox` só passa o valor ao modelo quando perde o foco, e clicar num espaço vazio da tela não tira o foco do campo (o print mostra o campo ainda focado com 30 e o aviso). Corrigido com `SettingsViewModel.DelayTextEdited`, ligado ao `TextChanged` do campo: texto que já é um atraso aceito vira o valor na hora e segue o caminho normal (grava depois de 500 ms e limpa o aviso). Texto ainda inválido continua sem aviso até sair do campo. Teste novo; **não verificado no app real**. Limite conhecido: o aviso ainda só aparece ao sair do campo, não a cada tecla.

#### Quarta rodada do G1: setinhas do atraso (20/12/2026)

O Marcos viu que, pelas setinhas do campo do atraso, passar de 40 ou ficar abaixo de 20 não mostrava o aviso de erro (voltar a um valor aceito funcionou). Causa, medida em teste com os botões reais do controle: a ligação do valor do `NumberBox` com o modelo só atualizava ao perder o foco (o padrão do controle), então o clique na setinha mudava o campo para 45 e o modelo continuava com 40. Corrigido com `UpdateSourceTrigger=PropertyChanged` na ligação; o teste novo clica nas setinhas (40 para 45 mostra o erro, voltar a 40 limpa, 20 para 15 mostra o erro, e o valor salvo não muda) e falha sem a correção. **Não verificado no app real.**

#### Quinta rodada do G1: campo do atraso não aceita valor inválido (20/12/2026)

Pedido do Marcos (com print de "-60" digitado): o campo não deve deixar passar de 40, ficar abaixo de 20 nem aceitar valor fora de 5 em 5 (33, por exemplo), nem pelas setas nem digitando. Isso **troca a decisão da rodada 2** (mostrar erro nesses casos): agora o campo impede, e o aviso "Atraso inválido" fica só como rede de segurança no modelo.
- `Minimum` 20 e `Maximum` 40 voltaram ao `NumberBox`: as setinhas e as setas do teclado param em 20 e 40. `MaxLength` 2.
- Cada tecla e cada colagem só passa se o texto resultante ainda puder virar 20, 25, 30, 35 ou 40 (`AppSettings.IsDelayPrefix`, no Core). Letras, "-", "1", "5", "33", "45" e "300" são barrados na hora.
- Texto incompleto ("3", "4" ou vazio) ao sair do campo ou apertar Enter volta ao valor gravado; sem isso o controle trocaria "3" por 20 sozinho.
- Testes: `DelayPrefixTests` (Core, 23 casos), tecla a tecla na página, setinhas que param em 20 e 40 e gravam cada passo, e a volta do texto incompleto. **Não verificado no app real**: repetir digitando 33, 41, 19, "-", letras, colando "45" e saindo do campo com "3".

#### Sexta rodada do G1: atraso só pelas setinhas (20/12/2026)

Pedido do Marcos: o atraso só muda pelas setinhas. **Substitui a quinta rodada** (que barrava tecla a tecla): o `NumberBox` agora é somente leitura (`IsReadOnly`), então não dá para digitar nem colar, e o código de filtro de tecla, colagem e "texto incompleto" saiu, junto com `AppSettings.IsDelayPrefix` e o teste dele. As setinhas do controle continuam funcionando em campo somente leitura (medido em teste) e param em 20 e 40 (`Minimum` e `Maximum`). Um campo somente leitura perde as setas do teclado, então Cima e Baixo passam por `SettingsViewModel.StepDelay` (5 em 5, limitado a 20 e 40). O aviso "Atraso inválido" fica só como rede de segurança no modelo. Testes: 1080 para 1055 (saíram os 23 casos do Core e os testes de digitação; entrou o do teclado). **Não verificado no app real**, nem a aparência do campo somente leitura (cor, anel de foco, o botão X de limpar aparece ou não). Para o Marcos repetir: tentar digitar e colar (não deve mudar nada), clicar nas setinhas até 20 e 40, e usar Cima e Baixo com o campo focado.

#### Lote de pendências da Home (20/12/2026)

Decisões do Marcos: tratar o que antes aparecia como "parado" ou só ia para o log.

- **Cartões da Home com problema:** se a recepção terminou em erro (porta em uso ou negada), o cartão Receber mostra "A recepção não iniciou. Veja a tela Receber." com ícone e cor de erro. No cartão Enviar o mesmo vale para envio em erro ("O envio não iniciou. Veja a tela Enviar.") e para o som que pode ter ficado mudo ("O som deste computador pode continuar mudo. Veja a tela Enviar."). `SenderSession.HasStuckMute` segue a regra do aviso da tela Enviar: pendência só de saída desconectada não conta, porque o app devolve o som quando ela voltar. Sessão rodando vence o erro antigo.
- **Falha ao gravar configurações:** a Home mostra o aviso "Configurações não gravadas" (a caixa "Mostrar esta tela ao abrir" e o último papel valem só até fechar o app), como já fazem as telas Receber, Enviar e Configurações.
- **Exceção ao parar na troca de papel:** `ShellViewModel.TryStop` agora escreve a exceção no log (tipo e mensagem, pelo mesmo filtro de privacidade do log).
- **Migração do `papel` antigo:** só `"emissor"` vira o último papel. `"receptor"` era o padrão do arquivo antigo e quase nunca uma escolha, então só vale se `retomarUltimoPapel` estava ligado.
- Testes: 1055 para 1062. **Não verificado no app real**: o visual dos dois cartões com erro (ícone, cor, quebra de linha), o aviso na Home e o texto lido pelo Narrador.

## Parte 4a: ícone na bandeja, menu, notificações, fechar para a bandeja e Sair (20/12/2026)

Só testes automáticos e um smoke do app real que não aciona nenhum "Iniciar": o roteiro L1a a L1n (cofre, seção 6L) é do Marcos. Ramo `feature/etapa-6-parte-4a-bandeja`. Versão continua 0.4.0. Testes: 1062 para 1155, build Release com 0 avisos e 0 erros.

### O que entrou
- `Tray/ShellTrayHost.cs`: host próprio do ícone (`Shell_NotifyIconW`, versão 4 do aviso), atrás de `Tray/ITrayHost.cs`. Nenhum pacote novo: o `WPF-UI.Tray` 4.3.0 foi baixado e lido (fora do repositório) e não tem balão nem trata `TaskbarCreated`, então o ícone sumiria quando o Explorer reinicia e não haveria notificação. O host reaparece sozinho depois do Explorer reiniciado, troca o ícone ao vivo quando muda o tema da barra, o DPI ou a tela, e sempre faz `NIM_DELETE` ao sair.
- `Tray/TrayStatus.cs` (estado do ícone, tooltip, menu), `Tray/TrayIconPicker.cs` (arquivo por estado, tema da barra e tamanho 16, 20, 24 ou 32), 24 PNGs em `Assets/Tray/` (copiados de `docs/design/icones/bandeja/`).
- `Tray/TrayController.cs` (lê o app a cada 1 s, atualiza o host, decide as notificações) e `TrayStartStop` (iniciar ou parar pelo mesmo caminho das telas; se falta algo ou a tentativa falha, abre a janela na tela do papel em vez de iniciar escondido). `Tray/TrayApp.cs` liga isso às sessões e aos view models que já existiam, sem estado novo.
- `Tray/TrayNotifications.cs`: `SenderPresenceTracker` (conectou e desconectou por diferença de listas, sem mexer no Core), `TrayNotifier` (no máximo uma a cada 5 s, rajada vira "N emissores conectaram", erro passa na frente e não repete, só com a janela escondida ou minimizada, aviso "continua na bandeja" uma vez por execução).
- `Tray/ExitFlow.cs`: `ExitFlow` (Sair: confirma se há sessão ativa, para as sessões com o mudo devolvido PRIMEIRO, depois remove o ícone e encerra; falha ao parar vai para o log, o mudo é devolvido à força e sai mesmo assim; cancelar não muda nada) e `WindowCloseGuard` (o botão de fechar da janela: com a chave ligada e o ícone de fato na bandeja só esconde; senão cai no `ExitFlow`).
- `ViewModels/MicrophoneActivity.cs`: a regra "microfone transmitindo" do Emissor saiu da `SendViewModel.SyncMicrophone` para uma classe usada pela tela Enviar e pela bandeja.
- Configurações, grupo Geral: chave "Fechar a janela minimiza para a bandeja" (texto do mockup, desligada por padrão, grava na hora, `AppSettings.CloseToTray` já existia). As chaves de iniciar com o Windows, iniciar minimizado e atualização automática continuam fora da tela.
- `MainWindow` perdeu o `SenderSession` e o `_exitConfirmed`: ganhou `CloseGuard` e `IsHiddenOrMinimized`. `App.xaml.cs` monta o dicionário de sessões uma vez e o divide entre `ExitFlow` e `TrayApp`; `SessionEnding` marca a saída como decidida (`MarkExiting`) para o fechar das janelas não perguntar nem esconder.

### Mapa: elemento do mockup para código
| Mockup | Código |
| ------ | ------ |
| Ícone inativo, ativo, microfone transmitindo (claro e escuro, 16 a 32 px) | `TrayIconPicker` e `Assets/Tray/*.png` |
| Tooltip "EarMerge - Receptor: ativo, 2 emissores" | `TrayText.Tooltip` |
| Menu: Abrir EarMerge, Parar envio, Papel atual, Sair | `TrayMenu.Build` e `ShellTrayHost.ShowMenu` |
| Notificações "X conectou", "X desconectou", "O retorno do microfone parou" | `TrayNotifier`, `SenderPresenceTracker`, `TrayController` |
| Diálogo "Sair do EarMerge?" | `ExitFlow.PromptFor` e `ConfirmDialog` |
| Linha "Fechar a janela minimiza para a bandeja" | `SettingsPage.xaml`, `SettingsViewModel.CloseToTray` |

### Tabela de saída (o que acontece em cada caso e o teste que prova)
| Caso | Resultado | Teste |
| ---- | --------- | ----- |
| Sair pelo menu, sem sessão | remove o ícone e encerra, sem diálogo | `ExitFlowTests.Sair_sem_sessao_ativa_sai_direto_sem_perguntar` |
| Sair pelo menu, envio ativo | diálogo; ao confirmar, para o envio (mudo devolvido primeiro), remove o ícone, encerra | `Sair_com_envio_ativo_pergunta_para_o_envio_antes_de_remover_o_icone_e_encerrar` |
| Sair pelo menu, recepção ativa | diálogo; ao confirmar, para a recepção, remove o ícone, encerra | `Sair_com_recepcao_ativa_pergunta_e_para_a_recepcao` |
| Sair e cancelar | nada muda | `Cancelar_mantem_tudo_nada_para_nada_sai` |
| Falha ao parar | log, mudo devolvido à força, sai | `Falha_ao_parar_registra_no_log_devolve_o_mudo_mesmo_assim_e_sai` e `Parar_que_diz_nao_ter_devolvido_o_mudo_tambem_chama_a_devolucao_a_forca_e_sai` |
| Fechar a janela, chave ligada, com sessão | só esconde; sessão, mudo e ícone ficam; aviso uma vez | `WindowCloseGuardTests.Chave_ligada_esconde_a_janela_sem_parar_a_sessao_sem_tirar_o_icone_e_sem_encerrar` |
| Fechar a janela, chave desligada, sem sessão | remove o ícone e encerra | `Chave_desligada_sem_sessao_fecha_direto_e_tira_o_icone` |
| Fechar a janela, chave desligada, com sessão | diálogo; confirmar para (mudo primeiro), remove o ícone, encerra | `Chave_desligada_com_sessao_pergunta_para_devolve_o_mudo_antes_de_fechar` |
| Fechar a janela, chave desligada, com sessão, cancelar | janela e sessão ficam | `Chave_desligada_com_sessao_e_cancelar_mantem_a_janela_e_a_sessao` |
| Chave ligada mas o ícone não está na bandeja (Explorer fora do ar) | não esconde: fecha de verdade, para não deixar o app sem como voltar | `Chave_ligada_mas_sem_icone_na_bandeja_nao_esconde_fecha_de_verdade` |
| Sair pelo menu com a chave ligada | encerra de verdade e devolve o mudo | `Sair_pelo_menu_com_a_chave_ligada_encerra_de_verdade_e_a_sessao_para_com_o_mudo_devolvido` |
| Fechar já decidido (Sair, fim de sessão do Windows) | não pergunta nem esconde de novo | `Depois_de_decidir_sair_o_fechar_seguinte_nao_e_interceptado` |
| Janela escondida e segunda execução | `BringToFront` mostra, restaura e dá foco | `MainWindowTests.Janela_escondida_na_bandeja_volta_com_BringToFront_visivel_e_ativa` e `Janela_minimizada_conta_como_escondida_e_BringToFront_restaura` |
| Fechar escondendo não destrói a janela | ela reabre sem exceção | `Fechar_com_a_guarda_que_esconde_nao_destroi_a_janela_e_ela_pode_voltar` |

### Verificação (20/12/2026)
- `dotnet build EarMerge.sln -c Release`: 0 avisos, 0 erros. `dotnet test EarMerge.sln -c Release`: 1155 aprovados, 0 falhas (antes 1062).
- Testes de tela: a chave tem nome acessível, expõe o padrão Toggle, entra na ordem de tabulação depois de "Voltar" e grava ao clicar; o diálogo de sair já tinha teste de foco e Esc no botão seguro (`SendPageTests`).
- Smoke do app real (Windows 11 build 10.0.26300, nenhum "Iniciar" acionado, nenhum áudio aberto): o app abriu; a segunda execução saiu sozinha e ficou um só processo; fechei só o processo que abri pela janela (`CloseMainWindow`), ele saiu em menos de 15 s e não sobrou processo. `settings.json` com o mesmo hash SHA-256, data e tamanho (376 bytes) antes e depois. O Windows registrou o ícone em `HKCU\Control Panel\NotifyIconSettings` (executável `EarMerge.App.exe`, UID 1, tooltip inicial "EarMerge: parado"), o que mostra que o `NIM_ADD` foi aceito e o tooltip chegou. Esse registro é do próprio Windows e fica depois do app fechar.
- O smoke NÃO viu o ícone pela UI Automation: no Windows 11 o ícone novo vai para o menu de ícones ocultos e a busca só achou o botão da barra de tarefas. Por isso "ícone visível e sem ícone fantasma depois de sair" fica como não verificado.

### Revisão (20/12/2026) e o que mudou por ela
Três revisões (code-reviewer, silent-failure-hunter, ponytail-review). Corrigido: `Show()` dentro do fechar da janela lançava exceção e derrubava o app ao pedir a confirmação (`MainWindow.BringToFront` não chama `Show` durante o fechar); um segundo Sair com a pergunta aberta abria outra; ícone sem imagem ou sem `NIM_SETVERSION` não conta mais como registrado (a janela não se esconde); `NIM_ADD` recusado tenta `NIM_MODIFY`; a imagem nova do estado entrava um tick atrasada; janela escondida sem ícone volta a aparecer depois de 3 s; erros do host, do `Tick` e de iniciar ou parar pela bandeja vão para o log; parar o envio pela bandeja com o mudo não devolvido abre a tela Enviar; `Tick` volta a logar. Ficou sem correção (escolha): `MarkExiting` do fim de sessão nunca é desfeito se o Windows cancelar o logoff; o ícone fica fantasma se o app cair por exceção não tratada; sem recuo (backoff) nas tentativas de registrar o ícone com o Explorer fora do ar.

### Conflitos e divergências com o mockup
- O menu do mockup tem "Trocar para Receptor". Segui o D4 e não pus a troca de papel (decisão do Marcos).
- O diálogo do mockup diz "notebook". O teste `NeutralWordsTests` proíbe "PC" e "notebook" nos textos de tela, então o texto diz "deste dispositivo".
- A notificação do mockup tem o X e o botão "Ver". Um balão do Windows não tem nenhum dos dois: o clique no balão abre a janela, no lugar de "Ver".
- O menu do mockup tem ícones nos itens. Os itens ficaram só com texto (a fidelidade visual é da 4c).

### Escolhas minhas sem fonte (o Marcos confirma)
- Intervalo mínimo de 5 s entre notificações; o tempo que o balão fica na tela é do Windows (o campo de tempo é ignorado desde o Vista).
- Textos sem origem no mockup: tooltip da Home ("EarMerge: parado"), "ativo, sem emissores", "ativo, 1 emissor", "enviando", "erro, abra a janela para ver o motivo"; "O EarMerge continua rodando na bandeja. Clique no ícone para abrir a janela."; "O envio parou por um erro" e "A recepção parou por um erro"; o diálogo de sair do Receptor ("A recepção está ativa..."); o menu sem papel ("Iniciar ou parar" desabilitado e "Papel atual: nenhum").
- O estado "erro" não é um quarto ícone (D3): vai no tooltip e na notificação.
- Retorno do microfone do Emissor parado conta como falha depois de 2 s (a mesma carência da tela Enviar).
- Sem a chave `SystemUsesLightTheme` no registro, a barra é tratada como escura.

### Não verificado
- O ícone na bandeja, o menu, o balão, a troca de tema e de escala ao vivo, o Explorer reiniciado e a ausência de ícone fantasma: nada disso foi visto.
- A chave `SystemUsesLightTheme` (tema da barra) e os códigos de evento da versão 4 do ícone (`NIN_SELECT`, `NIN_KEYSELECT`, `NIN_BALLOONUSERCLICK`) vêm do meu conhecimento, sem confirmação na documentação.
- Fim de sessão do Windows (logoff, desligamento) com sessão ativa, e o foco da janela trazida pelo ícone quando outro programa está em primeiro plano (o Windows pode só piscar a barra de tarefas).
- Narrador e leitor de tela no menu e no balão.
- Com o emissor travado (mudo não devolvido) o diálogo de sair diz "o envio está ativo" mesmo com a sessão já parada.

### Para a 4b e a 4c
- 4b: `--autostart`, iniciar minimizado (o nulo da `StartupPolicy` vira "só a bandeja"), iniciar com o Windows no registro e as duas chaves futuras na tela.
- 4c: firewall, estados de erro, ícone configurável por dispositivo e fidelidade visual (ícones no menu).
