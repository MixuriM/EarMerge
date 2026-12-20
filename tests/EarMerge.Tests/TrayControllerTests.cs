using EarMerge.App.Tray;
using EarMerge.Core;

namespace EarMerge.Tests;

// Etapa 6, parte 4a: a cola entre o app e o host da bandeja. Host e app falsos: nenhum ícone real, nenhum áudio, nenhuma sessão.
public class TrayControllerTests
{
    private sealed class FakeHost : ITrayHost
    {
        public event Action? Selected;
        public event Action<TrayCommand>? CommandInvoked;
        public List<(TrayIconState State, string Tip, IReadOnlyList<TrayMenuItem> Menu)> Updates { get; } = [];
        public List<TrayNotification> Notified { get; } = [];
        public bool Disposed { get; private set; }
        public bool IsRegistered { get; set; } = true;
        public void Update(TrayIconState state, string tooltip, IReadOnlyList<TrayMenuItem> menu) => Updates.Add((state, tooltip, menu));
        public void Notify(TrayNotification notification) => Notified.Add(notification);
        public void Dispose() => Disposed = true;
        public void Click() => Selected?.Invoke();
        public void Choose(TrayCommand command) => CommandInvoked?.Invoke(command);
        public bool HasHandlers => Selected is not null || CommandInvoked is not null;
    }

    private sealed class FakeApp : ITrayApp
    {
        public TrayStatus Status { get; set; } = new(AppRole.Receiver, TrayRunState.Stopped, 0, false);
        public List<SenderStatus> Senders { get; } = [];
        public bool MicrophoneReturnFailed { get; set; }
        public bool WindowHidden { get; set; } = true;
        public long Now { get; set; } = 1_000_000;
        public List<string> Calls { get; } = [];
        public bool ExitAnswer { get; set; } = true;
        public TrayStatus ReadStatus() => Status;
        public IReadOnlyList<SenderStatus> ReadSenders() => Senders;
        public void OpenWindow() => Calls.Add("abrir");
        public void StartOrStop(AppRole role) => Calls.Add($"iniciar-ou-parar {role}");
        public bool RequestExit() { Calls.Add("sair"); return ExitAnswer; }
    }

    private static SenderStatus Sender(ushort port, string name) =>
        new(new SenderKey(1, port), new SenderSnapshot { State = SenderState.Active }, name);

    private static (TrayController Controller, FakeHost Host, FakeApp App) Make()
    {
        var host = new FakeHost();
        var app = new FakeApp();
        return (new TrayController(host, app, () => app.Now), host, app);
    }

    [Fact]
    public void Tick_leva_icone_tooltip_e_menu_ao_host()
    {
        var (controller, host, app) = Make();
        app.Status = new(AppRole.Receiver, TrayRunState.Running, 2, false);

        controller.Tick();

        var u = Assert.Single(host.Updates);
        Assert.Equal(TrayIconState.Active, u.State);
        Assert.Equal("EarMerge - Receptor: ativo, 2 emissores", u.Tip);
        Assert.Contains(u.Menu, i => i.Text == "Parar recepção");
    }

    [Fact]
    public void Clique_no_icone_e_o_item_Abrir_abrem_a_janela()
    {
        var (controller, host, app) = Make();
        controller.Tick();

        host.Click();
        host.Choose(TrayCommand.Open);

        Assert.Equal(new[] { "abrir", "abrir" }, app.Calls);
    }

    [Fact]
    public void Iniciar_ou_parar_age_sobre_o_papel_atual()
    {
        var (controller, host, app) = Make();
        app.Status = new(AppRole.Sender, TrayRunState.Stopped, 0, false);
        controller.Tick();

        host.Choose(TrayCommand.StartStop);

        Assert.Equal(new[] { "iniciar-ou-parar Sender" }, app.Calls);
    }

    [Fact]
    public void Iniciar_ou_parar_sem_papel_nao_faz_nada()
    {
        var (controller, host, app) = Make();
        app.Status = new(null, TrayRunState.Stopped, 0, false);
        controller.Tick();

        host.Choose(TrayCommand.StartStop);

        Assert.Empty(app.Calls);
    }

    [Fact]
    public void Sair_pede_a_saida_ao_app()
    {
        var (controller, host, app) = Make();
        controller.Tick();

        host.Choose(TrayCommand.Exit);

        Assert.Equal(new[] { "sair" }, app.Calls);
    }

    [Fact]
    public void Emissor_que_conecta_com_a_janela_escondida_vira_balao_sem_IP()
    {
        var (controller, host, app) = Make();
        app.Status = new(AppRole.Receiver, TrayRunState.Running, 1, false);
        app.Senders.Add(Sender(5000, "Notebook-Marcos"));

        controller.Tick();

        Assert.Equal(new TrayNotification(TrayNotificationKind.Info, "Notebook-Marcos conectou"), Assert.Single(host.Notified));
    }

