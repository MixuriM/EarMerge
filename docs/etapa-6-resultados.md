# Etapa 6: resultados

Registro da Etapa 6. Esta página cobre a parte 1 (base do app e armazenamento das configurações). As partes 2 (Receber), 3 (Enviar e Configurações) e 4 (iniciar com o Windows, bandeja, erros e fidelidade ao mockup) ainda não foram feitas.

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
| Atualização automática | desligada | Fica para a Etapa 8 |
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

### Achados dos testes de 11/12/2026 (corrigidos na parte 1, antes da parte 2; reteste pendente)

| # | Teste | Achado | Correção (11/12/2026; reteste do Marcos pendente) |
|---|---|---|---|
| F1 | P1 | Em Configurações a engrenagem não fica turquesa, como no mockup | `DataTrigger` em `MainWindow.xaml`: com a página Configurações o botão usa `Appearance="Primary"` (destaque do tema). Não vi a cor; só compilou |
| F2 | P2 | Setas moviam o foco, mas a página só trocava com Espaço ou Enter | `OnRoleFocus` em `MainWindow.xaml.cs`: segmento que recebe o foco por seta vira o escolhido. **Smoke por UI Automation (notebook, 125%):** seta esquerda a partir do Receptor mostrou "Enviar" e a direita voltou a "Receber" |
| F3 | P3 | Em tela cheia ficava "estranho" e parecia menor | Causa provável: páginas coladas à esquerda, com um vazio enorme à direita, e a engrenagem a 1900 px do alternador. Referência: Microsoft recomenda janelas grandes usarem o espaço com reflow (Fluent 2, "Layout") e o breakpoint Large começa em 1008 px (Learn, "Screen sizes and breakpoints"); não achei regra oficial de largura máxima, então a escolha de 1000 (largura do desenho da Etapa 5) é minha. Alternador, engrenagem, avisos e páginas ficam numa coluna de no máximo 1000, centralizada. Vi o print maximizado (notebook, 125%): coluna centralizada; o Marcos ainda confirma se melhorou |
| F4 | P7 | A 150% a janela passava da área útil e o topo sumia | `SystemParameters.WorkArea` não é confiável aqui: o tamanho agora vem da área útil do monitor em pixels (`GetMonitorInfo`) dividida pela escala (`WindowFit`, 4 testes) e a janela é centralizada na área útil. No notebook (125%): janela 1250 por 900 px, dentro da área de 1920 por 1020. 150%: não testei |
| F5 | P7 | Segundo monitor com outra escala: volta a 100% (engasgo em 150%) | Recomendação adotada: `app.manifest` com `PerMonitorV2` (o WPF é só "system DPI aware" por padrão, o que força o Windows a esticar a janela ao trocar de monitor; Learn, "Developing a Per-Monitor DPI-Aware WPF Application"). Não testei com dois monitores |
| F6 | P8 | Alto contraste: barra de título duplicada, que fica ao desligar | Causa provável (lida no código do WPF-UI, não reproduzida): em alto contraste o `FluentWindow` continuava com Mica e monta o quadro de vidro, e o Windows desenha a barra nativa junto com a do app. Agora `ThemeService.Backdrop` é `None` em alto contraste e a janela refaz o fundo e o quadro quando o alto contraste liga ou desliga. **Não testei alto contraste** (mexe no Windows inteiro): o Marcos repete o P8 |

Não verificado depois dos testes: o 125% ("não abre inteira", sem detalhe), o Windows 10 e o claro no Windows 10, as cores de estado (ainda sem tela), leitor de tela, 175% e 200%.
