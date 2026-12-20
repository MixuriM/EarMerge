using System.Diagnostics;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using EarMerge.App.Views;
using EarMerge.Core;
using Wpf.Ui.Appearance;
using Wpf.Ui.Markup;
using Wpf.Ui.Controls;

namespace EarMerge.Tests;

/// <summary>
/// Thread de interface única para os testes de tela (Etapa 6, parte 2b, ETAPAS 5 e 6): cria um <c>Application</c> só com os recursos (sem janela nem <c>OnStartup</c> do app, então sem áudio, sem instância única e sem
/// escrita em %APPDATA%) e roda tudo na mesma thread STA. Nenhum teste de tela abre dispositivo de áudio.
/// </summary>
internal static class Ui
{
    private static readonly Dispatcher UiDispatcher = Start();

    private static Dispatcher Start()
    {
        Dispatcher? dispatcher = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            // Não usa o EarMerge.App.App: o Application posta o OnStartup dele no Dispatcher, e isso abriria a janela real, leria o settings.json e montaria o áudio.
            // Em vez disso, um Application vazio com os mesmos recursos do App.xaml (Tokens, Controls e AppResources, na mesma ordem do App.xaml).
            // A janela real usa pack://application:,,,/Assets/EarMerge.ico, que procura no ResourceAssembly. No host de teste ele seria o do teste: aponta para o App (só testes).
            typeof(Application).GetField("_resourceAssembly", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.SetValue(null, typeof(EarMerge.App.MainWindow).Assembly);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; // fechar a última janela de um teste (diálogo) não pode encerrar o Application dos outros
            app.Resources.MergedDictionaries.Add(new ThemesDictionary { Theme = ApplicationTheme.Dark });
            app.Resources.MergedDictionaries.Add(new ControlsDictionary());
            foreach (var nome in new[] { "Tokens", "Controls", "AppResources" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/EarMerge.App;component/Resources/{nome}.xaml") });
            _ = new ThemeService(); // escuta a troca de tema e aplica o destaque turquesa e as cores de estado
            ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.None, updateAccent: false);
            ready.Set();
            Dispatcher.Run();
        })
        { IsBackground = true, Name = "UI dos testes" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        return dispatcher!;
    }

    public static T Run<T>(Func<T> action) => UiDispatcher.Invoke(action);

    public static void Run(Action action) => UiDispatcher.Invoke(action);

    public static void SetTheme(bool dark) => Run(() => ApplicationThemeManager.Apply(dark ? ApplicationTheme.Dark : ApplicationTheme.Light, WindowBackdropType.None, updateAccent: false));
}

/// <summary>Tela Receber montada com os falsos da parte 2a: sessão com UDP real em 127.0.0.1, saída e microfone falsos, relógio virtual, mixer real (os níveis e os estados vêm do Core de verdade).</summary>
internal sealed class ReceiveScreen : IDisposable
{
    private static readonly long TicksPerMs = Stopwatch.Frequency / 1000;
    private readonly FakeStore _store = new();
    private readonly List<string> _log = [];
    private readonly Dictionary<SenderKey, (uint Sequence, uint Timestamp)> _counters = [];
    private readonly LocalAddressProvider _addresses;
    private readonly DeviceCatalog _devices;
    private long _now = Stopwatch.GetTimestamp();
    private Mixer? _mixer;

    public ReceiveScreen(bool twoNetworks = true, int? port = null)
    {
        Settings = new SettingsService(_store, AppSettings.Defaults with { Port = port ?? SessionRig.FreePort() });
        Session = new ReceiverSession(
            Settings,
            (mixer, _, id) =>
            {
                _mixer = mixer;
                var output = new FakeOutput(id, _log) { DeviceName = "Headset (L80PRO)", LatencyMilliseconds = 5 };
                Output = output;
                return output;
            },
            (_, _, id) =>
            {
                var microphone = new FakeMicrophone(id, _log) { DeviceName = "Microfone (L80PRO)" };
                Microphone = microphone;
                return microphone;
            });
        List<LocalInterface> network = [new("Wi-Fi", true, true, [IPAddress.Parse("192.168.0.14")])];
        if (twoNetworks) network.Add(new("Ethernet", true, false, [IPAddress.Parse("192.168.0.20")]));
        _addresses = new LocalAddressProvider(() => network, _ => new Nada());
        _devices = new DeviceCatalog(() => [new("saida-1", "Headset (L80PRO)", EndpointKind.Headset, true), new("saida-2", "Alto-falantes (Realtek)", EndpointKind.Speakers), new("saida-3", "LG TV (HDMI)", EndpointKind.Display)], () => [new("mic-1", "Microfone (L80PRO)", EndpointKind.Headset, true), new("mic-2", "Microfone (Realtek)", EndpointKind.Microphone)], _ => new Nada());
        Settings.Update(s => s with { OutputDeviceId = "saida-1", MicrophoneId = "mic-1" });
        Copied = [];
        Vm = new ReceiveViewModel(Session, Settings, _addresses, _devices, Copied.Add, () => _now);
    }

    private sealed class Nada : IDisposable
    {
        public void Dispose()
        {
        }
    }

    public long Now => _now;

    /// <summary>Ajuste feito já com a página ligada e atualizada, logo antes do desenho (a página chama <c>Refresh</c> ao ficar visível e a cada 34 ms, e refaria o que foi escrito antes).</summary>
    public Action? AfterAttach { get; set; }

    public SettingsService Settings { get; }
    public ReceiverSession Session { get; }
    public ReceiveViewModel Vm { get; }
    public List<string> Copied { get; }
    public FakeOutput? Output { get; private set; }
    public FakeMicrophone? Microphone { get; private set; }

