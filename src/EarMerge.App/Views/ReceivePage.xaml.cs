using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using EarMerge.App.Controls;
using EarMerge.App.ViewModels;

namespace EarMerge.App.Views;

/// <summary>
/// Tela Receber (Etapa 6, parte 2b). Um <see cref="DispatcherTimer"/> chama <see cref="ReceiveViewModel.Refresh"/> a no máximo 30 vezes por segundo (D5), só enquanto a página
/// está visível e carregada: para ao ocultar (outra página, papel Emissor, Configurações) e ao descarregar. Sem timer por cartão. O modo estreito (D7) é escrito aqui, pela largura.
/// </summary>
public partial class ReceivePage : UserControl
{
    /// <summary>Intervalo do temporizador: 34 ms, ou seja, até 29,4 atualizações por segundo (o limite de D5 é 30).</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(34);

    public static readonly DependencyProperty OpenSettingsCommandProperty =
        DependencyProperty.Register(nameof(OpenSettingsCommand), typeof(ICommand), typeof(ReceivePage));

    private readonly DispatcherTimer _timer;
    private Window? _window;

    public ReceivePage()
    {
        InitializeComponent();
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = RefreshInterval };
        _timer.Tick += OnTick;
        Loaded += (_, _) =>
        {
            _window = Window.GetWindow(this);
            if (_window is not null) _window.StateChanged += OnWindowStateChanged;
            UpdateTimer();
        };
        Unloaded += (_, _) =>
        {
            if (_window is not null) _window.StateChanged -= OnWindowStateChanged;
            _window = null;
            _timer.Stop();
        };
        IsVisibleChanged += (_, _) => UpdateTimer();
        SizeChanged += (_, e) => ApplyWidth(e.NewSize.Width);
    }

    /// <summary>Comando da engrenagem de Configurações, para o botão "Trocar a porta" (D6). A janela liga ao <c>ShellViewModel</c>.</summary>
    public ICommand? OpenSettingsCommand
    {
        get => (ICommand?)GetValue(OpenSettingsCommandProperty);
        set => SetValue(OpenSettingsCommandProperty, value);
    }

    /// <summary>O temporizador está rodando (para os testes).</summary>
    public bool IsRefreshing => _timer.IsEnabled;

    // Janela minimizada continua com IsVisible verdadeiro no WPF: sem olhar o estado, o temporizador rodaria 29 vezes por segundo sem ninguém ver.
    private void OnWindowStateChanged(object? sender, EventArgs e) => UpdateTimer();

    private void UpdateTimer()
    {
        if (IsLoaded && IsVisible && _window?.WindowState != WindowState.Minimized)
        {
            if (_timer.IsEnabled) return;
            Refresh(); // um desenho na hora: a página volta já atualizada, sem esperar o primeiro tique
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    private void OnTick(object? sender, EventArgs e) => Refresh();

    private void Refresh() => (DataContext as ReceiveViewModel)?.Refresh();

    // D7: abaixo de 900 de largura útil, Saída e Microfone empilham e o cartão perde Perda e RTT.
    private void ApplyWidth(double width)
    {
        Controls.Layout.SetIsCompact(this, width < Controls.Layout.CompactBelow);
        var narrow = width < Controls.Layout.NarrowBelow;
        if (Controls.Layout.GetIsNarrow(this) == narrow) return;
        Controls.Layout.SetIsNarrow(this, narrow);

        var grid = DevicesGrid;
        if (narrow)
        {
            grid.ColumnDefinitions[1].Width = new GridLength(0);
            grid.ColumnDefinitions[2].Width = new GridLength(0);
            grid.RowDefinitions.Clear();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(16) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(MicrophoneCard, 2);
            Grid.SetColumn(MicrophoneCard, 0);
        }
        else
        {
            grid.RowDefinitions.Clear();
            grid.ColumnDefinitions[1].Width = new GridLength(16);
            grid.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(MicrophoneCard, 0);
            Grid.SetColumn(MicrophoneCard, 2);
        }
    }

    // "Escolher outra saída": leva o foco à lista de saída e abre a lista.
    // O mesmo caminho do "Escolher outra saída" (Click), sem o Binding por ancestral, que no G1e do Marcos (20/12/2026) não respondeu ao clique de verdade.
    private void OnChangePort(object sender, RoutedEventArgs e)
    {
        if (OpenSettingsCommand is { } command && command.CanExecute(null)) command.Execute(null);
    }

    private void OnChooseOutput(object sender, RoutedEventArgs e)
    {
        OutputBox.Focus();
        OutputBox.IsDropDownOpen = true;
    }
}
