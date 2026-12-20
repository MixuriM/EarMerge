using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EarMerge.Core;

namespace EarMerge.App.ViewModels;

public enum ShellPage { Home, Receive, Send, Settings }

/// <summary>A sessão de um papel, como o alternador a vê (Etapa 6, parte 3b, D8): o app liga a <c>SenderSession</c> e a <c>ReceiverSession</c>, os testes usam falsas.</summary>
public interface IRoleSession
{
    /// <summary>A sessão está iniciando ou rodando.</summary>
    bool IsActive { get; }

    /// <summary>Para a sessão. Falso se algo que ela mudou não voltou (o som mudo do emissor): o papel não pode trocar.</summary>
    bool Stop();
}

/// <summary>Texto do diálogo de troca de papel com sessão ativa. O botão seguro (Cancelar) recebe o foco inicial, Enter e Esc.</summary>
public sealed record RoleSwitchPrompt(string Title, string Message, string ActionText, string SafeText);

/// <summary>
/// Navegação da janela: a Home (sem papel escolhido), o papel (Receptor mostra Receber, Emissor mostra Enviar) e a engrenagem de Configurações. Trocar de papel com o envio ou a recepção rodando pede confirmação,
/// para a sessão e só então troca (D8 da parte 3b); Cancelar, ou a sessão que não conseguiu parar direito, deixa tudo como estava e o alternador volta ao papel atual.
/// Na Home o papel é o escolhido nesta execução (nulo até escolher; o último papel usado de execuções anteriores fica nas configurações) e o alternador some (parte 3c, D6).
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    public const string SwitchFailedText = "Não consegui devolver o som deste dispositivo, então o papel não foi trocado. Tire o mudo da saída na janela Som do Windows e tente de novo.";

    private readonly IReadOnlyDictionary<AppRole, IRoleSession> _sessions;
    private readonly Func<RoleSwitchPrompt, bool> _confirm;
    private readonly Action<string> _log;
    private ShellPage _settingsReturn = ShellPage.Home;

    public ShellViewModel(AppRole? role, IReadOnlyList<string> notices, IReadOnlyDictionary<AppRole, IRoleSession>? sessions = null, Func<RoleSwitchPrompt, bool>? confirm = null, Action<string>? log = null)
    {
        _log = log ?? (_ => { });
        Notices = new ObservableCollection<string>(notices);
        _sessions = sessions ?? new Dictionary<AppRole, IRoleSession>();
        _confirm = confirm ?? (_ => false);
        Role = role;
        Page = PageFor(role);
    }

    /// <summary>Avisos fixos no alto da janela (Windows antigo, configurações que voltaram ao padrão, troca de papel que não parou o som).</summary>
    public ObservableCollection<string> Notices { get; }

    /// <summary>Pedido para levar o foco ao campo da porta em Configurações (botão "Trocar a porta" da tela Receber). A janela escuta e a página foca.</summary>
    public event Action? PortFocusRequested;

    public static RoleSwitchPrompt PromptFor(AppRole from, AppRole to) => from == AppRole.Sender
        ? new("Parar o envio e trocar para Receptor?",
            "O envio de áudio para o receptor vai parar e o som deste dispositivo volta ao normal. Depois o EarMerge mostra a tela Receber.",
            "Parar o envio e trocar", "Cancelar")
        : new("Parar a recepção e trocar para Emissor?",
            "A recepção vai parar: o áudio dos emissores deixa de tocar aqui e o retorno do microfone fecha. Depois o EarMerge mostra a tela Enviar.",
            "Parar a recepção e trocar", "Cancelar");

    /// <summary>O usuário escolheu um papel (depois de confirmar a troca, se havia sessão). O app grava como último papel usado.</summary>
    public event Action<AppRole>? RoleChosen;

    [ObservableProperty]
    public partial AppRole? Role { get; set; }

    [ObservableProperty]
    public partial ShellPage Page { get; set; }

    partial void OnRoleChanged(AppRole? value) => Page = PageFor(value);

    partial void OnPageChanged(ShellPage value)
    {
        OnPropertyChanged(nameof(IsAlternatorVisible));
        OnPropertyChanged(nameof(SettingsFromHome));
    }

    /// <summary>O alternador Emissor e Receptor aparece em toda tela menos na Home (D6).</summary>
    public bool IsAlternatorVisible => Page != ShellPage.Home;

    /// <summary>Configurações foi aberta a partir da Home: mostra todas as seções, cada uma rotulada pelo papel (D6).</summary>
    public bool SettingsFromHome => Page == ShellPage.Settings && _settingsReturn == ShellPage.Home;

    /// <summary>O papel cuja sessão está rodando, ou nulo. A troca só acontece depois de parar, então há no máximo um.</summary>
    public AppRole? ActiveRole
    {
        get
        {
            foreach (var (role, session) in _sessions)
                if (session.IsActive) return role;
            return null;
        }
    }

    // Também sai de Configurações e da Home quando o papel clicado já é o atual ou o da sessão que roda (sem pedir confirmação).
    [RelayCommand]
    private void SelectRole(AppRole role)
    {
        if (ActiveRole is { } running && running != role)
        {
            var active = _sessions[running];
            if (!_confirm(PromptFor(running, role)))
            {
                OnPropertyChanged(nameof(Page)); // o alternador relê o papel atual: o botão clicado não fica marcado
                return;
            }

            if (!TryStop(active))
            {
                Warn(SwitchFailedText);
                OnPropertyChanged(nameof(Page));
                return;
            }
        }

        Role = role;
        Page = PageFor(role);
        RoleChosen?.Invoke(role);
    }

    /// <summary>Logo e nome no alto da janela (nome acessível "Início"): volta à Home sem parar nenhuma sessão.</summary>
    [RelayCommand]
    private void GoHome() => Page = ShellPage.Home;

    // Exceção ao parar conta como falha: o papel não troca e o aviso aparece, em vez de a janela cair com a sessão em estado incerto.
    private bool TryStop(IRoleSession session)
    {
        try
        {
            return session.Stop();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _log($"falha ao parar a sessão na troca de papel: {e.GetType().Name}: {e.Message}");
            return false;
        }
    }

    // Tira o mesmo aviso antes de pôr, para a faixa que o usuário fechou voltar a aparecer na falha seguinte.
    private void Warn(string text)
    {
        Notices.Remove(text);
        Notices.Add(text);
    }

    /// <summary>Abre Configurações e pede o foco no campo da porta ("Trocar a porta", D3).</summary>
    [RelayCommand]
    private void OpenPortSettings()
    {
        EnterSettings();
        PortFocusRequested?.Invoke();
    }

    // A engrenagem só abre Configurações: clicar nela de novo não sai. Para sair, o botão Voltar, o logo ou outro papel.
    [RelayCommand]
    private void OpenSettings() => EnterSettings();

    // Guarda de onde veio (Home ou a página do papel), para o Voltar e para as seções da tela. Já dentro de Configurações não muda nada.
    private void EnterSettings()
    {
        if (Page != ShellPage.Settings) _settingsReturn = Page;
        Page = ShellPage.Settings;
        OnPropertyChanged(nameof(SettingsFromHome));
    }

    /// <summary>Botão Voltar de Configurações: volta à Home ou à página do papel, de onde Configurações foi aberta.</summary>
    [RelayCommand]
    private void CloseSettings() => Page = _settingsReturn;

    private static ShellPage PageFor(AppRole? role) => role switch { AppRole.Sender => ShellPage.Send, AppRole.Receiver => ShellPage.Receive, _ => ShellPage.Home };
}
