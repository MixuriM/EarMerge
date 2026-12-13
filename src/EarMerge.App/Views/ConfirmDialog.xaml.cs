using System.Windows;
using Wpf.Ui.Controls;

namespace EarMerge.App.Views;

/// <summary>
/// Diálogo de duas escolhas. <see cref="ShowChoice"/> devolve verdadeiro só se o usuário escolher a ação (a que desfaz algo). Esc, fechar e Enter dão o botão seguro,
/// que também recebe o foco inicial (Etapa 5, parte 2b: foco inicial no botão que não desfaz nada).
/// </summary>
public partial class ConfirmDialog : FluentWindow
{
    public ConfirmDialog(string title, string message, string actionText, string safeText)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        ActionButton.Content = actionText;
        SafeButton.Content = safeText;
    }

    /// <summary>A escolha foi a ação.</summary>
    public bool ActionChosen { get; private set; }

    private void OnAction(object sender, RoutedEventArgs e)
    {
        ActionChosen = true;
        DialogResult = true;
    }

    private void OnSafe(object sender, RoutedEventArgs e) => DialogResult = false;

    /// <summary>Mostra o diálogo sobre o dono e devolve se a ação foi escolhida. Sem dono (janela fechada), devolve falso.</summary>
    public static bool ShowChoice(Window? owner, string title, string message, string actionText, string safeText)
    {
        if (owner is null) return false;
        var dialog = new ConfirmDialog(title, message, actionText, safeText) { Owner = owner };
        dialog.ShowDialog();
        return dialog.ActionChosen;
    }
}
