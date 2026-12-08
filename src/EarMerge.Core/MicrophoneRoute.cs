namespace EarMerge.Core;

/// <summary>
/// Chave do microfone de um emissor (Etapa 4, D2): desligada ao nascer, ligada e desligada com a sessão rodando, sem persistência.
/// Quem liga e desliga é o <see cref="SenderRegistry.SetMicrophone"/>; a entrada que expira tem a rota desligada na saída, então
/// quem ainda segura a lista antiga não envia mais nada a ela. A entrada que volta depois de expirar é outra entrada, com outra rota, desligada.
/// </summary>
public sealed class MicrophoneRoute
{
    private volatile bool _enabled;

    public bool Enabled => _enabled;

    internal void Set(bool enabled) => _enabled = enabled;
}
