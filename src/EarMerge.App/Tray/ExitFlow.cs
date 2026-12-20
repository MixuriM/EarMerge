using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.App.Tray;

/// <summary>Texto do diálogo "sair com streaming ativo". O botão seguro (continuar) recebe o foco inicial, Enter e Esc.</summary>
public sealed record ExitPrompt(string Title, string Message, string ActionText, string SafeText);

/// <summary>
/// Sair de verdade (menu da bandeja, ou fechar a janela com "fechar para a bandeja" desligada), D7 da parte 4a. Com sessão ativa pergunta primeiro;
/// depois para as sessões (o envio devolve o mudo PRIMEIRO, dentro do <c>Stop</c>), remove o ícone e encerra. Falha ao parar não prende o app:
/// registra, devolve o mudo à força e sai do mesmo jeito.
/// </summary>
public sealed class ExitFlow(
    IReadOnlyDictionary<AppRole, IRoleSession> sessions,
    Func<ExitPrompt, bool> confirm,
    Action emergencyRestore,
    Action removeIcon,
    Action shutdown,
    Action<string> log)
{
    private bool _exiting, _prompting;

    /// <summary>A saída foi decidida: o fechamento da janela que vem depois não deve ser interceptado.</summary>
    public bool IsExiting => _exiting;

    public static ExitPrompt PromptFor(AppRole role) => role == AppRole.Sender
        ? new("Sair do EarMerge?", "O envio está ativo. Ao sair, o EarMerge para de enviar e devolve o som deste dispositivo (tira o mudo).", "Sair e devolver o som", "Continuar enviando")
        // sem fonte: o mockup só desenhou o diálogo do envio
        : new("Sair do EarMerge?", "A recepção está ativa. Ao sair, o EarMerge para de receber: o áudio dos emissores deixa de tocar aqui e o retorno do microfone fecha.", "Sair e parar a recepção", "Continuar recebendo");

    /// <summary>Fim de sessão do Windows: a saída já foi decidida por fora, o fechar das janelas não pode perguntar nem esconder.</summary>
    public void MarkExiting() => _exiting = true;

    /// <summary>Verdadeiro se o app está saindo (agora ou já estava). Falso se o usuário cancelou: nada mudou.</summary>
    public bool RequestExit()
    {
        if (_exiting) return true;
        if (_prompting) return false; // a pergunta já está aberta: um segundo Sair não abre outra dentro dela

        var active = sessions.Where(s => s.Value.IsActive).ToList();
        if (active.Count > 0)
        {
            _prompting = true;
            try
            {
                if (!confirm(PromptFor(active[0].Key))) return false;
            }
            finally
            {
                _prompting = false;
            }
        }

        _exiting = true;
        var restored = true;
        foreach (var (role, session) in active)
        {
            try
            {
                restored &= session.Stop();
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                log($"falha ao parar a sessão ({role}) ao sair: {e.GetType().Name}: {e.Message}");
                restored = false;
            }
        }

        if (!restored) Safe(emergencyRestore, "devolver o mudo à força");
        Safe(removeIcon, "remover o ícone da bandeja");
        shutdown();
        return true;
    }

    private void Safe(Action action, string what)
    {
        try
        {
            action();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log($"falha ao {what}: {e.GetType().Name}: {e.Message}");
        }
    }
}

/// <summary>
/// O que o botão de fechar da janela faz (D6 e D7 da parte 4a). Com "fechar para a bandeja" ligada E o ícone de fato na bandeja, só esconde a janela: as sessões continuam
/// e nada é destruído. Sem a chave, ou sem ícone (esconder deixaria o app sem como voltar), fecha de verdade pelo <see cref="ExitFlow"/>, que pergunta se há sessão ativa.
/// </summary>
public sealed class WindowCloseGuard(Func<bool> closeToTray, Func<bool> trayRegistered, ExitFlow exit, Action hideWindow, Action windowWentToTray)
{
    /// <summary>Verdadeiro se a janela pode fechar agora.</summary>
    public bool MayClose()
    {
        if (exit.IsExiting) return true;
        if (closeToTray() && trayRegistered())
        {
            hideWindow();
            windowWentToTray();
            return false;
        }

        return exit.RequestExit();
    }
}
