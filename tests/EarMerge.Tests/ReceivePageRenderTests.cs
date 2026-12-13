using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.Tests;

// Conferência visual da tela Receber (Etapa 6, parte 2b, ETAPA 6): monta cada estado do mockup com o ReceiveViewModel e os falsos da 2a e desenha a página em 720, 900 e 1000 de largura, nos temas
// escuro e claro. Os PNG só são gravados se EARMERGE_RENDER_DIR estiver definida (fora do repositório, nunca no git); sem a variável o teste só confere que o layout monta sem exceção.
// Nenhum áudio, nenhuma janela real e nenhum %APPDATA%.
[Collection("Interface")] // um Application só e o tema é global: as classes de tela não rodam em paralelo
public class ReceivePageRenderTests
{
    private static readonly int[] Widths = [720, 900, 1000];
    private static readonly string? OutDir = Environment.GetEnvironmentVariable("EARMERGE_RENDER_DIR");

    private static ReceiveScreen Parado() => new();

    private static ReceiveScreen Vazio()
    {
        var s = new ReceiveScreen();
        s.Start();
        return s;
    }

    internal static ReceiveScreen Ativo()
    {
        var s = new ReceiveScreen();
        s.Start();
        var a = ReceiveScreen.Key(14, 50412);
        var b = ReceiveScreen.Key(31, 50244);
        var c = ReceiveScreen.Key(23, 50123);
        s.Feed(a, 600, 0.35);
        s.Feed(b, 600, 0.12);
        s.Ping(c);
        s.Feed(c, 5, 0.0); // um bloco só: ainda conectando
        s.Name(a, "Notebook-Marcos");
        s.Name(b, "Notebook-Trabalho");
        s.Refresh();
        s.Vm.Senders[0].IsExpanded = true;
        s.Vm.Senders[0].MicrophoneEnabled = true;
        s.Microphone!.IsOpen = true;
        s.Refresh();
        return s;
    }

    private static ReceiveScreen Ocioso()
    {
        var s = new ReceiveScreen();
        s.Start();
        var a = ReceiveScreen.Key(14, 50412);
        var b = ReceiveScreen.Key(31, 50244);
        s.Feed(a, 300, 0.3);
        s.Feed(b, 300, 0.3);
        s.Name(a, "Notebook-Marcos");
        s.Name(b, "Notebook-Trabalho");
        for (var i = 0; i < 4; i++)
        {
            s.Silence(1000);
            s.Ping(a);
            s.Ping(b);
        }

        s.Refresh();
        return s;
    }

    // O Core tira o emissor da lista quando ele chega em Desconectado (10 s), então o cartão desconectado quase nunca aparece na tela real. Aqui um instantâneo é forçado direto no cartão, só para conferir o desenho.
    private static ReceiveScreen Desconectado()
    {
        var s = new ReceiveScreen();
        s.Start();
        var a = ReceiveScreen.Key(52, 50810);
        var b = ReceiveScreen.Key(31, 50244);
        s.Feed(a, 300, 0.3);
        s.Feed(b, 300, 0.3);
        s.Name(a, "Desktop-Sala");
        s.Name(b, "Notebook-Trabalho");
        s.Refresh();
        s.AfterAttach = () =>
        {
            var status = s.Session.Registry!.GetSnapshots(s.Now, 5).Single(x => x.Key == a);
            s.Vm.Senders.Single(c => c.Key == a).Update(status with { Snapshot = status.Snapshot with { State = SenderState.Disconnected } }, false);
        };
        return s;
    }

    private static ReceiveScreen Erro()
    {
        using var ocupante = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp);
        ocupante.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0));
        var porta = ((System.Net.IPEndPoint)ocupante.LocalEndPoint!).Port;
        var s = new ReceiveScreen(port: porta);
        s.Vm.ToggleReceptionCommand.Execute(null);
        s.Refresh();
        return s;
    }

    private static ReceiveScreen Microfone(MicrophoneFailureReason motivo, bool mudo)
    {
        var s = Ativo();
        s.Vm.Senders[0].IsExpanded = false;
        s.Microphone!.IsOpen = motivo == MicrophoneFailureReason.None;
        s.Microphone.FailureReason = motivo;
        s.Vm.MicrophoneMuted = mudo;
        s.Refresh();
        return s;
    }

    private static ReceiveScreen Oito()
    {
        var s = new ReceiveScreen();
        s.Start();
        for (byte i = 0; i < 8; i++)
        {
            var key = ReceiveScreen.Key((byte)(30 + i), (ushort)(50000 + i));
            s.Feed(key, 300, 0.05 + i * 0.04);
            s.Name(key, $"Notebook-{i + 1}");
        }

        s.Refresh();
        s.Vm.Senders[0].IsExpanded = true;
        return s;
    }

    private static ReceiveScreen Montar(string nome) => nome switch
    {
        "parado" => Parado(),
        "vazio" => Vazio(),
        "ativo" => Ativo(),
        "ocioso" => Ocioso(),
        "desconectado" => Desconectado(),
        "erro" => Erro(),
        "microfone-mudo" => Microfone(MicrophoneFailureReason.None, true),
        "microfone-sem-acesso" => Microfone(MicrophoneFailureReason.AccessDenied, false),
        "microfone-desconectado" => Microfone(MicrophoneFailureReason.DeviceUnavailable, false),
        "microfone-falha" => Microfone(MicrophoneFailureReason.Other, false),
        "oito-emissores" => Oito(),
        _ => throw new ArgumentOutOfRangeException(nameof(nome)),
    };

    [Theory]
    [InlineData("parado")]
    [InlineData("vazio")]
    [InlineData("ativo")]
    [InlineData("ocioso")]
    [InlineData("desconectado")]
    [InlineData("erro")]
    [InlineData("microfone-mudo")]
    [InlineData("microfone-sem-acesso")]
    [InlineData("microfone-desconectado")]
    [InlineData("microfone-falha")]
    [InlineData("oito-emissores")]
    public void Monta_e_desenha_o_estado_nas_tres_larguras_e_nos_dois_temas(string nome)
    {
        using var screen = Ui.Run(() => Montar(nome));
        foreach (var escuro in new[] { true, false })
        {
            Ui.SetTheme(escuro);
            foreach (var largura in Widths)
            {
                var arquivo = OutDir is null ? null : Path.Combine(OutDir, $"receber-{nome}-{(escuro ? "escuro" : "claro")}-{largura}.png");
                Ui.Run(() => ReceiveScreen.Render(screen, largura, arquivo));
                if (arquivo is not null) Assert.True(new FileInfo(arquivo).Length > 2000, $"{arquivo} saiu vazio");
            }
        }

        Ui.SetTheme(true);
    }
}
