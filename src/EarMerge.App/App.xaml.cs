using System.IO;
using System.Windows;
using EarMerge.App.Services;
using EarMerge.App.ViewModels;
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

        // Core, Audio e Network entram aqui nas partes 2 e 3, quando uma tela usar.
        _services = new ServiceCollection()
            .AddSingleton<ISettingsStore>(store)
            .AddSingleton(loaded.Settings)
            .AddSingleton<ThemeService>()
            .AddSingleton(sp => new ShellViewModel(sp.GetRequiredService<AppSettings>().Role, notices))
            .AddSingleton<MainWindow>()
            .BuildServiceProvider();

        var window = _services.GetRequiredService<MainWindow>();
        _services.GetRequiredService<ThemeService>().Apply(loaded.Settings.Theme, window);
        _instance.WhenAnotherStarts(() => Dispatcher.BeginInvoke(window.BringToFront));
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
