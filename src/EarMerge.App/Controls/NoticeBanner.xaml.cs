using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace EarMerge.App.Controls;

public enum NoticeSeverity { Info, Warning, Error }

/// <summary>Faixa de aviso reutilizável (Etapa 6, parte 2b): título, mensagem, gravidade e um slot de botões. Erro de uma ação pedida anuncia como assertivo; o resto como educado (Etapa 5, parte 3).</summary>
public partial class NoticeBanner : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(NoticeBanner));
    public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(nameof(Message), typeof(string), typeof(NoticeBanner));
    public static readonly DependencyProperty SeverityProperty = DependencyProperty.Register(nameof(Severity), typeof(NoticeSeverity), typeof(NoticeBanner), new PropertyMetadata(NoticeSeverity.Info));
    public static readonly DependencyProperty ActionsProperty = DependencyProperty.Register(nameof(Actions), typeof(object), typeof(NoticeBanner));
    public static readonly DependencyProperty LiveSettingProperty = DependencyProperty.Register(nameof(LiveSetting), typeof(AutomationLiveSetting), typeof(NoticeBanner), new PropertyMetadata(AutomationLiveSetting.Polite));

    public NoticeBanner() => InitializeComponent();

    public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    public string? Message { get => (string?)GetValue(MessageProperty); set => SetValue(MessageProperty, value); }

    public NoticeSeverity Severity { get => (NoticeSeverity)GetValue(SeverityProperty); set => SetValue(SeverityProperty, value); }

    public object? Actions { get => GetValue(ActionsProperty); set => SetValue(ActionsProperty, value); }

    public AutomationLiveSetting LiveSetting { get => (AutomationLiveSetting)GetValue(LiveSettingProperty); set => SetValue(LiveSettingProperty, value); }
}
