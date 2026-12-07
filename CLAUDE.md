# EarMerge

Aplicativo Windows em C# (.NET, NAudio, UDP) que junta o áudio de vários PCs em um único fone. O notebook é o emissor e o PC é o receptor. Projeto pessoal do Marcos, repositório público: `https://github.com/MixuriM/EarMerge`.

## Fonte de verdade
- Plano, escopo e etapas: cofre Obsidian `C:\Users\Marcos Castelli\Documents\Notas\EarMerge`. É **somente leitura**: só editar quando o Marcos pedir, nota por nota.
- Medições e decisões da Etapa 0: `docs/etapa-0-resultados.md`. Consultar sob demanda, não ler por padrão.
- Conflito entre o cofre e este arquivo: avisar o Marcos, não escolher sozinho. O cofre foi atualizado em 02/12/2026 com as decisões abaixo (Etapas 0, 1, 2, 4 e 8, Escopo, Arquitetura, Stack, Riscos, Plano e Distribuição). A pasta `05 - Testes` do cofre (criada em 03/12/2026) tem `Testes Realizados` (todos os testes feitos), `Testes Opcionais Pendentes` (os que ainda faltam) e `Como Fazer os Testes` (passo a passo de todos os testes: teste novo ganha seção nesse arquivo, sem roteiro avulso). A nota antiga `Etapa 0 - O Que Falta Testar` foi apagada a pedido do Marcos. Em 03/12/2026 o prefixo `EarMerge - ` saiu dos nomes de todas as notas do cofre.

## Stack (travada, não questionar)
- .NET 10 (SDK 10.0.404 em `global.json`, `rollForward: latestFeature`), C# 14, `Nullable` ligado, WPF para a janela.
- NAudio 3.3.0, xUnit. Pacotes e versões centralizados em `Directory.Packages.props`; propriedades comuns em `Directory.Build.props`.
- CI: GitHub Actions em `windows-latest` (job `build`: restaurar, compilar, testar).
- Captura de áudio: `WasapiRecorderBuilder().WithProcessLoopback(pid, ExcludeTargetProcessTree)`, excluindo o próprio processo. `WasapiLoopbackCapture` está obsoleta no NAudio 3.3.0 e, nos alto-falantes Realtek do notebook, zera o sinal com o dispositivo mudo ou com volume 0 (medido na 0.5).
- Silenciar a saída local: mudo do dispositivo (decisão da 0.6), implementado no `SenderTest` (Etapa 2, parte 2): `OutputMuteGuard` no Core (decisão), `CoreAudioMuteDevices` e `DefaultOutputWatcher` no Audio. Arquivo de pendências: `%LOCALAPPDATA%\EarMerge\mudo-pendente.json` (identificador do dispositivo e mudo original). Grava antes de silenciar e só apaga depois de restaurar; só mexe no mudo de dispositivo ativo; nunca volume nem dispositivo padrão. Se o arquivo estiver corrompido, o app avisa e o guarda ao lado como `.corrompido-*`.
- Reprodução: `WasapiPlayerBuilder` do NAudio (dispositivo escolhido, modo compartilhado, event sync, 30 ms). `WasapiOut` está obsoleto no 3.3.0, não usar (D6).
- VB-Cable: só para o microfone de retorno (Etapa 4). Nomes no Windows: `CABLE Input (VB-Audio Virtual Cable)` e `CABLE Output (VB-Audio Virtual Cable)`.

## Estrutura e dependências
```
src/EarMerge.Core      lógica sem dependência de Windows, incluindo o protocolo: cabeçalho, montagem de pacotes e contadores (net10.0)
src/EarMerge.Audio     captura e reprodução (net10.0-windows10.0.19041.0)
src/EarMerge.Network   só soquetes UDP (envio e recepção), sem lógica de protocolo (net10.0)
src/EarMerge.App       janela WPF (net10.0-windows10.0.19041.0)
tests/EarMerge.Tests   xUnit
tools/                 consoles de diagnóstico descartáveis
docs/                  resultados e documentação
scripts/               sync-branches.sh
```
- Core não referencia nada. Audio e Network referenciam só o Core. App referencia os três.
- `tools/` é diagnóstico descartável (NetTest, LoopbackTest, ProcessLoopbackTest, CableTest, CaptureTest, StartupGapTest, SenderTest, ReceiverTest). Não tem lógica de produção e nada de `src/` depende dele.
- O `EarMerge.App` está só com a janela vazia. Jitter buffer e interface vêm depois da Etapa 2. O protocolo está no Core (`PacketHeader`, `PacketBuilder`, `PacketReceiveStats`), os soquetes no Network (`UdpAudioSender`, `UdpAudioReceiver`), e a captura e a reprodução no `EarMerge.Audio` (`SystemAudioCapture`, `OutputDeviceInfo`, `PcmPlayer`). Só os consoles de `tools/` usam esses tipos.

