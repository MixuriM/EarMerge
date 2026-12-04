# Etapa 1: resultados

Medições da captura em console (Etapa 1, parte 2). Ferramenta: `tools/CaptureTest`, que usa `SystemAudioCapture` (`src/EarMerge.Audio`): `WasapiRecorderBuilder().WithProcessLoopback(pid, ExcludeTargetProcessTree)` com o próprio PID, pedindo sempre 48000 Hz, 2 canais, float 32 bits (decisão D1). O console fragmenta em blocos de 5 ms (960 bytes, PCM 16 bits), mede o nível, aplica o detector de silêncio (100 blocos zerados seguidos = ocioso, ou seja, 500 ms, valor provisório) e grava o WAV em memória, depois de parar.

## Ambiente

| Item | Valor |
|---|---|
| Data dos testes | 04/12/2026, de 09:57 a 10:17 |
| Máquina | `NOTEBOOK-MARCOS` (notebook, emissor) |
| Windows | 10.0.26300.0 |
| Código | ramo `feature/etapa-1-captura`, build Release, 0 avisos e 0 erros, 38 testes verdes |
| Áudio dos alto-falantes | Realtek(R) Audio, driver 6.0.9500.1, data 30/03/2023 no Gerenciador de Dispositivos (a Etapa 0 registrou 29/03/2023 para o mesmo driver) |
| Áudio do fone Bluetooth | i2GO Air Buds 400 (Air Buds2.0), driver Microsoft 10.0.26100.1 (31/03/2024); o perfil Hands-Free aparece com driver Microsoft 10.0.26100.9818 (25/10/2026) |
| Outros dispositivos de áudio presentes | AMD High Definition Audio Device 10.0.1.30 (08/07/2025) e VB-Audio Virtual Cable 3.5.2.0 (31/10/2026); nenhum foi usado nestes testes |
| Formato do mix, alto-falantes | 48000 Hz, 2 canais, 32 bits float (IeeeFloat) |
| Formato do mix, fone Bluetooth | 44100 Hz, 2 canais, 32 bits float (IeeeFloat) |
| Formato pedido à captura | 48000 Hz, 2 canais, 32 bits float, nos dois dispositivos |
| Fontes | Spotify (T1, T5, T6, T7), Chrome com YouTube (T2), jogo Brotato 1.1.15.4 (T3), nada tocando (T4) |

Fonte dos números: prints da saída do `CaptureTest` reunidos pelo Marcos (`prints captura etapa 1.docx`, fora do repositório). O que o Marcos ouviu e anotou está marcado como relato. O estado de mudo e volume do Windows não é lido pelo `CaptureTest` e não foi registrado.

## Resultados por caso

Todos com a saída padrão do Windows como veio, sem mudar mudo, volume nem dispositivo, exceto no T6 e no T7 (fone Bluetooth como saída padrão).

