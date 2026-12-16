using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using EarMerge.App.Views;
using EarMerge.Core;
using Button = System.Windows.Controls.Button;

namespace EarMerge.Tests;

/// <summary>Sessões e repositório falsos da Home: nada abre áudio, mexe no mudo real, inicia processo nem grava no %APPDATA%.</summary>
internal sealed class HomeRig
{
    public readonly FakeSession Sender = new(), Receiver = new();
    public readonly List<string> Opened = [];
    public readonly FakeStore Store = new();
    public readonly SettingsService Settings;
    public readonly ShellViewModel Shell;
    public readonly HomeViewModel Home;
    public int? Receiving;
    public bool Sending;
    public readonly List<RoleSwitchPrompt> Asked = [];

    public HomeRig(string? site = null, bool confirma = true)
    {
        Settings = new SettingsService(Store, AppSettings.Defaults);
        Shell = new ShellViewModel(null, [], new Dictionary<AppRole, IRoleSession> { [AppRole.Sender] = Sender, [AppRole.Receiver] = Receiver }, p => { Asked.Add(p); return confirma; });
        Home = new HomeViewModel(Shell, Settings, () => Receiving, () => Sending, Opened.Add, site);
    }

    public sealed class FakeSession : IRoleSession
    {
        public bool IsActive { get; set; }
        public int Stops { get; private set; }

        public bool Stop()
        {
            Stops++;
            IsActive = false;
            return true;
        }
    }
}

/// <summary>
/// Home (Etapa 6, parte 3c, ETAPAS 4, 7 e 8): conteúdo, primeira tela sem rolagem em 720 por 440, nomes acessíveis, regiões vivas, ordem de tabulação, textos neutros, XAML sem cor escrita
/// e imagens em escuro e claro (PNG só com EARMERGE_RENDER_DIR, fora do repositório).
/// </summary>
[Collection("Interface")]
public class HomePageTests
{
    private static readonly string? OutDir = Environment.GetEnvironmentVariable("EARMERGE_RENDER_DIR");

