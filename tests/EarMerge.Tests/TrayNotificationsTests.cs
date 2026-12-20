using EarMerge.App.Tray;
using EarMerge.Core;

namespace EarMerge.Tests;

// Etapa 6, parte 4a, D8 e D9: quando a bandeja notifica. Relógio e janela falsos, nenhum balão real.
public class TrayNotificationsTests
{
    private static SenderStatus Sender(ushort port, SenderState state = SenderState.Active, string? name = null) =>
        new(new SenderKey(0x0100007F, port), new SenderSnapshot { State = state }, name);

    private sealed class Rig
    {
        public long Now { get; set; } = 100_000;
        public bool Hidden { get; set; } = true;
        public List<TrayNotification> Shown { get; } = [];
        public TrayNotifier Notifier { get; }

        public Rig() => Notifier = new TrayNotifier(() => Now, () => Hidden, Shown.Add);
    }

    [Fact]
    public void Emissor_novo_conecta_e_o_que_some_desconecta_com_o_nome_lembrado()
    {
        var tracker = new SenderPresenceTracker();

        var conectou = tracker.Update([Sender(1, name: "Notebook-A")]);
        var desconectou = tracker.Update([]);

        Assert.Equal(new PresenceEvent(PresenceKind.Connected, "Notebook-A"), Assert.Single(conectou));
        Assert.Equal(new PresenceEvent(PresenceKind.Disconnected, "Notebook-A"), Assert.Single(desconectou));
    }

    [Fact]
    public void Sem_mudanca_nao_ha_evento_e_Idle_continua_conectado()
    {
        var tracker = new SenderPresenceTracker();
        tracker.Update([Sender(1)]);

        Assert.Empty(tracker.Update([Sender(1, SenderState.Idle)]));
        Assert.Empty(tracker.Update([Sender(1, SenderState.Active)]));
    }

    [Fact]
    public void Estado_Disconnected_conta_como_desconectou_e_a_volta_como_conectou()
    {
        var tracker = new SenderPresenceTracker();
        tracker.Update([Sender(1)]);

        Assert.Equal(PresenceKind.Disconnected, Assert.Single(tracker.Update([Sender(1, SenderState.Disconnected)])).Kind);
        Assert.Equal(PresenceKind.Connected, Assert.Single(tracker.Update([Sender(1)])).Kind);
    }

    [Fact]
    public void Sem_nome_a_notificacao_nao_mostra_IP_nem_porta()
    {
        var tracker = new SenderPresenceTracker();

        var e = Assert.Single(tracker.Update([Sender(4242)]));

        Assert.Equal("Um emissor", e.Name);
    }

    [Fact]
    public void Reset_esquece_os_emissores_da_sessao_anterior()
    {
        var tracker = new SenderPresenceTracker();
        tracker.Update([Sender(1)]);
        tracker.Reset();

        Assert.Empty(tracker.Update([]));
    }

    [Fact]
    public void Com_a_janela_a_vista_nada_e_notificado()
    {
        var rig = new Rig { Hidden = false };

        rig.Notifier.Add(new PresenceEvent(PresenceKind.Connected, "A"));
        rig.Notifier.AddError("O retorno do microfone parou");
        rig.Notifier.Tick();
        rig.Hidden = true;
        rig.Now += 60_000;
        rig.Notifier.Tick();

        Assert.Empty(rig.Shown);
    }

    [Fact]
    public void Janela_escondida_conectou_desconectou_e_erro_com_os_textos_do_mockup()
    {
        var rig = new Rig();

        rig.Notifier.Add(new PresenceEvent(PresenceKind.Connected, "Notebook-Marcos"));
        rig.Notifier.Tick();
        rig.Now += 5_000;
        rig.Notifier.Add(new PresenceEvent(PresenceKind.Disconnected, "Notebook-Marcos"));
        rig.Notifier.Tick();
        rig.Now += 5_000;
        rig.Notifier.AddError("O retorno do microfone parou");
        rig.Notifier.Tick();

        Assert.Equal(
            new[]
            {
                new TrayNotification(TrayNotificationKind.Info, "Notebook-Marcos conectou"),
                new TrayNotification(TrayNotificationKind.Info, "Notebook-Marcos desconectou"),
                new TrayNotification(TrayNotificationKind.Error, "O retorno do microfone parou"),
            },
            rig.Shown);
    }

    [Fact]
    public void Rajada_vira_uma_notificacao_so_e_respeita_o_intervalo_minimo()
    {
        var rig = new Rig();

        rig.Notifier.Add(new PresenceEvent(PresenceKind.Connected, "A"));
        rig.Notifier.Tick();
        rig.Notifier.Add(new PresenceEvent(PresenceKind.Connected, "B"));
        rig.Notifier.Add(new PresenceEvent(PresenceKind.Connected, "C"));
        rig.Now += 1_000;
        rig.Notifier.Tick();

        Assert.Equal("A conectou", Assert.Single(rig.Shown).Text);

        rig.Now += 4_000;
        rig.Notifier.Tick();

        Assert.Equal("2 emissores conectaram", rig.Shown[1].Text);
        Assert.Equal(2, rig.Shown.Count);
    }

    [Fact]
    public void Erro_repetido_enquanto_espera_aparece_uma_vez_e_erro_passa_na_frente()
    {
        var rig = new Rig();
        rig.Notifier.Add(new PresenceEvent(PresenceKind.Connected, "A"));
        rig.Notifier.AddError("falhou");
        rig.Notifier.AddError("falhou");

        rig.Notifier.Tick();

        Assert.Equal(TrayNotificationKind.Error, Assert.Single(rig.Shown).Kind);
        rig.Now += 5_000;
        rig.Notifier.Tick();
        rig.Now += 5_000;
        rig.Notifier.Tick();
        Assert.Equal(new[] { "falhou", "A conectou" }, rig.Shown.Select(n => n.Text));
    }

    [Fact]
    public void Janela_que_volta_a_aparecer_descarta_o_que_esperava()
    {
        var rig = new Rig();
        rig.Notifier.Add(new PresenceEvent(PresenceKind.Connected, "A"));
        rig.Notifier.Tick();
        rig.Notifier.Add(new PresenceEvent(PresenceKind.Connected, "B"));
        rig.Hidden = false;
        rig.Notifier.Tick();
        rig.Hidden = true;
        rig.Now += 60_000;
        rig.Notifier.Tick();

        Assert.Equal("A conectou", Assert.Single(rig.Shown).Text);
    }

    [Fact]
    public void Aviso_de_que_o_app_continua_na_bandeja_sai_uma_vez_por_execucao()
    {
        var rig = new Rig();

        rig.Notifier.NotifyFirstHide();
        rig.Notifier.NotifyFirstHide();

        var n = Assert.Single(rig.Shown);
        Assert.Equal(TrayNotificationKind.Info, n.Kind);
        Assert.Contains("continua", n.Text);
    }

    [Fact]
    public void Aviso_da_bandeja_nao_depende_da_janela_estar_escondida_no_relogio_do_Add()
    {
        var rig = new Rig { Hidden = false };

        rig.Notifier.NotifyFirstHide(); // a janela acabou de ser escondida: quem chama já decidiu

        Assert.Single(rig.Shown);
    }

    [Fact]
    public void Textos_novos_nao_tem_travessao()
    {
        var rig = new Rig();
        rig.Notifier.NotifyFirstHide();

        Assert.DoesNotContain('\u2014', rig.Shown.Single().Text);
    }
}