| Caso | Hora | Saída | Duração | Eventos | Buffer (mín, médio, máx) | Intervalo entre eventos (médio, máx) | Eventos zerados | Blocos (por segundo) | Áudio contra relógio | CPU do processo | Mudanças de estado |
|---|---|---|---|---|---|---|---|---|---|---|---|
| T1 música | 09:57 | Alto-falantes | 30 s | 2810 | 4096 B (10,67 ms) fixo | não visível no print | não visível no print | não visível no print | não visível no print | não visível no print | não visível no print |
| T1 repetido (resumo completo) | 11:04 | Alto-falantes | 30 s | 2811 | 4096 B (10,67 ms) fixo | 10,67 ms, 12,14 ms | 3 de 2811 | 5996 (199,9) | 29,984 s contra 30,000 s | 0,89% de um núcleo | 0 |
| T2 vídeo | 10:00 | Alto-falantes | 30 s | 2810 | 4096 B (10,67 ms) fixo | 10,67 ms, 11,97 ms | 3 de 2810 | 5994 (199,8) | 29,973 s contra 30,000 s | 0,94% de um núcleo | 0 |
| T3 jogo | 10:04 | Alto-falantes | 30 s | 2810 | 4096 B (10,67 ms) fixo | 10,67 ms, 12,91 ms | 3 de 2810 | 5994 (199,8) | 29,973 s contra 30,000 s | 0,36% de um núcleo | 0 |
| T4 nada tocando | 10:07 | Alto-falantes | 60 s | 5999 | 3840 B (10,00 ms) fixo | 10,00 ms, 11,93 ms | 5999 de 5999 | 11998 (200,0) | 59,990 s contra 60,001 s | 0,81% de um núcleo | 1: ocioso em 0,506 s, sem volta |
| T5 pausa de cerca de 5 s | 10:10 | Alto-falantes | 30 s | 2810 | 4096 B (10,67 ms) fixo | 10,67 ms, 15,12 ms | 547 de 2810 | 5994 (199,8) | 29,973 s contra 30,000 s | 0,99% de um núcleo | 2: ocioso em 11,121 s, ativo em 16,455 s |
| T5 repetido (pausa em cerca de 10,8 s, volta em cerca de 16 s, relato) | 11:07 | Alto-falantes | 30 s | 2810 | 4096 B (10,67 ms) fixo | 10,67 ms, 12,49 ms | 516 de 2810 | 5994 (199,8) | 29,973 s contra 30,000 s | 0,83% de um núcleo | 2: ocioso em 11,336 s, ativo em 16,338 s |
| T6 fone Bluetooth | 10:14 | Fone i2GO | 30 s | 2998 | 3840 B (10,00 ms) fixo | 10,00 ms, 11,35 ms | 3 de 2998 | 5996 (199,9) | 29,980 s contra 29,999 s | 1,15% de um núcleo | 0 |
| T7 fone ligado e desligado | 10:16 | Fone i2GO, depois alto-falantes, depois fone | 40 s | 3880 | 3840 B (10,00 ms), 3911 B (10,18 ms), 4096 B (10,67 ms) | 10,30 ms, 306,29 ms | 36 de 3880 | 7902 (197,5) | 39,513 s contra 40,000 s | 1,29% de um núcleo | 0 |

Em todos os casos, 0 eventos marcados como silêncio pelo Windows (`AUDCLNT_BUFFERFLAGS_SILENT`). O estado impresso a cada segundo foi `ativo` em T1, T2, T3, T6 e T7 do início ao fim. O pico por segundo ficou entre -7,1 e -8,3 dBFS (T1), entre -1,7 e -21,1 dBFS (T2, com queda entre t=13 e t=18 que não foi investigada), em cerca de -0,1 dBFS (T3) e em cerca de -6,7 dBFS (T5, T6 e T7).

Os blocos saem em rajadas de 2 a 3 por evento: 4096 B são 512 quadros (2,13 blocos de 240 quadros) e 3840 B são 480 quadros (2 blocos). O fragmentador carrega o resto entre eventos, então o total de blocos fica perto de 200 por segundo.

### WAV (T1, T2, T3, T5, T6)

