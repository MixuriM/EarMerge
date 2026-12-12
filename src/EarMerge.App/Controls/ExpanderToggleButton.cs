using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls.Primitives;

namespace EarMerge.App.Controls;

/// <summary>
/// Cabeçalho do cartão do emissor (Etapa 6, parte 2b, D9): um <c>ToggleButton</c> que também responde ao padrão ExpandCollapse da UI Automation, para o leitor de tela dizer
/// "expandido" ou "recolhido" em vez de "pressionado". O foco do teclado fica neste botão, então é aqui que o padrão precisa estar.
/// </summary>
public sealed class ExpanderToggleButton : ToggleButton
{
    protected override AutomationPeer OnCreateAutomationPeer() => new ExpanderToggleButtonPeer(this);

    private sealed class ExpanderToggleButtonPeer(ExpanderToggleButton owner) : ToggleButtonAutomationPeer(owner), IExpandCollapseProvider
    {
        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.ExpandCollapse ? this : base.GetPattern(patternInterface);

        public ExpandCollapseState ExpandCollapseState => owner.IsChecked == true ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

        public void Expand() => owner.Dispatcher.Invoke(() => owner.IsChecked = true);

        public void Collapse() => owner.Dispatcher.Invoke(() => owner.IsChecked = false);

        protected override string GetClassNameCore() => nameof(ExpanderToggleButton);

        // O padrão Toggle diria "ligado" para o cartão aberto; o estado certo é o do ExpandCollapse. O botão deixa de se anunciar como chave.
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
    }
}
