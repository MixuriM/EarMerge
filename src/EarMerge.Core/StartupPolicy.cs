namespace EarMerge.Core;

/// <summary>
/// Decisão de abertura do app (Etapa 6, parte 3c, D3). Função pura: o <c>App</c> só a chama e a parte 4 liga <paramref name="fromAutostart"/> à flag <c>--autostart</c> e
/// <paramref name="minimized"/> a "iniciar minimizado" (tarefas 6.5 e 6.6 do plano).
/// </summary>
public static class StartupPolicy
{
    /// <summary>
    /// Qual papel abrir: um papel, ou nulo para a Home. Iniciado pelo Windows ou minimizado, a Home nunca abre sozinha: vai para o último papel (sem último papel não há o que retomar, e o
    /// resultado é nulo; a janela nem aparece, então não há tela para ver). Aberto à mão, a Home abre com a caixa ligada; desligada, abre o último papel, e sem ele a Home mesmo assim.
    /// </summary>
    public static AppRole? RoleToOpen(bool fromAutostart, bool minimized, bool showHome, AppRole? lastRole) =>
        fromAutostart || minimized || !showHome ? lastRole : null;
}
