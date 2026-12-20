using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EarMerge.App.Tray;

/// <summary>
/// O ícone da bandeja de verdade: <c>Shell_NotifyIcon</c> com uma janela de nível superior escondida que recebe as mensagens (uma janela só de mensagens não recebe o
/// aviso "TaskbarCreated" do Explorer). O WPF-UI.Tray 4.3.0 não tem balão nem trata o Explorer reiniciado, por isso o host é próprio e não entra pacote novo.
/// Nada aqui roda em teste: o que é decisão fica em <see cref="TrayText"/>, <see cref="TrayMenu"/>, <see cref="TrayNotifier"/> e <see cref="ExitFlow"/>.
/// </summary>
public sealed class ShellTrayHost : ITrayHost
{
    // Valores do shellapi.h e do winuser.h.
    private const uint CallbackMessage = 0x8001; // WM_APP + 1
    private const uint IconId = 1;
    private const uint NimAdd = 0, NimModify = 1, NimDelete = 2, NimSetVersion = 4;
    private const uint NifMessage = 0x1, NifIcon = 0x2, NifTip = 0x4, NifInfo = 0x10, NifShowTip = 0x80;
    private const uint NotifyIconVersion4 = 4;
    private const int NinSelect = 0x400, NinKeySelect = 0x401, NinBalloonUserClick = 0x405, WmContextMenu = 0x7B;
    private const int WmSettingChange = 0x1A, WmDisplayChange = 0x7E, WmDpiChanged = 0x2E0, WmThemeChanged = 0x31A;
    private const uint NiifInfo = 1, NiifWarning = 2, NiifError = 3, NiifNoSound = 0x10, NiifRespectQuietTime = 0x80;

    private readonly Func<bool> _isLightTaskbar;
    private readonly Action<string> _log;
    private readonly HwndSource _source;
    private readonly uint _taskbarCreated;
    private IReadOnlyList<TrayMenuItem> _menu = [];
    private TrayIconState _state;
    private string _tooltip = "EarMerge";
    private IntPtr _icon;
    private (TrayIconState State, bool Light, int Size)? _iconKey;
    private bool _added, _disposed;
    private Window? _anchor;

    public ShellTrayHost(Func<bool>? isLightTaskbar = null, Action<string>? log = null)
    {
        _log = log ?? (_ => { });
        _isLightTaskbar = isLightTaskbar ?? TaskbarTheme.IsLight;
        _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        _source = new HwndSource(new HwndSourceParameters("EarMergeTray") { WindowStyle = 0, Width = 0, Height = 0 });
        _source.AddHook(WndProc);
    }

    public event Action? Selected;

    public event Action<TrayCommand>? CommandInvoked;

    public bool IsRegistered => _added && !_disposed;

    public void Update(TrayIconState state, string tooltip, IReadOnlyList<TrayMenuItem> menu)
    {
        if (_disposed) return;
        _menu = menu;
        var tip = tooltip.Length >= TrayText.TooltipLimit ? tooltip[..(TrayText.TooltipLimit - 1)] : tooltip;
        var changed = state != _state || tip != _tooltip;
        _state = state;
        _tooltip = tip;
        if (!_added) Register();
        else
        {
            var iconChanged = RefreshIconHandle(); // sempre: com `||` o estado novo mandaria o HICON antigo
            if (changed || iconChanged) Modify();
        }
    }

    public void Notify(TrayNotification notification)
    {
        if (_disposed || !_added) return;
        var data = NewData(NifInfo);
        data.szInfoTitle = "EarMerge";
        data.szInfo = notification.Text.Length > 200 ? notification.Text[..200] : notification.Text; // o Windows recomenda no máximo 200
        data.dwInfoFlags = notification.Kind switch
        {
            TrayNotificationKind.Error => NiifError,
            TrayNotificationKind.Warning => NiifWarning,
            _ => NiifInfo,
        } | NiifNoSound | NiifRespectQuietTime;
        ShellNotifyIcon(NimModify, ref data);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_added)
        {
            var data = NewData(0);
            ShellNotifyIcon(NimDelete, ref data);
            _added = false;
        }

