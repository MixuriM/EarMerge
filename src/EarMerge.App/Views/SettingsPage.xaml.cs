using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using EarMerge.App.Controls;
using EarMerge.App.ViewModels;
using EarMerge.Core;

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
        DataObject.AddPastingHandler(DelayBox, OnDelayPasting);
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

    // Atraso (G1h, 20/12/2026): o campo não deixa digitar o que nunca seria aceito (letras, "-", mais de 40, menos de 20, "33"). Cada tecla e cada colagem só passa se o texto resultante
    // ainda puder virar 20, 25, 30, 35 ou 40. As setinhas e as setas do teclado param em 20 e 40 (Minimum e Maximum do controle).
    private void OnDelayPreviewTextInput(object sender, TextCompositionEventArgs e) => e.Handled = !AppSettings.IsDelayPrefix(ResultingText(e.Text));

    private void OnDelayPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetData(DataFormats.UnicodeText) is not string pasted || !AppSettings.IsDelayPrefix(ResultingText(pasted)))
            e.CancelCommand();
    }

    private string ResultingText(string input) => DelayBox.Text.Remove(DelayBox.SelectionStart, DelayBox.SelectionLength).Insert(DelayBox.SelectionStart, input);

    // Texto incompleto ("3", "4" ou vazio) ao sair do campo ou apertar Enter: volta ao valor gravado, em vez de o controle escolher outro número por conta própria (3 viraria 20).
    private void OnDelayPreviewLostFocus(object sender, KeyboardFocusChangedEventArgs e) => RestoreIncompleteDelay();

    private void OnDelayPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return) RestoreIncompleteDelay();
    }

    private void RestoreIncompleteDelay()
    {
        if (Model is null || (int.TryParse(DelayBox.Text, out var typed) && AppSettings.IsValidDelay(typed))) return;
        DelayBox.Text = Model.SavedDelayMs.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private void OnDelayTextChanged(object sender, TextChangedEventArgs e) => Model?.DelayTextEdited(DelayBox.Text);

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