- Conferido por script nesta máquina: os 5 arquivos têm 48000 Hz, 16 bits, 2 canais e 29,97 s (T6: 29,98 s), e o pico de cada arquivo bate com o impresso pelo console (T1 -7,07 dBFS, T2 -1,68, T3 -0,11, T5 -6,53, T6 -6,56).
- Relato do Marcos (audição, sem análise objetiva de estalos): os 5 WAV ficaram com qualidade muito boa, sem erro, idênticos à saída de som original. Isso inclui o T6, com o dispositivo de 44,1 kHz pedindo 48 kHz. Não foi informado em que programa os arquivos foram ouvidos nem se o fone foi ouvido ao vivo durante o T6.
- A condição de parada da decisão D2 (defeito audível no fone Bluetooth) não ocorreu. A decisão D1 (formato fixo) não precisa ser revista com base nestes testes.
- Análise objetiva dos WAV (script em Python com numpy, 04/12/2026, sobre T1, T2, T3, T5 e T6; mede amostras, não o que se ouve):
  - Formato e duração confirmados (48000 Hz, 16 bits, 2 canais, 29,97 s; T6 29,98 s).
  - Cliques: 0 candidatos nos 2 canais dos 5 arquivos (critério: derivada segunda 40 vezes acima da média local e acima de 4000). Amostras saturadas: 0. O pico do T3 foi 32350 de 32767.
  - Fronteiras de bloco de 240 quadros: salto médio na fronteira igual ao das outras posições (por exemplo 707,3 contra 702,7 no T1 canal L), sem descontinuidade do fragmentador.
  - Trechos de zeros de 1 ms ou mais: em todos os arquivos, 1600 quadros (33,3 ms) no início, que correspondem aos primeiros eventos zerados da partida (31,3 ms no T6). Só o T5 tem mais: 5835,3 ms a partir de 10,593 s (a pausa) e 16,7 ms em 16,437 s, logo depois da retomada. A causa dos 16,7 ms depois da retomada não foi investigada (pode ser o próprio Spotify).
  - Não detecta: ruído de fundo, chiado, distorção suave, tom ou velocidade errados. A duração bate com o relógio (diferença de 0,02 a 0,03 s), o que indica velocidade correta, mas tom não foi medido.
  - Os 33 ms de zeros no início são o que a captura entregou nos primeiros eventos. A medição da seção "Zeros do início da captura" mostra que havia som tocando nesse intervalo.
- Os WAV ficavam em `%TEMP%\EarMerge`, fora do repositório (`*.wav` está no `.gitignore`), e foram apagados em 04/12/2026 depois da análise.

### T4 e D6: zeros contra ausência de eventos

Com nada tocando, a captura por processo continuou entregando eventos a cada 10 ms, todos com zeros (5999 de 5999). Nenhum período sem evento ocorreu depois do primeiro (o maior foi 17,84 ms, antes do primeiro evento). A ausência total de eventos não foi observada nesta máquina e com este driver. O detector ficou ocioso em 0,506 s, ou seja, 100 blocos de zeros (500 ms) mais o atraso de partida.

### T5: pausa e retomada

O detector ficou ocioso em 11,121 s e voltou a ativo em 16,455 s, no primeiro bloco com som. Pelos dados, o silêncio começou perto de 10,6 s (11,121 s menos os 500 ms do detector, inferência) e durou cerca de 5,8 s (544 eventos zerados além dos 3 da partida, a 10,67 ms cada). Os horários em que o Marcos pausou e retomou não foram informados, então não foi comparado com o relógio dele. A retomada não teve atraso além do bloco: o estado volta a ativo no mesmo bloco em que o som aparece, e o bloco passa. Se o início do som sai inteiro depois da retomada, só vale o que o Marcos ouviu no WAV (relato acima: sem erro).

Repetição em 04/12/2026, 11:07 (sem WAV), com os horários anotados: o Marcos pausou com cerca de 10 s "quase 11" e retomou com cerca de 16 s. O detector ficou ocioso em 11,336 s e voltou a ativo em 16,338 s. Os 500 ms do detector põem o início do silêncio perto de 10,84 s (inferência), o que bate com a pausa relatada. O silêncio durou cerca de 5,5 s (513 eventos zerados além dos 3 da partida, a 10,67 ms cada). O console mostra `ocioso` de t=12 a t=16 e `ativo` a partir de t=17, com pico de -6,6 dBFS no primeiro segundo depois da retomada (os outros ficam perto de -4,8 dBFS). A retomada voltou a ativo no primeiro bloco com som. Os horários do Marcos são aproximados (segundos inteiros lidos na tela), então a diferença entre a retomada dele e os 16,338 s não é medida com precisão menor que cerca de 1 s.

### T7: fone desligado e ligado no meio da captura

Relato do Marcos: desligou o fone com cerca de 15 s e o Windows trocou sozinho a saída para os alto-falantes do notebook, quase na hora. Ligou o fone de novo com cerca de 28 s (informado em 04/12/2026, aproximado) e o Windows voltou sozinho para ele. A música não parou, e o estado ficou `ativo` em todas as linhas.

