# Etapa 0: resultados

Decisões e medições da Etapa 0 (Viabilidade e Ambiente). Todo resultado de teste real registra data, máquina, versão do Windows e driver de áudio.

## Decisões

| Data | Decisão | Motivo |
|---|---|---|
| 02/12/2026 | .NET 10 em vez de .NET 8. SDK fixado em `global.json` (10.0.404, `rollForward: latestFeature`). | O .NET 8 saiu de suporte em 10/11/2026. |
| 02/12/2026 | Repositório público desde o início. | Decisão do Marcos. |
| 02/12/2026 | LICENSE adiada (decisão aberta). Sem licença, o código fica com todos os direitos reservados. | A nota permite adiar até a Etapa 8. |
| 02/12/2026 | Git Flow, merge só com "Rebase and merge". | Decisão do Marcos. |

## Ambiente

| Item | Valor |
|---|---|
| Notebook (emissor) | `Notebook-Marcos`, Windows 10.0.26300, SDK 10.0.404 e 11.0.100 instalados. Áudio: Realtek High Definition Audio 6.0.9500.1 (29/03/2023) e AMD High Definition Audio 10.0.1.30 (06/08/2025). Qual é a saída padrão fica para a 0.5. |
| PC (receptor) | `PC-Marcos`, Windows 10.0.26300, SDK 10.0.404, clone de `https://github.com/MixuriM/EarMerge.git`. Build e teste da solução passaram. Driver de áudio: não coletado ainda. |

## 0.4 Rede

Comando nas duas máquinas: `dotnet tools\NetTest\bin\Release\net10.0\NetTest.dll ping <ip> 50555 30` contra `echo 50555` na outra. Código: `develop`, commit `f334d88`. Perfil de rede Privado nas duas, regra de entrada UDP 50555 (perfil Privado, só sub-rede local) criada nas duas. O PC não tem Wi-Fi: só ele em cabo.

| Data | Origem | Destino | Meio | Enviados | Recebidos | Perda | Ida e volta (min, média, max) |
|---|---|---|---|---|---|---|---|
| 02/12/2026 | PC `192.168.0.107` | Notebook `192.168.0.162` | PC cabo, notebook cabo USB (100 Mbps) | 30 | 30 | 0,0% | 0,64 ms, 1,55 ms, 15,63 ms |
| 02/12/2026 | Notebook `192.168.0.162` | PC `192.168.0.107` | PC cabo, notebook cabo USB (100 Mbps) | 30 | 30 | 0,0% | 0,48 ms, 1,16 ms, 10,79 ms |

Observações:
- O máximo vem do primeiro pacote de cada rodada (15,63 ms e 10,79 ms). Do segundo em diante, os valores impressos ficam entre 0,48 e 1,82 ms.
- O meio do notebook foi inferido, não anotado na hora: o IP `192.168.0.162` pertence ao adaptador `Ethernet 2` (NX USB2.0 Fast Ethernet Adapter, 100 Mbps) e o Wi-Fi estava desconectado na leitura feita depois do teste.
- Não foi testado com o firewall sem a regra, então não se sabe se a regra foi necessária.
- Pendente: rodada com o notebook em Wi-Fi 5 GHz (PC em cabo) nos dois sentidos.
- Driver de áudio: não se aplica ao teste de rede. Os drivers estão na seção Ambiente.

## 0.5 Loopback e mute

Aguardando o Marcos.

## 0.6 Decisão sobre silenciar a saída local

Pendente: depende dos resultados da 0.5.

## 0.7 VB-Cable

Aguardando o Marcos.
