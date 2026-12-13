using System.IO;
using EarMerge.Audio;
using EarMerge.Core;
using EarMerge.Network;

namespace EarMerge.App.Services;

/// <summary>As peças reais do emissor: captura por processo, guarda do mudo com o arquivo do SenderTest, observador da saída padrão e retorno no "CABLE Input". Só o app as usa; os testes passam falsos.</summary>
public static class SenderAdapters
{
    /// <summary>O mesmo arquivo de pendências do <c>tools/SenderTest</c>: um app que morreu à força é recuperado por qualquer um dos dois.</summary>
    public static string MutePendingPath { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarMerge", "mudo-pendente.json");

    public static SenderParts Real() => new(
        async () => new SystemCaptureAdapter(await SystemAudioCapture.CreateAsync()),
        log => new OutputMuteGuard(new CoreAudioMuteDevices(), new FilePendingMuteStore(MutePendingPath), log),
        onChange => new DefaultOutputWatcher(onChange),
        sender => new MicrophonePlaybackAdapter(new MicrophoneReturnPlayback(sender.Microphone)));
}

internal sealed class SystemCaptureAdapter(SystemAudioCapture capture) : ISenderCapture
{
    public event AudioDataHandler? DataAvailable
    {
        add => capture.DataAvailable += value;
        remove => capture.DataAvailable -= value;
    }

    public event Action<Exception?>? Stopped
    {
        add => capture.Stopped += value;
        remove => capture.Stopped -= value;
    }

    public void Start() => capture.Start();

    public void Stop() => capture.Stop();

    public void Dispose() => capture.Dispose();
}

internal sealed class MicrophonePlaybackAdapter(MicrophoneReturnPlayback playback) : ISenderPlayback
{
    public CableReturnDecision? Decision => playback.Decision;

    public OutputState? OutputState => playback.OutputState;

    public Level Level => playback.Level;

    public event Action<string>? Log
    {
        add => playback.Log += value;
        remove => playback.Log -= value;
    }

    public void Start() => playback.Start();

    public void Dispose() => playback.Dispose();
}
