using EarMerge.App.Tray;
using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.Tests;

// Etapa 6, parte 4a, D7: Sair e fechar a janela. Sessões falsas, sem áudio, sem mudo real, sem ícone de bandeja.
public class ExitFlowTests
{
    private sealed class FakeSession(List<string> events, string name, bool active, bool stopResult = true, bool throws = false) : IRoleSession
    {
        public bool IsActive { get; private set; } = active;

        public bool Stop()
        {
            events.Add($"parar {name}");
            if (throws) throw new InvalidOperationException("falha ao parar");
            if (stopResult) IsActive = false;
            return stopResult;
        }
    }

    private sealed class Rig
    {
        public List<string> Events { get; } = [];
        public List<string> Log { get; } = [];
        public List<ExitPrompt> Prompts { get; } = [];
        public bool Answer { get; set; } = true;
        public ExitFlow Flow { get; }

        public Rig(bool sender = false, bool receiver = false, bool senderStopOk = true, bool senderThrows = false)
        {
            var sessions = new Dictionary<AppRole, IRoleSession>
            {
                [AppRole.Sender] = new FakeSession(Events, "envio", sender, senderStopOk, senderThrows),
                [AppRole.Receiver] = new FakeSession(Events, "recepção", receiver),
            };
            Flow = new ExitFlow(sessions,
                prompt => { Prompts.Add(prompt); Events.Add("diálogo"); return Answer; },
                () => Events.Add("devolver mudo à força"),
                () => Events.Add("remover ícone"),
                () => Events.Add("encerrar"),
                Log.Add);
        }
    }

    [Fact]
    public void Sair_sem_sessao_ativa_sai_direto_sem_perguntar()
    {
        var rig = new Rig();

        Assert.True(rig.Flow.RequestExit());

        Assert.Empty(rig.Prompts);
        Assert.Equal(new[] { "remover ícone", "encerrar" }, rig.Events);
        Assert.True(rig.Flow.IsExiting);
    }

    [Fact]
    public void Sair_com_envio_ativo_pergunta_para_o_envio_antes_de_remover_o_icone_e_encerrar()
    {
        var rig = new Rig(sender: true);

        Assert.True(rig.Flow.RequestExit());

        Assert.Equal(new[] { "diálogo", "parar envio", "remover ícone", "encerrar" }, rig.Events);
        Assert.Equal("Sair do EarMerge?", rig.Prompts.Single().Title);
        Assert.Contains("devolve o som", rig.Prompts.Single().Message);
    }

    [Fact]
    public void Sair_com_recepcao_ativa_pergunta_e_para_a_recepcao()
    {
        var rig = new Rig(receiver: true);

        Assert.True(rig.Flow.RequestExit());

        Assert.Equal(new[] { "diálogo", "parar recepção", "remover ícone", "encerrar" }, rig.Events);
        Assert.Contains("recepção", rig.Prompts.Single().Message);
    }

    [Fact]
    public void Cancelar_mantem_tudo_nada_para_nada_sai()
    {
        var rig = new Rig(sender: true) { Answer = false };

        Assert.False(rig.Flow.RequestExit());

        Assert.Equal(new[] { "diálogo" }, rig.Events);
        Assert.False(rig.Flow.IsExiting);
    }

    [Fact]
    public void O_botao_seguro_e_o_que_nao_desfaz_nada()
    {
        var envio = ExitFlow.PromptFor(AppRole.Sender);
        var recepcao = ExitFlow.PromptFor(AppRole.Receiver);

        Assert.Equal("Continuar enviando", envio.SafeText);
        Assert.Equal("Sair e devolver o som", envio.ActionText);
        Assert.Equal("Continuar recebendo", recepcao.SafeText);
        Assert.NotEqual(recepcao.ActionText, recepcao.SafeText);
    }

    [Fact]
    public void Falha_ao_parar_registra_no_log_devolve_o_mudo_mesmo_assim_e_sai()
    {
        var rig = new Rig(sender: true, senderThrows: true);

        Assert.True(rig.Flow.RequestExit());

        Assert.Equal(new[] { "diálogo", "parar envio", "devolver mudo à força", "remover ícone", "encerrar" }, rig.Events);
        Assert.Contains(rig.Log, l => l.Contains("falha ao parar"));
    }

    [Fact]
    public void Parar_que_diz_nao_ter_devolvido_o_mudo_tambem_chama_a_devolucao_a_forca_e_sai()
    {
        var rig = new Rig(sender: true, senderStopOk: false);

        Assert.True(rig.Flow.RequestExit());

        Assert.Equal(new[] { "diálogo", "parar envio", "devolver mudo à força", "remover ícone", "encerrar" }, rig.Events);
    }

    [Fact]
    public void Segundo_pedido_de_saida_nao_repete_nada()
    {
        var rig = new Rig();
        rig.Flow.RequestExit();
        rig.Events.Clear();

        Assert.True(rig.Flow.RequestExit());

        Assert.Empty(rig.Events);
    }

