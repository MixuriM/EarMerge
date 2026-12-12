using System.Diagnostics;

namespace EarMerge.App.ViewModels;

/// <summary>
/// Suavização do medidor de nível (Etapa 6, parte 2b, D8). Tabela de movimento da Etapa 5, parte 3: o preenchimento sobe na hora e desce suavizado em 150 ms; o pico sobe na hora, segura 1 s e cai em 500 ms, em linha reta.
/// Os 150, 1000 e 500 ms são escolha do projeto, sem fonte (a tabela os marca assim). Com "reduzir movimento" ligado mostra cada leitura como veio. Entradas e saídas de 0 a 1; NaN vira 0.
/// </summary>
public sealed class LevelSmoother
{
    private const double FallMs = 150, HoldMs = 1000, PeakFallMs = 500;
    private double _rms, _peak;
    private long _lastTicks, _peakAtTicks;
    private bool _started;

    public (double Rms, double Peak) Update(double rms, double peak, long ticks, bool reduceMotion)
    {
        rms = Clamp(rms);
        peak = Math.Max(Clamp(peak), rms);
        if (reduceMotion || !_started)
        {
            _rms = rms;
            _peak = peak;
            _peakAtTicks = ticks;
            _lastTicks = ticks;
            _started = true;
            return (_rms, _peak);
        }

        var dtMs = Math.Max((ticks - _lastTicks) * 1000.0 / Stopwatch.Frequency, 0);
        _lastTicks = ticks;
        _rms = rms >= _rms ? rms : rms + (_rms - rms) * Math.Exp(-dtMs / FallMs);

        if (peak >= _peak)
        {
            _peak = peak;
            _peakAtTicks = ticks;
        }
        else
        {
            var heldMs = (ticks - _peakAtTicks) * 1000.0 / Stopwatch.Frequency;
            if (heldMs > HoldMs)
            {
                var shown = _peak * (1 - Math.Min((heldMs - HoldMs) / PeakFallMs, 1));
                if (shown <= peak)
                {
                    _peak = peak;
                    _peakAtTicks = ticks;
                }
                else
                {
                    return (_rms, shown);
                }
            }
        }

        return (_rms, _peak);
    }

    private static double Clamp(double value) => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);
}
