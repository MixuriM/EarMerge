# Etapa 5: resultados do design da interface

Registro da Etapa 5. Esta página cobre a parte 1 (tarefa 5.1, base visual e identidade) e a parte 2a (navegação, tela Receber, cartão de emissor e estados do lado Receptor). Enviar, Configurações, bandeja e diálogos (parte 2b) e movimento, acessibilidade, protótipo e aprovação (parte 3) ainda não foram feitos.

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
