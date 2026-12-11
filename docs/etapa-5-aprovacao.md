# Etapa 5: aprovação do design

Índice e registro de aprovação da Etapa 5 (design da interface). Os detalhes, as medições e as decisões estão em `docs/etapa-5-resultados.md`; esta página reúne o que a Etapa 6 herda e o que o Marcos aprova. Só design: nenhum código de produção foi escrito. O arquivo Figma "EarMerge - Design" (endereço não versionado) tem as telas e o protótipo.

## Estado da aprovação

- Aprovação do Marcos: **aprovada em 11/12/2026**, depois de ele abrir o protótipo. Primeira resposta: "aprovado, mais deixe mais organizado". Reorganizei a seção do protótipo no Figma (mapa no topo, fileira do Receptor, fileira do Emissor, bloco "Fora do fluxo", títulos, sem sobreposição; as 20 reações não mudaram) e perguntei de novo. Segunda resposta: "Sim, aprovado".
- Limite: eu não abri o modo apresentar; a conferência clique a clique foi do Marcos, e ele não relatou nenhum ajuste de conteúdo além da organização.
- Teste de usabilidade (roteiro abaixo): não feito. A aprovação do design não é o resultado do teste.

## Onde está cada coisa

| O quê | Onde |
|---|---|
| Paleta, tokens, tipografia, espaçamento, ícones, logo | `docs/etapa-5-resultados.md` (parte 1) e `docs/design/` |
| Navegação (alternador de papel no topo), Receber, cartão compacto e expandido, 6 estados do microfone | parte 2a, PNG `receber-*`, `cartao-*`, `navegacao-*` |
| Enviar, Configurações, bandeja, diálogos, fallback do Windows 10 | parte 2b, PNG `enviar-*`, `configuracoes-*`, `bandeja-*`, `dialogo-*`, `*-windows10-*` |
| Tamanho da janela, movimento, acessibilidade, protótipo | parte 3, PNG `janela-*`, `prototipo-mapa-do-fluxo.png`, `receber-parado-*` |
| Mapa elemento da tela para campo ou ação do Core | partes 2a e 2b |

Telas exportadas (todas em `docs/design/telas/`, escuro e claro quando há par): Receber vazio, parado, carregando, ativo, ocioso, erro e desconectado; galerias de erros e avisos e de estados do microfone (Receber e Enviar); Enviar vazio, carregando, ativo, ocioso, erro e desconectado; Configurações padrão, papel Emissor, porta inválida e porta em uso; bandeja (menu e notificações) e diálogos; fallback do Windows 10 (Receber, Enviar, Configurações e diálogo); quadros de especificação (`especificacao-core-foco-tabulacao.png`, `especificacao-parte-2b.png`); janela em 720 px (Receber em modo estreito, Enviar e Configurações) e no mínimo 720 por 440 (Receber e Enviar, tela inteira com moldura tracejada da janela); mapa do fluxo do protótipo.

## Decisões que valem para a Etapa 6

- Tokens e cores: parte 1 (D2: destaque teal, estado nunca só por cor, Segoe UI Variable no app, espaçamento 4 a 48, raios 4 e 8). Texto terciário do tema claro só para texto grande, itens desabilitados e apoio não essencial (D3).
- Tamanho da janela (decisão do Marcos em 11/12/2026): padrão 1000 por 720 (90% da área útil se a tela for menor), mínimo 720 por 440, modo estreito abaixo de 900 px (Saída e Microfone empilhados, linha compacta sem Perda e RTT, selo "Transmitindo", rolagem vertical).
- Atraso do receptor: `NumberBox` de 20 a 40 ms, passo 5, padrão 30 (decisão do Marcos em 11/12/2026, no lugar do controle deslizante).
- Movimento: tabela da parte 3, com "reduzir movimento" valendo para tudo. Nenhum movimento carrega informação sozinho. Valores do WinUI 3; o que é escolha do projeto está marcado.
- Acessibilidade: contraste calculado (nada precisou mudar), área de clique mínima de 24 px para a chave e o chevron, anel de foco de 2 px, ordem de tabulação, nomes e papéis, regiões vivas, alto contraste do Windows, tamanho de texto até 225%, nenhum atalho próprio no 1.0 (a confirmar).
- Protótipo: fluxo do Receptor (P1 a P6) e do Emissor (P7 a P11), 20 reações. Componentização (botão iniciar e parar, chave do microfone, alternador, cartão) fica para a Etapa 6.
- Windows mínimo a declarar: Windows 10 build 20348 ou superior, ou Windows 11 (CLAUDE.md). O app checa ao abrir e avisa.

## Sem função no Core (a Etapa 6 resolve)

Itens desenhados ou listados, mas sem função no Core hoje. A Etapa 6 cria a função, adapta a tela ou corta o item:

1. Lista de IPs das interfaces de rede do PC (o app lê as interfaces).
2. `Stop()` do receptor (parar a recepção sem fechar o app).
3. Nome do emissor (hoje só `SenderKey`, IP e porta).
4. Motivo da falha do microfone (hoje só `MicrophoneController.Failures` e o evento `Log`, em texto).
5. Detecção de firewall (o aviso é uma dica quando nenhum emissor aparece).
6. Estado único de conexão do Emissor.
7. Mudo e sem acesso do Windows do microfone do PC, vistos pelo Emissor (no Emissor aparecem como "Aguardando o PC enviar o microfone").
8. "Porta em uso" no Emissor (o `UdpAudioSender` liga em `Any:0`, então a tela Enviar não tem essa mensagem; ela existe só em Configurações, para o Receptor).

Também ficam para a Etapa 6: a escolha de produto de continuar enviando sem eco no "Sem resposta do PC"; o tempo na tela das notificações; o app lembrar ou não o último papel.

## Roteiro do teste de usabilidade

Quem faz: o Marcos. O teste não foi feito e nada aqui diz que passa. Quem conhece o app não é um bom sujeito de teste: se possível, usar outra pessoa que nunca viu a tela e que o Marcos acompanhe.

Preparar: abrir o protótipo do Figma no modo apresentar, começando por "Receber - parado" (P1). Deixar o PC e o notebook reais de lado, só para a pessoa olhar o endereço. Cronômetro.

Tarefa, dita em uma frase, sem explicar nenhuma tela: **"Conecte o notebook ao PC."**

Não ajudar. Não dizer onde clicar. Se a pessoa perguntar, responder só "o que você faria?".

Observar e anotar:
- Tempo até a tela mostrar o notebook conectado (P5 ou P10, conforme o caminho).
- Quantos cliques deu e quantos foram errados.
- Onde hesitou: quanto tempo procurou o endereço do PC, se achou o campo do IP, se viu a porta.
- Se trocou de papel sozinha e se entendeu o que Emissor e Receptor significam.
- O que disse em voz alta.

Critério proposto: conectou em menos de 1 minuto, sem ajuda. Limite do teste: o protótipo não digita o IP, não mede rede nem firewall; o tempo real só se conhece no app (Etapa 6). Registrar nesta página: data, quem fez, o tempo, os cliques, as hesitações e a conclusão do Marcos.

| Data | Quem | Tempo | Cliques | Hesitações | Conectou em menos de 1 minuto |
|---|---|---|---|---|---|
| a preencher | | | | | |

## Registro da aprovação

- Marcos abre o protótipo no modo apresentar e responde: aprovar como está, aprovar com ajustes (ele lista) ou não aprovar.
- Resposta: aprovado, com o ajuste de organização da seção do protótipo (aplicado). Data: 11/12/2026.
