using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using EarMerge.App.Controls;
using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using Wpf.Ui.Controls;

namespace EarMerge.App;

public partial class MainWindow : FluentWindow
{
    private const double DefaultWidth = 1000, DefaultHeight = 720;
    private readonly ThemeService _theme;
    private readonly MotionWatcher _motion;
    private readonly ReceiveViewModel _receive;

    public MainWindow(ShellViewModel viewModel, ReceiveViewModel receive, ThemeService theme)
    {
        _theme = theme;
        _receive = receive;
        WindowBackdropType = theme.Backdrop;

        DataContext = viewModel;
        InitializeComponent();
        ReceiveView.DataContext = receive;
        ReceiveView.OpenSettingsCommand = viewModel.OpenSettingsCommand; // "Trocar a porta" abre Configurações (D6)

        // "Reduzir movimento" do Windows (D8): vale sem reiniciar o app. Os modelos de controle leem Motion.IsReduced e os medidores o ReduceMotion do view model.
        _motion = new MotionWatcher(ApplyMotion);
        ApplyMotion(_motion.IsReduced);
        // O aviso do UISettings não chegou ao religar os efeitos com o app aberto (R1o): relê também ao voltar o foco e na mudança do parâmetro.
        Activated += (_, _) => ApplyMotion(_motion.IsReduced);

        SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        Closed += (_, _) =>
        {
            SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _motion.Dispose();
        };
    }

    /// <summary>Traz a janela para a frente, mesmo minimizada.</summary>
    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
    }

    // Tamanho e posição iniciais: o padrão 1000 por 720, limitado a 90% da área útil do monitor (em pixels, convertidos
    // pela escala), e centralizado. Só aqui o HWND existe e a escala do monitor é conhecida. O mínimo 720 por 440 está no XAML.
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        var monitor = MonitorFromWindow(new WindowInteropHelper(this).Handle, 2 /* MONITOR_DEFAULTTONEAREST */);
        if (!GetMonitorInfo(monitor, ref info)) return;

        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var work = info.Work;
        var (width, height) = WindowFit.Fit(DefaultWidth, DefaultHeight, work.Right - work.Left, work.Bottom - work.Top, scale);
        Width = width;
        Height = height;
        Left = (work.Left + ((work.Right - work.Left) - width * scale) / 2) / scale;
        Top = (work.Top + ((work.Bottom - work.Top) - height * scale) / 2) / scale;
    }

    private void ApplyMotion(bool reduced)
    {
        Motion.SetIsReduced(this, reduced);
        _receive.ReduceMotion = reduced;
    }

    // Trocar de tema de contraste (Aquáticos para Deserto, por exemplo) não muda o HighContrast, mas muda as cores do sistema: refaz as cores. O evento vem de outra thread.
    private void OnUserPreferenceChanged(object? sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (e.Category is Microsoft.Win32.UserPreferenceCategory.Color or Microsoft.Win32.UserPreferenceCategory.General)
            Dispatcher.BeginInvoke(() =>
            {
                if (SystemParameters.HighContrast) _theme.Reapply();
            });
    }

    // Alto contraste ligado ou desligado com o app aberto: refaz o tema e o fundo (e o quadro da janela) sem Mica.
    // Animações do Windows ligadas ou desligadas: relê a opção.
    private void OnSystemParameterChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
            Dispatcher.BeginInvoke(() =>
            {
                _theme.Reapply();
                WindowBackdropType = _theme.Backdrop;
            });
        else if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
            Dispatcher.BeginInvoke(() => ApplyMotion(_motion.IsReduced));
    }

    // As setas só moviam o foco: a página mudava depois de Espaço ou Enter (P2, F2). Item que recebe o foco por seta
    // passa a ser o escolhido: Emissor e Receptor mostram a sua página e a engrenagem abre Configurações.
    // Tab não conta, só as setas.
    private void OnNavigationFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!(Keyboard.IsKeyDown(Key.Left) | Keyboard.IsKeyDown(Key.Right) | Keyboard.IsKeyDown(Key.Up) | Keyboard.IsKeyDown(Key.Down)))
            return;

        var viewModel = (ShellViewModel)DataContext;
        switch (e.NewFocus)
        {
            case RadioButton { IsChecked: false, Command: { } comando } segmento when comando.CanExecute(segmento.CommandParameter):
                comando.Execute(segmento.CommandParameter);
                break;
            case Wpf.Ui.Controls.Button when viewModel.Page != ShellPage.Settings:
                viewModel.OpenSettingsCommand.Execute(null);
                break;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public Rect Monitor; public Rect Work; public uint Flags; }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
