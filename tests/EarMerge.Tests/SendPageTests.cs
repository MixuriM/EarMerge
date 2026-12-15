using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EarMerge.App.Controls;
using EarMerge.App.ViewModels;
using EarMerge.App.Views;
using EarMerge.Core;
using Wpf.Ui.Controls;
using Button = Wpf.Ui.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;

namespace EarMerge.Tests;

// Tela Enviar (Etapa 6, parte 3a, ETAPAS 5 e 6): acessibilidade pelos AutomationPeers, foco e Esc dos diálogos, temporizador só com a página visível e renderização dos estados do mockup
// em escuro e claro (PNG só com EARMERGE_RENDER_DIR, fora do repositório). Nenhum teste abre áudio nem altera o mudo real.
[Collection("Interface")]
public class SendPageTests
{
    private static readonly string? OutDir = Environment.GetEnvironmentVariable("EARMERGE_RENDER_DIR");

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T t) yield return t;
            foreach (var d in Descendants<T>(child)) yield return d;
        }
    }

    private static (SendPage Page, Border Host, HwndSource Source) Mount(SendRig rig, double width)
    {
        var page = new SendPage { DataContext = rig.Vm };
        var host = new Border { Width = width, Child = page };
        host.SetResourceReference(Border.BackgroundProperty, "ApplicationBackgroundBrush");
        var source = ReceiveScreen.Attach(host);
        ReceiveScreen.Measure(host, width);
        ReceiveScreen.Pump(200);
        ReceiveScreen.Measure(host, width);
        return (page, host, source);
    }

    private static void Com(Func<SendRig> build, Action<SendRig, SendPage> test)
    {
        using var rig = Ui.Run(build);
        Ui.Run(() =>
        {
            var (page, _, source) = Mount(rig, 1000);
            using (source) test(rig, page);
        });
    }

    private static SendRig Vazio() => new();

    private static SendRig Enviando()
    {
        var rig = new SendRig();
        rig.StartAsync().GetAwaiter().GetResult();
        var samples = new float[240 * 2 * 20];
        Array.Fill(samples, 0.4f);
        rig.Rig.Captures[0].Raise(samples);
        rig.ControlEcho();
        rig.Vm.Refresh();
        return rig;
    }

    // Acessibilidade -------------------------------------------------------------------------------------------------

    [Fact]
    public void Campos_botoes_e_medidores_tem_os_nomes_acessiveis_da_etapa_5()
    {
        Com(Vazio, (rig, page) =>
        {
            var nomes = Descendants<FrameworkElement>(page).Select(AutomationProperties.GetName).Where(n => n.Length > 0).ToList();
            foreach (var esperado in new[] { "IP do receptor", "Porta UDP", "Nível do áudio capturado", "Ativar microfone" })
                Assert.Contains(esperado, nomes.Concat(Descendants<Button>(page).Select(b => b.Content?.ToString() ?? "")));

            var botao = Descendants<StartStopButton>(page).Single();
            var peer = UIElementAutomationPeer.CreatePeerForElement(Descendants<Button>(botao).Single());
            Assert.Equal("Iniciar envio", peer.GetName());
        });
    }

    [Fact]
    public void Sem_ip_o_botao_iniciar_esta_desabilitado_e_o_ativar_microfone_tambem()
    {
        Com(Vazio, (rig, page) =>
        {
            var iniciar = Descendants<Button>(Descendants<StartStopButton>(page).Single()).Single();
            Assert.False(iniciar.IsEnabled);
            var ativar = Descendants<Button>(page).Single(b => (b.Content as string) == "Ativar microfone");
            Assert.False(ativar.IsEnabled);
            Assert.True(Descendants<TextBlock>(page).First(t => t.Text == "Como conectar").IsVisible);
        });
    }

    [Fact]
    public void Campos_ficam_desabilitados_enquanto_envia_e_o_botao_vira_parar()
    {
        Com(Enviando, (rig, page) =>
        {
            ReceiveScreen.Pump(50);
            var caixas = Descendants<Wpf.Ui.Controls.TextBox>(page).ToList();
            Assert.Equal(2, caixas.Count);
            Assert.All(caixas, c => Assert.False(c.IsEnabled));
            var peer = UIElementAutomationPeer.CreatePeerForElement(Descendants<Button>(Descendants<StartStopButton>(page).Single()).Single());
            Assert.Equal("Parar envio", peer.GetName());
            Assert.False(Descendants<TextBlock>(page).First(t => t.Text == "Como conectar").IsVisible, "o cartão Como conectar some ao iniciar");
        });
    }

    [Fact]
    public void Titulo_e_blocos_tem_nivel_de_cabecalho()
    {
        Com(Vazio, (_, page) =>
        {
            var titulos = Descendants<TextBlock>(page).Where(t => AutomationProperties.GetHeadingLevel(t) != AutomationHeadingLevel.None).Select(t => t.Text).ToList();
            Assert.Contains("Enviar", titulos);
            Assert.Contains("Destino", titulos);
            Assert.Contains("Áudio capturado deste dispositivo", titulos);
            Assert.Contains("Microfone do receptor neste dispositivo", titulos);
        });
    }

    [Fact]
    public void Ordem_de_tabulacao_e_a_visual_botao_ip_porta_microfone()
    {
        Com(Enviando, (rig, page) =>
        {
            // Sem TabIndex nem painel de tabulação própria: a ordem é a da árvore visual. Conferimos que a ordem dos controles focalizáveis da página segue botão, IP, porta, microfone.
            var focaveis = Descendants<Control>(page).Where(c => c.Focusable && c.IsTabStop && c is Button or Wpf.Ui.Controls.TextBox).ToList();
            var nomes = focaveis.Select(c => c is Button b ? b.Content?.ToString() : AutomationProperties.GetName(c)).ToList();
            Assert.True(nomes.IndexOf("Parar envio") < nomes.IndexOf("IP do receptor"));
            Assert.True(nomes.IndexOf("IP do receptor") < nomes.IndexOf("Porta UDP"));
            Assert.True(nomes.IndexOf("Porta UDP") < nomes.IndexOf("Ativar microfone"));
        });
    }

    [Fact]
    public void Temporizador_so_roda_com_a_pagina_visivel()
    {
        using var rig = Ui.Run(Vazio);
        Ui.Run(() =>
        {
            var (page, host, source) = Mount(rig, 1000);
            using (source)
            {
                Assert.True(page.IsRefreshing);
                page.Visibility = Visibility.Collapsed;
                ReceiveScreen.Measure(host, 1000);
                Assert.False(page.IsRefreshing);
                page.Visibility = Visibility.Visible;
                ReceiveScreen.Measure(host, 1000);
                Assert.True(page.IsRefreshing);
            }
        });
    }

    // Diálogos ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void Dialogo_tem_o_foco_inicial_no_botao_seguro_e_esc_e_enter_dao_o_seguro()
    {
        Ui.Run(() =>
        {
            var dialog = new ConfirmDialog("Sair do EarMerge?", "texto", "Sair e devolver o som", "Continuar enviando");
            try
            {
                dialog.WindowStartupLocation = WindowStartupLocation.Manual;
                dialog.Left = -32000;
                dialog.Top = -32000;
                dialog.ShowActivated = false;
                dialog.Show();
                ReceiveScreen.Pump(200);
                var seguro = (Button)dialog.FindName("SafeButton")!;
                var acao = (Button)dialog.FindName("ActionButton")!;
                Assert.Equal("Continuar enviando", seguro.Content);
                Assert.Equal("Sair e devolver o som", acao.Content);
                Assert.True(seguro.IsCancel && seguro.IsDefault, "o botão seguro deve ser o de Esc e de Enter");
                Assert.False(acao.IsCancel || acao.IsDefault);
                Assert.Same(seguro, FocusManager.GetFocusedElement(dialog) ?? Keyboard.FocusedElement);
                Assert.False(dialog.ActionChosen);
            }
            finally
            {
                dialog.Close();
            }
        });
    }

    [Fact]
    public void Dialogo_tem_a_altura_do_conteudo_sem_espaco_vazio_embaixo()
    {
        Ui.Run(() =>
        {
            var dialog = new ConfirmDialog("Sair do EarMerge?", "O envio está ativo. Ao sair, o EarMerge para de enviar e devolve o som deste dispositivo (tira o mudo).", "Sair e devolver o som", "Continuar enviando");
            try
            {
                dialog.WindowStartupLocation = WindowStartupLocation.Manual;
                dialog.Left = -32000;
                dialog.Top = -32000;
                dialog.ShowActivated = false;
                dialog.Show();
                ReceiveScreen.Pump(200);
                var conteudo = (FrameworkElement)dialog.Content;
                Assert.True(dialog.ActualHeight <= conteudo.DesiredSize.Height + 60, $"janela {dialog.ActualHeight}, conteúdo {conteudo.DesiredSize.Height}");
            }
            finally
            {
                dialog.Close();
            }
        });
    }

    [Fact]
    public void Dialogo_sem_dono_nao_escolhe_a_acao()
    {
        Assert.False(Ui.Run(() => ConfirmDialog.ShowChoice(null, "t", "m", "a", "s")));
    }

    // Renderização -----------------------------------------------------------------------------------------------------

    private static void Render(string nome, Func<SendRig> build, bool dark, double width = 1000, Action<SendRig>? depois = null)
    {
        Ui.SetTheme(dark);
        try
        {
            using var rig = Ui.Run(build);
            Ui.Run(() =>
            {
                var (page, host, source) = Mount(rig, width);
                using (source)
                {
                    depois?.Invoke(rig);
                    rig.Vm.Refresh();
                    ReceiveScreen.Pump(100);
                    ReceiveScreen.Measure(host, width);
                    Assert.True(host.ActualHeight > 100, "a página não mediu");
                    if (OutDir is null) return;
                    var height = Math.Max(1, Math.Ceiling(host.ActualHeight));
                    var bitmap = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(host);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    var path = Path.Combine(OutDir, $"enviar-{nome}-{(dark ? "escuro" : "claro")}-{width}.png");
                    Directory.CreateDirectory(OutDir);
                    using var stream = File.Create(path);
                    encoder.Save(stream);
                }
            });
        }
        finally
        {
            Ui.SetTheme(true);
        }
    }

    private static SendRig Estado(string nome)
    {
        var rig = new SendRig(withCable: nome != "sem-cabo");
        if (nome == "vazio") return rig;
        if (nome == "erro-validacao")
        {
            rig.Vm.AddressText = "192.168.0";
            rig.Vm.PortText = "70000";
            return rig;
        }

        rig.StartAsync().GetAwaiter().GetResult();
        var som = new float[240 * 2 * 20];
        Array.Fill(som, 0.4f);
        switch (nome)
        {
            case "ativo":
                rig.Rig.Captures[0].Raise(som);
                rig.ControlEcho();
                break;
            case "ocioso":
                rig.Rig.Captures[0].Raise(new float[240 * 2 * (SilenceDetector.DefaultSilentBlocksToIdle + 4)]);
                rig.ControlEcho();
                rig.Vm.Refresh();
                rig.Advance(11.5);
                break;
            case "desconectado":
                rig.Rig.Captures[0].Raise(som);
                for (var i = 0; i < RttTracker.MissedPingsBeforeReset; i++) rig.Rig.Session.Rtt!.OnPingSent();
                break;
            case "erro":
                rig.Rig.Captures[0].Raise(som);
                rig.Rig.Captures[0].Fail(new InvalidOperationException("fone saiu"));
                break;
            case "microfone-transmitindo":
                rig.Rig.Captures[0].Raise(som);
                rig.ControlEcho();
                rig.Vm.ToggleMicrophoneCommand.ExecuteAsync(null).GetAwaiter().GetResult();
                rig.Rig.Playbacks[0].Level = new Level(0.4f, 0.2f);
                rig.PcSendsMicrophone();
                break;
            case "microfone-aguardando":
                rig.ControlEcho();
                rig.Vm.ToggleMicrophoneCommand.ExecuteAsync(null).GetAwaiter().GetResult();
                break;
            case "laco":
                rig.ControlEcho();
                rig.Vm.ToggleMicrophoneCommand.ExecuteAsync(null).GetAwaiter().GetResult();
                rig.Rig.Playbacks[0].Decision = CableReturnDecision.RefusedLoop;
                rig.Rig.Playbacks[0].OutputState = null;
                break;
            case "saida-parada":
                rig.ControlEcho();
                rig.Vm.ToggleMicrophoneCommand.ExecuteAsync(null).GetAwaiter().GetResult();
                rig.Rig.Playbacks[0].OutputState = OutputState.NoOutput;
                rig.Advance(SendViewModel.OutputGraceSeconds + 0.5);
                break;
            case "sem-cabo":
                rig.ControlEcho();
                rig.Vm.AddressText = "127.0.0.1";
                rig.DialogAnswer = false;
                rig.Vm.ToggleMicrophoneCommand.ExecuteAsync(null).GetAwaiter().GetResult();
                break;
        }

        rig.Vm.Refresh();
        return rig;
    }

    public static IEnumerable<object[]> Estados() => new[]
    {
        "vazio", "erro-validacao", "ativo", "ocioso", "desconectado", "erro", "microfone-aguardando", "microfone-transmitindo", "laco", "saida-parada", "sem-cabo",
    }.SelectMany(e => new[] { new object[] { e, true }, new object[] { e, false } });

    [Theory]
    [MemberData(nameof(Estados))]
    public void Estado_monta_em_escuro_e_claro_nas_tres_larguras(string estado, bool escuro)
    {
        foreach (var largura in new double[] { 720, 900, 1000 })
            Render(estado, () => Estado(estado), escuro, largura);
    }
}
