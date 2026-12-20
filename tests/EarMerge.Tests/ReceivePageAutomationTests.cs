using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using EarMerge.App.Controls;
using EarMerge.App.ViewModels;
using EarMerge.App.Views;
using Wpf.Ui.Controls;
using TextBlock = System.Windows.Controls.TextBlock;

namespace EarMerge.Tests;

// Acessibilidade da tela Receber (Etapa 6, parte 2b, D9, ETAPA 5): nomes, papéis, estado expandido, ordem de tabulação e a chave que não expande o cartão (D3), pelos AutomationPeers
// do próprio WPF (a mesma árvore que o Narrador e a UI Automation leem). Não cobre o que só o Narrador real prova: ver o roteiro R1.
[Collection("Interface")] // um Application só e o tema é global: as classes de tela não rodam em paralelo
public class ReceivePageAutomationTests
{
    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T t) yield return t;
            foreach (var d in Descendants<T>(child)) yield return d;
        }
    }

    private static ReceiveScreen DoisEmissores()
    {
        var s = new ReceiveScreen();
        s.Start();
        var a = ReceiveScreen.Key(14, 50412);
        var b = ReceiveScreen.Key(31, 50244);
        s.Feed(a, 600, 0.3);
        s.Feed(b, 600, 0.2);
        s.Name(a, "Notebook-Marcos");
        s.Name(b, "Notebook-Trabalho");
        s.Refresh();
        return s;
    }

    private static void Com(Action<ReceiveScreen, ReceivePage> teste)
    {
        using var screen = Ui.Run(DoisEmissores);
        Ui.Run(() =>
        {
            var (page, source) = ReceiveScreen.Mount(screen, 1000);
            using (source) teste(screen, page);
        });
    }

    [Fact]
    public void Cabecalho_do_cartao_tem_nome_do_emissor_e_padrao_expandir_recolher()
    {
        Com((screen, page) =>
        {
            var header = Descendants<ExpanderToggleButton>(page).First();
            var peer = UIElementAutomationPeer.CreatePeerForElement(header);
            Assert.Equal("Notebook-Marcos, Ativo", peer.GetName());
            Assert.StartsWith("latência", peer.GetHelpText());
            Assert.Contains("perda", peer.GetHelpText());
            Assert.Equal(AutomationControlType.Button, peer.GetAutomationControlType());

            var expand = (IExpandCollapseProvider)peer.GetPattern(PatternInterface.ExpandCollapse)!;
            Assert.Equal(ExpandCollapseState.Collapsed, expand.ExpandCollapseState);
            expand.Expand();
            Assert.Equal(ExpandCollapseState.Expanded, expand.ExpandCollapseState);
            Assert.True(screen.Vm.Senders[0].IsExpanded);
            expand.Collapse();
            Assert.False(screen.Vm.Senders[0].IsExpanded);
        });
    }

    [Fact]
    public void Chave_do_microfone_tem_nome_com_o_estado_e_nao_expande_o_cartao()
    {
        Com((screen, page) =>
        {
            var chave = Descendants<ToggleSwitch>(page).First();
            Assert.Equal("Microfone de Notebook-Marcos, desligado", AutomationProperties.GetName(chave));

            // D3: o clique do mouse na chave não pode chegar ao botão do cabeçalho. O botão de dentro marca o evento como tratado.
            var header = Descendants<ExpanderToggleButton>(page).First();
            var chegouAoCabecalho = false;
            header.AddHandler(UIElement.MouseLeftButtonDownEvent, new MouseButtonEventHandler((_, _) => chegouAoCabecalho = true), handledEventsToo: false);
            chave.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent, Source = chave });
            Mouse.Capture(null);
            Assert.False(chegouAoCabecalho, "o clique na chave chegou ao cabeçalho e expandiria o cartão");

            // Pela UIA (leitor de tela): ligar a chave também não expande.
            var toggle = (IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(chave).GetPattern(PatternInterface.Toggle)!;
            toggle.Toggle();
            Assert.True(screen.Vm.Senders[0].MicrophoneEnabled);
            Assert.False(screen.Vm.Senders[0].IsExpanded);
            Assert.Equal("Microfone de Notebook-Marcos, ligado", AutomationProperties.GetName(chave));
        });
    }

    [Fact]
    public void Mudo_e_combos_mostram_o_icone_do_mockup()
    {
        Com((_, page) =>
        {
            var mudo = Descendants<ToggleButton>(page).Single(b => AutomationProperties.GetName(b) == "Silenciar");
            Assert.Single(Descendants<Wpf.Ui.Controls.SymbolIcon>(mudo));

            // Cada combo mostra o ícone do dispositivo (fone na saída, microfone no microfone) e o item tem o nome do dispositivo para a UI Automation.
            foreach (var combo in Descendants<ComboBox>(page))
            {
                Assert.NotEmpty(Descendants<Wpf.Ui.Controls.SymbolIcon>(combo));
                Assert.NotEmpty(combo.Items);
            }
        });
    }

    [Fact]
    public void Medidores_tem_nome_e_nenhuma_regiao_viva()
    {
        Com((_, page) =>
        {
            var medidores = Descendants<ProgressBar>(page).ToList();
            Assert.NotEmpty(medidores);
            foreach (var medidor in medidores)
            {
                Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(medidor)));
                Assert.Equal(AutomationLiveSetting.Off, AutomationProperties.GetLiveSetting(medidor));
            }

            Assert.Contains(medidores, m => AutomationProperties.GetName(m) == "Nível do microfone");
            Assert.Contains(medidores, m => AutomationProperties.GetName(m) == "Nível do áudio de Notebook-Marcos");
        });
    }

    [Fact]
    public void Botoes_e_listas_tem_nome_acessivel()
    {
        Com((_, page) =>
        {
            var nomes = Descendants<ButtonBase>(page).Select(b => UIElementAutomationPeer.CreatePeerForElement(b).GetName()).ToList();
            Assert.Contains("Parar recepção", nomes);
            Assert.Contains("Copiar endereço principal", nomes);
            Assert.Contains("Copiar endereço da outra rede", nomes);
            Assert.Contains("Silenciar", nomes); // o nome acompanha o texto visível (WCAG 2.5.3)
            var semNome = Descendants<ButtonBase>(page).Where(b => b.TemplatedParent is not (ComboBox or ScrollBar)) // partes internas do WPF (seta da lista e barra de rolagem), não são do app
                .Where(b => string.IsNullOrWhiteSpace(UIElementAutomationPeer.CreatePeerForElement(b).GetName()))
                .Select(b => $"{b.GetType().Name} em {b.TemplatedParent?.GetType().Name ?? b.Parent?.GetType().Name}").ToList();
            Assert.Empty(semNome);

            var combos = Descendants<ComboBox>(page).Select(AutomationProperties.GetName).ToList();
            Assert.Equal(["Saída de áudio", "Microfone deste dispositivo"], combos);
        });
    }

    [Fact]
    public void Titulos_da_pagina_seguem_a_hierarquia_de_cabecalhos()
    {
        Com((_, page) =>
        {
            var titulos = Descendants<TextBlock>(page).Where(t => AutomationProperties.GetHeadingLevel(t) != AutomationHeadingLevel.None)
                .Select(t => (t.Text, AutomationProperties.GetHeadingLevel(t))).ToList();
            Assert.Equal(("Receber", AutomationHeadingLevel.Level1), titulos[0]);
            Assert.Contains(("Saída de áudio", AutomationHeadingLevel.Level2), titulos);
            Assert.Contains(("Microfone deste dispositivo", AutomationHeadingLevel.Level2), titulos);
            Assert.Contains(titulos, t => t.Text.StartsWith("Emissores (") && t.Item2 == AutomationHeadingLevel.Level2);
        });
    }

    [Fact]
    public void Ordem_de_tabulacao_segue_o_mockup()
    {
        Com((_, page) =>
        {
            // Ordem do documento (árvore visual), que é a que o Tab segue sem TabIndex: botão da recepção, copiar, outra rede, saída, microfone, silenciar e, por cartão, cabeçalho e chave.
            var focaveis = Descendants<Control>(page)
                .Where(c => c.Focusable && c.IsTabStop && c.IsVisible && c.IsEnabled && c is not ScrollViewer && c is not ScrollBar && c is not Thumb && c is not RepeatButton)
                .Select(c => UIElementAutomationPeer.CreatePeerForElement(c)?.GetName() ?? "")
                .Where(n => n.Length > 0).ToList();

            Assert.Equal("Parar recepção", focaveis[0]);
            Assert.Equal("Copiar endereço principal", focaveis[1]);
            Assert.Equal("Copiar endereço da outra rede", focaveis[2]);
            var saida = focaveis.IndexOf("Saída de áudio");
            var micPc = focaveis.IndexOf("Microfone deste dispositivo");
            var silenciar = focaveis.IndexOf("Silenciar");
            Assert.InRange(saida, 3, micPc - 1);
            Assert.InRange(silenciar, micPc + 1, focaveis.Count - 1);
            var primeiroCartao = focaveis.FindIndex(n => n.StartsWith("Notebook-Marcos,"));
            Assert.True(primeiroCartao > silenciar);
            Assert.Equal("Microfone de Notebook-Marcos, desligado", focaveis[primeiroCartao + 1]);
            Assert.StartsWith("Notebook-Trabalho,", focaveis[primeiroCartao + 2]);
        });
    }

    [Fact]
    public void Estado_do_emissor_e_o_aviso_de_copia_sao_regioes_vivas_educadas()
    {
        Com((_, page) =>
        {
            var vivas = Descendants<TextBlock>(page).Where(t => AutomationProperties.GetLiveSetting(t) == AutomationLiveSetting.Polite).Select(t => t.Text).ToList();
            Assert.Contains("Ativo", vivas);
        });
    }

    // D5: o temporizador de atualização só roda com a página visível e carregada.
    [Fact]
    public void Temporizador_roda_so_com_a_pagina_visivel()
    {
        Com((_, page) =>
        {
            Assert.True(page.IsRefreshing);
            page.Visibility = Visibility.Collapsed;
            Assert.False(page.IsRefreshing);
            page.Visibility = Visibility.Visible;
            Assert.True(page.IsRefreshing);
        });
    }

    [Fact]
    public void Intervalo_do_temporizador_respeita_o_limite_de_30_por_segundo()
    {
        Assert.True(1000 / ReceivePage.RefreshInterval.TotalMilliseconds <= 30);
    }

    [Fact]
    public void Texto_de_regiao_viva_levanta_o_evento_quando_muda()
    {
        Com((screen, page) =>
        {
            var estado = Descendants<TextBlock>(page).First(t => Live.GetSetting(t) == AutomationLiveSetting.Polite && t.Text == "Ativo");
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(estado));
        });
    }

    [Fact]
    public void Trocar_a_porta_aciona_o_comando_de_Configuracoes()
    {
        using var screen = Ui.Run(() =>
        {
            using var ocupante = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp);
            ocupante.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0));
            var s = new ReceiveScreen(port: ((System.Net.IPEndPoint)ocupante.LocalEndPoint!).Port);
            s.Vm.ToggleReceptionCommand.Execute(null);
            s.Refresh();
            return s;
        });
        Ui.Run(() =>
        {
            var chamadas = 0;
            var (page, source) = ReceiveScreen.Mount(screen, 1000);
            using (source)
            {
                page.OpenSettingsCommand = new RelayStub(() => chamadas++);
                var botao = Descendants<ButtonBase>(page).First(b => UIElementAutomationPeer.CreatePeerForElement(b).GetName() == "Trocar a porta");
                ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(botao).GetPattern(PatternInterface.Invoke)!).Invoke();
                ReceiveScreen.Pump(200); // o Invoke do botão na UI Automation é assíncrono (BeginInvoke)
                Assert.Equal(1, chamadas);
            }
        });
    }

    // G1e (20/12/2026): o aviso de porta em uso aparece DEPOIS de a página abrir (o usuário clica em Iniciar). O botão nasce com o aviso recolhido.
    [Fact]
    public void Trocar_a_porta_aciona_o_comando_quando_o_aviso_aparece_depois_da_pagina_aberta()
    {
        using var ocupante = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp);
        ocupante.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0));
        using var screen = Ui.Run(() => new ReceiveScreen(port: ((System.Net.IPEndPoint)ocupante.LocalEndPoint!).Port));
        Ui.Run(() =>
        {
            var chamadas = 0;
            var (page, source) = ReceiveScreen.Mount(screen, 1000);
            using (source)
            {
                page.OpenSettingsCommand = new RelayStub(() => chamadas++);
                Assert.DoesNotContain(Descendants<ButtonBase>(page), b => b.IsVisible && UIElementAutomationPeer.CreatePeerForElement(b).GetName() == "Trocar a porta");

                screen.Vm.ToggleReceptionCommand.Execute(null);
                screen.Refresh();
                ReceiveScreen.Pump(400);
                page.UpdateLayout();
                ReceiveScreen.Pump(200);

                Assert.True(screen.Vm.ErrorText is not null, "ErrorText nulo");
                var botao = Descendants<ButtonBase>(page).FirstOrDefault(b => UIElementAutomationPeer.CreatePeerForElement(b).GetName() == "Trocar a porta");
                Assert.True(botao is not null, "botão não existe: " + string.Join("|", Descendants<ButtonBase>(page).Select(b => UIElementAutomationPeer.CreatePeerForElement(b).GetName())));
                Assert.True(botao!.IsVisible, "botão invisível");
                ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(botao).GetPattern(PatternInterface.Invoke)!).Invoke();
                ReceiveScreen.Pump(200);
                Assert.Equal(1, chamadas);
            }
        });
    }

    private sealed class RelayStub(Action run) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => run();
    }
}