    [Fact]
    public void Com_a_janela_a_vista_nao_ha_balao()
    {
        var (controller, host, app) = Make();
        app.WindowHidden = false;
        app.Senders.Add(Sender(5000, "A"));

        controller.Tick();

        Assert.Empty(host.Notified);
    }

    [Fact]
    public void Erro_da_sessao_vira_um_balao_so_na_transicao()
    {
        var (controller, host, app) = Make();
        controller.Tick();
        app.Status = new(AppRole.Receiver, TrayRunState.Error, 0, false);

        controller.Tick();
        app.Now += 10_000;
        controller.Tick();

        var n = Assert.Single(host.Notified);
        Assert.Equal(TrayNotificationKind.Error, n.Kind);
    }

    [Fact]
    public void Retorno_do_microfone_que_para_usa_o_texto_do_mockup()
    {
        var (controller, host, app) = Make();
        controller.Tick();
        app.MicrophoneReturnFailed = true;

        controller.Tick();

        Assert.Equal("O retorno do microfone parou", Assert.Single(host.Notified).Text);
    }

    [Fact]
    public void Fim_da_sessao_zera_a_memoria_dos_emissores()
    {
        var (controller, host, app) = Make();
        app.Status = new(AppRole.Receiver, TrayRunState.Running, 1, false);
        app.Senders.Add(Sender(5000, "A"));
        controller.Tick();
        app.Status = new(AppRole.Receiver, TrayRunState.Stopped, 0, false);
        app.Senders.Clear();
        app.Now += 10_000;

        controller.Tick();

        Assert.Single(host.Notified); // só o "conectou": parar a recepção não é "desconectou" de cada emissor
    }

    [Fact]
    public void Primeira_vez_na_bandeja_avisa_uma_vez()
    {
        var (controller, host, _) = Make();

        controller.WindowWentToTray();
        controller.WindowWentToTray();

        Assert.Contains("continua", Assert.Single(host.Notified).Text);
    }

    [Fact]
    public void Janela_escondida_sem_icone_na_bandeja_volta_a_aparecer_depois_de_3_ticks()
    {
        var (controller, host, app) = Make();
        host.IsRegistered = false;
        app.WindowHidden = true;

        controller.Tick();
        controller.Tick();
        Assert.DoesNotContain("abrir", app.Calls);
        controller.Tick();
        controller.Tick();

        Assert.Single(app.Calls, c => c == "abrir"); // uma vez só, não a cada segundo
    }

    [Fact]
    public void Janela_escondida_com_icone_registrado_continua_escondida()
    {
        var (controller, host, app) = Make();
        host.IsRegistered = true;
        app.WindowHidden = true;

        for (var i = 0; i < 6; i++) controller.Tick();

        Assert.DoesNotContain("abrir", app.Calls);
    }

    [Fact]
    public void Dispose_solta_os_eventos_e_descarta_o_host()
    {
        var (controller, host, _) = Make();

        controller.Dispose();

        Assert.True(host.Disposed);
        Assert.False(host.HasHandlers);
    }
}

public class TrayStartStopTests
{
    private sealed class Rig
    {
        public bool Running { get; set; }
        public bool CanStart { get; set; } = true;
        public bool Failed { get; set; }
        public List<string> Calls { get; } = [];

        public TrayStartStop Make() => new(
            _ => Running,
            _ => CanStart,
            role => { Calls.Add($"alternar {role}"); return Task.CompletedTask; },
            _ => Failed,
            role => Calls.Add($"mostrar tela {role}"));
    }

    [Fact]
    public async Task Parar_so_alterna_sem_abrir_a_janela()
    {
        var rig = new Rig { Running = true };

        await rig.Make().RunAsync(AppRole.Receiver);

        Assert.Equal(new[] { "alternar Receiver" }, rig.Calls);
    }

    [Fact]
    public async Task Iniciar_que_funciona_continua_escondido()
    {
        var rig = new Rig();

        await rig.Make().RunAsync(AppRole.Sender);

        Assert.Equal(new[] { "alternar Sender" }, rig.Calls);
    }

    [Fact]
    public async Task Faltando_algo_para_iniciar_nao_inicia_escondido_abre_a_tela_do_papel()
    {
        var rig = new Rig { CanStart = false };

        await rig.Make().RunAsync(AppRole.Sender);

        Assert.Equal(new[] { "mostrar tela Sender" }, rig.Calls);
    }

    [Fact]
    public async Task Iniciar_que_falha_abre_a_tela_que_mostra_o_motivo()
    {
        var rig = new Rig { Failed = true };

        await rig.Make().RunAsync(AppRole.Receiver);

        Assert.Equal(new[] { "alternar Receiver", "mostrar tela Receiver" }, rig.Calls);
    }
}