    public static SenderKey Key(byte last, ushort port) => new(0x0000A8C0u | ((uint)last << 24), port);

    public void Start()
    {
        Vm.ToggleReceptionCommand.Execute(null);
        Vm.Refresh();
    }

    public void Name(SenderKey key, string name)
    {
        var payload = new byte[SenderName.MaxPayloadBytes];
        var size = SenderName.Write(name, payload);
        Session.Registry!.Push(key, JitterTestSupport.Header(0, 0, size) with { Channel = PacketChannel.Control }, payload.AsSpan(0, size), _now);
    }

    public void Ping(SenderKey key)
    {
        var payload = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Ping, 1, _now, 6000).Write(payload); // RTT informado de 6 ms
        Session.Registry!.Push(key, JitterTestSupport.Header(0, 0, payload.Length) with { Channel = PacketChannel.Control }, payload, _now);
    }

    /// <summary>Alimenta o emissor com tom de <paramref name="amplitude"/> por <paramref name="ms"/> milissegundos de tempo virtual, puxando o mixer a cada bloco (o que mede o nível e move o estado).</summary>
    public void Feed(SenderKey key, int ms, double amplitude)
    {
        var read = new byte[JitterTestSupport.Block * 4];
        for (var elapsed = 0; elapsed < ms; elapsed += 5)
        {
            var (sequence, timestamp) = _counters.GetValueOrDefault(key);
            var payload = JitterTestSupport.Payload(JitterTestSupport.Block, j => (short)(amplitude * 32767 * Math.Sin(2 * Math.PI * 440 * (timestamp + j) / 48000)));
            Session.Registry!.Push(key, JitterTestSupport.Header(sequence, timestamp, payload.Length), payload, _now);
            _counters[key] = (sequence + 1, timestamp + (uint)JitterTestSupport.Block);
            _mixer!.Read(read, _now);
            _now += 5 * TicksPerMs;
        }
    }

    /// <summary>Deixa o tempo virtual correr sem pacotes (para o estado passar a ocioso e a desconectado).</summary>
    public void Silence(int ms) => _now += ms * TicksPerMs;

    public void Refresh() => Vm.Refresh();

    public void Dispose()
    {
        Session.Dispose();
        _addresses.Dispose();
        _devices.Dispose();
    }

    // Renderização -------------------------------------------------------------------------------------------------

    /// <summary>Monta a página no tamanho dado (largura fixa, altura do conteúdo) e devolve o desenho. Se <paramref name="path"/> não for nulo, grava o PNG.</summary>
    public static (ReceivePage Page, double Height) Layout(ReceiveViewModel vm, double width)
    {
        var page = new ReceivePage { DataContext = vm };
        var host = new Border { Width = width, Child = page };
        host.SetResourceReference(Border.BackgroundProperty, "ApplicationBackgroundBrush");
        Measure(host, width);
        return (page, host.ActualHeight);
    }

    /// <summary>Roda a fila do dispatcher por <paramref name="ms"/> milissegundos (as animações do WPF só andam com o relógio rodando).</summary>
    public static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    /// <summary>Liga o elemento a uma fonte de apresentação (HwndSource sem estilo visível, fora da tela): sem ela <c>IsVisible</c> fica falso e gatilhos e animações do WPF não rodam como no app.</summary>
    public static HwndSource Attach(FrameworkElement host)
    {
        var parameters = new HwndSourceParameters("EarMergeTeste", 100, 100) { PositionX = -32000, PositionY = -32000, WindowStyle = unchecked((int)0x80000000) /* WS_POPUP, sem WS_VISIBLE */ };
        return new HwndSource(parameters) { RootVisual = host };
    }

    /// <summary>Monta a página ligada a uma fonte de apresentação, já medida e com as animações assentadas. Quem chama descarta o <see cref="HwndSource"/>.</summary>
    public static (ReceivePage Page, HwndSource Source) Mount(ReceiveScreen screen, double width)
    {
        var page = new ReceivePage { DataContext = screen.Vm };
        var host = new Border { Width = width, Child = page };
        host.SetResourceReference(Border.BackgroundProperty, "ApplicationBackgroundBrush");
        var source = Attach(host);
        Measure(host, width);
        Pump(400);
        Measure(host, width);
        return (page, source);
    }

    public static void Measure(Border host, double width)
    {
        for (var pass = 0; pass < 3; pass++)
        {
            host.Measure(new Size(width, double.PositiveInfinity));
            host.Arrange(new Rect(0, 0, width, host.DesiredSize.Height));
            host.UpdateLayout();
        }
    }

    public static void Render(ReceiveScreen screen, double width, string? path, Action<ReceivePage>? tweak = null)
    {
        var page = new ReceivePage { DataContext = screen.Vm };
        tweak?.Invoke(page);
        var host = new Border { Width = width, Child = page };
        host.SetResourceReference(Border.BackgroundProperty, "ApplicationBackgroundBrush");
        using var source = Attach(host);
        Measure(host, width);
        Pump(500); // deixa as animações de abrir o cartão e da chave terminarem antes de desenhar
        screen.AfterAttach?.Invoke(); // depois do Pump: o temporizador da página roda durante ele e refaria o que fosse escrito antes
        Measure(host, width);
        if (path is null) return;

        var height = Math.Max(1, Math.Ceiling(host.ActualHeight));
        var bitmap = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(host);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = File.Create(path);
        encoder.Save(stream);
    }
}
