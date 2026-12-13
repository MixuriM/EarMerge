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
            AttachTrace();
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

    // Diagnóstico da tremida (UiTrace, só com EARMERGE_DIAG=1): tamanho e posição da janela, rolagem, largura da página e travadas da interface.
    private DispatcherTimer? _stallTimer;
    private long _lastStallTick;

    private void AttachTrace()
    {
        if (Environment.GetEnvironmentVariable("EARMERGE_DIAG") != "1" || _stallTimer is not null) return;
        if (_window is not null)
        {
            _window.SizeChanged += (_, e) => Services.UiTrace.Write($"janela tamanho {e.NewSize.Width:F0}x{e.NewSize.Height:F0}");
            _window.LocationChanged += (_, _) => Services.UiTrace.Write($"janela posição {_window.Left:F0},{_window.Top:F0}");
        }

        SizeChanged += (_, e) => Services.UiTrace.Write($"página tamanho {e.NewSize.Width:F1}x{e.NewSize.Height:F1}");
        if (Content is ScrollViewer scroll)
            scroll.ScrollChanged += (_, e) => Services.UiTrace.Write($"rolagem extensão {e.ExtentHeight:F0} (variou {e.ExtentHeightChange:F0}) viewport {e.ViewportHeight:F0}x{e.ViewportWidth:F0} (variou {e.ViewportHeightChange:F0}x{e.ViewportWidthChange:F0}) deslocamento {e.VerticalOffset:F0}");

        _lastStallTick = System.Diagnostics.Stopwatch.GetTimestamp();
        _stallTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(10) };
        _stallTimer.Tick += (_, _) =>
        {
            var gap = System.Diagnostics.Stopwatch.GetElapsedTime(_lastStallTick).TotalMilliseconds;
            _lastStallTick = System.Diagnostics.Stopwatch.GetTimestamp();
            if (gap > 40) Services.UiTrace.Write($"interface parada por {gap:F0} ms");
        };
        _stallTimer.Start();
    }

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
    private void OnChooseOutput(object sender, RoutedEventArgs e)
    {
        OutputBox.Focus();
        OutputBox.IsDropDownOpen = true;
    }
}
