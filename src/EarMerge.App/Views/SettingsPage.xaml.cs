using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using EarMerge.App.Controls;
using EarMerge.App.ViewModels;

namespace EarMerge.App.Views;

/// <summary>
/// Tela Configurações (Etapa 6, parte 3b). Um <see cref="DispatcherTimer"/> chama <see cref="SettingsViewModel.Refresh"/> a cada 250 ms (gravação depois de 500 ms, porta em uso, dispositivos),
/// só enquanto a página está visível e carregada; ao ficar oculta chama <see cref="SettingsViewModel.Leave"/> (grava o que for válido e devolve os campos inválidos ao valor salvo).
/// O modo estreito (abaixo de 900) empilha Saída e Microfone. "Trocar a porta" da tela Receber leva o foco ao campo da porta.
/// </summary>
public partial class SettingsPage : UserControl
{
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(250);

    private readonly DispatcherTimer _timer;
    private SettingsViewModel? _watched;

    public SettingsPage()
    {
        InitializeComponent();
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = RefreshInterval };
        _timer.Tick += (_, _) => Model?.Refresh();
        Loaded += (_, _) => UpdateTimer();
        Unloaded += (_, _) =>
        {
            _timer.Stop();
            Detach();
        };
        IsVisibleChanged += OnVisibleChanged;
        DataContextChanged += (_, _) =>
        {
            Detach();
            Attach();
        };
        SizeChanged += (_, e) => ApplyWidth(e.NewSize.Width);
    }

    private SettingsViewModel? Model => DataContext as SettingsViewModel;

    /// <summary>O temporizador está rodando (para os testes).</summary>
    public bool IsRefreshing => _timer.IsEnabled;

    private void Attach()
    {
        _watched = Model;
        if (_watched is not null) _watched.PortFocusRequested += FocusPort;
    }

    private void Detach()
    {
        if (_watched is not null) _watched.PortFocusRequested -= FocusPort;
        _watched = null;
    }

    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        UpdateTimer();
        if (!IsVisible) Model?.Leave();
    }

    private void UpdateTimer()
    {
        if (IsLoaded && IsVisible)
        {
            if (_timer.IsEnabled) return;
            Model?.Refresh();
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    // A página ainda pode estar oculta quando o pedido chega: o foco vai depois do layout, quando ela já está visível.
    private void FocusPort() => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
    {
        PortBox.Focus();
        PortBox.SelectAll();
    });

    // As setas escolhem Escuro, Claro ou Automático (G1f, 20/12/2026); a lógica é a mesma do alternador de papel da janela.
    private void OnThemeKeyDown(object sender, KeyEventArgs e) => SegmentKeys.OnPreviewKeyDown(sender, e);

    private void OnPortLostFocus(object sender, RoutedEventArgs e) => Model?.PortLostFocus();

    // Atraso (G1h, 20/12/2026): o campo só muda pelas setinhas (somente leitura, sem digitar nem colar). Um campo somente leitura perde as setas do teclado, então Cima e Baixo andam 5 em 5 aqui, parando em 20 e 40.
    private void OnDelayPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var passo = e.Key switch { Key.Up => 1, Key.Down => -1, _ => 0 };
        if (passo == 0) return;
        e.Handled = true;
        Model?.StepDelay(passo);
    }

    private void OnDelayLostFocus(object sender, RoutedEventArgs e) => Model?.DelayLostFocus();

    // Abaixo de 900 de largura útil, Saída e Microfone empilham (D9).
    private void ApplyWidth(double width)
    {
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
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(MicrophonePanel, 2);
            Grid.SetColumn(MicrophonePanel, 0);
        }
        else
        {
            grid.RowDefinitions.Clear();
            grid.ColumnDefinitions[1].Width = new GridLength(16);
            grid.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(MicrophonePanel, 0);
            Grid.SetColumn(MicrophonePanel, 2);
        }
    }
}
