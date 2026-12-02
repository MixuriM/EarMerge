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
| PC (receptor) | `PC-Marcos`, Windows 10.0.26300, SDK 10.0.404, clone de `https://github.com/MixuriM/EarMerge.git`. Build e teste da solução passaram. Drivers de áudio em 02/12/2026: Realtek High Definition Audio 6.0.9700.1 (24/06/2024), NVIDIA Virtual Audio Device (Wave Extensible) (WDM) 4.92.0.0 (07/04/2026), High Definition Audio Device (Microsoft) 10.0.26100.9818 (24/10/2026), 2 x USB Audio Device 10.0.26100.10068 (10/11/2026). |

## 0.4 Rede

Máquinas e versões: ver seção Ambiente (Windows 10.0.26300 nas duas). O PC não tem Wi-Fi: ele fica sempre em cabo.

### Procedimento (nas duas máquinas, PowerShell como administrador)

1. Ver o perfil: `Get-NetConnectionProfile`. Se `NetworkCategory` for `Public`: `Set-NetConnectionProfile -InterfaceAlias "<InterfaceAlias>" -NetworkCategory Private`.
2. Liberar a porta, só em rede Privada e só na sub-rede local: `New-NetFirewallRule -DisplayName "EarMerge NetTest UDP 50555" -Direction Inbound -Protocol UDP -LocalPort 50555 -Action Allow -Profile Private -RemoteAddress LocalSubnet`
3. Desfazer: `Remove-NetFirewallRule -DisplayName "EarMerge NetTest UDP 50555"`
4. Compilar: `dotnet build tools\NetTest\NetTest.csproj -c Release`
5. Numa máquina: `dotnet tools\NetTest\bin\Release\net10.0\NetTest.dll echo 50555`. Na outra: `dotnet tools\NetTest\bin\Release\net10.0\NetTest.dll ping <ip> 50555 30`. Depois inverter.

Código: `develop`, commit `f334d88`. A ida e volta é de UDP (`NetTest ping`), não de ICMP.

### Resultados

| Data | Origem | Destino | Meio | Enviados | Recebidos | Perda | Ida e volta (min, média, max) |
|---|---|---|---|---|---|---|---|
| 02/12/2026 | PC `192.168.0.107` | Notebook `192.168.0.162` | PC cabo, notebook cabo USB (100 Mbps) | 30 | 30 | 0,0% | 0,64 ms, 1,55 ms, 15,63 ms |
| 02/12/2026 | Notebook `192.168.0.162` | PC `192.168.0.107` | PC cabo, notebook cabo USB (100 Mbps) | 30 | 30 | 0,0% | 0,48 ms, 1,16 ms, 10,79 ms |
| 02/12/2026 | PC `192.168.0.107` | Notebook `192.168.0.110` | PC cabo, notebook Wi-Fi 5 GHz | 30 | 30 | 0,0% | 1,98 ms, 2,63 ms, 12,12 ms |
| 02/12/2026 | Notebook `192.168.0.110` | PC `192.168.0.107` | PC cabo, notebook Wi-Fi 5 GHz | 30 | 30 | 0,0% | 1,83 ms, 2,81 ms, 11,57 ms |

Wi-Fi do notebook na hora do teste: Realtek 8821CE 802.11ac, rede `Marcos_5Ghz`, banda 5 GHz, canal 149, 433,3 Mbps, sinal 100% (RSSI -42).

### Observações

- O máximo de cada rodada é o primeiro pacote (partida a frio). Do segundo em diante, os valores impressos ficam entre 0,48 e 1,82 ms em cabo e entre 1,83 e 3,52 ms em Wi-Fi.
- O meio das duas primeiras rodadas foi inferido, não anotado na hora: o IP `192.168.0.162` pertence ao adaptador `Ethernet 2` (NX USB2.0 Fast Ethernet Adapter, 100 Mbps) e o Wi-Fi estava desconectado na leitura feita depois.
- Ao conectar no Wi-Fi, o Windows classificou a rede como Pública. A regra de firewall só vale em Privada, então foi preciso trocar para Privada antes do teste.
- Limites: 30 pacotes por rodada, um pacote a cada 100 ms, com o notebook a poucos metros do roteador (sinal 100%). Não mede rede sob carga contínua nem pior caso de sinal.
- Não foi testado com o firewall sem a regra, então não se sabe se a regra foi necessária.
- Driver de áudio: não se aplica ao teste de rede. Os drivers estão na seção Ambiente.

## 0.5 Loopback e mute

Máquina: notebook (`Notebook-Marcos`). Ferramenta: `tools/LoopbackTest`, que só abre `WasapiLoopbackCapture` no dispositivo de saída padrão e conta eventos. Mudo e volume são só lidos, nunca alterados: quem muda é o Marcos, pelo Windows, antes de cada caso.

Compilar: `dotnet build tools\LoopbackTest\LoopbackTest.csproj -c Release`. Rodar: `dotnet tools\LoopbackTest\bin\Release\net10.0-windows\LoopbackTest.dll 10` (o número é a duração em segundos).

Casos: A (áudio tocando), B (nada tocando), C (dispositivo mudo), D (volume em 0), E (fone Bluetooth ou USB como saída padrão). Em cada um, o que importa é a linha "eventos com sinal" (pico maior que 0) e o estado de mudo e volume.

Observações:
- O NAudio 3.3.0 marca `WasapiLoopbackCapture` como obsoleta (a nova API é `WasapiRecorderBuilder`). A tarefa pede essa classe, então o aviso foi suprimido só neste console. Registrado como risco para as próximas etapas.
- Hipótese da documentação da Microsoft, ainda NÃO testada: em drivers do Windows 11 24H2 em diante, o loopback sem atributos é coletado antes de volume e mudo (`KSPROPERTY_AUDIOLOOPBACK`). O resultado real depende do driver e só vale o que for medido nos casos C, D e E.

Resultados: aguardando o Marcos.

## 0.6 Decisão sobre silenciar a saída local

Pendente: depende dos resultados da 0.5.

## 0.7 VB-Cable

Aguardando o Marcos.