## Regras
- Arquivos sempre com LF (`.gitattributes`: `* text=auto eol=lf`). Se o Visual Studio ou o `dotnet sln` gravar CRLF, converter antes do commit.
- Repo público: nunca commitar segredo, chave, token, credencial nem dado pessoal. Nunca imprimir nem ler token ou senha. O `gh auth login` é do Marcos.
- Documentação, comentários e commits em português do Brasil. Sem travessão (em dash): use vírgula, dois-pontos ou hífen.
- Não inventar conteúdo técnico, comandos, versões nem números de medição.
- **Não presumir resultado de teste real** (rede, mudo, VB-Cable, chamada, driver). Teste real é do Marcos: preparar o roteiro, receber os prints e registrar. O que não foi verificado vai escrito como "não verificado".
- Todo resultado registrado em `docs/` leva data, máquina, versão do Windows e driver de áudio.
- Windows mínimo a declarar no README e na Etapa 8: Windows 10 build 20348 ou superior, ou Windows 11. Só o build 10.0.26300 foi testado. O app deve checar a versão ao abrir e avisar.
- O instalador do VB-Cable não é redistribuído: o app só abre a página oficial da VB-Audio. Ler a página de licenciamento antes da Etapa 4.
- Não escrever fora de `Projetos_Dev\EarMerge`, exceto instalação aprovada ou edição do cofre pedida pelo Marcos.

## Comandos
Na raiz do repo, em PowerShell ou Git Bash:
- Compilar: `dotnet build EarMerge.sln -c Release` (esperado: 0 avisos, 0 erros)
- Testar: `dotnet test EarMerge.sln -c Release`
- Rede UDP (0.4), no receptor `dotnet tools\NetTest\bin\Release\net10.0\NetTest.dll echo 50555` e no emissor `... NetTest.dll ping <ip> 50555 30`; precisa da regra de firewall `EarMerge NetTest UDP 50555` (entrada, UDP, perfil Privado, sub-rede local); remover com `Remove-NetFirewallRule -DisplayName "EarMerge NetTest UDP 50555"` (administrador)
- Loopback do sistema (0.5): `dotnet tools\LoopbackTest\bin\Release\net10.0-windows\LoopbackTest.dll 10`
- Captura por processo (0.6): `dotnet tools\ProcessLoopbackTest\bin\Release\net10.0-windows10.0.19041.0\ProcessLoopbackTest.dll 10`
- VB-Cable (0.7): `dotnet tools\CableTest\bin\Release\net10.0-windows10.0.19041.0\CableTest.dll 5`; passa se houver eventos com sinal
- Captura da Etapa 1: `dotnet tools\CaptureTest\bin\Release\net10.0-windows10.0.19041.0\CaptureTest.dll <segundos> [caminho.wav ou -] [identificador da saída]`; o WAV (até 120 s, gravado ao fim) vai para `%TEMP%\EarMerge`, nunca para o repositório
- Emissor e receptor da Etapa 2 (o emissor silencia o notebook por padrão; `--sem-mudo` roda sem tocar no mudo; `--restaurar` só devolve o mudo pendente e sai, sem IP; uma instância por vez): no PC (receptor) `dotnet tools\ReceiverTest\bin\Release\net10.0-windows10.0.19041.0\ReceiverTest.dll [porta] [id da saída] [--sem-audio] [--segundos N]` (`... ReceiverTest.dll list` lista as saídas); no notebook (emissor) `dotnet tools\SenderTest\bin\Release\net10.0-windows10.0.19041.0\SenderTest.dll <ip do PC> [porta] [--segundos N] [--sem-mudo]` ou, para só restaurar, `dotnet tools\SenderTest\bin\Release\net10.0-windows10.0.19041.0\SenderTest.dll --restaurar`. Porta padrão 50555 (precisa da regra de firewall acima). Nunca rodar o receptor com áudio na mesma máquina do emissor: forma laço
- Realinhar a `develop` depois de um merge na `main`: `scripts/sync-branches.sh` (sem pedir confirmação, autorizado pelo Marcos em 04/12/2026: rodar logo depois de cada merge de `develop` para `main` e conferir com `git ls-remote --heads origin main develop`)