    [Fact]
    public void Excecao_ao_remover_o_icone_nao_impede_de_encerrar()
    {
        var events = new List<string>();
        var flow = new ExitFlow(new Dictionary<AppRole, IRoleSession>(), _ => true, () => { }, () => throw new InvalidOperationException("sem ícone"), () => events.Add("encerrar"), events.Add);

        Assert.True(flow.RequestExit());

        Assert.Contains("encerrar", events);
    }
}

// Fechar a janela (D6 e D7): a chave "fechar para a bandeja" liga ou desliga o esconder; sessão, mudo e ícone provados com falsos.
public class WindowCloseGuardTests
{
    private sealed class Rig
    {
        public List<string> Events { get; } = [];
        public bool CloseToTray { get; set; }
        public bool TrayRegistered { get; set; } = true;
        public bool SessionActive { get; set; }
        public bool Answer { get; set; } = true;
        public WindowCloseGuard Guard { get; }
        public ExitFlow Flow { get; }

        public Rig()
        {
            var session = new ActiveSession(() => SessionActive, Events);
            Flow = new ExitFlow(new Dictionary<AppRole, IRoleSession> { [AppRole.Sender] = session },
                _ => { Events.Add("diálogo"); return Answer; },
                () => Events.Add("devolver mudo à força"),
                () => Events.Add("remover ícone"),
                () => Events.Add("encerrar"),
                Events.Add);
            Guard = new WindowCloseGuard(() => CloseToTray, () => TrayRegistered, Flow, () => Events.Add("esconder"), () => Events.Add("aviso da bandeja"));
        }
    }

    private sealed class ActiveSession(Func<bool> active, List<string> events) : IRoleSession
    {
        public bool IsActive => active();
        public bool Stop() { events.Add("parar envio"); return true; }
    }

    [Fact]
    public void Segundo_Sair_com_a_pergunta_aberta_nao_abre_outra_pergunta_nem_repete_a_saida()
    {
        var rig = new Rig { SessionActive = true };
        var prompts = 0;
        ExitFlow? flow = null;
        var events = new List<string>();
        var session = new ActiveSession(() => true, events);
        flow = new ExitFlow(new Dictionary<AppRole, IRoleSession> { [AppRole.Sender] = session },
            _ =>
            {
                prompts++;
                Assert.False(flow!.RequestExit()); // o clique em Sair feito com a pergunta aberta
                return true;
            },
            () => events.Add("devolver mudo à força"), () => events.Add("remover ícone"), () => events.Add("encerrar"), events.Add);

        Assert.True(flow.RequestExit());

        Assert.Equal(1, prompts);
        Assert.Equal(new[] { "parar envio", "remover ícone", "encerrar" }, events);
    }

    [Fact]
    public void Chave_ligada_esconde_a_janela_sem_parar_a_sessao_sem_tirar_o_icone_e_sem_encerrar()
    {
        var rig = new Rig { CloseToTray = true, SessionActive = true };

        Assert.False(rig.Guard.MayClose());

        Assert.Equal(new[] { "esconder", "aviso da bandeja" }, rig.Events);
    }

    [Fact]
    public void Chave_desligada_sem_sessao_fecha_direto_e_tira_o_icone()
    {
        var rig = new Rig();

        Assert.True(rig.Guard.MayClose());

        Assert.Equal(new[] { "remover ícone", "encerrar" }, rig.Events);
    }

    [Fact]
    public void Chave_desligada_com_sessao_pergunta_para_devolve_o_mudo_antes_de_fechar()
    {
        var rig = new Rig { SessionActive = true };

        Assert.True(rig.Guard.MayClose());

        Assert.Equal(new[] { "diálogo", "parar envio", "remover ícone", "encerrar" }, rig.Events);
    }

    [Fact]
    public void Chave_desligada_com_sessao_e_cancelar_mantem_a_janela_e_a_sessao()
    {
        var rig = new Rig { SessionActive = true, Answer = false };

        Assert.False(rig.Guard.MayClose());

        Assert.Equal(new[] { "diálogo" }, rig.Events);
    }

    [Fact]
    public void Chave_ligada_mas_sem_icone_na_bandeja_nao_esconde_fecha_de_verdade()
    {
        var rig = new Rig { CloseToTray = true, TrayRegistered = false };

        Assert.True(rig.Guard.MayClose());

        Assert.DoesNotContain("esconder", rig.Events);
        Assert.Contains("encerrar", rig.Events);
    }

    [Fact]
    public void Depois_de_decidir_sair_o_fechar_seguinte_nao_e_interceptado()
    {
        var rig = new Rig { CloseToTray = true };
        rig.Flow.RequestExit();
        rig.Events.Clear();

        Assert.True(rig.Guard.MayClose());

        Assert.Empty(rig.Events);
    }

    [Fact]
    public void Sair_pelo_menu_com_a_chave_ligada_encerra_de_verdade_e_a_sessao_para_com_o_mudo_devolvido()
    {
        var rig = new Rig { CloseToTray = true, SessionActive = true };

        Assert.True(rig.Flow.RequestExit());

        Assert.Equal(new[] { "diálogo", "parar envio", "remover ícone", "encerrar" }, rig.Events);
    }
}
