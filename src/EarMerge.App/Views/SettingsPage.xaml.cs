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

    // As setas só moviam o foco entre Escuro, Claro e Automático (G1f, 20/12/2026): a opção que recebe o foco por seta passa a ser a escolhida, como no alternador de papel da janela.
    // Tab não conta, só as setas.
    private void OnThemeFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!(Keyboard.IsKeyDown(Key.Left) | Keyboard.IsKeyDown(Key.Right) | Keyboard.IsKeyDown(Key.Up) | Keyboard.IsKeyDown(Key.Down)))
            return;

        if (e.NewFocus is RadioButton { IsChecked: false, Command: { } comando } opcao && comando.CanExecute(opcao.CommandParameter))
            comando.Execute(opcao.CommandParameter);
    }

    private void OnPortLostFocus(object sender, RoutedEventArgs e) => Model?.PortLostFocus();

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
