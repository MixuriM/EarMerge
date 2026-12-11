using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using Wpf.Ui.Controls;

namespace EarMerge.App;

public partial class MainWindow : FluentWindow
{
    public MainWindow(ShellViewModel viewModel, ThemeService theme)
    {
        // Padrão 1000 por 720; em tela menor, 90% da área útil. O mínimo 720 por 440 está no XAML.
        var area = System.Windows.SystemParameters.WorkArea;
        Width = Math.Min(1000, area.Width * 0.9);
        Height = Math.Min(720, area.Height * 0.9);
        WindowBackdropType = theme.Backdrop;

        DataContext = viewModel;
        InitializeComponent();
    }

    /// <summary>Traz a janela para a frente, mesmo minimizada.</summary>
    public void BringToFront()
    {
        if (WindowState == System.Windows.WindowState.Minimized) WindowState = System.Windows.WindowState.Normal;
        Show();
        Activate();
    }
}