## Workflow
- **Antes de qualquer alteração, conferir o ramo** (`git branch --show-current`). Trabalho sai da `develop`, em ramo curto: `feature/`, `fix/`, `docs/`, `chore/`. `hotfix/` sai da `main`. Nunca commitar direto na `main` nem na `develop`. Não há ramo `release/`.
- Git local é livre dentro do repo: commits pequenos, uma ideia por commit, tipos `feat`, `fix`, `refactor`, `test`, `docs`, `chore`. Nunca `git add -A` nem `git add .`: adicionar arquivo por arquivo.
- **Sem pedir confirmação (autorizado pelo Marcos em 02/12/2026), para ramo de trabalho indo para a `develop`:** `git push -u origin <ramo>`, `gh pr create --base develop`, `gh pr checks --watch` e `gh pr merge <número> --rebase --delete-branch`. Antes do push, build e teste verdes com a saída como evidência. Se o CI falhar, parar e investigar, não juntar.
- **Pedir confirmação ao Marcos, uma por ação, dizendo o que, onde e o comando exato, antes de:** qualquer PR ou merge de `develop` para `main`, criar repositório, instalar qualquer ferramenta, marcar a rede como Privada, criar regra de firewall e qualquer ação que exija administrador. Autorização anterior não vale para a próxima.
- Build e teste verdes antes de cada push, com a saída dos comandos como evidência.
- Todo merge é por Pull Request com **Rebase and merge**: `gh pr merge <número> --rebase --delete-branch`. Nunca `--delete-branch` em PR cujo ramo de origem seja a `develop`. A exclusão automática de ramos do GitHub fica desligada (ela apagou a `develop` uma vez). Se a `develop` sumir: `git push origin origin/main:refs/heads/develop` e depois `scripts/sync-branches.sh`.
- `main` protegida: check `build` obrigatório (`strict`), PR obrigatório, `enforce_admins`, sem force push, sem deleção. A `develop` fica desprotegida de propósito, porque o `sync-branches.sh` precisa de force push.
- **README a cada release (pedido do Marcos em 04/12/2026):** toda vez que a `main` for atualizada (PR de `develop` para `main`, uma por etapa), atualizar o `README.md` antes de abrir o PR: estado do projeto (etapa concluída e o que ainda não funciona), requisitos, comandos, estrutura e ferramentas. Fazer isso num commit `docs:` em ramo curto, que entra na `develop` pelo fluxo normal e chega na `main` junto com a release. Ao pedir a confirmação do PR para a `main`, dizer que o README foi atualizado.
- Em rebase os hashes mudam: hash de commit local não é definitivo.
- Usar o e-mail noreply do GitHub nos commits (`105806291+MixuriM@users.noreply.github.com`), nunca o e-mail pessoal.
- Planejar antes de criar vários arquivos de uma vez. Nada de Etapa 1 em diante sem o Marcos pedir.