Dados do console:
- A captura não terminou com erro e o código de saída foi 0 (relato do Marcos: todos os casos saíram com 0). Não houve evento de parada.
- Dois segundos têm queda de eventos: t=16 (66 eventos, 136 blocos) e t=28 (85 eventos, 171 blocos). Os horários do relato (cerca de 15 s e cerca de 28 s) batem com as duas quedas, com a precisão de cerca de 1 s. O maior vazio entre eventos foi 306,29 ms. Só o maior vazio é medido de forma isolada. Pelas linhas por segundo, a primeira troca (desligar) perdeu cerca de 30 eventos, uns 300 ms, e a segunda (ligar) cerca de 15, uns 150 ms (inferência).
- O áudio capturado foi 39,513 s em 40,000 s de relógio, 0,488 s a menos, contra cerca de 0,02 s nos outros casos. A diferença vem das duas trocas.
- Eventos zerados: 36, contra 3 nos casos sem troca. Os 33 a mais, cerca de 0,35 s, devem estar nas trocas (inferência, o momento exato não é medido). Como ficaram abaixo de 500 ms, o detector não ficou ocioso.
- O tamanho do buffer acompanhou o dispositivo: 3840 B (10,00 ms) no fone e 4096 B (10,67 ms) nos alto-falantes, com a captura aberta o tempo todo. Entre t=17 e t=27 o console mostra 94 eventos por segundo, o ritmo dos alto-falantes.
- Conclusão para a Etapa 2 (D3): a captura por processo continua sozinha quando a saída padrão muda. Não há evento de parada para tratar a troca. O app só pode saber da troca observando o dispositivo padrão do Windows, o que não foi implementado.

## Zeros do início da captura

Medição em 04/12/2026, 11:25, `NOTEBOOK-MARCOS`, Windows 10.0.26300.0, alto-falantes Realtek(R) Audio (driver 6.0.9500.1), música tocando sem pausa no Spotify, sem mudo e com volume em 50% (relato do Marcos; o programa não lê o estado). Ferramenta: `tools/StartupGapTest`, 5 repetições de abrir e fechar a captura por processo, com um loopback do sistema (referência) rodando o tempo todo. Os dois gravadores entregam o QPC de cada pacote; o programa compara a janela de zeros da captura por processo com o que a referência viu na mesma janela. Usa a API do NAudio diretamente, não a classe `SystemAudioCapture` (mesma captura por processo, inferência de que o comportamento é igual).

Resultado, igual nas 5 repetições:
- Os 3 primeiros pacotes (512 quadros, 10,67 ms cada) chegam com todas as amostras em zero: janela de 32,00 ms, começando entre 10,25 e 11,43 ms depois do `Start` e terminando entre 42,25 e 43,40 ms.
- O 4º pacote já tem som (picos de -5,1 a -18,8 dBFS) e a captura segue com som.
- Na mesma janela, a referência tinha som em todos os pacotes que a cobrem, com picos de -12,7 a -26,9 dBFS (o pico máximo da referência na execução foi -10,4 dBFS).
- Conclusão: o som existia e a captura por processo entregou zeros. Os cerca de 32 ms iniciais de cada captura são som perdido (ou zerado pelo Windows). A causa não foi investigada. Acontece em toda abertura da captura.

Limites:
- O alinhamento entre as duas capturas depende de os QPC dos dois pacotes terem o mesmo significado (horário do primeiro quadro). Como a referência tinha som em todos os pacotes de 4 a 50 ms depois do `Start`, a conclusão não depende de um alinhamento fino (inferência).
- Um notebook, um driver, a saída nos alto-falantes. Não foi medido com o fone Bluetooth nem em outro driver.
- Só a abertura da captura foi medida. Se o Windows repete isso em outras situações (retomada depois de a saída mudar, por exemplo), não foi verificado. No T7 a captura continuou sem reabrir, com o vazio de cerca de 306 ms descrito acima.

Impacto: um corte único de cerca de 32 ms no começo de cada captura. Com o fluxo contínuo ele não se repete. Para o EarMerge é pequeno (a música já está tocando quando o app liga), mas o app não deve tratar esse trecho como silêncio real: o detector de silêncio precisa de 100 blocos zerados para ficar ocioso e os 6 blocos zerados do início não o acionam.

