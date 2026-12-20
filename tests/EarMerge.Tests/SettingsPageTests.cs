using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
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

/// <summary>
/// Tela Configurações (Etapa 6, parte 3b, ETAPAS 5 e 6): nomes acessíveis, regiões vivas, ordem de tabulação, papéis, foco da porta, diálogo de troca de papel e imagens dos estados em escuro e claro
/// (PNG só com EARMERGE_RENDER_DIR, fora do repositório). Armazenamento falso: nada vai para o %APPDATA% real. Nenhum teste abre áudio, mexe no mudo real nem inicia processo.
/// </summary>
[Collection("Interface")]
public class SettingsPageTests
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

    private static (SettingsPage Page, Border Host, HwndSource Source) Mount(SettingsRig rig, double width)
    {
        var page = new SettingsPage { DataContext = rig.Vm };
        var host = new Border { Width = width, Child = page };
        host.SetResourceReference(Border.BackgroundProperty, "ApplicationBackgroundBrush");
        var source = ReceiveScreen.Attach(host);
        ReceiveScreen.Measure(host, width);
        ReceiveScreen.Pump(200);
        ReceiveScreen.Measure(host, width);
        return (page, host, source);
    }

    private static void Com(AppRole papel, Action<SettingsRig, SettingsPage> test, double width = 1000)
    {
        using var rig = Ui.Run(() => new SettingsRig(papel));
        Ui.Run(() =>
        {
            var (page, _, source) = Mount(rig, width);
            using (source) test(rig, page);
        });
    }

    // O NumberBox do atraso também é um TextBox (e traz botões de passo próprios): o campo da porta é achado pelo nome.
    private static Wpf.Ui.Controls.TextBox CampoPorta(DependencyObject page) =>
        Descendants<Wpf.Ui.Controls.TextBox>(page).Single(c => c is not NumberBox && AutomationProperties.GetName(c) == "Porta UDP");

    private static ToggleSwitch Chave(DependencyObject page, string nome) =>
        Descendants<ToggleSwitch>(page).Single(c => AutomationProperties.GetName(c) == nome);

    private static List<string> Textos(DependencyObject page) => Descendants<TextBlock>(page).Where(t => t.IsVisible).Select(t => t.Text).ToList();

    // Conteúdo por papel ---------------------------------------------------------------------------------------------

    [Fact]
    public void Receptor_mostra_os_cinco_grupos_e_so_as_tres_chaves_de_Geral()
    {
        Com(AppRole.Receiver, (_, page) =>
        {
            var textos = Textos(page);
            foreach (var esperado in new[] { "Configurações", "Geral", "Rede", "Tema", "Dispositivos (Receptor)", "Atraso do receptor (jitter buffer)", "Diagnóstico", "Mostrar contadores de pacotes na tela Enviar", "Mostrar a tela inicial ao abrir" })
                Assert.Contains(esperado, textos);
            // As chaves futuras (iniciar com o Windows e irmãs) não aparecem: só a da tela inicial, a de fechar para a bandeja (parte 4a) e a dos contadores.
            Assert.Equal(["Fechar a janela minimiza para a bandeja", "Mostrar a tela inicial ao abrir", "Mostrar contadores de pacotes na tela Enviar"], Descendants<ToggleSwitch>(page).Select(c => AutomationProperties.GetName(c)).Order());
        });
    }

    [Fact]
    public void Emissor_nao_mostra_Dispositivos_nem_Atraso()
    {
        Com(AppRole.Sender, (_, page) =>
        {
            var textos = Textos(page);
            Assert.DoesNotContain("Dispositivos (Receptor)", textos);
            Assert.DoesNotContain("Atraso do receptor (jitter buffer)", textos);
            foreach (var esperado in new[] { "Geral", "Rede", "Tema", "Diagnóstico" }) Assert.Contains(esperado, textos);
            Assert.All(Descendants<ComboBox>(page), c => Assert.False(c.IsVisible));
        });
    }

    [Fact]
    public void Trocar_o_papel_com_a_tela_aberta_mostra_ou_esconde_Dispositivos_e_Atraso()
    {
        Com(AppRole.Sender, (rig, page) =>
        {
            rig.Shell.SelectRoleCommand.Execute(AppRole.Receiver);
            ReceiveScreen.Pump(50);

            Assert.Contains("Dispositivos (Receptor)", Textos(page));
            Assert.Contains("Atraso do receptor (jitter buffer)", Textos(page));
        });
    }

    [Fact]
    public void As_chaves_futuras_nao_aparecem_em_nenhum_papel()
    {
        foreach (var papel in new[] { AppRole.Receiver, AppRole.Sender })
        {
            Com(papel, (_, page) =>
            {
                var tudo = string.Join("|", Textos(page));
                foreach (var proibido in new[] { "Iniciar com o Windows", "Iniciar minimizado", "Retomar o último papel", "Atualização automática" })
                    Assert.DoesNotContain(proibido, tudo);
            });
        }
    }

    [Fact]
    public void Textos_fixos_sao_os_do_mockup()
    {
        Com(AppRole.Receiver, (_, page) =>
        {
            var textos = Textos(page);
            Assert.Contains("O Emissor e o Receptor precisam usar a mesma porta. A padrão é 45555.", textos);
            Assert.Contains("De 20 a 40 ms, de 5 em 5 ms. Padrão: 30 ms.", textos);
            Assert.Contains("Atraso menor deixa o som mais perto do tempo real. Atraso maior aguenta melhor redes com falhas, como o Wi-Fi.", textos);
            Assert.Contains("Automático (segue o Windows)", textos);
            var botoes = Descendants<Button>(page).Select(b => b.Content?.ToString()).ToList();
            Assert.Contains("Copiar diagnóstico", botoes);
            Assert.Contains("Abrir pasta de logs", botoes);
        });
    }

    // Acessibilidade -------------------------------------------------------------------------------------------------

    [Fact]
    public void Controles_tem_nomes_acessiveis_e_os_blocos_tem_nivel_de_cabecalho()
    {
        Com(AppRole.Receiver, (_, page) =>
        {
            var nomes = Descendants<FrameworkElement>(page).Select(AutomationProperties.GetName).Where(n => n.Length > 0).ToList();
            foreach (var esperado in new[] { "Voltar", "Mostrar contadores de pacotes na tela Enviar", "Porta UDP", "Tema", "Escuro", "Claro", "Automático, segue o Windows", "Saída de áudio", "Microfone", "Atraso do receptor, em milissegundos, de 20 a 40", "Copiar diagnóstico", "Abrir pasta de logs" })
                Assert.Contains(esperado, nomes);

            var titulos = Descendants<TextBlock>(page).Where(t => AutomationProperties.GetHeadingLevel(t) != AutomationHeadingLevel.None).Select(t => t.Text).ToList();
            foreach (var esperado in new[] { "Configurações", "Geral", "Rede", "Tema", "Dispositivos (Receptor)", "Atraso do receptor (jitter buffer)", "Diagnóstico" })
                Assert.Contains(esperado, titulos);
            Assert.Equal(AutomationHeadingLevel.Level1, AutomationProperties.GetHeadingLevel(Descendants<TextBlock>(page).Single(t => t.Text == "Configurações")));
        });
    }

    // G1f (20/12/2026): a seta escolhe a opção vizinha. O evento é levantado à mão no contêiner, sem depender do estado real das teclas.
    private static KeyEventArgs Seta(Key tecla, DependencyObject de)
    {
        var origem = PresentationSource.FromVisual((Visual)de)!;
        return new KeyEventArgs(Keyboard.PrimaryDevice, origem, Environment.TickCount, tecla) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
    }

    // G1h (20/12/2026): as setinhas do campo mudam o valor do controle na hora (a ligação era só no LostFocus) e param em 20 e 40.
    [Fact]
    public void Setinhas_do_atraso_param_em_20_e_em_40_e_gravam_cada_passo()
    {
        Com(AppRole.Receiver, (rig, page) =>
        {
            var campo = Descendants<NumberBox>(page).Single();
            var passos = Descendants<System.Windows.Controls.Primitives.ButtonBase>(campo).Where(b => b.IsVisible).ToList();
            Assert.Equal(2, passos.Count);
            var (mais, menos) = (passos[0], passos[1]);
            void Clicar(System.Windows.Controls.Primitives.ButtonBase b)
            {
                b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                ReceiveScreen.Pump(100);
                rig.Advance(1);
                rig.Vm.Refresh();
            }

            for (var i = 0; i < 4; i++) Clicar(mais); // 30, 35, 40 e a quarta tentativa não passa de 40
            Assert.Equal(40, campo.Value);
            Assert.Equal(40, rig.Settings.Current.ReceiverDelayMs);
            Assert.Null(rig.Vm.DelayError);

            for (var i = 0; i < 6; i++) Clicar(menos); // 35, 30, 25, 20 e as outras não passam de 20
            Assert.Equal(20, campo.Value);
            Assert.Equal(20, rig.Settings.Current.ReceiverDelayMs);
            Assert.Null(rig.Vm.DelayError);
        });
    }

    // G1h (20/12/2026): o campo do atraso só muda pelas setinhas (e por Cima e Baixo no teclado): não dá para digitar nem colar.
    [Fact]
    public void Campo_do_atraso_e_somente_leitura_e_as_setas_do_teclado_andam_de_cinco_em_cinco()
    {
        Com(AppRole.Receiver, (rig, page) =>
        {
            var campo = Descendants<NumberBox>(page).Single();
            Assert.True(campo.IsReadOnly);
            Assert.Equal(20, campo.Minimum);
            Assert.Equal(40, campo.Maximum);

            void Tecla(Key tecla)
            {
                campo.Focus();
                var origem = PresentationSource.FromVisual(campo)!;
                campo.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, origem, Environment.TickCount, tecla) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                ReceiveScreen.Pump(100);
                rig.Advance(1);
                rig.Vm.Refresh();
            }

            Tecla(Key.Up);
            Assert.Equal(35, campo.Value);
            Assert.Equal(35, rig.Settings.Current.ReceiverDelayMs);
            Tecla(Key.Up);
            Tecla(Key.Up); // não passa de 40
            Assert.Equal(40, campo.Value);
            Assert.Equal(40, rig.Settings.Current.ReceiverDelayMs);
            for (var i = 0; i < 6; i++) Tecla(Key.Down); // não passa de 20
            Assert.Equal(20, campo.Value);
            Assert.Equal(20, rig.Settings.Current.ReceiverDelayMs);
            Assert.Null(rig.Vm.DelayError);
        });
    }

    [Fact]
    public void Setas_escolhem_o_tema_vizinho_e_dao_a_volta()
    {
        Com(AppRole.Receiver, (rig, page) =>
        {
            var radios = Descendants<RadioButton>(page).ToList();
            var grupo = (Border)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(radios[0]));
            radios[0].Focus();
            Assert.Same(radios[0], Keyboard.FocusedElement);

            grupo.RaiseEvent(Seta(Key.Right, grupo));
            Assert.Equal(AppTheme.Light, rig.Vm.Theme);
            Assert.Equal([AppTheme.Light], rig.ThemesApplied);
            Assert.Same(radios[1], Keyboard.FocusedElement);

            grupo.RaiseEvent(Seta(Key.Down, grupo));
            Assert.Equal(AppTheme.Auto, rig.Vm.Theme);

            grupo.RaiseEvent(Seta(Key.Right, grupo)); // dá a volta: Automático para Escuro
            Assert.Equal(AppTheme.Dark, rig.Vm.Theme);

            grupo.RaiseEvent(Seta(Key.Left, grupo)); // e para trás: Escuro para Automático
            Assert.Equal(AppTheme.Auto, rig.Vm.Theme);
            Assert.Equal(AppTheme.Auto, rig.Store.Saved.Last().Theme);
        });
    }

    [Fact]
    public void Outras_teclas_nao_mudam_o_tema()
    {
        Com(AppRole.Receiver, (rig, page) =>
        {
            var radios = Descendants<RadioButton>(page).ToList();
            var grupo = (Border)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(radios[0]));
            radios[0].Focus();
            var args = Seta(Key.Tab, grupo);
            grupo.RaiseEvent(args);
            Assert.False(args.Handled);
            Assert.Empty(rig.ThemesApplied);
        });
    }

    [Fact]
    public void Chave_e_opcoes_do_tema_aparecem_como_controles_de_verdade_para_o_leitor_de_tela()
    {
        Com(AppRole.Receiver, (_, page) =>
        {
            foreach (var nome in new[] { "Mostrar contadores de pacotes na tela Enviar", "Mostrar a tela inicial ao abrir", "Fechar a janela minimiza para a bandeja" })
            {
                var peer = UIElementAutomationPeer.CreatePeerForElement(Chave(page, nome));
                Assert.Equal(nome, peer.GetName());
                Assert.NotNull(peer.GetPattern(PatternInterface.Toggle)); // o leitor de tela anuncia ligado ou desligado
            }

            var radios = Descendants<RadioButton>(page).ToList();
            Assert.Equal(3, radios.Count);
            Assert.Equal(["Escuro", "Claro", "Automático, segue o Windows"], radios.Select(r => UIElementAutomationPeer.CreatePeerForElement(r).GetName()));
            Assert.All(radios, r => Assert.Equal(AutomationControlType.RadioButton, UIElementAutomationPeer.CreatePeerForElement(r).GetAutomationControlType()));
            Assert.Single(radios, r => r.IsChecked == true); // só o tema atual está marcado
        });
    }

    [Fact]
    public void Mensagens_de_erro_sao_assertivas_e_as_de_estado_sao_educadas()
    {
        Com(AppRole.Receiver, (rig, page) =>
        {
            rig.Vm.PortText = "70000";
            rig.Vm.PortLostFocus();
            rig.Vm.CopyDiagnosticCommand.Execute(null);
            ReceiveScreen.Pump(50);

            Assert.Equal(AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting(Descendants<TextBlock>(page).Single(t => t.Text.StartsWith("Porta inválida"))));
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(Descendants<TextBlock>(page).Single(t => t.Text == "Diagnóstico copiado")));
        });
    }

    [Fact]
    public void Porta_invalida_mostra_a_mensagem_do_mockup_com_a_faixa_do_core()
    {
        Com(AppRole.Receiver, (rig, page) =>
        {
            rig.Vm.PortText = "70000";
            rig.Vm.PortLostFocus();
            ReceiveScreen.Pump(50);

            Assert.Contains("Porta inválida. Use um número de 1024 a 65535.", Textos(page));
            Assert.Equal("Porta inválida. Use um número de 1024 a 65535.", AutomationProperties.GetHelpText(CampoPorta(page)));
        });
    }

    [Fact]
    public void Chave_de_fechar_para_a_bandeja_tem_o_texto_do_mockup_e_aparece_nos_dois_papeis()
    {
        foreach (var papel in new[] { AppRole.Receiver, AppRole.Sender })
            Com(papel, (_, page) =>
            {
                var textos = Textos(page);
                Assert.Contains("Fechar a janela minimiza para a bandeja", textos);
                Assert.Contains("Sair de verdade é pelo menu da bandeja.", textos);
            });
    }

    [Fact]
    public void Ordem_de_tabulacao_e_a_do_mockup()
    {
        Com(AppRole.Receiver, (_, page) =>
        {
            // Sem TabIndex: a ordem é a da árvore visual. O alternador de papel e a engrenagem ficam na janela, antes da página.
            var ordem = Descendants<Control>(page)
                .Where(c => c.Focusable && c.IsTabStop && c.IsVisible && (c is Button or ToggleSwitch or Wpf.Ui.Controls.TextBox or RadioButton or ComboBox or NumberBox))
                .Select(c => c is Button b ? b.Content?.ToString() : AutomationProperties.GetName(c))
                .ToList();

            string[] esperado = ["Voltar", "Fechar a janela minimiza para a bandeja", "Mostrar contadores de pacotes na tela Enviar", "Porta UDP", "Escuro", "Claro", "Automático, segue o Windows", "Saída de áudio", "Microfone", "Atraso do receptor, em milissegundos, de 20 a 40", "Copiar diagnóstico", "Abrir pasta de logs"];
            Assert.Equal(esperado, ordem.Where(esperado.Contains).Distinct().ToList());
        });
    }

    [Fact]
    public void Grupo_do_tema_entra_uma_vez_na_tabulacao_e_as_setas_trocam()
    {
        Com(AppRole.Receiver, (_, page) =>
        {
            var grupo = Descendants<Border>(page).Single(b => AutomationProperties.GetName(b) == "Tema");
            Assert.Equal(KeyboardNavigationMode.Once, KeyboardNavigation.GetTabNavigation(grupo));
            Assert.All(Descendants<RadioButton>(grupo), r => Assert.Equal("Tema", r.GroupName));
        });
    }

    [Fact]
    public void Area_de_clique_das_chaves_e_dos_botoes_tem_pelo_menos_24_px()
    {
        Com(AppRole.Receiver, (_, page) =>
        {
            Assert.All(Descendants<ToggleSwitch>(page), t => Assert.True(t.ActualHeight >= 24 && t.ActualWidth >= 44, $"chave {t.ActualWidth}x{t.ActualHeight}"));
            Assert.All(Descendants<Button>(page).Where(b => b.IsVisible && b.TemplatedParent is not NumberBox && !Descendants<NumberBox>(page).Any(n => n.IsAncestorOf(b))), b => Assert.True(b.ActualHeight >= 24, $"botão {b.Content} {b.ActualHeight}"));
            Assert.All(Descendants<RadioButton>(page), r => Assert.True(r.ActualHeight >= 24));
        });
    }

    // Foco e temporizador --------------------------------------------------------------------------------------------

    [Fact]
    public void Pedido_de_foco_da_porta_leva_o_foco_ao_campo_depois_do_layout()
    {
        Com(AppRole.Receiver, (rig, page) =>
        {
            rig.Shell.OpenPortSettingsCommand.Execute(null);
            ReceiveScreen.Pump(200);

            var campo = CampoPorta(page);
            Assert.True(campo.IsKeyboardFocusWithin || campo.IsFocused || Keyboard.FocusedElement == campo || Descendants<System.Windows.Controls.TextBox>(campo).Any(t => t.IsKeyboardFocused),
                $"o foco ficou em {Keyboard.FocusedElement}");
        });
    }

    [Fact]
    public void Temporizador_so_roda_com_a_pagina_visivel_e_ao_ocultar_o_campo_invalido_volta_ao_salvo()
    {
        using var rig = Ui.Run(() => new SettingsRig());
        Ui.Run(() =>
        {
            var (page, host, source) = Mount(rig, 1000);
            using (source)
            {
                Assert.True(page.IsRefreshing);
                rig.Vm.PortText = "70000";
                rig.Vm.PortLostFocus();
                Assert.NotNull(rig.Vm.PortError);

                page.Visibility = Visibility.Collapsed;
                ReceiveScreen.Measure(host, 1000);

                Assert.False(page.IsRefreshing);
                Assert.Null(rig.Vm.PortError);
                Assert.Equal(rig.Settings.Current.Port.ToString(), rig.Vm.PortText);

                page.Visibility = Visibility.Visible;
                ReceiveScreen.Measure(host, 1000);
                Assert.True(page.IsRefreshing);
            }
        });
    }

    [Fact]
    public void Perder_o_foco_do_campo_da_porta_grava_a_porta_valida()
    {
        Com(AppRole.Receiver, (rig, page) =>
        {
            var campo = CampoPorta(page);
            campo.Text = "46500";
            Assert.Equal("46500", rig.Vm.PortText);

            campo.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));

            Assert.Equal(46500, rig.Settings.Current.Port);
        });
    }

    [Fact]
    public void Chave_dos_contadores_clicada_grava_e_o_tema_clicado_aplica()
    {
        Com(AppRole.Receiver, (rig, page) =>
        {
            Chave(page, "Mostrar contadores de pacotes na tela Enviar").IsChecked = true;
            Assert.True(rig.Settings.Current.ShowPacketCounters);

            Chave(page, "Mostrar a tela inicial ao abrir").IsChecked = false;
            Assert.False(rig.Settings.Current.ShowHomeOnStart);

            Assert.False(rig.Settings.Current.CloseToTray); // desligada por padrão
            Chave(page, "Fechar a janela minimiza para a bandeja").IsChecked = true;
            Assert.True(rig.Settings.Current.CloseToTray);

            var claro = Descendants<RadioButton>(page).Single(r => AutomationProperties.GetName(r) == "Claro");
            claro.Command.Execute(claro.CommandParameter);
            Assert.Equal([AppTheme.Light], rig.ThemesApplied);
            Assert.Equal(AppTheme.Light, rig.Settings.Current.Theme);
        });
    }

    // Diálogo da troca de papel --------------------------------------------------------------------------------------

    [Theory]
    [InlineData(AppRole.Sender, "Parar o envio e trocar para Receptor?")]
    [InlineData(AppRole.Receiver, "Parar a recepção e trocar para Emissor?")]
    public void Dialogo_da_troca_de_papel_tem_o_foco_em_Cancelar_e_Esc_e_Enter_cancelam(AppRole de, string titulo)
    {
        var prompt = ShellViewModel.PromptFor(de, de == AppRole.Sender ? AppRole.Receiver : AppRole.Sender);
        Assert.Equal(titulo, prompt.Title);
        Ui.Run(() =>
        {
            var dialog = new ConfirmDialog(prompt.Title, prompt.Message, prompt.ActionText, prompt.SafeText);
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
                Assert.Equal("Cancelar", seguro.Content);
                Assert.Equal(prompt.ActionText, acao.Content);
                Assert.True(seguro.IsCancel && seguro.IsDefault);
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

    // Renderização ---------------------------------------------------------------------------------------------------

    private static void Render(string nome, AppRole papel, bool dark, double width, Action<SettingsRig>? preparar = null)
    {
        Ui.SetTheme(dark);
        try
        {
            using var rig = Ui.Run(() => new SettingsRig(papel));
            Ui.Run(() =>
            {
                var (page, host, source) = Mount(rig, width);
                using (source)
                {
                    preparar?.Invoke(rig);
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
                    var path = Path.Combine(OutDir, $"configuracoes-{nome}-{(dark ? "escuro" : "claro")}-{width}.png");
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

    private static void Estado(string nome, SettingsRig rig)
    {
        switch (nome)
        {
            case "porta-invalida":
                rig.Vm.PortText = "70000";
                rig.Vm.PortLostFocus();
                break;
            case "porta-em-uso":
                rig.Settings.Update(s => s with { Port = rig.Settings.Current.Port });
                rig.Vm.PortText = "45555";
                rig.Vm.PortLostFocus();
                break;
            case "atraso-invalido":
                rig.Vm.DelayValue = 33;
                rig.Vm.DelayLostFocus();
                break;
            case "diagnostico-copiado":
                rig.Vm.CopyDiagnosticCommand.Execute(null);
                break;
            case "falha-ao-copiar":
                rig.CopyWorks = false;
                rig.Vm.CopyDiagnosticCommand.Execute(null);
                break;
            case "nao-gravou":
                rig.Store.Fail = true;
                rig.Vm.ShowPacketCounters = true;
                break;
            case "recepcao-rodando":
                rig.Receiver.Start();
                break;
        }
    }

    [Theory]
    [InlineData("padrao", AppRole.Receiver, true, 1000)]
    [InlineData("padrao", AppRole.Receiver, false, 1000)]
    [InlineData("papel-emissor", AppRole.Sender, true, 1000)]
    [InlineData("papel-emissor", AppRole.Sender, false, 1000)]
    [InlineData("padrao", AppRole.Receiver, true, 900)]
    [InlineData("padrao", AppRole.Receiver, false, 900)]
    [InlineData("padrao", AppRole.Receiver, true, 720)]
    [InlineData("padrao", AppRole.Receiver, false, 720)]
    [InlineData("papel-emissor", AppRole.Sender, false, 720)]
    [InlineData("porta-invalida", AppRole.Receiver, true, 1000)]
    [InlineData("porta-invalida", AppRole.Receiver, false, 1000)]
    [InlineData("porta-invalida", AppRole.Receiver, false, 720)]
    [InlineData("atraso-invalido", AppRole.Receiver, true, 1000)]
    [InlineData("diagnostico-copiado", AppRole.Receiver, true, 1000)]
    [InlineData("falha-ao-copiar", AppRole.Receiver, true, 1000)]
    [InlineData("nao-gravou", AppRole.Receiver, true, 1000)]
    [InlineData("recepcao-rodando", AppRole.Receiver, true, 1000)]
    [InlineData("recepcao-rodando", AppRole.Receiver, false, 720)]
    public void Estados_renderizam_e_medem(string estado, AppRole papel, bool escuro, int largura) =>
        Render(estado, papel, escuro, largura, rig => Estado(estado, rig));
}