## Decisões fechadas (não reabrir)
- .NET 10 em vez de .NET 8 (o .NET 8 saiu de suporte em 10/11/2026).
- Repositório público desde o início. LICENSE adiada até a Etapa 8 (sem licença, todos os direitos reservados).
- Git Flow, merge só com "Rebase and merge".
- 0.6: mudo do dispositivo mais captura por processo. O VB-Cable não vai na saída do notebook, só no microfone.
- Etapa 1, formato fixo (D1): a captura por processo pede sempre 48000 Hz, 2 canais, float 32 bits. Sem downmix 5.1/7.1, mono, 44,1 kHz nem reamostragem (substitui a tarefa 1.2 da nota). Parte 1 (Core) e parte 2 (`SystemAudioCapture`, `tools/CaptureTest`, testes T1 a T7 de 04/12/2026 em `docs/etapa-1-resultados.md`) feitas. Nos testes o Marcos relatou WAV sem defeito nos alto-falantes (48 kHz) e no fone Bluetooth (44,1 kHz), então o formato fixo fica.
- Etapa 1, troca de saída (D3): a captura por processo continua sozinha quando a saída padrão muda (vazio de 306 ms medido, sem evento de parada, sem erro). O app não detecta a troca; se a saída padrão mudar enquanto o app mantém o mudo, o novo dispositivo não estará mudo. (Na parte 2 da Etapa 2 o app passou a observar a troca e silenciar o novo: ver D9.)
- Etapa 1, silêncio (D6): sem nada tocando, a captura por processo entrega eventos com zeros (5999 de 5999 em 60 s) e não parou de entregar eventos. Os 500 ms do detector ficam (decisão do Marcos em 04/12/2026). Toda abertura da captura por processo entrega 3 pacotes zerados (32 ms) mesmo com som tocando (medido com `tools/StartupGapTest`, 5 de 5): é som perdido no início, não silêncio real.
- Etapa 2, protocolo (D1 a D3, D5): cabeçalho de 20 bytes little-endian (marcador `EM`, versão 1, canal 1 sistema, 2 microfone, 3 controle, sequência uint32, timestamp uint32 em quadros por canal, sample rate, canais, formato 1 = PCM 16 bits LE, payload uint16). Sequência avança só em pacote enviado (D2, `PacketBuilder.UndoSequence()` quando o `Send` falha) e dá a volta; timestamp avança 240 por bloco capturado, inclusive silencioso. Pacote inválido é descartado em silêncio e só contado, nunca lança exceção. Porta UDP fixa 50555, formato fixo 48000 Hz, 2 canais, PCM 16 bits.
- Etapa 2, receptor (D6 a D9): `PcmPlayer` com fila só `BufferedWaveProvider` de 100 ms, descarte no estouro, sem pré-enchimento nem correção de deriva (vêm na Etapa 3). Um emissor por vez: origem (IP:porta) nova zera os contadores. D9 (implementado na parte 2): se a saída padrão do notebook mudar com o mudo ativo, o app silencia o novo, devolve o estado original do antigo e continua enviando (nessa ordem, para o som não vazar).
- Etapa 2, parte 2 feita no código (PRs #34, #35 e #36) e testada pelo Marcos em 07/12/2026 (T1 a T8 em `docs/etapa-2-resultados.md`): mudo e restauração em Ctrl+C, fechar a janela, morte forçada com restauração na próxima abertura, notebook já mudo, troca para o fone e fone desligado com a entrada mantida até ele voltar (depois da restauração o Marcos relatou que o som voltou no fone). T8 (chamada no Meet): o Marcos ouviu a contagem inteligível no fone do PC com o notebook mudo. Achados corrigidos: som vazando cerca de 0,5 s na troca de saída e fone Bluetooth desligado aceitando a restauração sem efeito. O marco M1 só é declarado cumprido pelo Marcos.
- Etapa 2, parte 1 feita (PR #26, testes T1 a T6 de 04/12/2026 em `docs/etapa-2-resultados.md`). Mudo pelo app e marco M1 ficaram para a parte 2. Resultados: sem perda pela sequência em cabo e em Wi-Fi 5 GHz, exceto 203 pacotes (0,169%) no T3 por erros de envio no emissor; no Wi-Fi a fila de 100 ms estoura e esvazia (497 esvaziamentos e 31859 estouros em 10 min); em cabo a fila sobe cerca de 8 ms por minuto (deriva) e no T3 repetido chegou a 100 ms, o limite, aos 9,7 min. Relato do Marcos (geral): cabo sem cortes, Wi-Fi cortou bastante, o que combina com os esvaziamentos e estouros do Wi-Fi.
- Motivo da 0.6: no loopback do sistema, mudo e volume 0 zeram o sinal nos alto-falantes Realtek e mantêm no fone Bluetooth. A captura por processo manteve sinal nos dois (medido no notebook com o Spotify e com o Chrome, e no PC com o Spotify). No PC o loopback do sistema não zerou: o comportamento varia por máquina e driver.

## Pendências e riscos conhecidos
- Etapa 2, não verificado: logoff, desligamento e queda de energia com o mudo ativo, saída do `--restaurar` do T4, tempo que o Windows dá ao fechar a janela, outro fone ou outro dispositivo Bluetooth, cortes por caso (o relato é só geral), saída a 44100 Hz, `Headset (L80PRO)` com outro driver, testes de 30 minutos, causa dos 203 erros de envio do primeiro T3 (o T3 repetido em 04/12/2026 não teve erro de envio; o `SenderTest` agora imprime o código do soquete, caso volte), causa das rajadas no Wi-Fi a partir de cerca de 17 s, causa do esvaziamento isolado aos 56 s no T3. Risco conhecido: o receptor aceita troca de origem de qualquer pacote válido (D8), sem pareamento.
- 0.7 testada em 03/12/2026 (`docs/etapa-0-resultados.md`): na chamada real no Meet, o outro lado ouviu o tom do `CABLE Output`, o notebook não o tocou e a saída e o microfone padrão do Windows não mudaram (conferido na janela Som). O uso real pelo app é da Etapa 4.
- Testes opcionais feitos em 03/12/2026: no PC (Realtek 6.0.9700.1 e fone Headset L80PRO) o loopback do sistema manteve sinal com mudo e volume 0, ao contrário do notebook; a captura por processo manteve sinal nos dois. No notebook, a captura por processo também manteve sinal com o Chrome tocando (mudo e normal).
- Não verificado: mudo feito pelo próprio app, ruído de fundo e tom nos WAV (cliques e descontinuidades foram analisados), zeros do início da captura com o fone Bluetooth e em outro driver, música com silêncio digital longo e o detector de 500 ms, ausência total de eventos na captura por processo (não observada), buffer de 4096 B com áudio e de 3840 B sem áudio nos alto-falantes (causa não investigada), Windows abaixo do build 26300, latência do VB-Cable, causa do chiado no fim do tom, volume 0 com o Chrome, chamada com a captura por processo ativa.
- Cofre atualizado em 03/12/2026: a 0.7 e o "Estado" da Etapa 0 já refletem os testes. Testes opcionais ainda não feitos: Chrome sozinho com os três estados, captura por processo com chamada ativa, driver do Headset (L80PRO), chiado no fim do tom, outro aplicativo de chamada (lista em `05 - Testes` do cofre).
