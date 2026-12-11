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

- Tudo que é visual: Mica, destaque turquesa, cores de estado, tema claro, tamanho da janela e mínimo 720 por 440 (não sei se o mínimo vale para a janela inteira ou só para a área de conteúdo).
- Tema automático e a reação à troca do tema do Windows com o app aberto: o código usa a API documentada, mas nunca vi acontecer.
- Se a segunda execução realmente traz a primeira para a frente (o Windows pode só piscar o botão na barra).
- Enter no alternador (uso `KeyboardNavigation.AcceptsReturn`; Espaço e setas são do `RadioButton`).
- Segoe UI Variable resolvida pelo nome `Segoe UI Variable` em WPF.
- Escalas de tela 125% e 150%, monitor secundário (o app não declara DPI por monitor), alto contraste.
- Windows 10: nada foi testado.
- O `InfoBar` de aviso com várias mensagens e a barra de título com o ícone.

## Roteiro do Marcos (parte 1)

Quem faz: o Marcos. Nada aqui diz que passa. Abrir o app: `src\EarMerge.App\bin\Release\net10.0-windows10.0.19041.0\EarMerge.App.exe` (depois de `dotnet build EarMerge.sln -c Release`). O app só lê o `settings.json` ao abrir, então depois de editar o arquivo é preciso fechar e abrir de novo. O arquivo fica em `%APPDATA%\EarMerge\settings.json`; ele não existe até você criá-lo, porque nesta parte o app ainda não grava.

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
| P1 | Abrir o app sem `settings.json` | Tema escuro, destaque turquesa no segmento "Receptor", fundo Mica (se o papel de parede aparece levemente no fundo), título "Receber" | a preencher | | |
| P2 | Clicar em Emissor, Receptor e na engrenagem. Depois usar só o teclado: Tab até o alternador, setas, Enter e Espaço; Tab até a engrenagem, Enter e Espaço | Emissor mostra "Enviar", Receptor mostra "Receber", a engrenagem mostra "Configurações" e, de novo, volta à página do papel. O anel de foco de 2 px aparece em cada controle | a preencher | | |
| P3 | Arrastar a borda até o menor tamanho possível | Para em 720 por 440 e o alternador e a engrenagem seguem visíveis | a preencher | | |
| P4 | Com o app aberto, abrir uma segunda vez (pelo mesmo `.exe`); repetir com a janela minimizada | A segunda execução não abre outra janela e a primeira vem para a frente, também a minimizada. Dizer se só piscou na barra | a preencher | | |
| P5 | Gravar `"tema": "claro"` e abrir; depois `"tema": "automatico"` e abrir; com o automático aberto, trocar o modo do Windows (Configurações, Personalização, Cores, Escolha seu modo) | Claro: fundo claro e destaque `#0F766E`. Automático: segue o Windows e muda sozinho na troca, sem fechar o app | a preencher | | |
| P6 | Escrever `isto nao e json` no `settings.json` e abrir | Padrões (escuro, Receptor), um aviso amarelo no alto da janela, e ao lado o arquivo `settings.json.corrompido-AAAAMMDDHHMMSS` com o texto antigo. O `settings.json` deixa de existir | a preencher | | |
| P7 | Escala de tela em 125% e depois em 150% (Configurações, Sistema, Tela, Escala) | Nada cortado nem sobreposto. Dizer se o texto fica embaçado | a preencher | | |
| P8 | Ligar um tema de alto contraste do Windows e abrir | Só ver se quebra: texto legível, nada invisível. O destaque turquesa não é aplicado de propósito | a preencher | | |

Depois do teste: voltar o tema do Windows, a escala e o contraste ao que estava, e apagar o `settings.json` e os `.corrompido-*` de teste. Registrar os resultados nesta tabela.
