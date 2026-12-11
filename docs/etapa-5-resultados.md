# Etapa 5: resultados do design da interface

Registro da Etapa 5. Esta página cobre a parte 1 (tarefa 5.1, base visual e identidade), a parte 2a (navegação, tela Receber, cartão de emissor e estados do lado Receptor) e a parte 2b (Enviar, Configurações, bandeja, diálogos, estados do lado Emissor e fallback do Windows 10 dessas telas). A parte 3 (tarefas 5.4 e 5.5: limpeza, tamanho da janela, movimento, acessibilidade e protótipo clicável) está no fim desta página; a aprovação do Marcos está registrada em `docs/etapa-5-aprovacao.md`.

## Parte 1: base visual e identidade

- Data: 10/12/2026.
- Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300.
- Driver de áudio: não se aplica. Nada de áudio foi aberto nem medido nesta parte.
- Código de produção: nenhum. Não houve mudança em `src/`, `tests/` nem `tools/`, nem XAML, nem pacote NuGet.
- Arquivo de design: arquivo Figma "EarMerge - Design", página "Base visual", criado na conta do Marcos. O link não está aqui porque o repositório é público e não foi verificado como o arquivo está compartilhado. O Marcos tem o link.
- Ferramentas: Figma (Plugin API), Context7 para o WPF UI, documentação da Microsoft, script de contraste fora do repositório (duas implementações independentes, que deram os mesmos números).

### Decisões desta parte

1. Cor de destaque única: turquesa. O Marcos escolheu entre três candidatas (turquesa, violeta e orquídea, todas com a mesma tabela de contraste no Figma).
2. As cores de estado (ativo, conectando, ocioso, desconectado, erro e microfone transmitindo) são separadas do destaque. Nenhum estado depende só de cor: cada um tem ícone e texto.
3. Temas claro e escuro. O fundo base é o Mica no Windows 11 e uma cor sólida de reserva no Windows 10 (ver "Reserva do Windows 10").
4. Tipografia do app: Segoe UI Variable. No Figma a fonte não existe, então o mockup usa Inter (reserva só do mockup).
5. Ícones: Fluent System Icons, estilo regular, escolhidos por função.
6. Logo: conceito 6, "Pente EM" (um E girado 90 graus forma um m). O Marcos escolheu entre dez conceitos, em três rodadas.
7. O logotipo (a palavra) é Manrope ExtraBold convertida em contornos, então os SVGs não dependem da fonte instalada.

### Contraste (WCAG 2.x)

Fórmula: luminância relativa de cada cor em sRGB linearizado, `L = 0,2126 R + 0,7152 G + 0,0722 B`, e razão `(L claro + 0,05) / (L escuro + 0,05)`. Cores com transparência foram compostas sobre o fundo antes do cálculo. Mínimos: 4,5:1 para texto normal, 3:1 para texto grande e para ícones.

Fundos usados:

| Tema | Fundo "Mica" | Fundo de reserva sólido | Cartão (sobre o Mica) |
|---|---|---|---|
| Escuro | #202020 (valor assumido) | #202020 | #FFFFFF a 5% de opacidade sobre o fundo |
| Claro | #F3F3F3 (valor assumido) | #FAFAFA | #FFFFFF a 70% de opacidade sobre o fundo |

O Mica real depende do papel de parede e não tem uma cor fixa. Os valores #202020 e #F3F3F3 são o `SolidBackgroundFillColorBase` do WPF UI, usado como estimativa e marcado como "valor assumido". O de reserva escuro (#202020) e o claro (#FAFAFA, `ApplicationBackgroundColor`) vêm dos arquivos de tema do WPF UI.

Destaque (turquesa) e texto sobre o destaque:

| Tema | Cor | Sobre Mica | Sobre reserva | Sobre cartão | Passa | Texto sobre o destaque |
|---|---|---|---|---|---|---|
| Escuro | #2DD4BF | 8,75 | 8,75 | 7,57 | sim | #000000, 11,28 |
| Claro | #0F766E | 4,93 | 5,24 | 5,31 | sim | #FFFFFF, 5,47 |

Cores de estado (valores finais, depois do ajuste descrito abaixo):

| Estado | Escuro | Sobre Mica e reserva | Sobre cartão | Claro | Sobre Mica | Sobre reserva | Sobre cartão | Ícone |
|---|---|---|---|---|---|---|---|---|
| Ativo | #6CCB5F | 8,03 | 6,94 | #0F7B0F | 4,90 | 5,21 | 5,28 | Checkmark Circle |
| Conectando | #4CC2FF | 8,12 | 7,02 | #0070CC | 4,52 | 4,80 | 4,86 | Arrow Sync |
| Ocioso | #A0A0A0 | 6,23 | 5,39 | #6B6B6B | 4,80 | 5,11 | 5,17 | Weather Moon |
| Desconectado | #929292 | 5,24 | 4,53 | #6F6F6F | 4,53 | 4,81 | 4,87 | Plug Disconnected |
| Erro | #FF99A4 | 8,03 | 6,94 | #C42B1C | 5,10 | 5,42 | 5,49 | Error Circle |
| Microfone transmitindo | #FFA94D | 8,56 | 7,40 | #B45309 | 4,53 | 4,81 | 4,87 | Mic |

Todas passam em 4,5:1 como texto e, por consequência, em 3:1 como ícone.

