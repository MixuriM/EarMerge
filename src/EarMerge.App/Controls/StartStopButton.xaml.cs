using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace EarMerge.App.Controls;

/// <summary>Botão de iniciar e parar reutilizável (Etapa 6, parte 2b): a tela Receber usa "Iniciar/Parar recepção"; a Enviar (parte 3) usa o mesmo com "Iniciar/Parar envio".</summary>
public partial class StartStopButton : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(StartStopButton));
    public static readonly DependencyProperty IsRunningProperty = DependencyProperty.Register(nameof(IsRunning), typeof(bool), typeof(StartStopButton));
    public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(nameof(Command), typeof(ICommand), typeof(StartStopButton));

    public StartStopButton() => InitializeComponent();

    public string? Text { get => (string?)GetValue(TextProperty); set => SetValue(TextProperty, value); }

    public bool IsRunning { get => (bool)GetValue(IsRunningProperty); set => SetValue(IsRunningProperty, value); }

    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
}
