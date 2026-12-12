using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using EarMerge.Audio;
using EarMerge.Core;
using Microsoft.Extensions.DependencyInjection;

namespace EarMerge.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instance = SingleInstance.TryAcquire();
        if (_instance is null)
        {
            Shutdown();
            return;
        }

        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EarMerge", "settings.json");
        var store = new FileSettingsStore(path);
        var loaded = store.Load();

        var notices = new List<string>(loaded.Warnings);
        var windows = Environment.OSVersion.Version;
        if (!WindowsVersionCheck.IsSupported(windows))
            notices.Add($"Este Windows ({windows}) é mais antigo que o mínimo do EarMerge: Windows 10 build {WindowsVersionCheck.MinWindows10Build} ou superior, ou Windows 11. O app tenta abrir mesmo assim, sem garantia.");

        // Parte 2a: o receptor (sessão, configurações, endereços, dispositivos e o ReceiveViewModel). O lado Emissor entra na parte 3.
        _services = new ServiceCollection()
            .AddSingleton<ISettingsStore>(store)
            .AddSingleton(loaded.Settings)
            .AddSingleton(sp => new SettingsService(sp.GetRequiredService<ISettingsStore>(), sp.GetRequiredService<AppSettings>()))
            .AddSingleton(sp => new ReceiverSession(
                sp.GetRequiredService<SettingsService>(),
                (mixer, registry, id) => new AudioOutput(mixer.Read, registry.RestartAll, id),
                (registry, microphoneReturn, id) => new MicrophoneController(registry, microphoneReturn, id)))
            .AddSingleton(_ => new LocalAddressProvider(LocalAddressProvider.ReadSystemInterfaces, LocalAddressProvider.SubscribeToSystem))
            .AddSingleton(_ => new DeviceCatalog(
                () => AudioEndpoints.ListActive(NAudio.CoreAudioApi.DataFlow.Render),
                () => AudioEndpoints.ListActive(NAudio.CoreAudioApi.DataFlow.Capture),
                onChange => new DefaultOutputWatcher(onChange)))
            .AddSingleton(sp => new ReceiveViewModel(
                sp.GetRequiredService<ReceiverSession>(),
                sp.GetRequiredService<SettingsService>(),
                sp.GetRequiredService<LocalAddressProvider>(),
                sp.GetRequiredService<DeviceCatalog>(),
                CopyToClipboard,
                openUri: OpenUri))
            .AddSingleton<ThemeService>()
            .AddSingleton(sp => new ShellViewModel(sp.GetRequiredService<AppSettings>().Role, notices))
            .AddSingleton<MainWindow>()
            .BuildServiceProvider();

        var window = _services.GetRequiredService<MainWindow>();
        _services.GetRequiredService<ThemeService>().Apply(loaded.Settings.Theme, window);
        _instance.WhenAnotherStarts(() => Dispatcher.BeginInvoke(window.BringToFront));
        window.Show();
    }

    // A área de transferência pode estar presa por outro programa (CLIPBRD_E_CANT_OPEN): copiar falha em silêncio, o endereço continua na tela.
    private static void CopyToClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch (COMException)
        {
        }
    }

    // Só abre o endereço (hoje, a página de privacidade do microfone do Windows). Se o sistema não souber abrir, não há o que fazer: a tela já diz onde ir.
    private static void OpenUri(string uri)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
