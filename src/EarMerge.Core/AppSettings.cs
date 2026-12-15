using System.Net;
using System.Net.Sockets;

namespace EarMerge.Core;

public enum AppRole { Receiver, Sender }

public enum AppTheme { Dark, Light, Auto }

/// <summary>
/// Configurações do app (<c>settings.json</c>). Os padrões abaixo são seguros: nada começa a operar sozinho.
/// Os quatro últimos (iniciar minimizado, retomar papel, fechar para a bandeja, atualização automática) e o papel
/// inicial são escolha do projeto sem fonte, para o Marcos confirmar na parte 3 da Etapa 6.
/// </summary>
public sealed record AppSettings
{
    public const int MinPort = 1024; // acima das portas reservadas; a faixa válida é escolha do projeto
    public const int MaxPort = 65535;
    public const int MinDelayMs = 20;
    public const int MaxDelayMs = 40;
    public const int DelayStepMs = 5;
    public const int DefaultDelayMs = 30;

    public static AppSettings Defaults { get; } = new();

    public AppRole Role { get; init; } = AppRole.Receiver;

    /// <summary>IPv4 do PC (usado pelo Emissor). Vazio quando ainda não foi informado.</summary>
    public string PcAddress { get; init; } = "";

    public int Port { get; init; } = PacketHeader.DefaultPort;

    /// <summary>Nulo segue a saída padrão do Windows.</summary>
    public string? OutputDeviceId { get; init; }

    /// <summary>Nulo segue o microfone padrão do Windows.</summary>
    public string? MicrophoneId { get; init; }

    public int ReceiverDelayMs { get; init; } = DefaultDelayMs;

    public AppTheme Theme { get; init; } = AppTheme.Dark;

    public bool StartWithWindows { get; init; }

    public bool StartMinimized { get; init; }

    public bool ResumeLastRole { get; init; }

    public bool CloseToTray { get; init; }

    public bool AutoUpdate { get; init; }

    /// <summary>Mostra na tela Enviar "Enviados: N pacotes, N erros de envio" (pedido do Marcos no S1b). Desligado por padrão; erro de envio acima de zero aparece mesmo desligado.</summary>
    public bool ShowPacketCounters { get; init; }

    public static bool IsValidPort(int port) => port is >= MinPort and <= MaxPort;

    public static bool IsValidDelay(int ms) => ms is >= MinDelayMs and <= MaxDelayMs && (ms - MinDelayMs) % DelayStepMs == 0;

    /// <summary>Vazio vale (ainda não informado); fora isso, só IPv4 com quatro partes.</summary>
    public static bool IsValidAddress(string text) =>
        text.Length == 0 || (text.Count(c => c == '.') == 3 && IPAddress.TryParse(text, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork);
}