    // Altura útil da página na janela mínima 720 por 440: 440 menos a barra de título (32) e a faixa da engrenagem (24 + 32 + 8).
    private const double MinimumPageHeight = 440 - 32 - 64;

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T t) yield return t;
            foreach (var d in Descendants<T>(child)) yield return d;
        }
    }

    private static void Com(Action<HomeRig, HomePage> test, double width = 1000, double? height = null, bool dark = true, Action<HomeRig>? prepare = null, string? site = null)
    {
        Ui.SetTheme(dark);
        var rig = new HomeRig(site);
        Ui.Run(() =>
        {
            prepare?.Invoke(rig);
            rig.Home.Refresh();
            var page = new HomePage { DataContext = rig.Home };
            var host = new Border { Width = width, Child = page };
            if (height is { } h) host.Height = h;
            host.SetResourceReference(Border.BackgroundProperty, "ApplicationBackgroundBrush");
            using var source = ReceiveScreen.Attach(host);
            Measure(host, width, height);
            ReceiveScreen.Pump(200);
            Measure(host, width, height);
            test(rig, page);
        });
    }

    private static void Measure(Border host, double width, double? height)
    {
        for (var pass = 0; pass < 3; pass++)
        {
            host.Measure(new Size(width, height ?? double.PositiveInfinity));
            host.Arrange(new Rect(0, 0, width, height ?? host.DesiredSize.Height));
            host.UpdateLayout();
        }
    }

    private static List<string> Textos(DependencyObject page) => Descendants<TextBlock>(page).Where(t => t.IsVisible).Select(t => t.Text).Where(t => t.Length > 0).ToList();

    private static List<string> Nomes(DependencyObject page) => Descendants<Control>(page).Select(c => AutomationProperties.GetName(c)).Where(n => n.Length > 0).ToList();

    private static Button Cartao(HomePage page, string nome) => Descendants<Button>(page).Single(b => AutomationProperties.GetName(b) == nome);

    // Conteúdo ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Mostra_o_conteudo_fixo_do_mockup()
    {
        Com((_, page) =>
        {
            var textos = Textos(page);
            string[] esperado =
            [
                "Junta o som de vários computadores em um único fone.", "Enviar", "Receber",
                "Este computador manda o som dele para o computador que tem o fone.", "Este computador toca, no fone dele, o som que chega dos outros.",
                "Mostrar esta tela ao abrir", "Como funciona", "No computador do fone, escolha Receber", "No outro computador, escolha Enviar", "Ouça tudo em um fone",
                "Antes de começar", "Os dois computadores na mesma rede", "Microfone de retorno", "Opcional", "Se não conectar", "Firewall do computador que recebe",
                "A mesma porta nos dois computadores", "Links",
            ];
            foreach (var texto in esperado) Assert.Contains(texto, textos);
            Assert.Contains(textos, t => t.Contains($"({PacketHeader.DefaultPort} por padrão)") && t.Contains("perfil de rede Privado") && t.Contains("pede administrador"));
            Assert.DoesNotContain(textos, t => t.Contains("Windows 10") || t.Contains("build")); // sem linha de Windows: o app já checa a versão ao abrir
        });
    }

    [Fact]
    public void Sem_endereco_do_site_o_botao_nao_existe_e_com_ele_aparece()
    {
        Com((_, page) =>
        {
            Assert.DoesNotContain("Abrir o site do EarMerge", Nomes(page).Where(n => Descendants<Control>(page).Any(c => c.IsVisible && AutomationProperties.GetName(c) == n)));
            Assert.Contains("Abrir o GitHub", Nomes(page));
        });
        Com((_, page) =>
        {
            Assert.Contains(Descendants<Control>(page), c => c.IsVisible && AutomationProperties.GetName(c) == "Abrir o site do EarMerge" && c.IsEnabled);
        }, site: "https://exemplo.invalid/earmerge");
    }

    [Fact]
    public void Nenhum_texto_de_tela_usa_PC_nem_notebook()
    {
        Com((_, page) =>
        {
            var tudo = Textos(page).Concat(Nomes(page));
            Assert.DoesNotContain(tudo, t => Regex.IsMatch(t, @"\bPC\b|notebook", RegexOptions.IgnoreCase));
        });
    }

    [Fact]
    public void Xaml_da_Home_nao_tem_cor_escrita()
    {
        var raiz = AppDomain.CurrentDomain.BaseDirectory;
        while (raiz is not null && !File.Exists(Path.Combine(raiz, "EarMerge.sln"))) raiz = Path.GetDirectoryName(raiz);
        Assert.NotNull(raiz);
        foreach (var arquivo in new[] { "src/EarMerge.App/Views/HomePage.xaml" })
        {
            var texto = File.ReadAllText(Path.Combine(raiz, arquivo));
            Assert.DoesNotMatch(@"=""#[0-9A-Fa-f]{3,8}""", texto);
            Assert.DoesNotMatch(@"FontFamily=""", texto);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Recursos_da_Home_existem_nos_dois_temas(bool escuro)
    {
        Ui.SetTheme(escuro);
        Ui.Run(() =>
        {
            foreach (var chave in new[] { "HomeLogo", "HomeCardHoverOverlayBrush", "HomeCardPressedOverlayBrush", "HomeIconTileBrush", "AccentFillColorDefaultBrush", "StateActiveBrush" })
                Assert.NotNull(Application.Current.TryFindResource(chave));
            var logo = (BitmapImage)Application.Current.FindResource("HomeLogo");
            Assert.EndsWith(escuro ? "earmerge-horizontal-escuro.png" : "earmerge-horizontal-claro.png", logo.UriSource.ToString());
            Assert.True(logo.PixelWidth > 0);
        });
    }

    // Primeira tela ---------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(720, false)]
    [InlineData(720, true)]
    [InlineData(900, false)]
    [InlineData(1000, false)]
    public void Primeira_tela_tem_logo_frase_cartoes_e_caixa_sem_rolagem_na_janela_minima(double largura, bool sessaoAtiva)
    {
        Com((_, page) =>
        {
            var caixa = Descendants<CheckBox>(page).Single();
            var fundo = caixa.TransformToAncestor(page).TransformBounds(new Rect(0, 0, caixa.ActualWidth, caixa.ActualHeight)).Bottom;
            Assert.True(fundo <= MinimumPageHeight, $"a caixa termina em {fundo:0} px e a janela mínima dá {MinimumPageHeight:0}");
            Assert.True(Cartao(page, "Escolher Enviar").ActualWidth > 0);
        }, width: largura, height: MinimumPageHeight, prepare: sessaoAtiva ? rig =>
        {
            rig.Receiver.IsActive = true;
            rig.Receiving = 2;
        } : null);
    }

    // Cartões e estados -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Clicar_no_cartao_escolhe_o_papel_pelo_leitor_de_tela()
    {
        Com((rig, page) =>
        {
            var peer = UIElementAutomationPeer.CreatePeerForElement(Cartao(page, "Escolher Receber"));
            Assert.Equal(AutomationControlType.Button, peer.GetAutomationControlType());
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            ReceiveScreen.Pump(100); // o Invoke do botão só enfileira o clique

            Assert.Equal(ShellPage.Receive, rig.Shell.Page);
        });
    }

    [Fact]
    public void Cartoes_tem_nome_acessivel_foco_de_teclado_e_estilo_proprio()
    {
        Com((_, page) =>
        {
            foreach (var nome in new[] { "Escolher Enviar", "Escolher Receber" })
            {
                var cartao = Cartao(page, nome);
                Assert.True(cartao.Focusable && cartao.IsTabStop);
                Assert.Equal("HomeCardFocusRing", Application.Current.Resources.MergedDictionaries.SelectMany(d => d.Keys.Cast<object>().Where(k => ReferenceEquals(d[k], cartao.FocusVisualStyle)).Select(k => k.ToString())).FirstOrDefault());
                Assert.Equal(nome, UIElementAutomationPeer.CreatePeerForElement(cartao).GetName());
            }
        });
    }

    [Fact]
    public void Recepcao_ativa_mostra_o_estado_no_Receber_e_o_aviso_no_Enviar_como_regioes_vivas_educadas()
    {
        Com((_, page) =>
        {
            var textos = Textos(page);
            Assert.Contains("Recebendo: 2 emissores", textos);
            Assert.Contains("Escolher aqui encerra a recepção (pede confirmação).", textos);
            foreach (var texto in new[] { "Recebendo: 2 emissores", "Escolher aqui encerra a recepção (pede confirmação)." })
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(Descendants<TextBlock>(page).Single(t => t.Text == texto)));
            Assert.DoesNotContain("Enviando áudio", textos);
        }, prepare: rig =>
        {
            rig.Receiver.IsActive = true;
            rig.Receiving = 2;
        });
    }

    [Fact]
    public void Envio_ativo_mostra_Enviando_audio_no_Enviar_e_o_aviso_no_Receber()
    {
        Com((_, page) =>
        {
            var textos = Textos(page);
            Assert.Contains("Enviando áudio", textos);
            Assert.Contains("Escolher aqui encerra o envio (pede confirmação).", textos);
            Assert.DoesNotContain(textos, t => t.StartsWith("Recebendo:"));
        }, prepare: rig =>
        {
            rig.Sender.IsActive = true;
            rig.Sending = true;
        });
    }

    [Fact]
    public void Estado_do_cartao_muda_quando_a_sessao_comeca_com_a_pagina_aberta()
    {
        Com((rig, page) =>
        {
            Assert.DoesNotContain(Textos(page), t => t.StartsWith("Recebendo:"));

            rig.Receiver.IsActive = true;
            rig.Receiving = 1;
            rig.Home.Refresh();
            ReceiveScreen.Pump(50);

            Assert.Contains("Recebendo: 1 emissor", Textos(page));
        });
    }

    // Caixa, tabulação e links ------------------------------------------------------------------------------------------------

    [Fact]
    public void Caixa_tem_nome_acessivel_e_grava_a_opcao_nas_configuracoes()
    {
        Com((rig, page) =>
        {
            var caixa = Descendants<CheckBox>(page).Single();
            Assert.True(caixa.IsChecked);
            Assert.Equal("Mostrar esta tela ao abrir", UIElementAutomationPeer.CreatePeerForElement(caixa).GetName());

            caixa.IsChecked = false;

            Assert.False(rig.Settings.Current.ShowHomeOnStart);
        });
    }

    [Fact]
    public void Ordem_de_tabulacao_e_cartoes_caixa_e_botoes_de_link_sem_armadilha()
    {
        Com((_, page) =>
        {
            var ordem = Descendants<Control>(page)
                .Where(c => c.Focusable && c.IsTabStop && c.IsVisible && c is Button or CheckBox)
                .Select(c => AutomationProperties.GetName(c))
                .ToList();

            Assert.Equal(["Escolher Enviar", "Escolher Receber", "Mostrar esta tela ao abrir", "Abrir página do VB-Cable", "Abrir o GitHub", "Relatar um problema"], ordem);
            Assert.All(Descendants<Control>(page).Where(c => c.IsVisible), c => Assert.NotEqual(KeyboardNavigationMode.None, KeyboardNavigation.GetTabNavigation(c)));
        });
    }

    [Fact]
    public void Botoes_de_link_chamam_so_o_lancador_injetado_com_https()
    {
        Com((rig, page) =>
        {
            foreach (var nome in new[] { "Abrir página do VB-Cable", "Abrir o GitHub", "Relatar um problema" })
            {
                var botao = Descendants<Control>(page).Single(c => AutomationProperties.GetName(c) == nome);
                ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(botao).GetPattern(PatternInterface.Invoke)).Invoke();
            }

            ReceiveScreen.Pump(100); // o Invoke do botão só enfileira o clique

            Assert.Equal([VirtualCable.OfficialPage, ProjectLinks.Repository, ProjectLinks.Issues], rig.Opened);
        });
    }

    [Fact]
    public void Titulos_de_secao_tem_nivel_de_cabecalho_e_a_area_de_clique_tem_24_px()
    {
        Com((_, page) =>
        {
            foreach (var titulo in new[] { "Como funciona", "Antes de começar", "Se não conectar", "Links" })
                Assert.Equal(AutomationHeadingLevel.Level2, AutomationProperties.GetHeadingLevel(Descendants<TextBlock>(page).Single(t => t.Text == titulo)));
            Assert.All(Descendants<Button>(page).Where(b => b.IsVisible), b => Assert.True(b.ActualHeight >= 24, $"botão {AutomationProperties.GetName(b)} {b.ActualHeight}"));
            Assert.True(Descendants<CheckBox>(page).Single().ActualHeight >= 24);
        });
    }

    [Fact]
    public void Temporizador_so_roda_com_a_pagina_visivel()
    {
        Com((_, page) => Assert.True(page.IsRefreshing));
        Ui.Run(() =>
        {
            var page = new HomePage();
            Assert.False(page.IsRefreshing); // sem janela: não carregada, não roda
        });
    }

    // Imagens (só com EARMERGE_RENDER_DIR) ----------------------------------------------------------------------------------------

    [Theory]
    [InlineData("sem-sessao", 720, true)]
    [InlineData("sem-sessao", 900, true)]
    [InlineData("sem-sessao", 1000, true)]
    [InlineData("sem-sessao", 720, false)]
    [InlineData("sem-sessao", 900, false)]
    [InlineData("sem-sessao", 1000, false)]
    [InlineData("recepcao-ativa", 720, true)]
    [InlineData("recepcao-ativa", 1000, true)]
    [InlineData("recepcao-ativa", 720, false)]
    [InlineData("recepcao-ativa", 1000, false)]
    [InlineData("envio-ativo", 1000, true)]
    public void Imagens_da_Home(string estado, double largura, bool escuro)
    {
        if (OutDir is null) return;
        Com((_, page) =>
        {
            var host = (Border)page.Parent;
            var altura = Math.Max(1, Math.Ceiling(host.ActualHeight));
            var bitmap = new RenderTargetBitmap((int)largura, (int)altura, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(host);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            Directory.CreateDirectory(OutDir);
            using var stream = File.Create(Path.Combine(OutDir, $"home-{estado}-{(escuro ? "escuro" : "claro")}-{largura}.png"));
            encoder.Save(stream);
        }, width: largura, dark: escuro, prepare: rig =>
        {
            if (estado == "recepcao-ativa")
            {
                rig.Receiver.IsActive = true;
                rig.Receiving = 2;
            }
            else if (estado == "envio-ativo")
            {
                rig.Sender.IsActive = true;
                rig.Sending = true;
            }
        });
    }
}
