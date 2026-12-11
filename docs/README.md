# docs

Decisões técnicas, resultados das medições e relatórios das etapas do EarMerge.

- [etapa-0-resultados.md](etapa-0-resultados.md): decisões e medições da Etapa 0 (ambiente, rede, loopback, mute e VB-Cable).
- [etapa-1-resultados.md](etapa-1-resultados.md): resultados da captura em console (Etapa 1, parte 2): ritmo dos buffers, silêncio, CPU, WAV e troca de dispositivo.
- [etapa-2-resultados.md](etapa-2-resultados.md): resultados da Etapa 2, parte 1 (áudio do notebook por UDP tocando no PC): perdas, fila, deriva, Wi-Fi contra cabo, ociosidade e reinício do emissor. Parte 2: mudo do notebook pelo app, restauração, troca de saída e fone desligado.
- [etapa-3-resultados.md](etapa-3-resultados.md): resultados da Etapa 3, parte 1 (jitter buffer, deriva de clock, estados do emissor, estatísticas e `FakeSender`): desenho, constantes, testes, mutações e smoke local.
- Etapa 3, parte 3, código (no mesmo [etapa-3-resultados.md](etapa-3-resultados.md)): canal de controle (ping e eco), RTT, vida do emissor pelo ping, mutações, smoke local e o roteiro dos testes reais R1 a R11 (a preencher pelo Marcos).
- Etapa 3, parte 2 (no mesmo [etapa-3-resultados.md](etapa-3-resultados.md)): vários emissores, mixer com limitador e saída puxada: decisões D5 e D8, testes, mutações, smoke local e o que ficou não verificado.
- [etapa-4-resultados.md](etapa-4-resultados.md): Etapa 4. Parte 1 (microfone de retorno no Core e na rede, sem dispositivo de áudio): ping que cria entrada, chave por emissor, canal 2, mudo, medidor, testes, mutações e smoke local. Parte 2 (captura do microfone, lista, saída no CABLE Input e anti-laço, sem dispositivo aberto): decisões, testes, o que não foi verificado e o roteiro M1 a M7 do Marcos. Parte 3 (preparação, só roteiro): componentes da latência da voz, configuração recomendada e o roteiro C1 a C8 da chamada real, com tabelas em branco.
- [etapa-5-resultados.md](etapa-5-resultados.md): resultados da Etapa 5, parte 1 (base visual e identidade): contraste WCAG, tokens, tipografia, ícones, logo, componentes do WPF UI e reserva do Windows 10. Arquivos do kit em [design/](design/). Parte 2a (navegação, tela Receber, cartão de emissor e estados): mapa elemento para Core, contrastes novos e telas exportadas em [design/telas/](design/telas/).
