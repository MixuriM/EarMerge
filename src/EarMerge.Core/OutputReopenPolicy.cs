namespace EarMerge.Core;

public enum OutputState
{
    /// <summary>Nenhum dispositivo aberto: o receptor continua recebendo e contando, e a saída tenta abrir quando o Windows avisar de uma mudança.</summary>
    NoOutput,

    Playing,
}

public enum OutputTrigger
{
    /// <summary>O player parou sozinho (erro, dispositivo removido ou invalidado).</summary>
    Stopped,

    /// <summary>O Windows avisou de mudança na saída padrão ou na lista de dispositivos.</summary>
    DeviceChange,
}

/// <summary>Quando a saída deve fechar e reabrir. Lógica pura, sem dispositivo, para ser testada sem áudio.</summary>
public static class OutputReopenPolicy
{
    /// <param name="followDefault">Verdadeiro se a saída segue a saída padrão do Windows, falso se é um dispositivo fixo.</param>
    /// <param name="currentId">Identificador do dispositivo aberto (nulo sem saída).</param>
    /// <param name="defaultId">Identificador da saída padrão agora (nulo se não há nenhuma ou não foi possível ler).</param>
    public static bool ShouldReopen(OutputTrigger trigger, bool followDefault, OutputState state, string? currentId, string? defaultId)
    {
        if (trigger == OutputTrigger.Stopped || state == OutputState.NoOutput) return true;
        return followDefault && (defaultId is null || defaultId != currentId);
    }
}
