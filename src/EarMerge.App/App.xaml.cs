using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using EarMerge.App.Services;
using EarMerge.App.Tray;
using EarMerge.App.ViewModels;
using EarMerge.Audio;
using EarMerge.Core;
using Microsoft.Extensions.DependencyInjection;

namespace EarMerge.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private ServiceProvider? _services;
    private SenderSession? _sender;
    private FileLog? _log;
    private TrayController? _tray;
    private System.Windows.Threading.DispatcherTimer? _trayTimer;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnMainWindowClose; // a janela pode ficar escondida na bandeja: só Shutdown() ou o fechar de verdade encerram

        _instance = SingleInstance.TryAcquire();
        if (_instance is null)
        {
            Shutdown();
            return;
        }

        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EarMerge");
        var path = Path.Combine(root, "settings.json");
        var logFolder = Path.Combine(root, "logs");
        var version = (Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?").Split('+')[0];
        _log = new FileLog(logFolder, PrivacyScrubber.ForCurrentUser().Clean);
        var log = _log;
        log.Write($"EarMerge {version} iniciado");
        var store = new FileSettingsStore(path);
        var loaded = store.Load();

        var notices = new List<string>(loaded.Warnings);
        var windows = Environment.OSVersion.Version;
        if (!WindowsVersionCheck.IsSupported(windows))
            notices.Add($"Este Windows ({windows}) é mais antigo que o mínimo do EarMerge: Windows 10 build {WindowsVersionCheck.MinWindows10Build} ou superior, ou Windows 11. O app tenta abrir mesmo assim, sem garantia.");

        // Parte 3c (D3): sem papel inicial. A flag --autostart e "iniciar minimizado" são da parte 4: por enquanto o app sempre abre à mão e visível.
        var openRole = StartupPolicy.RoleToOpen(fromAutostart: false, minimized: false, loaded.Settings.ShowHomeOnStart, loaded.Settings.LastRole);

        // Parte 2a: o receptor (sessão, configurações, endereços, dispositivos e o ReceiveViewModel). Parte 3a: o emissor (SenderSession e SendViewModel).
        _services = new ServiceCollection()
            .AddSingleton<ISettingsStore>(store)
            .AddSingleton(loaded.Settings)
            .AddSingleton(sp => new SettingsService(sp.GetRequiredService<ISettingsStore>(), sp.GetRequiredService<AppSettings>()))
            .AddSingleton(sp => new ReceiverSession(
                sp.GetRequiredService<SettingsService>(),
                (mixer, registry, id) => new AudioOutput(mixer.Read, registry.RestartAll, id),
                (registry, microphoneReturn, id) =>
                {
                    var microphone = new MicrophoneController(registry, microphoneReturn, id);
                    microphone.Log += log.Write;
                    return microphone;
                }))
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
            .AddSingleton(_ => new SenderSession(SenderAdapters.Real(), action => Dispatcher.BeginInvoke(action)))
            .AddSingleton(sp => new SendViewModel(
                sp.GetRequiredService<SenderSession>(),
                sp.GetRequiredService<SettingsService>(),
                sp.GetRequiredService<DeviceCatalog>(),
                OpenUri,
                AskInstallCable))
            .AddSingleton<ThemeService>()
            .AddSingleton(sp => new ShellViewModel(
                openRole,
                notices,
                new Dictionary<AppRole, IRoleSession>
                {
                    [AppRole.Sender] = new SenderRoleSession(sp.GetRequiredService<SenderSession>()),
                    [AppRole.Receiver] = new ReceiverRoleSession(sp.GetRequiredService<ReceiverSession>()),
                },
                // Trocar de papel com sessão ativa (D8 da parte 3b): Cancelar é o botão seguro (foco inicial, Enter e Esc).
                prompt => Views.ConfirmDialog.ShowChoice(Current.MainWindow, prompt.Title, prompt.Message, prompt.ActionText, prompt.SafeText),
                log.Write))
            .AddSingleton(sp => new HomeViewModel(
                sp.GetRequiredService<ShellViewModel>(),
                sp.GetRequiredService<SettingsService>(),
                () => sp.GetRequiredService<ReceiverSession>() is { State: ReceiverState.Running } receiver ? SweptCount(receiver.Registry) : null,
                () => sp.GetRequiredService<SenderSession>().State is SenderSessionState.Starting or SenderSessionState.Running,
                uri => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true })?.Dispose(), // sem catch: a Home mostra o erro
                ProjectLinks.Site,
                () => sp.GetRequiredService<ReceiverSession>().State == ReceiverState.Error,
                () => sp.GetRequiredService<SenderSession>().State == SenderSessionState.Error,
                () => sp.GetRequiredService<SenderSession>().HasStuckMute))
            .AddSingleton(sp => new SettingsViewModel(
                sp.GetRequiredService<SettingsService>(),
                sp.GetRequiredService<ReceiverSession>(),
                sp.GetRequiredService<SenderSession>(),
                sp.GetRequiredService<DeviceCatalog>(),
                sp.GetRequiredService<ShellViewModel>(),
                theme => sp.GetRequiredService<ThemeService>().Apply(theme, sp.GetRequiredService<MainWindow>()),
                () => DiagnosticReport.Build(
                    DiagnosticSnapshot.Collect(version, Environment.OSVersion.Version, sp.GetRequiredService<ShellViewModel>().Role, sp.GetRequiredService<SettingsService>().Current,
                        sp.GetRequiredService<ReceiverSession>(), sp.GetRequiredService<SenderSession>(), log.Tail(DiagnosticReport.LogLines)),
                    PrivacyScrubber.ForCurrentUser()),
                TryCopyToClipboard,
                new LogFolderOpener(logFolder, () => Environment.GetFolderPath(Environment.SpecialFolder.Windows), info => Process.Start(info)?.Dispose()).Open))
            .AddSingleton<MainWindow>()
            .BuildServiceProvider();

        // D2 da parte 3a: o mudo que um app morto à força deixou volta antes de qualquer coisa, e as saídas do app (exceção, fim de sessão, saída do processo) o devolvem também.
        _sender = _services.GetRequiredService<SenderSession>();
        _sender.LogLine += log.Write; // antes da restauração: o que ela disser também vai para o arquivo
        var unrestored = _sender.RestorePendingOnStartup();
        // A tela Enviar tem o aviso (calmo se a saída só está desconectada, alerta se a devolução falhou). A faixa do topo só entra para quem não abre direto nela (Home ou Receptor), e só com falha de verdade.
        if (unrestored > 0 && openRole != AppRole.Sender
            && !(_sender.UnrestoredDevices.Count == unrestored && _sender.UnrestoredDevices.All(d => d.Absent)))
            notices.Add("O som deste dispositivo pode continuar mudo: um envio anterior não terminou direito e o EarMerge não conseguiu devolver o som. Tire o mudo da saída na janela Som do Windows.");
        // O último papel usado é gravado quando o usuário escolhe um papel (depois de confirmar a troca, se havia sessão).
        var settingsForRole = _services.GetRequiredService<SettingsService>();
        _services.GetRequiredService<ShellViewModel>().RoleChosen += role => settingsForRole.Update(s => s with { LastRole = role });
        // Saída desconectada que volta com o app aberto e parado: tenta devolver o mudo de novo. Na thread da interface, a mesma do início do envio.
        _services.GetRequiredService<DeviceCatalog>().Changed += () => Dispatcher.BeginInvoke(() => _sender.RetryPendingMutes());
        var settingsService = _services.GetRequiredService<SettingsService>();
        var receiver = _services.GetRequiredService<ReceiverSession>();
        settingsService.SaveFailed += reason => log.Write($"falha ao gravar as configurações: {reason}");
        receiver.LogLine += log.Write;
        DispatcherUnhandledException += (_, args) =>
        {
            _sender.EmergencyRestore(); // o som volta primeiro
            log.Write($"exceção não tratada: {args.Exception}");
            log.Flush();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            _sender.EmergencyRestore();
            log.Write($"exceção não tratada: {args.ExceptionObject}");
            log.Flush(); // o processo morre logo depois: sem isto a linha não chega ao disco
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => _sender.EmergencyRestore();
        ExitFlow? exitFlow = null;
        SessionEnding += (_, _) =>
        {
            exitFlow?.MarkExiting(); // o fechar das janelas que o WPF faz a seguir não pode perguntar nem esconder
            _sender.Stop();
        }; // na thread da interface: para tudo e devolve o mudo, e a sessão não fica 'rodando' sem guarda se o fim de sessão for cancelado

        var window = _services.GetRequiredService<MainWindow>();
        _services.GetRequiredService<ThemeService>().Apply(loaded.Settings.Theme, window);
        _instance.WhenAnotherStarts(() => Dispatcher.BeginInvoke(window.BringToFront)); // também traz a janela escondida na bandeja (D5)

        // Parte 4a: ícone na bandeja, Sair e fechar para a bandeja. O ícone fica sempre; esconder a janela só vale com a chave ligada e o ícone de fato registrado.
        var shell = _services.GetRequiredService<ShellViewModel>();
        var roleSessions = new Dictionary<AppRole, IRoleSession>
        {
            [AppRole.Sender] = new SenderRoleSession(_sender),
            [AppRole.Receiver] = new ReceiverRoleSession(receiver),
        };
        exitFlow = new ExitFlow(
            roleSessions,
            prompt =>
            {
                window.BringToFront(); // sem janela à vista o diálogo não teria dono: ela aparece e o usuário vê o que será parado
                return Views.ConfirmDialog.ShowChoice(window, prompt.Title, prompt.Message, prompt.ActionText, prompt.SafeText);
            },
            () =>
            {
                var left = _sender.EmergencyRestore();
                if (left > 0) log.Write("AVISO: saí com o mudo do som deste dispositivo sem devolver; a próxima abertura tenta de novo");
            },
            () => _tray?.Dispose(),
            () => Dispatcher.BeginInvoke(new Action(Shutdown)),
            log.Write);
        var flow = exitFlow;
        var trayApp = new TrayApp(
            shell, receiver, _sender,
            _services.GetRequiredService<SendViewModel>(), _services.GetRequiredService<ReceiveViewModel>(),
            () => window.IsHiddenOrMinimized,
            window.BringToFront,
            role =>
            {
                shell.SelectRoleCommand.Execute(role);
                window.BringToFront();
            },
            flow.RequestExit,
            log.Write);
        try
        {
            _tray = new TrayController(new ShellTrayHost(log: log.Write), trayApp, () => Environment.TickCount64);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.Write($"não consegui criar o ícone da bandeja: {ex.GetType().Name}: {ex.Message}"); // o app segue sem bandeja; fechar a janela encerra, como antes
        }

        window.CloseGuard = new WindowCloseGuard(
            () => settingsService.Current.CloseToTray,
            () => _tray?.IsRegistered ?? false,
            flow,
            window.Hide,
            () => _tray?.WindowWentToTray()).MayClose;
        window.Show();

        if (_tray is not null)
        {
            var failures = 0;
            void Tick()
            {
                try
                {
                    _tray?.Tick();
                    failures = 0;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    failures++;
                    // a leitura repete a cada segundo: loga a primeira falha e depois de 10 em 10
                    if (failures % 10 == 1) log.Write($"falha ao atualizar a bandeja ({failures}): {ex.GetType().Name}: {ex.Message}");
                }
            }

            Tick();
            _trayTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _trayTimer.Tick += (_, _) => Tick();
            _trayTimer.Start();
        }
    }

    // Diálogo do VB-Cable (D9): só a página oficial é aberta, e só se o usuário pedir. "Agora não" é o botão seguro (foco inicial, Enter e Esc).
    private static Task<bool> AskInstallCable() => Task.FromResult(Views.ConfirmDialog.ShowChoice(Current.MainWindow, "Instalar o VB-Cable?",
        "O retorno do microfone precisa do VB-Cable, um driver gratuito da VB-Audio. O EarMerge só abre a página oficial: a instalação é sua e pede administrador.",
        "Abrir página da VB-Audio", "Agora não"));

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

    // Copiar diagnóstico: devolve falso se a área de transferência estiver presa por outro programa (a tela mostra o aviso).
    private static bool TryCopyToClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            return false;
        }
    }

    // Com a Home aberta a tela Receber não roda: sem a varredura aqui, o emissor que sumiu nunca expira (e a chave do microfone dele ficaria ligada).
    private static int SweptCount(SenderRegistry? registry)
    {
        if (registry is null) return 0;
        registry.Sweep(System.Diagnostics.Stopwatch.GetTimestamp());
        return registry.Count;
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
        _sender?.EmergencyRestore(); // primeiro: o som volta mesmo que o descarte seguinte demore
        _trayTimer?.Stop();
        try
        {
            try
            {
                _tray?.Dispose(); // tira o ícone da bandeja: sem isto ele ficaria fantasma até o mouse passar por cima
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _log?.Write($"falha ao remover o ícone da bandeja: {ex.GetType().Name}: {ex.Message}");
            }

            _services?.Dispose();
        }
        finally
        {
            _log?.Write("EarMerge encerrado");
            _log?.Dispose();
            _instance?.Dispose();
        }

        base.OnExit(e);
    }
}