        _anchor?.Close();
        _source.RemoveHook(WndProc);
        _source.Dispose();
        if (_icon != IntPtr.Zero) DestroyIcon(_icon);
        _icon = IntPtr.Zero;
    }

    private void Register()
    {
        RefreshIconHandle();
        if (_icon == IntPtr.Zero)
        {
            LogOnce("o ícone da bandeja não carregou: não registrei, a janela não será escondida");
            return;
        }

        var data = NewData(NifMessage | NifIcon | NifTip | NifShowTip);
        _added = ShellNotifyIcon(NimAdd, ref data);
        if (!_added)
        {
            // Já existe (um NIM_MODIFY que falhou por tempo esgotado do Explorer não tirou o ícone): se o MODIFY passa, está registrado.
            var existing = NewData(NifIcon | NifTip | NifShowTip);
            if (!ShellNotifyIcon(NimModify, ref existing))
            {
                LogOnce("o Windows recusou o ícone da bandeja (NIM_ADD): tento de novo a cada atualização");
                return;
            }

            _added = true;
        }

        data.uVersion = NotifyIconVersion4;
        if (!ShellNotifyIcon(NimSetVersion, ref data))
        {
            // Sem a versão 4 os cliques chegam em outro formato e o ícone ficaria morto: desfaz, para a janela nunca ser escondida sem como voltar.
            ShellNotifyIcon(NimDelete, ref data);
            _added = false;
            LogOnce("o Windows recusou a versão 4 do ícone da bandeja (NIM_SETVERSION): ícone removido");
        }
    }

    private string? _lastLogged;

    // Mesma frase não se repete a cada segundo: Update tenta registrar de novo a cada atualização.
    private void LogOnce(string message)
    {
        if (_lastLogged == message) return;
        _lastLogged = message;
        _log(message);
    }

    private void Modify()
    {
        var data = NewData(NifIcon | NifTip | NifShowTip);
        if (!ShellNotifyIcon(NimModify, ref data)) _added = false; // some: o próximo Update registra de novo
    }

    private NotifyIconData NewData(uint flags) => new()
    {
        cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
        hWnd = _source.Handle,
        uID = IconId,
        uFlags = flags,
        uCallbackMessage = CallbackMessage,
        hIcon = _icon,
        szTip = _tooltip,
    };

    // Reconstrói o HICON se estado, tema da barra ou tamanho mudaram. Verdadeiro se trocou.
    private bool RefreshIconHandle()
    {
        var key = (_state, _isLightTaskbar(), TrayIconPicker.NearestSize(GetSystemMetricsForDpi(49 /* SM_CXSMICON */, GetDpiForSystem())));
        if (_iconKey == key && _icon != IntPtr.Zero) return false;

        var fresh = LoadIcon(TrayIconPicker.FileName(key.Item1, key.Item2, key.Item3));
        if (fresh == IntPtr.Zero) return false;
        var old = _icon;
        _icon = fresh;
        _iconKey = key;
        if (old != IntPtr.Zero) DestroyIcon(old); // o Windows copia o ícone a cada NIM_ADD ou NIM_MODIFY: o antigo não é mais usado
        return true;
    }

    private static IntPtr LoadIcon(string fileName)
    {
        try
        {
            var frame = BitmapFrame.Create(new Uri($"pack://application:,,,/Assets/Tray/{fileName}", UriKind.Absolute));
            var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            int w = bgra.PixelWidth, h = bgra.PixelHeight;
            var pixels = new byte[w * h * 4];
            bgra.CopyPixels(pixels, w * 4, 0);
            var color = CreateBitmap(w, h, 1, 32, pixels);
            var mask = CreateBitmap(w, h, 1, 1, null);
            try
            {
                var info = new IconInfo { fIcon = true, hbmColor = color, hbmMask = mask };
                return CreateIconIndirect(ref info);
            }
            finally
            {
                DeleteObject(color);
                DeleteObject(mask);
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return IntPtr.Zero; // Register registra a falha e não adiciona o ícone
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        try
        {
            return HandleMessage(msg, wParam, lParam, ref handled);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // Uma exceção aqui subiria até o dispatcher e derrubaria o app, talvez com a janela escondida.
            _log($"falha na mensagem {msg:X} da bandeja: {e.GetType().Name}: {e.Message}");
            return IntPtr.Zero;
        }
    }

    private IntPtr HandleMessage(int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == CallbackMessage)
        {
            handled = true;
            switch ((int)(lParam.ToInt64() & 0xFFFF))
            {
                case NinSelect:
                case NinKeySelect:
                case NinBalloonUserClick:
                    Selected?.Invoke();
                    break;
                case WmContextMenu:
                    ShowMenu((short)(wParam.ToInt64() & 0xFFFF), (short)((wParam.ToInt64() >> 16) & 0xFFFF));
                    break;
            }
        }
        else if (msg == _taskbarCreated && _taskbarCreated != 0)
        {
            _added = false; // o Explorer recomeçou e levou os ícones: registra de novo
            Register();
        }
        else if (msg is WmSettingChange or WmDisplayChange or WmDpiChanged or WmThemeChanged && _added)
        {
            if (RefreshIconHandle()) Modify();
        }

        return IntPtr.Zero;
    }

    // Janela de 1 pixel no ponto do clique: o menu do WPF só fecha ao clicar fora se a janela dele for a ativa.
    private void ShowMenu(int x, int y)
    {
        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        foreach (var item in _menu)
        {
            if (item.Separator)
            {
                menu.Items.Add(new Separator());
                continue;
            }

            var entry = new MenuItem { Header = item.Text, IsEnabled = item.Enabled };
            System.Windows.Automation.AutomationProperties.SetName(entry, item.Text);
            if (item.Command is { } command) entry.Click += (_, _) => CommandInvoked?.Invoke(command);
            menu.Items.Add(entry);
        }

        _anchor ??= new Window
        {
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            Topmost = true,
            Width = 1,
            Height = 1,
            WindowStartupLocation = WindowStartupLocation.Manual,
        };
        _anchor.Show();
        var handle = new WindowInteropHelper(_anchor).Handle;
        SetWindowPos(handle, new IntPtr(-1) /* HWND_TOPMOST */, x, y, 1, 1, 0x0010 /* SWP_NOACTIVATE */);
        _anchor.Activate();
        menu.PlacementTarget = _anchor;
        menu.Closed += (_, _) => _anchor?.Hide();
        menu.IsOpen = true;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion; // união com uTimeout
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        [MarshalAs(UnmanagedType.Bool)] public bool fIcon;
        public uint xHotspot, yHotspot;
        public IntPtr hbmMask, hbmColor;
    }

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellNotifyIcon(uint message, ref NotifyIconData data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll")]
    private static extern IntPtr CreateIconIndirect(ref IconInfo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bitsPerPixel, byte[]? bits);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);
}

/// <summary>Tema da barra de tarefas (não o do app): a chave <c>SystemUsesLightTheme</c> do Windows. Sem a chave (Windows 10 antigo) a barra é escura. Não verificado na documentação oficial: só lido na máquina de teste.</summary>
public static class TaskbarTheme
{
    public static bool IsLight()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is int value && value == 1;
    }
}
