using System.Net;
using EarMerge.App.Services;
using EarMerge.Audio;
using EarMerge.Core;
using EarMerge.Network;

namespace EarMerge.Tests;

// Falsos da sessão do emissor (Etapa 6, parte 3a, D2 e D12): nenhum teste abre captura, saída nem altera o mudo real do Windows, e nenhum grava no %APPDATA% nem no %LOCALAPPDATA% reais.
internal sealed class FakeMuteDevices(List<string> log) : IMuteDevices
{
    public Dictionary<string, bool> Muted { get; } = new() { ["fone"] = false };
    public string? Default { get; set; } = "fone";
    public bool FailUnmute { get; set; }
    public bool Absent { get; set; } // o dispositivo está desconectado: SetMute lança DeviceNotActiveException
    public Dictionary<string, string> Names { get; } = [];
    public bool ThrowOnGetDefault { get; set; }

    public string? GetDefaultOutputId() => ThrowOnGetDefault ? throw new InvalidOperationException("sem dispositivo") : Default;

    public bool GetMute(string deviceId) => Muted[deviceId];

    public void SetMute(string deviceId, bool muted)
    {
        if (!muted && Absent) throw new DeviceNotActiveException("dispositivo não está ativo (falso)");
        if (!muted && FailUnmute) throw new InvalidOperationException("falha ao restaurar (falsa)");
        Muted[deviceId] = muted;
        log.Add($"mudo {deviceId}={muted}");
    }

    public string DescribeDevice(string deviceId) => Names.GetValueOrDefault(deviceId, deviceId);
}

internal sealed class FakePendingStore : IPendingMuteStore
{
    public Dictionary<string, bool> Disk { get; set; } = [];

    public IReadOnlyDictionary<string, bool> Load() => new Dictionary<string, bool>(Disk);

    public void Save(IReadOnlyDictionary<string, bool> entries) => Disk = new Dictionary<string, bool>(entries);
}

internal sealed class FakeCapture(List<string> log) : ISenderCapture
{
    public bool Started { get; private set; }
    public bool Disposed { get; private set; }
    public int StopCalls { get; private set; }
    public bool FailStart { get; set; }
    public event AudioDataHandler? DataAvailable;
    public event Action<Exception?>? Stopped;

    public void Start()
    {
        if (FailStart) throw new InvalidOperationException("captura não iniciou (falsa)");
        Started = true;
        log.Add("captura iniciada");
    }

    public void Stop()
    {
        StopCalls++;
        log.Add("captura parada");
    }

    public void Dispose()
    {
        Disposed = true;
        log.Add("captura descartada");
    }

    public void Raise(ReadOnlySpan<float> samples) => DataAvailable?.Invoke(samples, false);

    public void Fail(Exception? error) => Stopped?.Invoke(error);
}

internal sealed class FakePlayback(List<string> log) : ISenderPlayback
{
    public bool Disposed { get; private set; }
    public bool Started { get; private set; }
    public CableReturnDecision? Decision { get; set; } = CableReturnDecision.Play;
    public OutputState? OutputState { get; set; } = EarMerge.Core.OutputState.Playing;
    public Level Level { get; set; }
    public bool FailStart { get; set; }
    public event Action<string>? Log;

    public void Start()
    {
        if (FailStart) throw new InvalidOperationException("retorno não iniciou (falso)");
        Started = true;
        log.Add("retorno iniciado");
    }

    public void Say(string text) => Log?.Invoke(text);

    public void Dispose()
    {
        Disposed = true;
        log.Add("retorno descartado");
    }
}

internal sealed class SenderRig : IDisposable
{
    public List<string> Log { get; } = [];
    public FakeMuteDevices Devices { get; }
    public FakePendingStore Store { get; } = new();
    public List<FakeCapture> Captures { get; } = [];
    public List<FakePlayback> Playbacks { get; } = [];
    public List<OutputWatcherProbe> Watchers { get; } = [];
    public bool FailCaptureStart { get; set; }
    public bool FailCreateCapture { get; set; }
    public bool FailWatch { get; set; }
    public bool FailPlaybackStart { get; set; }
    public TaskCompletionSource? CaptureGate { get; set; }
    public SenderSession Session { get; }

    /// <summary>Ações que a sessão pediu para rodar na thread da interface (a captura que cai); os testes as rodam quando querem.</summary>
    public List<Action> Posted { get; } = [];

    public SenderRig()
    {
        Devices = new FakeMuteDevices(Log);
        Session = new SenderSession(new SenderParts(
            async () =>
            {
                if (CaptureGate is { } gate) await gate.Task;
                if (FailCreateCapture) throw new InvalidOperationException("captura não abriu (falsa)");
                var capture = new FakeCapture(Log) { FailStart = FailCaptureStart };
                Captures.Add(capture);
                return capture;
            },
            log => new OutputMuteGuard(Devices, Store, log),
            onChange =>
            {
                if (FailWatch) throw new InvalidOperationException("observador não abriu (falso)");
                var probe = new OutputWatcherProbe(onChange, Log);
                Watchers.Add(probe);
                return probe;
            },
            _ =>
            {
                var playback = new FakePlayback(Log) { FailStart = FailPlaybackStart };
                Playbacks.Add(playback);
                return playback;
            }), Posted.Add);
    }

    public static IPAddress Loopback { get; } = IPAddress.Loopback;

    public static int FreePort() => SessionRig.FreePort();

    public void Dispose() => Session.Dispose();
}

internal sealed class OutputWatcherProbe(Action onChange, List<string> log) : IDisposable
{
    public bool Disposed { get; private set; }

    public void Fire() => onChange();

    public void Dispose()
    {
        Disposed = true;
        log.Add("observador descartado");
    }
}
