using System.Net;
using System.Net.Sockets;
using EarMerge.App.Services;
using EarMerge.Core;

namespace EarMerge.Tests;

// Falsos da sessão do receptor (Etapa 6, parte 2a, D5): nenhum teste abre microfone ou saída, e nenhum grava no %APPDATA% real.
internal sealed class FakeStore : ISettingsStore
{
    public List<AppSettings> Saved { get; } = [];
    public bool Fail { get; set; }

    public SettingsLoadResult Load() => new(AppSettings.Defaults, []);

    public void Save(AppSettings settings)
    {
        if (Fail) throw new IOException("disco cheio (falso)");
        Saved.Add(settings);
    }
}

internal sealed class FakeOutput(string? id, List<string> log) : IReceiverOutput
{
    public string? Id { get; } = id;
    public bool Disposed { get; private set; }
    public bool Started { get; private set; }
    public OutputState State { get; set; } = OutputState.Playing;
    public int LatencyMilliseconds { get; set; } = 30;
    public string? DeviceName { get; set; } = "Saída falsa";

    public void Start()
    {
        Started = true;
        log.Add($"saída {Id ?? "padrão"} iniciada");
    }

    public void Dispose()
    {
        Disposed = true;
        log.Add($"saída {Id ?? "padrão"} descartada");
    }
}

internal sealed class FakeMicrophone(string? id, List<string> log) : IReceiverMicrophone
{
    public string? Id { get; } = id;
    public bool Disposed { get; private set; }
    public bool IsOpen { get; set; }
    public string? DeviceName { get; set; }
    public MicrophoneFailureReason FailureReason { get; set; }

    public void Start() => log.Add($"microfone {Id ?? "padrão"} iniciado");

    public void Dispose()
    {
        Disposed = true;
        log.Add($"microfone {Id ?? "padrão"} descartado");
    }
}

internal sealed class SessionRig : IDisposable
{
    public FakeStore Store { get; } = new();
    public List<string> Log { get; } = [];
    public List<FakeOutput> Outputs { get; } = [];
    public List<FakeMicrophone> Microphones { get; } = [];
    public SettingsService Settings { get; }
    public ReceiverSession Session { get; }

    public SessionRig(int? port = null)
    {
        Settings = new SettingsService(Store, AppSettings.Defaults with { Port = port ?? FreePort() });
        Session = new ReceiverSession(
            Settings,
            (_, _, id) =>
            {
                var output = new FakeOutput(id, Log);
                Outputs.Add(output);
                return output;
            },
            (_, _, id) =>
            {
                var microphone = new FakeMicrophone(id, Log);
                Microphones.Add(microphone);
                return microphone;
            });
    }

    public void Dispose() => Session.Dispose();

    public static int FreePort()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        socket.Bind(new IPEndPoint(IPAddress.Any, 0));
        return ((IPEndPoint)socket.LocalEndPoint!).Port;
    }
}
