using System.Windows;
using Windows.UI.ViewManagement;

namespace EarMerge.App.Controls;

/// <summary>
/// "Reduzir movimento" (Etapa 6, parte 2b, D8). <see cref="IsReducedProperty"/> herda pela árvore: a janela escreve nela e os modelos de controle trocam
/// a animação por mudança instantânea. A fonte é <c>UISettings.AnimationsEnabled</c> (o que a Microsoft recomenda em "Tailoring effects and experiences";
/// o evento <c>AnimationsEnabledChanged</c> existe a partir do Windows 10 build 19041). Escolha entre isso e <c>SystemParameters.ClientAreaAnimation</c>: sem fonte que decida, não verificado em execução.
/// </summary>
public static class Motion
{
    public static readonly DependencyProperty IsReducedProperty =
        DependencyProperty.RegisterAttached("IsReduced", typeof(bool), typeof(Motion), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetIsReduced(DependencyObject element) => (bool)element.GetValue(IsReducedProperty);

    public static void SetIsReduced(DependencyObject element, bool value) => element.SetValue(IsReducedProperty, value);
}

/// <summary>Lê e acompanha a opção de animações do Windows. O evento chega em outra thread: o aviso é reenviado para a da interface.</summary>
public sealed class MotionWatcher : IDisposable
{
    private readonly UISettings? _settings;
    private readonly Action<bool> _changed;
    private readonly System.Windows.Threading.Dispatcher _dispatcher;

    public MotionWatcher(Action<bool> changed)
    {
        _changed = changed;
        _dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        try
        {
            _settings = new UISettings();
            _settings.AnimationsEnabledChanged += OnChanged;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException or PlatformNotSupportedException)
        {
            _settings = null; // sem a opção do Windows: animações ligadas
        }
    }

    /// <summary>Verdadeiro se o usuário desligou as animações do Windows.</summary>
    public bool IsReduced => _settings is { AnimationsEnabled: false };

    private void OnChanged(UISettings sender, UISettingsAnimationsEnabledChangedEventArgs args) => _dispatcher.BeginInvoke(() => _changed(IsReduced));

    public void Dispose()
    {
        if (_settings is not null) _settings.AnimationsEnabledChanged -= OnChanged;
    }
}
