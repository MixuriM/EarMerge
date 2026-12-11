using CommunityToolkit.Mvvm.ComponentModel;
using EarMerge.Core;

namespace EarMerge.App.ViewModels;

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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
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

    /// <summary>Chave "Microfone para este emissor". Escrever liga ou desliga no registro; se o emissor já saiu da lista, volta a desligada.</summary>
    [ObservableProperty]
    public partial bool MicrophoneEnabled { get; set; }

    partial void OnMicrophoneEnabledChanged(bool value)
    {
        if (_applying || _setMicrophone(Key, value)) return;
        Apply(false);
    }

    public void Update(in SenderStatus status, bool microphoneEnabled)
    {
        var snapshot = status.Snapshot;
        Name = status.Name;
        State = snapshot.State;
        LevelPeak = snapshot.Level.Peak;
        LevelRms = snapshot.Level.Rms;
        LatencyMs = snapshot.EstimatedLatencyMs;
        LossPercent = snapshot.LossPercent;
        Apply(microphoneEnabled);
    }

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
