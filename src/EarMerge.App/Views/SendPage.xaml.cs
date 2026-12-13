using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using EarMerge.App.ViewModels;

namespace EarMerge.App.Views;

/// <summary>
/// Tela Enviar (Etapa 6, parte 3a). Um <see cref="DispatcherTimer"/> chama <see cref="SendViewModel.Refresh"/> a no máximo 30 vezes por segundo (D10), só enquanto a página
/// está visível e carregada e a janela não está minimizada, como a tela Receber.
/// </summary>
public partial class SendPage : UserControl
{
    private readonly DispatcherTimer _timer;
    private Window? _window;

    public SendPage()
    {
        InitializeComponent();
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = ReceivePage.RefreshInterval };
        _timer.Tick += (_, _) => Refresh();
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
        SizeChanged += (_, e) =>
        {
            // Mesmos limites da tela Receber: abaixo de 900 as faixas empilham o texto e os botões.
            Controls.Layout.SetIsCompact(this, e.NewSize.Width < Controls.Layout.CompactBelow);
            Controls.Layout.SetIsNarrow(this, e.NewSize.Width < Controls.Layout.NarrowBelow);
        };
    }

    /// <summary>O temporizador está rodando (para os testes).</summary>
    public bool IsRefreshing => _timer.IsEnabled;

    private void OnWindowStateChanged(object? sender, EventArgs e) => UpdateTimer();

    private void UpdateTimer()
    {
        if (IsLoaded && IsVisible && _window?.WindowState != WindowState.Minimized)
        {
            if (_timer.IsEnabled) return;
            Refresh();
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    private void Refresh() => (DataContext as SendViewModel)?.Refresh();
}
