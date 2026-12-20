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