Ajuste feito depois da segunda conferência: o primeiro cálculo deixou três valores abaixo de 4,5:1 como texto (conectando claro #0078D4 com 4,08, desconectado claro #707070 com 4,46 e desconectado escuro #8A8A8A sobre cartão com 4,08). Os três foram escurecidos ou clareados o mínimo necessário (#0070CC, #6F6F6F e #929292). Os valores de #0078D4 e #8A8A8A vieram da paleta do WPF UI (`Attention` e uma escolha própria); os novos são do projeto, não do WPF UI, então, se o app usar os recursos do WPF UI direto, esses dois estados terão de ser sobrescritos na Etapa 6.

Tokens de texto (vindos do WPF UI, não alterados):

| Token | Escuro | Sobre Mica | Sobre cartão | Claro | Sobre Mica | Sobre reserva | Sobre cartão |
|---|---|---|---|---|---|---|---|
| texto/primário | #FFFFFF | 16,29 | 14,09 | #E4000000 | 15,73 | 16,59 | 16,77 |
| texto/secundário | #C5FFFFFF | 10,17 | 9,03 | #9E000000 | 5,99 | 6,11 | 6,13 |
| texto/terciário | #87FFFFFF | 5,51 | 5,09 | #72000000 | **3,27** | **3,30** | **3,30** |

Decisão do Marcos (10/12/2026, segue a proposta): o texto terciário do tema claro (cerca de 3,3:1) só vale para (1) texto grande, que na definição do WCAG é a partir de 24 px em peso normal ou 18,67 px em negrito (o piso de 3:1 vale, e ele dá 3,27 a 3,30), (2) rótulo de item desabilitado, que o WCAG não obriga a ter contraste mínimo, e (3) apoio que não carregue informação essencial. Informação essencial, incluindo os estilos Legenda (12 px) e Corpo (14 px), usa o texto secundário (5,99 a 6,13:1). No tema escuro o terciário passa em 4,5:1 (5,09 a 5,51) e não tem essa restrição. Isso é regra de uso do design, não uma mudança de valor: o token continua o do WPF UI.

Segunda opinião: a skill `design:accessibility-review` foi carregada, mas ela entrega só um modelo genérico de checklist, sem calcular nada. A segunda conferência de contraste foi um segundo script independente (`c2.mjs`, fora do repositório), que reproduziu todos os valores do primeiro (`contrast.py`) e achou os três itens acima e o texto terciário claro. Não houve divergência entre os dois scripts. Revisão com leitor de tela, teclado e zoom é da parte 3 e não foi feita.

Ícones da bandeja e do app sobre a barra de tarefas: as cores da barra de tarefas do Windows não foram obtidas de fonte, então a conferência usou #202020 e #F3F3F3 como estimativa ("valor assumido"). Não verificado em tela real.

### Espaçamento, raios, elevação, tipografia

Todos estão no Figma como variáveis (coleções "Cores", "Espaçamento", "Raios", "Ícones", com escopo definido em cada variável) e estilos. O plano do Figma do Marcos só permite um modo por coleção, então a coleção "Cores" tem uma variável por tema (prefixos `escuro/` e `claro/`) em vez de dois modos.

- Espaçamento, em múltiplos de 4: 4, 8, 12, 16, 20, 24, 32, 40 e 48 px. Escolha do projeto, não vem da Microsoft.
- Raios (documentação "Geometry in Windows"): 4 px para elementos de página (botão, lista, barra de progresso) e 8 px para contêineres de topo (janela, flyout, diálogo). No WPF UI, `ControlCornerRadius` e `OverlayCornerRadius` valem 4 e `PopupCornerRadius` vale 8.
- Elevação (documentação "Elevation in Windows"): janela e diálogo 128, flyout 32, tooltip 16, cartão 8, controle 2, contorno de 1 px. No Figma há três estilos de efeito (cartão 8, sobreposição 32, diálogo 128). A opacidade da sombra (14% e 28%) é escolha minha, sem fonte: valor assumido.
- Tipografia (documentação "Typography in Windows"), tamanho e altura de linha em px: Legenda 12/16 Regular; Corpo 14/20 Regular; Corpo forte 14/20 Semibold; Subtítulo 20/28 Semibold; Título 28/36 Semibold. Existem também Corpo grande 18/24, Título grande 40/52 e Display 68/92, ainda sem estilo no Figma por não terem uso previsto. A Microsoft recomenda Semibold em vez de Bold, frase em maiúscula só na primeira letra, mínimo de 14 Semibold e 12 Regular, e a variante Display da Segoe UI Variable de 20 px para cima.
- Fonte: Segoe UI Variable no app (fonte do sistema do Windows 11). No Figma ela não existe (a lista de 1938 famílias não tem nenhuma Segoe), então os estilos de texto do mockup usam Inter, só como reserva do mockup. A licença de uso da Segoe UI Variable não foi conferida; no WPF a fonte do sistema é referenciada, não redistribuída. Passo manual do Marcos, se quiser conferir.

### Ícones

- Conjunto: Fluent System Icons, licença MIT, Copyright (c) 2020 Microsoft Corporation (texto conferido no repositório `microsoft/fluentui-system-icons`). Só os usados são copiados.
- Estilo regular. Tamanhos padronizados: 16 (padrão do WPF UI, `DefaultIconFontSize`), 20, 24 e 48.
- No Figma há uma amostra com 13 ícones em 4 tamanhos: Mic (microfone), Mic Off (mudo), Play (iniciar), Stop (parar), Copy (copiar), Dismiss (fechar), Info (informação), Open (abrir), Laptop (enviar, notebook), Warning (alerta), Error Circle (erro), Checkmark Circle (ativo) e Arrow Sync (conectando).
- Conferidos no repositório de ícones, ainda não na amostra do Figma: Weather Moon (ocioso, tema), Plug Disconnected (desconectado), Plug Connected, Settings (configurações), Paint Brush (tema), Headphones (fone), Desktop (PC), Shield, Arrow Download (instalar), Folder Open e Sign Out (sair). A função de cada um fica para a parte 2.
- Não existe um ícone "Wifi Off" com esse nome no repositório (404), por isso não foi usado.
- Os arquivos SVG de ícones Fluent não foram copiados para o repositório nesta parte. A amostra existe só no Figma. Copiar os usados fica para a Etapa 6, junto da licença MIT.

### Identidade

Símbolo: três barras verticais (a do meio mais curta) presas por uma barra superior, no desenho do conceito 6. As barras levam o destaque e a barra superior é neutra (branca no escuro, quase preta no claro). A barra mais curta deixa um vão sob ela, usado no ícone de bandeja para o ponto laranja do microfone.

Fonte do logotipo: Manrope ExtraBold, licença SIL OFL 1.1, Copyright 2018 The Manrope Project Authors (github.com/googlefonts/manrope, Mikhail Sharanda). Texto convertido em contornos.

Kit exportado em `docs/design/` (SVG e PNG):

- `logo/`: símbolo, horizontal e vertical, cada um em quatro variantes: colorida (fundo claro), colorida (fundo escuro), monocromática clara (#FFFFFF) e monocromática escura (#1A1A1A). O prompt pedia três variantes. A colorida ganhou duas versões porque o neutro do logotipo some no fundo oposto. PNG do símbolo a 512 px, do horizontal a 1200 px de largura e do vertical a 800 px de largura.
- `icones/app/`: `earmerge-app.svg` (um SVG escalável, em vez de um por tamanho, porque o desenho é o mesmo) e PNG em 16, 24, 32, 48, 64, 128 e 256 px. É um ladrilho escuro #202020 com cantos arredondados e o símbolo colorido.
- `icones/bandeja/`: seis ícones (inativo, ativo, microfone transmitindo, para barra de tarefas escura e clara), em SVG e em PNG de 16, 20, 24 e 32 px. Inativo é cinza, ativo é turquesa e microfone transmitindo é turquesa com um ponto laranja. O estado é diferenciado por cor e pelo ponto, e o texto do estado vai no tooltip do ícone (item 6.6 da Etapa 6). Limite: inativo e ativo diferem só por cor no ícone em si.
- `github/`: imagem da página do repositório, 1280 por 640 px (mínimo do GitHub 640 por 320, menos de 1 MB), fundo #202020 e logo horizontal centralizado.

Área de proteção: 35 unidades em todos os lados do logo horizontal, metade da altura visível do símbolo (70 unidades), mostrada no Figma. Tamanho mínimo proposto: símbolo com 16 px de largura (conferido nos ícones de 16 px ampliados 12 vezes: o pente e a barra curta aparecem), horizontal com 120 px e vertical com 100 px de largura. Os dois últimos não foram verificados em tela real, só no Figma.

Os arquivos foram gerados por um script próprio (Node, sem dependências) fora do repositório, a partir das mesmas formas do Figma. O `.ico` multi-tamanho, a ligação com o `.csproj` e o ícone do instalador são da Etapa 6.

### Componentes do WPF UI (D9)

Conferido na documentação do `lepoco/wpfui` pelo Context7, sem instalar nada. A versão não foi registrada: conferir na Etapa 6, ao instalar.

| Necessidade | Situação |
|---|---|
| Janela com Mica e barra de título | existe (`FluentWindow`, `TitleBar`); o Mica exige `ExtendsContentIntoTitleBar="True"` |
| Cartão por emissor | existe (`Card`, `CardControl`) |
| Chave liga e desliga (microfone de retorno, mudo) | existe (`ToggleSwitch`) |
| Navegação | existe (`NavigationView`, `BreadcrumbBar`) |
| Aviso fixo na janela | existe (`InfoBar`); selo `InfoBadge` |
| Aviso temporário | existe (`Snackbar`, `SnackbarPresenter`) |
| Diálogo | existe (`ContentDialog`, `ContentDialogHost`) |
| Ícone de bandeja | existe, em pacote separado (`Wpf.Ui.Tray`, `NotifyIcon`) |
| Campo numérico (atraso alvo) | existe (`NumberBox`) |
| Indicador de espera | existe (`ProgressRing`, `ProgressBar`) |
| Medidor de nível de áudio | **precisa de estilo próprio**: não há controle de medidor, só `ProgressBar`, que pode receber um template |
| Lista de emissores, estados com ícone e texto | não verificado (provavelmente `ListView` com template próprio) |
| Cor de destaque | existe (`ApplicationAccentColorManager.Apply(cor do sistema, tema)`, com sobrecarga de quatro cores, e `ApplySystemAccent()`); chamar `Apply` na troca de tema é o jeito de ter um destaque por tema |

O WPF UI tem `ApplySystemAccent()` para seguir o destaque do sistema. O turquesa do projeto exige chamar o gerenciador com a cor escolhida, uma por tema (#2DD4BF no escuro e #0F766E no claro). Não verificado em execução.

### Reserva do Windows 10

O Mica só existe no Windows 11 (build 22000 ou superior). No Windows 10, com transparência desligada, em economia de bateria, com a janela inativa ou em hardware fraco, o sistema cai numa cor sólida (documentação "Mica material", `SolidBackgroundFillColorBase`). O app deve fazer o mesmo: fundo sólido #202020 no escuro e #F3F3F3 (base) ou #FAFAFA (`ApplicationBackgroundColor`) no claro, com os mesmos tokens de texto, cartão e destaque. A tabela de contraste acima cobre os dois fundos. Nada disso foi testado numa máquina com Windows 10. O Windows mínimo declarado no README é o build 20348 ou superior (ou Windows 11).

### Não verificado

- Nenhuma tela real: tudo está no Figma ou em arquivos exportados. Nada foi aberto em WPF.
- A cor real do Mica com papel de parede e a cor da barra de tarefas (os valores de contraste usam estimativas marcadas "valor assumido").
- Legibilidade dos ícones de bandeja a 100%, 125%, 150% e 200% de escala, e sobre barra de tarefas real.
- Tamanhos mínimos do logo horizontal e vertical em tela real.
- A opacidade das sombras de elevação (escolha sem fonte).
- A licença de uso da Segoe UI Variable.
- A versão do WPF UI e o comportamento do gerenciador de acento em execução.
- Windows 10.
- Revisão de acessibilidade com leitor de tela, teclado e zoom (parte 3).
- A exportação do arquivo `.fig` e as variáveis do Figma não saem por ferramenta: o que está no repositório são só SVG e PNG.

### Para a parte 2

- Estados do emissor no Core: `Connecting`, `Active`, `Idle` (2 s sem pacote) e `Disconnected` (10 s). Cores, ícones e textos de cada um estão na tabela acima. Ocioso é normal com o PC do emissor em silêncio.
- Campos do `SenderSnapshot` já disponíveis para exibir: `State`, `Received`, `Lost`, `LossPercent`, `Underruns`, `Overflows`, `BufferDelayMs`, `OutputLatencyMs`, `RttMs` (pode ser nulo), `EstimatedLatencyMs` e `Level`.
- Decisões do VB-Cable já fechadas e que a interface deve mostrar: `NoCable` (instalar, abrindo só a página oficial), `RefusedLoop` e `Play`.
- A chave do microfone é por emissor, desligada ao nascer. O botão, o foco da janela e o indicador visual do microfone são da Etapa 6.
- O ícone de microfone do Windows não acendeu com a captura aberta (Etapa 4), então a interface precisa de um indicador próprio.
- Texto terciário claro: regra de uso já decidida (acima), a parte 2 só precisa respeitá-la.

## Parte 2a: navegação, tela Receber, cartão de emissor e estados do lado Receptor

- Data: 11/12/2026.
- Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300.
- Driver de áudio: não se aplica. Nada de áudio foi aberto nem medido nesta parte.
- Código de produção: nenhum. Sem mudança em `src/`, `tests/` nem `tools/`, nem XAML, nem pacote NuGet.
- Arquivo de design: o mesmo arquivo Figma "EarMerge - Design", com duas páginas novas, "Navegação" e "Receber". Reusa as coleções de variáveis (Cores, Espaçamento, Raios, Ícones) e os estilos de texto da parte 1. Link fora do repositório, como na parte 1.
- Telas exportadas em `docs/design/telas/` (PNG, escuro e claro). Os PNG são do Figma, sem tela real.

### Decisões do Marcos nesta parte

1. Navegação: proposta B, alternador de papel no topo (Emissor | Receptor) com a engrenagem de Configurações à direita. A proposta A (menu lateral com `NavigationView`) fica em `docs/design/telas/navegacao-a-menu-lateral-escuro.png`. Motivo da B: largura total para os cartões. Custo da B: o WPF UI não tem controle segmentado documentado (conferido no Context7: só `NavigationView` com `PaneDisplayMode` Left, Top, LeftCompact e LeftMinimal), então o alternador exige estilo próprio sobre `RadioButton` ou `ToggleButton`. Não verificado em execução.
2. Cartão de emissor: versão combinada. A linha compacta é o cabeçalho de um `CardExpander` do WPF UI e os detalhes (medidor maior, latência por parcela, perda com contadores) aparecem ao expandir. As duas versões separadas ficam em `docs/design/telas/cartao-compacto-*.png` e `cartao-expandido-*.png`. A documentação do WPF UI mostra `ToggleSwitch` dentro do `Header` do `CardExpander`; se clicar na chave expande o cartão, não foi verificado.

### O que foi desenhado

- Página "Navegação": as duas propostas, só o esqueleto, em tema escuro, com ganho e custo anotados.
- Página "Receber": cartão compacto e expandido (5 estados, escuro e claro), tela Receber em 6 estados (vazio, carregando, ativo, ocioso, erro e desconectado, escuro e claro), galeria de mensagens de erro, galeria dos 6 estados do microfone (D10), 2 frames do fallback Windows 10 (fundo sólido, escuro e claro) e um quadro de especificação (mapa do Core, foco, tabulação e nomes acessíveis).
- Ícones novos na amostra da parte 1 (página "Base visual"): Weather Moon, Plug Disconnected, Settings, Headphones, Desktop e Shield, a partir dos SVG oficiais do `microsoft/fluentui-system-icons` (MIT), desenho de 20 px também usado em 16 e 24 px. O Chevron Down, também do Fluent, entrou só nas telas. Nenhum SVG foi copiado para o repositório (Etapa 6). Não existe "Wifi Off" nos Fluent; nenhum ícone de rede foi preciso, o aviso de firewall usa Warning.
- As peças são frames de auto layout ligados às variáveis e aos estilos de texto, não componentes nem variantes do Figma. Componentizar fica para a parte 2b ou 3.

### Elemento da tela para campo ou ação do Core

| Elemento | Campo ou ação do Core | Situação |
|---|---|---|
| Porta de escuta | `UdpAudioReceiver.LocalPort` | existe |
| IP do PC (e mais de uma interface) | nenhum | sem função no Core: o app lê as interfaces de rede (Etapa 6) |
| Copiar endereço | nenhum | ação do app (área de transferência) |
| Iniciar e Parar recepção | `UdpAudioReceiver.Start()` e `Dispose()` | não existe `Stop()`: parar é descartar e criar de novo. A Etapa 6 decide |
| Lista de saídas de áudio | `AudioEndpoints.ListActive` (Render) | existe |
| Lista de microfones | `AudioEndpoints.ListActive` (Capture) | existe |
| Microfone aberto ou fechado | `MicrophoneController.IsOpen`, `DeviceName` | existe |
| Medidor do microfone do PC | `Level` (`LevelMeter.Measure`) | de onde o nível do microfone sai para a interface: não verificado |
| Silenciar | `MicrophoneReturn.Muted` | existe |
| Lista de emissores (até 8) | `SenderRegistry.GetSnapshots` | existe |
| Nome do emissor | nenhum | sem função no Core (D7, Etapa 6). Fallback: `SenderKey` (IP e porta) |
| Estado (ícone e texto) | `SenderSnapshot.State` | existe |
| Medidor do emissor | `Level.Rms` e `Level.Peak` | existe, estilo próprio |
| Latência e detalhes | `EstimatedLatencyMs`, `BufferDelayMs`, `OutputLatencyMs`, `RttMs` | existe |
| Perda e detalhes | `LossPercent`, `Lost`, `Received`, `Underruns` | existe |
| RTT | `RttMs` (nulo vira "-") | existe |
| Chave "Microfone para este emissor" | `SenderRegistry.SetMicrophone`, `MicrophoneRoute` | existe |
| "Microfone transmitindo" | derivado: chave ligada, microfone aberto e não mudo | regra a confirmar na Etapa 6 |
| Sem acesso do Windows e dispositivo desconectado | `MicrophoneController.Failures` e evento `Log` (texto) | sem função estruturada no Core: não há motivo da falha. A Etapa 6 precisa mapear |
| Retorno recusado por laço e sem VB-Cable | `VirtualCable.Decide` (`RefusedLoop`, `NoCable`) | existe |
| Aviso de porta em uso | erro de `Bind` do `UdpAudioReceiver` | tipo da exceção não verificado |
| Aviso de firewall | nenhum | sem função no Core: não há detecção. O aviso é uma dica quando nenhum emissor aparece |
| Aviso de saída desconectada | `AudioOutput` (reabertura) e `DefaultOutputWatcher` | existe, evento para a interface não verificado |
| Avisos de silêncio e sem sinal | `SenderState.Idle` e `Disconnected` | existe |

O seletor de microfone, o medidor e o botão Silenciar vêm da nota "Interface e Design" do cofre e foram incluídos na tela Receber.

### Contraste das combinações novas

Mesma fórmula e mesmos fundos da parte 1, por script fora do repositório. Cartão e contornos compostos sobre o fundo antes do cálculo.

| Combinação | Escuro (Mica e reserva) | Claro (Mica) | Claro (reserva) | Mínimo |
|---|---|---|---|---|
| Contorno forte sobre o cartão (chave desligada, botões, caixas) | 5,38 | 3,34 | 3,35 | 3:1 |
| Contorno forte sobre o fundo | 5,84 | 3,30 | 3,33 | 3:1 |
| Preenchimento do medidor (destaque) sobre a trilha | 6,11 | 4,65 | 4,73 | 3:1 |
| Marca de pico (texto primário) sobre a trilha | 11,38 | 14,52 | 14,75 | 3:1 |
| Marca de pico sobre o preenchimento do medidor | 1,86 | 3,13 | 3,12 | 3:1 |
| Texto sobre o laranja do indicador "Microfone transmitindo" | 11,03 | 5,02 | 5,02 | 4,5:1 |
| Laranja (borda e ícone) sobre o cartão | 7,42 | 4,87 | 4,96 | 4,5:1 |

Resultado: tudo passa, menos a marca de pico sobre o preenchimento no escuro (1,86). Isso só ocorre com o pico quase igual ao RMS, porque o pico nunca fica abaixo do RMS e a marca fica na trilha, onde o contraste é 11,38. Não foi alterado. Se o Marcos preferir, a marca ganha um contorno escuro na parte 2b ou 3.

Cores de estado e tokens de texto não mudaram: tabela da parte 1. Regra do terciário claro (D3) respeitada: o token só aparece no rótulo e no ícone do microfone desabilitado (emissor desconectado), na chave desabilitada e nos botões desabilitados do estado "carregando". Informação essencial usa texto secundário ou primário.

### Foco, tabulação e nomes acessíveis (anotados, validação na parte 3)

Estão no quadro de especificação do Figma (`docs/design/telas/especificacao-core-foco-tabulacao.png`): anel de foco de 2 px, ordem de tabulação (alternador, Configurações, Iniciar ou Parar, botões do aviso, Copiar, saída, microfone, Silenciar e, por emissor, cabeçalho e chave) e `AutomationProperties.Name` dos controles. Nada foi testado com teclado, leitor de tela nem zoom.

### Textos das mensagens

Curtos, sem culpar o usuário, com ação sugerida: porta em uso (Abrir Configurações, Tentar de novo), nenhum emissor apareceu com dica de firewall (Como liberar a porta), VB-Cable não instalado (Abrir página da VB-Audio), fone desconectado (Escolher outra saída), sem acesso ao microfone (Abrir configurações de privacidade) e retorno recusado por laço (Abrir configurações de som). Seguem os testes da Etapa 4: sem acesso só volta desligando e ligando a chave, desconectado volta sozinho. Os textos do Core (`VirtualCable.MissingMessage` e `LoopMessage`) são mais longos que os do mockup; a Etapa 6 escolhe qual usar.

### Crítica de design

Aplicado: o endereço ganhou o nome da rede no rótulo ("na rede Wi-Fi") no lugar de um rótulo solto ao lado do botão Copiar. Os nomes "Wi-Fi" e "Ethernet" são exemplo: o Core não os fornece.

Para o Marcos decidir: (a) a ordem dos blocos da tela (endereço, saída e microfone, emissores) segue o cofre; (b) o botão Parar recepção fica no título da tela, sem confirmação, e o diálogo de sair com streaming ativo é da parte 2b; (c) IPs, nomes e valores das telas são exemplos inventados para o mockup.

### Fallback do Windows 10

Dois frames da tela "ativo" com o fundo sólido da reserva (#202020 no escuro, #FAFAFA no claro). O resto é da parte 2b. Não testado no Windows 10.

### Não verificado

- Nenhuma tela real: tudo está no Figma ou em PNG. Nada foi aberto em WPF.
- Mica real, WPF UI em execução, `CardExpander` com a chave dentro do cabeçalho e o alternador de papel.
- Foco, teclado, leitor de tela e zoom (parte 3).
- O tema claro das telas foi gerado trocando as variáveis do escuro. Conferi à vista só ativo, erro, microfone e o cartão compacto.
- A fonte do mockup é Inter, não Segoe UI Variable: larguras de texto no app podem diferir.

### Para a parte 2b

- Herdar a navegação B, o cartão combinado e os 6 estados do microfone.
- Telas Enviar e Configurações, menu da bandeja, diálogos (sair com streaming ativo, firewall, VB-Cable, atualização) e o resto do fallback do Windows 10. O estado do VB-Cable e o botão "Ativar microfone" do lado Emissor ainda não foram desenhados.
- Resolver o que ficou "sem função no Core": lista de IPs, parar a recepção, nome do emissor, motivo da falha do microfone e detecção de firewall.

## Parte 2b: Enviar, Configurações, bandeja, diálogos e estados do lado Emissor

- Data: 11/12/2026.
- Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300.
- Driver de áudio: não se aplica. Nada de áudio foi aberto nem medido nesta parte.
- Código de produção: nenhum. Sem mudança em `src/`, `tests/` nem `tools/`, nem XAML, nem pacote NuGet. O README não foi editado.
- Arquivo de design: o mesmo arquivo Figma "EarMerge - Design". O plano Starter limita o arquivo a 3 páginas, então não foi criada página nova: as telas estão em quatro Seções da página "Navegação" ("Enviar", "Configurações" e "Bandeja e diálogos"; a seção "Enviar" também leva as galerias do lado Emissor). Reusa as coleções de variáveis e os estilos de texto da parte 1. Link fora do repositório, como nas partes anteriores.
- Telas exportadas em `docs/design/telas/` (PNG, escuro e claro). Os PNG são do Figma, sem tela real.
- Valores de exemplo (IPs, nomes, versão 0.4.0, contagens de pacotes, níveis em dBFS) são inventados só para o mockup.

### O que foi desenhado

- Página "Base visual": 5 ícones Fluent novos na amostra (Plug Connected, Arrow Download, Folder Open, Paint Brush e Sign Out), a partir dos SVG oficiais do `microsoft/fluentui-system-icons` (MIT), em 16, 20 e 24 px. Nenhum SVG foi copiado para o repositório (Etapa 6). Os ícones Copy e Settings já existiam.
- Seção "Enviar": tela Enviar em 6 estados (vazio, carregando, ativo, ocioso, erro e desconectado), escuro e claro (12 frames); galeria dos estados do microfone do lado Emissor (6 estados) e galeria de mensagens de erro do lado Emissor, escuro e claro; fallback do Windows 10 do estado ativo, escuro e claro.
- Seção "Configurações": tela em 3 estados (padrão, porta inválida e porta em uso), escuro e claro, mais o fallback do Windows 10 do estado padrão, escuro e claro. Os frames do estado padrão são do papel Receptor (com Dispositivos e Atraso do receptor); a versão do papel Emissor, sem essas duas caixas, está em `configuracoes-papel-emissor-escuro.png` e `configuracoes-papel-emissor-claro.png`. Os estados de porta valem para os dois papéis.
- Seção "Bandeja e diálogos": ícones da bandeja com tooltip (papel e estado), menu da bandeja, 3 notificações discretas, 4 diálogos (sair com streaming ativo, firewall, VB-Cable e atualização, cada um com o que acontece ao fechar), 1 diálogo no fallback do Windows 10 e um quadro de especificação (mapa do Core, foco, tabulação e nomes acessíveis).
- As peças são frames de auto layout ligados às variáveis e aos estilos de texto, como na 2a: não são componentes nem variantes do Figma. Componentizar fica para a parte 3.

### Decisões tomadas sem perguntar (confirmadas pelo Marcos em 11/12/2026)

Nenhuma pergunta foi feita ao Marcos durante a execução. Estas escolhas eram minhas. Em 11/12/2026 o Marcos pediu para seguir as recomendações abaixo: manter as decisões 1, 2, 3, 6, 7, 8 e 9; manter a 4 no desenho e levar a escolha de produto (continuar enviando sem eco) para a Etapa 6; mudar a 5. A 7 segue com a ressalva de conferir o `Slider` no WPF UI antes da Etapa 6 (alternativa: `NumberBox`).

1. "Ativar microfone" liga e desliga o retorno local do notebook (`MicrophoneReturnPlayback.Start()` e `Dispose()`), que toca no "CABLE Input". A chave que faz o PC mandar o microfone é por emissor e fica no PC (`SenderRegistry.SetMicrophone`): o Emissor não tem como pedi-la (não há mensagem de controle para isso).
2. O Emissor só sabe se chegam pacotes de microfone. Mudo, sem acesso do Windows e dispositivo desconectado do microfone do PC aparecem no Emissor como "Aguardando o PC enviar o microfone". Os estados "Transmitindo", "Retorno recusado por laço", "Sem VB-Cable" e "Saída do CABLE Input não abriu" existem no Emissor; os outros três da 2a não.
3. "Iniciar envio" fica desabilitado sem IP. O botão ocupa a mesma posição do "Parar recepção" da Receber (alinhado à direita do título).
4. Com "Sem resposta do PC" o envio de áudio continua (o `ControlPinger` só mede; nada no Core para o envio por falta de eco). O texto diz isso.
5. Configurações mostra "Dispositivos (Receptor)" e "Atraso do receptor" com o rótulo do papel, mas as duas caixas aparecem mesmo com o papel Emissor ativo. Decisão: mostrar só o que vale para o papel ativo. Feito em 11/12/2026: com o papel Emissor as duas caixas somem (Geral, Rede, Tema e Diagnóstico ficam nos dois papéis).
6. O alternador de papel em Configurações não marca nenhum papel e a engrenagem fica em destaque.
7. O atraso do receptor usa um controle deslizante de 20 a 40 ms (padrão 30). O `Slider` não estava na lista de controles conferida (D6) e não foi conferido no Context7: não verificado se o WPF UI o estiliza no padrão do design.
8. "Fechar a janela minimiza para a bandeja" entrou em Configurações porque a Etapa 6.6 pede "opção em configurações"; não estava na lista do prompt desta parte.
9. Nos diálogos o foco inicial vai para o botão que não desfaz nada (Continuar enviando, Agora não e Depois), e Esc equivale ao botão secundário.

### Elemento da tela para campo ou ação do Core

| Elemento | Campo ou ação do Core | Situação |
|---|---|---|
| Campo IP do PC e último IP lembrado | `UdpAudioSender(IPAddress, porta)`; validação e lembrança | validação e lembrança são do app (Etapa 6) |
| Porta UDP (Enviar e Configurações) | `PacketHeader.DefaultPort` (45555) e argumento de porta | existe; gravar o valor é do app |
| Indicador de conexão (conectado, tentando, sem resposta) | derivado de `RttTracker` (`EchoesReceived`, `PingsSent`, `LastRttMs` nulo depois de 5 pings sem eco) | derivado: não existe um estado único no Core, a regra é da Etapa 6 |
| RTT (nulo vira "-") | `RttTracker.LastRttMs` | existe |
| Medidor do áudio capturado | `LevelMeter.Measure` sobre `SystemAudioCapture.DataAvailable` | existe; ligação com a interface não verificada |
| Silêncio no notebook (ocioso) | `flaggedSilent` de `DataAvailable` e o detector de 500 ms | derivado |
| Captura parada (erro) | `SystemAudioCapture.Stopped(Exception?)` | existe; motivo estruturado não verificado |
| Pacotes enviados e erros de envio | `UdpAudioSender.Sent`, `Errors`, `LastError` | existe |
| Aviso de saída silenciada | `OutputMuteGuard.Engage()` e `Release()` | existe |
| Iniciar e parar envio | `SystemAudioCapture.Start()/Stop()`, `ControlPinger.Start()`, `UdpAudioSender.Dispose()` | existe em partes; juntar é da Etapa 6 |
| Microfone transmitindo e medidor | `UdpAudioSender.MicrophoneReceivedCount` subindo e `MicrophoneReturnPlayback.OutputState` e `Level` | derivado |
| VB-Cable instalado, ausente e laço | `VirtualCable.Scan`, `Decide` (`NoCable`, `RefusedLoop`, `Play`), `OfficialPage` | existe |
| Ativar e desativar microfone | `MicrophoneReturnPlayback.Start()` e `Dispose()` | existe |
| Saída do CABLE Input não abriu | `MicrophoneReturnPlayback.OutputState` (`NoOutput`) | existe |
| Mensagem "IP inválido" e "Porta inválida" | nenhum | validação do app |
| Iniciar com o Windows, minimizado, retomar papel, fechar minimiza, atualização automática, tema | nenhum | persistência e ações do app (Etapas 6 e 8) |
| Porta em uso (Configurações) | erro de `Bind` do `UdpAudioReceiver` | tipo da exceção não verificado |
| Lista de saídas e microfones | `AudioEndpoints.ListActive` (Render e Capture) | existe |
| Atraso do receptor (20 a 40 ms) | alvo do `JitterBuffer`: o Core aceita 5 a 200 ms, padrão 30 | existe; a faixa 20 a 40 é recorte do design |
| Copiar diagnóstico | nenhum | ação do app (monta texto com contadores do Core) |
| Abrir pasta de logs | nenhum | ação do app; arquivo de log em disco: não verificado |
| Menu da bandeja (abrir, iniciar ou parar, papel atual, sair) e tooltip | nenhum | `NotifyIcon` do app (Etapa 6.6); sair chama `OutputMuteGuard.Release()` |
| Notificações de emissor que conecta e desconecta | `SenderState` e `SenderRegistry.GetSnapshots` | existe; evento para a interface não verificado |
| Diálogo de firewall | nenhum | sem função no Core: não há detecção |
| Diálogo do VB-Cable | `VirtualCable.Decide` e `OfficialPage` | existe; só abre a página oficial |
| Diálogo de atualização | nenhum | Etapa 8 |

Sem função no Core (listados em vez de desenhados como funcionais): mudo, sem acesso e desconectado do microfone do PC vistos pelo Emissor; "porta em uso" no Emissor (o `UdpAudioSender` liga em `Any:0`, então a tela Enviar não tem essa mensagem; ela existe só em Configurações, para o Receptor); detecção de firewall; estado único de conexão; nome do emissor (herdado da 2a).

### Contraste das combinações novas

Fórmula e fundos da parte 1. Um script em JavaScript fora do repositório, uma implementação só (na parte 1 foram duas independentes). Cartão e realce compostos sobre o fundo antes do cálculo.

| Combinação | Escuro (Mica e reserva) | Claro (Mica) | Claro (reserva) | Mínimo |
|---|---|---|---|---|
| Texto primário sobre item do menu em destaque | 13,27 | 13,86 | 14,62 | 4,5:1 |
| Texto secundário sobre item do menu em destaque | 8,54 | 5,72 | 5,85 | 4,5:1 |
| Alça do controle deslizante (destaque) sobre o cartão | 7,59 | 5,31 | 5,40 | 3:1 |
| Trilha do controle deslizante e chave desligada (contorno forte) sobre o cartão | 5,38 | 3,34 | 3,35 | 3:1 |
| Texto terciário sobre o cartão (botão desabilitado) | 5,11 | 3,34 | 3,35 | isento (item desabilitado, D3) |
| Texto terciário sobre botão primário desabilitado | 4,48 | 3,26 | 3,27 | isento (item desabilitado, D3) |

Resultado: tudo o que tem mínimo passa. O botão primário desabilitado tem fundo quase igual ao do cartão (1,24 no escuro e 1,14 no claro); isso vale só para estado desabilitado, que o WCAG não obriga a ter contraste. Cores de estado, destaque, texto sobre destaque, contorno forte e tokens de texto não mudaram (tabelas das partes 1 e 2a); o cálculo do texto de validação (cor de erro) sobre o cartão e sobre o Mica está na parte 1. A cor da barra de tarefas atrás dos ícones de bandeja segue "valor assumido".

Regra do terciário claro (D3): o token só aparece em "Iniciar envio" e "Ativar microfone" desabilitados (estados vazio e carregando, texto e ícone). Conferido por varredura no Figma: 12 usos, todos nesses dois botões. Informação essencial usa texto secundário ou primário.

### Foco, tabulação e nomes acessíveis (anotados, validação na parte 3)

Estão no quadro de especificação da seção "Bandeja e diálogos" (mesmo conteúdo no Figma; o PNG do quadro não foi exportado, ver "Não verificado"): anel de foco de 2 px, ordem de tabulação das telas Enviar e Configurações, menu da bandeja e diálogos, e `AutomationProperties.Name` dos controles novos. Nada foi testado com teclado, leitor de tela nem zoom.

### Textos das mensagens

Escritos com a skill `design:ux-copy` como referência de estrutura (o que houve, por que, como resolver): IP inválido, porta inválida, sem resposta do PC (com a dica de firewall no PC), VB-Cable ausente, dispositivo de áudio desconectado, retorno recusado por laço e saída do CABLE Input fechada. Os textos de `VirtualCable.MissingMessage` e `LoopMessage` são mais longos; a Etapa 6 escolhe qual usar.

### Crítica de design (`design:design-critique`)

Aplicado: o texto do aviso de laço, clonado da 2a, dizia "ligue a chave de novo", o que é do lado Receptor; no Emissor passou a "ative o microfone de novo" (2 frames).

Para o Marcos decidir ou para a próxima rodada:

1. Antes havia suspeita de espaço vertical a mais no cartão "Microfone do PC neste notebook" (estado ativo). Medido em 11/12/2026: o cartão do estado ativo tem 8 px a mais (176 contra 168) porque o selo "Microfone transmitindo" tem 28 px de altura e a linha de texto dos outros estados tem 20 px. Padding de cima e de baixo iguais (cerca de 17 px) no PNG. Não é defeito.
2. Resolvido em 11/12/2026: Configurações no papel Emissor não tem mais "Dispositivos (Receptor)" nem "Atraso do receptor" (decisão 5).
3. "Sem resposta do PC" mostra um aviso que diz que o envio continua. Desenho mantido; a escolha de produto (continuar enviando sem eco) fica para a Etapa 6. Sugestão registrada: manter, porque o firewall pode bloquear só a volta.
4. O controle deslizante do atraso mostra só o valor atual em texto; sem rótulo de valor ao arrastar.
5. 22 textos "16 px" herdados da barra de título da 2a (clonada) estão sem variável de cor. Não verifiquei se aparecem na tela; nos PNG que vi não apareceram.

### Consistência entre Enviar e Receber (7f)

Medido no Figma, frame de 1000 px: barra superior, título e conteúdo começam nas mesmas posições (título em y 164 e altura 38; barra superior 1000 por 116). O botão iniciar ou parar fica alinhado à direita do título nas duas telas (borda direita em x 968); a largura muda com o rótulo (135 contra 161 px). O alternador de papel é o mesmo, com Emissor selecionado em Enviar. A altura do conteúdo é menor em Enviar (648 contra 831 px) porque tem menos blocos.

### Fallback do Windows 10

Fundo sólido da reserva (#202020 no escuro e #FAFAFA no claro) nas telas Enviar (ativo) e Configurações (padrão), escuro e claro, e em 1 diálogo (sair com streaming ativo). O diálogo e o menu da bandeja não dependem de Mica no desenho (têm fundo e contorno próprios), então um diálogo basta para o Marcos ver. Não testado no Windows 10. No tema escuro o fundo da reserva é igual ao do Mica assumido (#202020), então os PNG escuros do fallback de Configurações são idênticos aos da tela normal.

### Não verificado

- Nenhuma tela real: tudo está no Figma ou em PNG. Nada foi aberto em WPF.
- Os 2 PNG que faltavam (diálogo do fallback do Windows 10 no tema claro e quadro de especificação) foram exportados em 11/12/2026, no ramo de pendências da 2b.
- Mica real, WPF UI em execução, `Slider`, `NumberBox`, `NotifyIcon` e o diálogo no estilo do WPF UI.
- Foco, teclado, leitor de tela e zoom (parte 3).
- Revisão visual: conferi à vista os PNG de Enviar (ativo escuro; vazio, carregando, ocioso e erro claros), Configurações (porta inválida claro, porta em uso escuro), galeria de estados do microfone (claro), bandeja e diálogos (escuro e claro) e o quadro de especificação. Não conferi à vista Enviar desconectado escuro, Configurações padrão e porta em uso claro nem os frames do Windows 10 (só pelo tamanho do arquivo exportado).
- A fonte do mockup é Inter, não Segoe UI Variable: larguras de texto no app podem diferir.
- Tooltip e menu da bandeja no Windows real e a cor da barra de tarefas.

### Para a parte 3

- Componentizar: botões, campos, cartões, avisos, diálogos e chaves foram repetidos como frames, não como componentes.
- Nada pendente de exportação da 2b.
- Protótipo clicável, movimento dos medidores e das transições (com reduzir movimento), acessibilidade completa e aprovação.
- Resolver o que ficou "sem função no Core": lista de IPs, `Stop()` do receptor, nome do emissor, motivo da falha do microfone, detecção de firewall e estado único de conexão do Emissor.

## Parte 3: limpeza, janela, movimento, acessibilidade e protótipo

- Data: 11/12/2026.
- Máquina: Notebook-Marcos, Windows 11 Pro 10.0.26300.
- Driver de áudio: não se aplica (só design no Figma e Markdown, nenhum dispositivo aberto).
- Tarefas 5.4 (movimento e acessibilidade) e 5.5 (protótipo clicável). Nenhum código de produção. Os cálculos de contraste e de largura de janela foram feitos por script fora do repositório. O estado da aprovação do Marcos está em `docs/etapa-5-aprovacao.md`.

### Limpeza (Etapa 1)

1. Textos "16 px" sem variável de cor: eram 40, não 22 (26 na página "Navegação" e 14 na página "Receber"). Todos passaram a usar a variável `texto/primario` do tema do quadro onde estão. O único "16 px" da página "Base visual" (amostra de ícones) não foi mexido: não aparece em nenhuma tela. Depois da aprovação o Marcos apontou conteúdo escondido nos quadros de 720 por 440, e fiz uma varredura nas 3 páginas do Figma (filhos que passam do limite de um quadro que corta). Achados e correções em 11/12/2026: os rótulos "16 px" eram texto escondido fora do quadro do ícone (57 no total, contando as cópias do protótipo) e foram apagados em vez de ligados à variável; os medidores de nível ficavam 2 a 284 px mais largos que a coluna (cartões, telas ativas e quadros estreitos) e passaram a preencher a largura da coluna, com o preenchimento e a marca de pico reescalados nos quadros estreitos; a mensagem de validação da porta (Mensagens de erro do lado Emissor) passou a quebrar em 2 linhas dentro do campo; os 2 quadros de 720 por 440 passaram a mostrar a tela inteira, com uma moldura tracejada de 720 por 440 que marca o que aparece sem rolar. Nova varredura: nenhum filho fora do limite, e nenhum texto com corte por reticências no Figma. A página "Base visual" não tinha conteúdo escondido.
2. Os 6 PNG que a parte 2b não tinha conferido à vista (Enviar desconectado escuro, Configurações padrão claro, Configurações porta em uso claro e os 3 pares do fallback do Windows 10 que faltavam) foram abertos e não mostraram defeito.
3. Atraso do receptor: o WPF UI não tem o `Slider` estilizado confirmado na documentação oficial consultada (Context7); o `NumberBox` está na lista conferida na parte 1. O Marcos escolheu trocar por `NumberBox` em 11/12/2026. Isso substitui a decisão 7 da parte 2b. Nos 8 quadros de Configurações do papel Receptor o cartão "Atraso do receptor" passou a ter o campo "Atraso alvo" (30 ms), os botões "-" e "+" de 28 por 28 px, e o texto "De 20 a 40 ms, de 5 em 5 ms. Padrão: 30 ms." (o Core aceita 5 a 200 ms; a faixa de 20 a 40 é recorte do design). Os 8 PNG de Configurações foram exportados de novo (1000 por 1298 px). O item 4 da crítica da 2b (rótulo ao arrastar) deixou de existir. Não verificado: o `NumberBox` do WPF UI em execução.

### Tamanho da janela (Etapa 2)

Larguras e alturas efetivas (resolução dividida pela escala; altura útil supõe barra de tarefas de cerca de 48 px, não verificado):

| Resolução | 100% | 125% | 150% | 175% |
|---|---|---|---|---|
| 1920 por 1080 | 1920 por 1080 | 1536 por 864 | 1280 por 720 | 1097 por 617 |
| 1366 por 768 | 1366 por 768 | 1093 por 614 | 911 por 512 | 781 por 439 |
| 2560 por 1440 | 2560 por 1440 | 2048 por 1152 | 1707 por 960 | 1463 por 823 |

Decisão do Marcos (11/12/2026), entre as opções que propus: tamanho padrão 1000 por 720 (se a tela útil for menor, abre em 90% dela) e tamanho mínimo 720 por 440, com modo estreito abaixo de 900 px de largura.

Modo estreito (desenhado e conferido nos quadros da seção "Parte 3 - Tamanho da janela" do Figma, em 720 px de largura):
- "Saída de áudio" e "Microfone deste PC" passam a ficar um embaixo do outro; o texto de estado do microfone quebra em mais de uma linha.
- A linha compacta do cartão do emissor perde as colunas Perda e RTT (as duas continuam no cartão expandido); a coluna Nível encolhe para 60 px; o nome do emissor corta no fim com reticências (tooltip com o nome inteiro); o selo "Microfone transmitindo" vira "Transmitindo".
- O conteúdo rola na vertical. Em 720 por 440 só cabe o topo da tela; o resto rola. Nos quadros do Figma a tela aparece inteira e uma moldura tracejada mostra a janela de 720 por 440.
- Enviar e Configurações cabem em 720 px sem mudar nada (os diálogos têm 480 px).
- Teste em 640 px (descartado): a coluna do nome do emissor ficava com 1 px, o selo era cortado e o texto do microfone também. Por isso o mínimo é 720.

Não verificado: nada disso foi aberto em WPF. A fonte do mockup é Inter, não Segoe UI Variable: as larguras de texto no app podem diferir, e o corte do nome do emissor e o ponto de troca para o modo estreito precisam ser conferidos na Etapa 6.

### Movimento (5.4)

Fontes (Microsoft Learn, conferidas em 11/12/2026): "Timing and easing" e "Motion in Windows". Durações padrão do WinUI 3: `ControlFasterAnimationDuration` 83 ms, `ControlFastAnimationDuration` 167 ms, `ControlNormalAnimationDuration` 250 ms. Curvas: entrada direta `cubic-bezier(0,0,0,1)`, elemento existente (ponto a ponto) `cubic-bezier(0.55,0.55,0,1)`, saída direta `cubic-bezier(0,0,0,1)` em 167 ms sempre com fade, saída suave `cubic-bezier(1,0,1,1)` em 167 ms, mínimo (só opacidade) linear em 83 ms. Esses valores são do WinUI 3; o WPF UI não os expõe como recursos (não verificado), então a Etapa 6 os copia como constantes do projeto.

Detecção de "reduzir movimento": a Microsoft recomenda ler `UISettings.AnimationsEnabled` (Configurações, Acessibilidade, Efeitos visuais, "Efeitos de animação") e ouvir `UISettings.AnimationsEnabledChanged` (Windows 10 build 19041 ou superior). Em WPF existe também `SystemParameters.ClientAreaAnimation`. Qual dos dois a Etapa 6 usa não foi verificado em execução. A mudança em tempo de execução tem de valer sem reiniciar o app.

Regra: nenhum movimento carrega informação sozinho. Todo estado tem ícone e texto estáticos (parte 1). Com "reduzir movimento" ligado, toda transição vira troca instantânea do estado final, exceto a opacidade de 83 ms, que a própria Microsoft chama de mínimo.

| Elemento | Dispara | Duração e curva | Com "reduzir movimento" |
|---|---|---|---|
| Medidor de nível (preenchimento) | novo valor de `Level.Rms`, no máximo cerca de 30 por segundo | subida imediata, descida suavizada em 150 ms, linear. Escolha do projeto, sem fonte: calibrar na Etapa 6 | continua atualizando, porque o nível é o dado e não decoração. Sem suavização: mostra o valor de cada leitura |
| Marca de pico do medidor | novo `Level.Peak` | sobe na hora, segura 1 s e desce em 500 ms, linear. Escolha do projeto, sem fonte | sobe na hora e volta ao valor da leitura seguinte, sem queda animada |
| Troca de estado do cartão (cor e ícone) | `SenderState` muda | 167 ms, ponto a ponto `cubic-bezier(0.55,0.55,0,1)`, cor do ícone e do texto em fade cruzado | troca instantânea. Ícone e texto novos já aparecem |
| Expandir e recolher o cartão | clique no cabeçalho, Enter ou Espaço | 250 ms, entrada `cubic-bezier(0,0,0,1)`; o chevron gira 180 graus em 167 ms. Recolher: 167 ms `cubic-bezier(1,0,1,1)` | altura muda na hora, chevron troca sem girar |
| Entrada do diálogo | abertura do `ContentDialog` | 250 ms, entrada direta, opacidade de 0 a 1 mais deslocamento vertical curto | só opacidade, 83 ms, linear |
| Saída do diálogo | botão, Esc | 167 ms, saída direta com fade | só opacidade, 83 ms, linear |
| Alternador de papel | clique ou seta | o realce passa de um segmento ao outro em 167 ms, ponto a ponto. O conteúdo da tela troca com opacidade de 83 ms | realce e conteúdo trocam na hora |
| Notificação discreta | emissor conecta, desconecta, erro | entra em 250 ms, sai em 167 ms. Tempo na tela a definir na Etapa 6 | aparece e some na hora, com o mesmo tempo na tela |
| Selo "Microfone transmitindo" | chave ligada, microfone aberto e não mudo | aparece em 167 ms (opacidade e escala de 0,95 a 1), sem pulsar | aparece na hora. Nunca pisca nem pulsa, com ou sem a opção |

Regras gerais: nada pisca mais de 3 vezes por segundo; nenhuma animação passa de 333 ms; o selo não pulsa. O que é escolha do projeto sem fonte (suavização e queda do medidor, tempo na tela da notificação, escala do selo) ficou marcado e não foi verificado em execução. Não há animação desenhada no Figma: o movimento é só especificação.

### Acessibilidade (5.4)

Contraste. Calculado por script (fórmula de luminância relativa do WCAG 2.x), 176 combinações: claro e escuro, Mica e reserva do Windows 10, fundo e cartão. Mínimos: 4,5 para texto, 3 para componentes e ícones informativos.

| Grupo | Resultado | Mínimo |
|---|---|---|
| Texto primário | 14,09 a 17,03 | 4,5 |
| Texto secundário | 5,99 ou mais | 4,5 |
| Os 6 estados como texto | 4,52 ou mais (o menor é "Conectando" no claro) | 4,5 |
| Os 6 estados como ícone | 3 ou mais | 3 |
| Contorno forte de controle | 3,26 ou mais | 3 |
| Destaque (teal) sobre fundo e cartão | 4,93 ou mais | 3 |
| Texto sobre o destaque (botão primário, segmento selecionado) | 5,47 ou mais | 4,5 |
| Texto do selo "Microfone transmitindo" | 5,02 ou mais | 4,5 |
| Bolinha da chave sobre o destaque | 5,47 ou mais | 3 |
| Preenchimento do medidor sobre a trilha | 4,66 ou mais | 3 |
| Marca de pico sobre a trilha | 11,31 ou mais | 3 |
| Anel de foco (cor do texto primário) sobre fundo e cartão | 14,09 ou mais | 3 |

Combinações abaixo do mínimo (10 de 176), nenhuma exige mudar o visual:
- Texto terciário no tema claro (3,26 a 3,31 contra 4,5): é o caso previsto na decisão D3, só para texto grande, itens desabilitados e apoio não essencial.
- Marca de pico sobre o preenchimento no tema escuro (1,86): mantida por decisão anterior do Marcos (D3). O nível continua legível pelo tamanho do preenchimento.
- Anel de foco sobre o segmento selecionado do alternador, tema escuro (1,86): não se aplica, porque o anel fica 2 px afastado e cai sobre a superfície, não sobre o destaque.
- Contorno forte sobre a trilha do medidor, tema claro (2,90 a 2,91): não é falha na prática, porque o limite do componente é contra a superfície externa (3,26 ou mais).

Alvo de toque e clique (WCAG 2.2, critério 2.5.8, nível AA, mínimo de 24 por 24 px; a Microsoft recomenda 40 px, não verificado). Medido no Figma:
- Abaixo de 24 px de altura: a chave (40 por 20) e o chevron do cartão (20 por 20). Regra proposta: manter o desenho e dar uma área de clique invisível mínima de 24 px (chave 44 por 24, chevron 24 por 24). O cabeçalho inteiro do cartão também expande, o que cobre o chevron pela exceção "alvo equivalente". Não verificado no WPF UI.
- Passam: botões de passo do `NumberBox` (28 por 28), engrenagem (36 por 36), segmentos do alternador (36 de altura), botões (36 a 38), lista suspensa (38), itens de menu (32 a 36). As linhas de opção de Configurações (622 por 40) incluem a chave.

Foco. Anel de 2 px, afastado 2 px, na cor do texto primário (contraste acima). Nada de foco só por cor de fundo.

Ordem de tabulação (segue a ordem visual, de cima para baixo e da esquerda para a direita; no modo estreito a ordem é a mesma, com Saída antes de Microfone):
- Receber: alternador de papel, Configurações, Iniciar ou Parar recepção, botões dos avisos, Copiar do endereço principal, Copiar da outra rede, Saída, dispositivo do microfone, Silenciar, e por emissor o cabeçalho e depois a chave do microfone. Setas movem entre os segmentos do alternador; Enter ou Espaço expande o cartão e alterna a chave.
- Enviar: alternador, Configurações, Iniciar ou Parar envio, botões dos avisos, IP, Porta, Ativar ou Desativar microfone.
- Configurações: alternador (sem papel marcado), Configurações em destaque, as 5 chaves, Porta, Tema (grupo, setas trocam), Saída, Microfone, Atraso alvo, Copiar diagnóstico, Abrir pasta de logs.
- Diálogos: foco inicial no botão que não desfaz nada (Continuar enviando, Agora não, Depois); Esc equivale ao botão secundário; o foco volta ao controle que abriu o diálogo. O foco fica preso dentro do diálogo enquanto ele estiver aberto.

Nomes e papéis (`AutomationProperties.Name`, papel de automação esperado):

| Controle | Nome | Papel |
|---|---|---|
| Alternador de papel | "Papel: Emissor" e "Papel: Receptor", com "selecionado" no ativo | grupo de botões de opção |
| Engrenagem | "Configurações" | botão |
| Iniciar e parar | "Iniciar recepção", "Parar recepção", "Iniciar envio", "Parar envio" | botão |
| Copiar | "Copiar endereço principal" e "Copiar endereço da outra rede" | botão |
| Cartão do emissor | "{nome}, {estado}, latência {n} milissegundos, perda {n} por cento" | item expansível (estado expandido ou recolhido lido pelo padrão ExpandCollapse) |
| Chave do microfone do emissor | "Microfone de {nome}, ligado" ou "desligado" | botão de alternância |
| Medidores | "Nível do áudio capturado" e "Nível do microfone", valor pelo padrão de faixa, sem região viva | indicador de faixa |
| Campo IP e Porta | "IP do PC receptor" e "Porta UDP"; mensagem de erro em `HelpText` | caixa de texto |
| Atraso alvo | "Atraso do receptor, 30 milissegundos, de 20 a 40" | caixa de rotação (`NumberBox`: mínimo 20, máximo 40, passo 5) |
| Tema | "Tema: Escuro, selecionado" | botão de opção em grupo |
| Chaves de Configurações | "Iniciar com o Windows, desligada" (e as outras 4 no mesmo padrão) | botão de alternância |

Anúncios para o leitor de tela (regiões vivas, `AutomationProperties.LiveSetting` mais `RaiseAutomationEvent(AutomationEvents.LiveRegionChanged)`; a documentação consultada é do .NET Framework 4.7.1 ou superior, o comportamento no .NET 10 não foi verificado):
- Educado (Polite): emissor conectou ou saiu, estado do cartão mudou, "Microfone transmitindo" começou ou parou, endereço copiado, "Sem resposta do PC" (o envio continua).
- Assertivo (Assertive): só falha de uma ação que a pessoa acabou de pedir: porta em uso, IP inválido, retorno recusado por laço, VB-Cable ausente ao ativar o microfone.
- Os medidores nunca anunciam. No máximo um anúncio por segundo por região; avisos que chegam juntos são agrupados.

Alto contraste do Windows. Usar `SystemColors` e os pincéis do sistema, sem cor fixa; não usar `GrayText` para texto secundário (a Microsoft desaconselha); bordas de 2 px nas superfícies transitórias (diálogo, menu, notificação). Detectar com `SystemParameters.HighContrast` (não verificado qual evento avisa a troca em tempo de execução). Ícone mais texto nos 6 estados continuam: a cor nunca é o único sinal. Segmento selecionado, preenchimento do medidor e anel de foco usam `Highlight` e `HighlightText`. Sem Mica nem transparência em alto contraste (fundo sólido do sistema). Não verificado: nenhum tema de alto contraste foi aberto.

Tamanho do texto (Configurações, Acessibilidade, "Tamanho do texto", de 100% a 225%; `UISettings.TextScaleFactor` vai de 1 a 2,25 e tem o evento `TextScaleFactorChanged`): nenhuma altura fixa em texto, containers com crescimento automático e quebra de linha; texto cortado ganha tooltip; ícones não escalam com o texto; a janela rola na vertical e, em 225%, o mínimo de 720 por 440 só mostra o topo. Não verificado: nenhum tamanho de texto foi testado.

Atalhos de teclado. Proposta: nenhum atalho próprio no 1.0, só as teclas padrão do Windows (Tab, Shift mais Tab, Enter, Espaço, setas, Esc). Motivo: o app roda ao lado de aplicativos de chamada e jogos, que usam muitos atalhos globais e de janela, e um atalho próprio que conflite seria um erro novo sem ganho; o fluxo principal tem 1 a 3 cliques. Atalho para Silenciar ou Parar pode voltar depois, se o Marcos sentir falta. Decisão a confirmar na Etapa 6.

### Protótipo clicável (5.5)

Está na seção "Parte 3 - Protótipo clicável" da página "Navegação" do arquivo Figma "EarMerge - Design" (o endereço do arquivo não é versionado). Reaproveitei as variáveis e os estilos do arquivo; nenhuma página nova. Os quadros do fluxo são cópias dos quadros existentes, com 3 quadros auxiliares feitos só para as reações.

- O "Receber - parado" não existia: o "Receber - vazio" já mostrava "Parar recepção". Por escolha do Marcos criei o quadro "Receber - parado" (botão "Iniciar recepção" habilitado, lista com "Recepção parada"; versão clara pronta, fora do fluxo). Esse quadro é o ponto de partida do Receptor.
- Auxiliares: Receber com emissor ativo e microfone desligado (chave do primeiro emissor desligada, medidor do PC fechado), Enviar com o IP digitado ("Iniciar envio" habilitado) e Enviar ativo com o microfone desativado ("Ativar microfone" habilitado).
- Fluxo do Receptor (P1 a P6): Receber parado, Configurações (engrenagem; o segmento Receptor volta), Iniciando (1,5 s sozinho), Escutando sem emissor (2,5 s sozinho), emissor ativo com microfone desligado, clique na chave, "Microfone transmitindo" (clicar de novo volta). "Parar recepção" em P4, P5 e P6 volta a P1. O segmento Emissor de P1 abre P7.
- Fluxo do Emissor (P7 a P11): Enviar vazio, clique no campo IP (vai ao quadro com o IP digitado), Iniciar envio, Iniciando (1,5 s sozinho), ativo com microfone desativado, "Ativar microfone", ativo transmitindo ("Desativar microfone" volta). "Parar envio" volta a P7. O segmento Receptor de P7 abre P1.
- 20 reações criadas pelo MCP (`use_figma`, `setReactionsAsync`), conferidas por leitura: nenhum destino inválido; dissolver de 167 ms; 2 pontos de partida marcados (P1 e P7). Os tempos de 1,5 s e 2,5 s são simulação minha da espera real, não medida.
- Mapa do fluxo exportado: `docs/design/telas/prototipo-mapa-do-fluxo.png`.
- Nada foi transformado em componente ou variante: as reações funcionam nos quadros e nos filhos nomeados, então a componentização do botão iniciar e parar, da chave do microfone, do alternador e do cartão compacto e expandido ficou para a Etapa 6 (D4). Tudo continua como quadros de auto layout ligados às variáveis.
- Não verificado: eu não abri o modo apresentar. A conferência do clique a clique é do Marcos (etapa de aprovação). O campo IP do protótipo não aceita digitação: o clique só mostra o quadro com o IP já preenchido.

### Contagem de cliques e telas

Contagem sobre o protótipo, com o app já aberto na tela do papel (se o app não lembrar o último papel, soma 1 clique no alternador):

| Tarefa | Cliques | Digitação | Telas |
|---|---|---|---|
| PC: começar a ouvir (Iniciar recepção) | 1 | 0 | 1 (Receber) |
| PC: ligar o microfone de um emissor (chave) | 2 no total | 0 | 1 (Receber) |
| Notebook: enviar o áudio (campo IP, Iniciar envio) | 2 | o IP | 1 (Enviar) |
| Notebook: ativar o retorno do microfone | 3 no total | o IP | 1 (Enviar) |
| Conectar o notebook ao PC (as duas máquinas) | 3 | o IP | 2 (uma por máquina) |

Detalhes: o endereço do PC já aparece em "Receber" antes de iniciar a recepção, então o IP pode ser lido antes. Depende do Windows e não está no protótipo: a regra de firewall `EarMerge UDP 45555` no PC. Sem ela, o notebook mostra "Sem resposta do PC" com a dica de firewall.

### Roteiro do teste de usabilidade

Está em `docs/etapa-5-aprovacao.md`. O teste é do Marcos; não declaro que passa.

### Não verificado

- Tudo que depende de WPF, WPF UI, Windows real, leitor de tela, teclado, zoom, alto contraste, tamanho de texto e "reduzir movimento": o desenho e a especificação não foram abertos em nada disso.
- O protótipo no modo apresentar (eu só conferi as reações por leitura e o mapa por imagem).
- Mica real, `NumberBox` e `Snackbar` do WPF UI, `UISettings` no app, regiões vivas no .NET 10.
- O PNG do quadro de especificação da parte 2b ainda mostra "controle deslizante"; o texto do Figma foi corrigido, o PNG não foi exportado de novo.
- Larguras de texto: a fonte do mockup é Inter, não Segoe UI Variable.
- O teste de usabilidade e a aprovação.

### Para a Etapa 6

- Seguir os tokens, o mínimo de 720 por 440 com modo estreito, a tabela de movimento e a de nomes e papéis desta parte.
- Componentizar botão iniciar e parar, chave do microfone, alternador e cartão compacto e expandido.
- Dar área de clique mínima de 24 px à chave e ao chevron.
- Escolher como detectar "reduzir movimento" e alto contraste, e testar regiões vivas.
- A lista de itens "sem função no Core" está consolidada em `docs/etapa-5-aprovacao.md`.
- A nota "Etapa 5" do cofre está desatualizada (5.2 com Enviar, Configurações, bandeja e diálogos ainda sem marca, e 5.4 só com 125% e 150%). O cofre é somente leitura: só o Marcos pede a edição.
