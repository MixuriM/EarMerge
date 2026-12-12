using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace EarMerge.App.Controls;

/// <summary>
/// Região viva de um <c>TextBlock</c> (Etapa 6, parte 2b, D9): define o <c>AutomationProperties.LiveSetting</c> e levanta <c>LiveRegionChanged</c> quando o texto muda.
/// Só definir <c>LiveSetting</c> não basta: o <c>TextBlock</c> do WPF não levanta o evento sozinho (achado da revisão; sem confirmação no Narrador). Texto vazio ou nulo não levanta.
/// </summary>
public static class Live
{
    public static readonly DependencyProperty SettingProperty =
        DependencyProperty.RegisterAttached("Setting", typeof(AutomationLiveSetting), typeof(Live), new PropertyMetadata(AutomationLiveSetting.Off, OnSettingChanged));

    public static AutomationLiveSetting GetSetting(DependencyObject element) => (AutomationLiveSetting)element.GetValue(SettingProperty);

    public static void SetSetting(DependencyObject element, AutomationLiveSetting value) => element.SetValue(SettingProperty, value);

    private static readonly DependencyPropertyDescriptor TextDescriptor = DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));

    private static void OnSettingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock block) return;
        AutomationProperties.SetLiveSetting(block, (AutomationLiveSetting)e.NewValue);
        // Liga uma vez: Loaded liga, Unloaded desliga (o descritor guarda referência ao elemento).
        block.Loaded -= OnLoaded;
        block.Unloaded -= OnUnloaded;
        block.Loaded += OnLoaded;
        block.Unloaded += OnUnloaded;
        if (block.IsLoaded) OnLoaded(block, null!);
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        TextDescriptor.RemoveValueChanged(sender, OnTextChanged);
        TextDescriptor.AddValueChanged(sender, OnTextChanged);
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e) => TextDescriptor.RemoveValueChanged(sender, OnTextChanged);

    private static void OnTextChanged(object? sender, EventArgs e)
    {
        if (sender is not TextBlock { Text.Length: > 0 } block) return;
        if (!AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged)) return;
        UIElementAutomationPeer.CreatePeerForElement(block)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
