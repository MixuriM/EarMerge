using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace EarMerge.Core;

public enum AppRole { Receiver, Sender }

public enum AppTheme { Dark, Light, Auto }

/// <summary>
/// Configurações do app (<c>settings.json</c>). Os padrões abaixo são seguros: nada começa a operar sozinho.
/// Não existe papel inicial (decisão do Marcos, 16/12/2026): o app abre na tela inicial ou, com ela desligada, no último papel usado.
/// Os três últimos booleanos futuros (iniciar minimizado, fechar para a bandeja, atualização automática) são escolha do projeto sem fonte e valem a partir da parte 4.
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

    /// <summary>Último papel usado (Emissor ou Receptor). Vazio até o usuário escolher um papel pela primeira vez.</summary>
    public AppRole? LastRole { get; init; }

    /// <summary>Abre na tela inicial (Home). Desligado, o app abre direto no <see cref="LastRole"/>; sem ele a Home abre mesmo assim (<see cref="StartupPolicy"/>).</summary>
    public bool ShowHomeOnStart { get; init; } = true;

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

    public bool CloseToTray { get; init; }

    public bool AutoUpdate { get; init; }

    /// <summary>Mostra na tela Enviar "Enviados: N pacotes, N erros de envio" (pedido do Marcos no S1b). Desligado por padrão; erro de envio acima de zero aparece mesmo desligado.</summary>
    public bool ShowPacketCounters { get; init; }

    public static bool IsValidPort(int port) => port is >= MinPort and <= MaxPort;

    public static bool IsValidDelay(int ms) => ms is >= MinDelayMs and <= MaxDelayMs && (ms - MinDelayMs) % DelayStepMs == 0;

    /// <summary>
    /// O texto digitado ainda pode virar um atraso aceito (20, 25, 30, 35 ou 40)? Vazio, "2", "3", "4" e os próprios valores aceitos valem; "33", "45", "19", "-60" e letras não.
    /// A tela usa isto para nem deixar digitar o que nunca seria aceito.
    /// </summary>
    public static bool IsDelayPrefix(string text)
    {
        for (var ms = MinDelayMs; ms <= MaxDelayMs; ms += DelayStepMs)
            if (ms.ToString(CultureInfo.InvariantCulture).StartsWith(text, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>Vazio vale (ainda não informado); fora isso, só IPv4 com quatro partes.</summary>
    public static bool IsValidAddress(string text) =>
        text.Length == 0 || (text.Count(c => c == '.') == 3 && IPAddress.TryParse(text, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork);
}
