using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace EarMerge.App.Controls;

/// <summary>
/// Setas do teclado num grupo de opções em segmentos (Escuro, Claro e Automático; Emissor e Receptor): a seta passa para a opção vizinha e a escolhe, como se tivesse sido clicada.
/// Feito no PreviewKeyDown, que não depende do estado das teclas nem de a opção já vir marcada pelo foco (o G1f do Marcos, 20/12/2026, mostrou que a escolha por GotKeyboardFocus não pegava).
/// Tab não passa por aqui. As setas dão a volta no grupo.
/// </summary>
public static class SegmentKeys
{
    /// <summary>Ligue ao <c>PreviewKeyDown</c> do contêiner das opções.</summary>
    public static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var step = e.Key switch { Key.Left or Key.Up => -1, Key.Right or Key.Down => 1, _ => 0 };
        if (step == 0 || sender is not DependencyObject root || Keyboard.FocusedElement is not RadioButton current)
            return;

        var options = new List<RadioButton>();
        Collect(root, options);
        var index = options.IndexOf(current);
        if (index < 0 || options.Count < 2)
            return;

        e.Handled = true;
        var next = options[(index + step + options.Count) % options.Count];
        if (next.Command is { } command && command.CanExecute(next.CommandParameter))
            command.Execute(next.CommandParameter);
        next.Focus();
    }

    private static void Collect(DependencyObject parent, List<RadioButton> into)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is RadioButton { IsVisible: true, IsEnabled: true } radio) into.Add(radio);
            else Collect(child, into);
        }
    }
}
