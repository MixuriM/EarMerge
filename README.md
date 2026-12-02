# EarMerge

Junta o áudio de vários computadores Windows em um único fone, ligado ao PC receptor, via UDP na rede local.

## Estado do projeto

Em desenvolvimento, ainda sem versão utilizável. Ambiente e estrutura iniciais (Etapa 0).

## Como compilar e testar

Requer o SDK do .NET 10 (versão fixada em `global.json`) e Windows.

```
dotnet build EarMerge.sln
dotnet test EarMerge.sln
```

## Estrutura

- `src/EarMerge.Core`: protocolo, jitter buffer e mixer, sem dependência de Windows.
- `src/EarMerge.Audio`: acesso ao áudio do Windows (NAudio).
- `src/EarMerge.Network`: UDP.
- `src/EarMerge.App`: interface WPF.
- `tests/EarMerge.Tests`: testes automatizados (xUnit).
- `tools/`: consoles de diagnóstico (rede, loopback, cabo virtual).
- `docs/`: decisões técnicas e resultados das medições.
- `scripts/`: scripts de apoio (sincronização de branches).

## Documentação

Veja a pasta [docs](docs/).
