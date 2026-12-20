namespace EarMerge.App.Tray;

/// <summary>
/// O ícone da bandeja visto pelo resto do app (D11): ícone, tooltip, menu e balão. A implementação de verdade (<see cref="ShellTrayHost"/>) mexe no Windows;
/// os testes usam um falso, porque ícone de bandeja real não roda em teste. Tudo na thread da interface.
/// </summary>
public interface ITrayHost : IDisposable
{
    /// <summary>Clique simples ou Enter no ícone, ou clique no balão: abre ou traz a janela.</summary>
    event Action? Selected;

    /// <summary>Item do menu escolhido (clique ou teclado).</summary>
    event Action<TrayCommand>? CommandInvoked;

    /// <summary>O ícone está de fato na bandeja. Sem ele (Explorer fora do ar), esconder a janela a deixaria sem como voltar.</summary>
    bool IsRegistered { get; }

    /// <summary>Troca ícone, tooltip e menu. Só toca no Windows se algo mudou; se o ícone sumiu (Explorer reiniciado), registra de novo.</summary>
    void Update(TrayIconState state, string tooltip, IReadOnlyList<TrayMenuItem> menu);

    /// <summary>Balão sem som. O tempo na tela é do Windows.</summary>
    void Notify(TrayNotification notification);
}
