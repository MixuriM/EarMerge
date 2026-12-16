using System.Windows.Controls;
using System.Windows.Threading;
using EarMerge.App.ViewModels;

namespace EarMerge.App.Views;

/// <summary>
/// Home (Etapa 6, parte 3c). Um <see cref="DispatcherTimer"/> chama <see cref="HomeViewModel.Refresh"/> a cada 250 ms, só enquanto a página está visível e carregada: com a Home aberta a tela Receber
/// não atualiza, então o estado dos cartões ("Recebendo: N emissores") vem daqui. O layout é o mesmo de 720 a 1280: não há modo estreito (o de 900 não foi desenhado; ver docs/etapa-6-resultados.md).
/// </summary>
public partial class HomePage : UserControl
{
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(250);

    private readonly DispatcherTimer _timer;

    public HomePage()
    {
        InitializeComponent();
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = RefreshInterval };
        _timer.Tick += (_, _) =>
        {
            try
            {
                Model?.Refresh();
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                _timer.Stop(); // uma falha na leitura do estado não pode derrubar a janela a cada 250 ms; os cartões ficam como estavam
                System.Diagnostics.Debug.WriteLine($"HomePage.Refresh: {e}");
            }
        };
        Loaded += (_, _) => UpdateTimer();
        Unloaded += (_, _) => _timer.Stop();
        IsVisibleChanged += (_, _) => UpdateTimer();
    }

    private HomeViewModel? Model => DataContext as HomeViewModel;

    /// <summary>O temporizador está rodando (para os testes).</summary>
    public bool IsRefreshing => _timer.IsEnabled;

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
}
