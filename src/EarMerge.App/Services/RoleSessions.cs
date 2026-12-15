using EarMerge.App.ViewModels;

namespace EarMerge.App.Services;

/// <summary>O envio como o alternador de papel o vê (D8 da parte 3b). Parar devolve o mudo PRIMEIRO (<see cref="SenderSession.Stop"/>); se alguma pendência do mudo não voltou, devolve falso e o papel não troca.</summary>
public sealed class SenderRoleSession(SenderSession session) : IRoleSession
{
    // Mudo que não voltou conta como ativo: o segundo clique depois de uma falha ainda pede confirmação e tenta devolver o som de novo.
    public bool IsActive => session.State is SenderSessionState.Starting or SenderSessionState.Running || session.UnrestoredMutes > 0;

    public bool Stop()
    {
        session.Stop();
        if (session.UnrestoredMutes > 0) session.EmergencyRestore();
        return session.UnrestoredMutes == 0;
    }
}

/// <summary>A recepção como o alternador de papel a vê. Parar descarta microfone, soquete e saída e nada fica mudo, então sempre dá certo.</summary>
public sealed class ReceiverRoleSession(ReceiverSession session) : IRoleSession
{
    public bool IsActive => session.State == ReceiverState.Running;

    public bool Stop()
    {
        session.Stop();
        return true;
    }
}