## Resposta às perguntas do critério de pronto

- Formato do mix e formato pedido registrados: sim, na tabela de ambiente acima.
- Blocos de 5 ms estáveis: tamanho fixo de 960 bytes em todos os casos e perto de 200 blocos por segundo com áudio tocando (199,8 a 200,0 nos casos sem troca). Estalos no WAV: nenhum, pelo relato do Marcos, sem análise objetiva.
- Custo de CPU da captura em silêncio: 0,81% de um núcleo em 60 s (T4). É a CPU do processo inteiro do console (runtime .NET, impressão de uma linha por segundo e a thread de captura), não só da captura. Com áudio, de 0,36% a 1,29%.

## Observações

- O buffer dos alto-falantes foi de 4096 B (10,67 ms) com áudio tocando (T1, T2, T3, T5) e de 3840 B (10,00 ms) com nada tocando (T4). A causa não foi investigada. O fone ficou em 3840 B nos dois estados.
- O maior intervalo entre eventos ficou entre 11,35 e 15,12 ms nos casos sem troca. Na Etapa 0, com o loopback do sistema, o maior intervalo foi de 62 a 64 ms: não apareceu na captura por processo.
- O maior período sem evento nos casos sem troca (17,84 a 31,09 ms) é sempre o tempo entre iniciar a captura e o primeiro evento.
- A diferença de 0,011 s a 0,027 s entre o áudio capturado e o relógio é compatível com esse atraso de partida mais o último buffer parcial (inferência).

## Decisão sobre os 500 ms do detector de silêncio

**Decidido pelo Marcos em 04/12/2026: manter 500 ms (100 blocos).** A constante `SilenceDetector.DefaultSilentBlocksToIdle` fica como está. A decisão vale para o que foi testado; rever se aparecer silêncio digital longo no meio de uma música ou outro aplicativo.

Base (proposta feita antes da decisão):
- T4: com nada tocando o detector fica ocioso em 0,506 s e continua ocioso por 60 s.
- T5: a pausa de cerca de 5,8 s virou ocioso 500 ms depois do começo do silêncio e voltou a ativo no primeiro bloco com som.
- Falso ocioso: não ocorreu em T1 (repetido), T2, T3, T6 e T7, onde o maior trecho de zeros foi de cerca de 30 ms na partida (T1, T2, T3, T6) ou de cerca de 0,35 s somados nas trocas (T7), abaixo de 100 blocos.

O que os testes não cobrem: música com silêncio digital longo no meio (entre faixas, por exemplo) e outros aplicativos. Um valor menor economiza pouca banda (o fluxo é de 192 KB/s, cerca de 1,5 Mbit/s) e aumenta o risco de cortar o começo de sons depois de um silêncio. A constante `SilenceDetector.DefaultSilentBlocksToIdle` não foi alterada.

## Limites e não verificado

- Um notebook, um driver Realtek (6.0.9500.1), um fone (i2GO Air Buds 400). Windows 10.0.26300 apenas.
- Fontes: Spotify, Chrome com YouTube e um jogo (Brotato). Chamada de voz com a captura ativa, outros navegadores e outros jogos: não verificado.
- Os 5 WAV foram avaliados por audição do Marcos e pela análise objetiva de cliques e descontinuidades acima. Ruído de fundo, distorção suave e tom: não verificados.
- T1: o primeiro print do resumo foi cortado; a repetição de 04/12/2026 às 11:04 completou todos os números.
- T5: os horários de pausa e retomada são o relato aproximado do Marcos (cerca de 10,8 s e cerca de 16 s), lidos em segundos inteiros na tela.
- T7: os horários das trocas são o relato aproximado do Marcos (cerca de 15 s e cerca de 28 s), e o vazio de cada troca não é medido isoladamente.
- Efeito do mudo do dispositivo com a captura por processo rodando pelo app: não verificado (o mudo ainda não está implementado no app).
- Desempenho com a máquina sob carga, com a bateria fraca ou em modo de economia: não verificado.
- Windows abaixo do build 26300: não verificado.
