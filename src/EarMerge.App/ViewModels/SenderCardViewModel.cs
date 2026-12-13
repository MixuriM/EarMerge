using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using EarMerge.Core;

namespace EarMerge.App.ViewModels;

/// <summary>Selo do microfone no cabeçalho do cartão (os estados 1 a 4 da galeria da Etapa 5). Só aparece com a chave do emissor ligada.</summary>
public enum MicrophoneBadge { None, Sending, Muted, NoAccess, Disconnected, Failed }

/// <summary>
/// Cartão de um emissor (Etapa 6, parte 2a, D10). Liga-se ao emissor pela <see cref="SenderKey"/>, nunca pela posição na lista (a posição muda quando um emissor expira).
/// O nome é o que o emissor informou, já limpo; sem nome (emissor antigo) o cartão mostra IP e porta. <see cref="Update"/> só troca o que mudou, sem alocar.
/// </summary>
public sealed partial class SenderCardViewModel : ObservableObject
{
    private readonly Func<SenderKey, bool, bool> _setMicrophone;
    private bool _applying;

    public SenderCardViewModel(SenderKey key, Func<SenderKey, bool, bool> setMicrophone)
    {
        Key = key;
        _setMicrophone = setMicrophone;
        Address = Format(key);
    }

    public SenderKey Key { get; }

    /// <summary>IP e porta de origem, por exemplo <c>192.168.0.7:51234</c>.</summary>
    public string Address { get; }

    public string DisplayName => Name ?? Address;

    /// <summary>Só o IP de origem (sem a porta), para mostrar IP e porta separados na segunda linha do cabeçalho.</summary>
    public string Ip => Address[..Address.LastIndexOf(':')];

    /// <summary>Texto completo para a dica e o leitor de tela (a linha do cartão leva só "Porta" por falta de espaço).</summary>
    public string AddressDescription => $"IP {Ip}, Porta UDP {Port}";

    /// <summary>Porta UDP de origem do emissor.</summary>
    public int Port => Key.Port;

