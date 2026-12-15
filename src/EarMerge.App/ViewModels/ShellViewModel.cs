using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EarMerge.App.Services;
using EarMerge.Core;

namespace EarMerge.App.ViewModels;

public enum ShellPage { Receive, Send, Settings }

/// <summary>Navegação da janela: o papel (Receptor mostra Receber, Emissor mostra Enviar) e a engrenagem de Configurações.</summary>
public sealed partial class ShellViewModel : ObservableObject
{
    public ShellViewModel(AppRole role, IReadOnlyList<string> notices, SettingsService? settings = null)
    {
        _settings = settings;
        Notices = notices;
        Role = role;
        Page = PageFor(role);
    }

    private readonly SettingsService? _settings;

    /// <summary>Opção de Configurações: mostra os contadores de pacotes na tela Enviar. Grava na hora, como as outras escolhas do app.</summary>
    public bool ShowSendCounters
    {
        get => _settings?.Current.ShowSendCounters ?? false;
        set
        {
            if (_settings is null || value == ShowSendCounters) return;
            _settings.Update(c => c with { ShowSendCounters = value });
            OnPropertyChanged();
        }
    }

    /// <summary>Avisos fixos no alto da janela (Windows antigo, configurações que voltaram ao padrão).</summary>
    public IReadOnlyList<string> Notices { get; }

    [ObservableProperty]
    public partial AppRole Role { get; set; }

    [ObservableProperty]
    public partial ShellPage Page { get; set; }

    partial void OnRoleChanged(AppRole value) => Page = PageFor(value);

    // Também sai de Configurações quando o papel clicado já é o atual.
    [RelayCommand]
    private void SelectRole(AppRole role)
    {
        Role = role;
        Page = PageFor(role);
    }

    // A engrenagem só abre Configurações: clicar nela de novo não sai. Para sair, o botão Voltar ou outro papel.
    [RelayCommand]
    private void OpenSettings() => Page = ShellPage.Settings;

    /// <summary>Botão Voltar de Configurações: volta à página do papel atual.</summary>
    [RelayCommand]
    private void CloseSettings() => Page = PageFor(Role);

    private static ShellPage PageFor(AppRole role) => role == AppRole.Sender ? ShellPage.Send : ShellPage.Receive;
}
