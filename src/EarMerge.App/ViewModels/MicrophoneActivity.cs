using System.Diagnostics;
using EarMerge.Core;

namespace EarMerge.App.ViewModels;

/// <summary>
/// A regra de "chegam pacotes de microfone" do Emissor, num lugar só: a tela Enviar (<see cref="SendViewModel"/>) e a bandeja usam a mesma. Um contador que sobe
/// renova o instante; passado <see cref="SendViewModel.MicrophoneSilenceSeconds"/> sem subir, o microfone deixa de "transmitir".
/// </summary>
public sealed class MicrophoneActivity
{
    private long _count, _at;

    /// <summary>Verdadeiro se o contador subiu há menos de <see cref="SendViewModel.MicrophoneSilenceSeconds"/> segundos (contador zero nunca conta).</summary>
    public bool Recent(long count, long now)
    {
        if (count != _count)
        {
            _count = count;
            _at = now;
        }

        return count > 0 && (now - _at) / (double)Stopwatch.Frequency < SendViewModel.MicrophoneSilenceSeconds;
    }

    /// <summary>O retorno do microfone foi desligado: a próxima contagem recomeça.</summary>
    public void Reset() => _count = 0;

    /// <summary>"Transmitindo": retorno tocando no CABLE Input e pacotes recentes.</summary>
    public static bool IsTransmitting(CableReturnDecision? decision, OutputState? output, bool recent) =>
        decision == CableReturnDecision.Play && output == OutputState.Playing && recent;
}