    /// <summary>Com nome, a segunda linha mostra IP e porta; sem nome, o título já é o endereço e a segunda linha avisa que falta o nome.</summary>
    public bool HasName => Name is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName), nameof(SecondaryName), nameof(HasName), nameof(MicrophoneSwitchName))]
    public partial string? Name { get; private set; }

    [ObservableProperty]
    public partial SenderState State { get; private set; }

    [ObservableProperty]
    public partial double LevelPeak { get; private set; }

    [ObservableProperty]
    public partial double LevelRms { get; private set; }

    [ObservableProperty]
    public partial double LatencyMs { get; private set; }

    [ObservableProperty]
    public partial double LossPercent { get; private set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    // Textos prontos para a tela (Etapa 6, parte 2b). Cada um só dispara PropertyChanged quando o texto muda, então Update repetido não redesenha nada.
    [ObservableProperty]
    public partial string StateText { get; private set; } = "";

    [ObservableProperty]
    public partial string LatencyText { get; private set; } = "-";

    [ObservableProperty]
    public partial string LossText { get; private set; } = "-";

    [ObservableProperty]
    public partial string RttText { get; private set; } = "-";

    [ObservableProperty]
    public partial string LatencyDetail { get; private set; } = "";

    [ObservableProperty]
    public partial string LossDetail { get; private set; } = "";

    [ObservableProperty]
    public partial string AutomationName { get; private set; } = "";

    /// <summary>Latência e perda para o <c>HelpText</c> do cartão: mudam a cada leitura e por isso não entram no nome, que o leitor de tela relê quando muda.</summary>
    [ObservableProperty]
    public partial string AutomationHelp { get; private set; } = "";

    /// <summary>Nível de 0 a 1 para o medidor (RMS no preenchimento, pico na marca): decibéis de -60 a 0, nunca dB na tela.</summary>
    [ObservableProperty]
    public partial double LevelRmsUnit { get; private set; }

    [ObservableProperty]
    public partial double LevelPeakUnit { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MicrophoneBadgeText), nameof(MicrophoneBadgeShortText))]
    public partial MicrophoneBadge MicrophoneBadge { get; set; }

    /// <summary>Segunda linha do cabeçalho: o endereço, ou "Nome não informado" quando o nome já é o endereço.</summary>
    public string SecondaryName => Name is null ? "Nome não informado" : Address;

    public string? MicrophoneBadgeText => MicrophoneBadge switch
    {
        MicrophoneBadge.Sending => "Microfone transmitindo",
        MicrophoneBadge.Muted => "Microfone mudo",
        MicrophoneBadge.NoAccess => "Sem acesso ao microfone",
        MicrophoneBadge.Disconnected => "Microfone desconectado",
        MicrophoneBadge.Failed => "Falha no microfone",
        _ => null,
    };

    /// <summary>Texto do selo no modo estreito: só "Transmitindo" encurta (o mockup não encurta os outros).</summary>
    public string? MicrophoneBadgeShortText => MicrophoneBadge == MicrophoneBadge.Sending ? "Transmitindo" : MicrophoneBadgeText;

    public string MicrophoneSwitchName => $"Microfone de {DisplayName}, {(MicrophoneEnabled ? "ligado" : "desligado")}";

    /// <summary>Chave "Microfone para este emissor". Escrever liga ou desliga no registro; se o emissor já saiu da lista, volta a desligada.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MicrophoneSwitchName))]
    public partial bool MicrophoneEnabled { get; set; }

    partial void OnMicrophoneEnabledChanged(bool value)
    {
        if (_applying || _setMicrophone(Key, value)) return;
        Apply(false);
    }

    private readonly LevelSmoother _smoother = new();

    public void Update(in SenderStatus status, bool microphoneEnabled, long ticks = 0, bool reduceMotion = false)
    {
        var snapshot = status.Snapshot;
        Name = status.Name;
        State = snapshot.State;
        LevelPeak = snapshot.Level.Peak;
        LevelRms = snapshot.Level.Rms;
        LatencyMs = snapshot.EstimatedLatencyMs;
        LossPercent = snapshot.LossPercent;
        Apply(microphoneEnabled);
        UpdateTexts(snapshot);
        (LevelRmsUnit, LevelPeakUnit) = _smoother.Update(ToUnit(snapshot.Level.Rms), ToUnit(snapshot.Level.Peak), ticks, reduceMotion);
    }

    internal static readonly CultureInfo Culture = CreateCulture();

    // Milhar com espaço, como no mockup ("15 300"); decimal com vírgula.
    private static CultureInfo CreateCulture()
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("pt-BR").Clone();
        culture.NumberFormat.NumberGroupSeparator = "\u00A0";
        return culture;
    }

    private static string Ms(double value) => $"{Math.Round(value).ToString("N0", Culture)} ms";

    private void UpdateTexts(in SenderSnapshot snapshot)
    {
        var disconnected = snapshot.State == SenderState.Disconnected;
        StateText = snapshot.State switch
        {
            SenderState.Connecting => "Conectando",
            SenderState.Active => "Ativo",
            SenderState.Idle => "Ocioso",
            _ => "Desconectado",
        };
        LatencyText = disconnected ? "-" : Ms(snapshot.EstimatedLatencyMs);
        LossText = disconnected ? "-" : $"{snapshot.LossPercent.ToString("N1", Culture)}%";
        RttText = disconnected || snapshot.RttMs is null ? "-" : Ms(snapshot.RttMs.Value);
        LatencyDetail = disconnected
            ? "buffer - + saída - + rede -"
            : $"buffer {Ms(snapshot.BufferDelayMs)} + saída {Ms(snapshot.OutputLatencyMs)} + rede {(snapshot.RttMs is { } rtt ? Ms(rtt / 2) : "sem RTT")}";
        LossDetail = disconnected
            ? "sem dados"
            : $"{snapshot.Lost.ToString("N0", Culture)} perdidos de {snapshot.Received.ToString("N0", Culture)} recebidos, {snapshot.Underruns.ToString("N0", Culture)} esvaziamentos";
        AutomationName = $"{DisplayName}, {StateText}";
        AutomationHelp = disconnected
            ? ""
            : $"latência {Math.Round(snapshot.EstimatedLatencyMs).ToString("N0", Culture)} milissegundos, perda {snapshot.LossPercent.ToString("N1", Culture)} por cento";
    }

    // Linear para 0 a 1 pela escala de decibéis do Core. NaN e infinito não quebram o desenho.
    private static double ToUnit(float linear) => float.IsNaN(linear) ? 0 : LevelMeter.ToUnit(LevelMeter.ToDbfs(Math.Max(linear, 0f)));

    private void Apply(bool microphoneEnabled)
    {
        _applying = true;
        MicrophoneEnabled = microphoneEnabled;
        _applying = false;
    }

    // Address guarda os 4 bytes na ordem em que chegam: o primeiro octeto é o byte menos significativo.
    public static string Format(SenderKey key)
    {
        var bytes = BitConverter.GetBytes(key.Address);
        return $"{bytes[0]}.{bytes[1]}.{bytes[2]}.{bytes[3]}:{key.Port}";
    }
}
