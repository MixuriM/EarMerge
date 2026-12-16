using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EarMerge.App.Services;
using EarMerge.Core;

namespace EarMerge.App.ViewModels;

/// <summary>
/// Tela Home (Etapa 6, parte 3c). Dois cartões de papel, a caixa "Mostrar esta tela ao abrir" e os links. A escolha de papel é do <see cref="ShellViewModel"/> (o mesmo diálogo de troca).
/// Com uma sessão rodando o cartão do papel ativo mostra só o estado, e o do outro avisa que escolher encerra a sessão (D7). A página chama <see cref="Refresh"/> enquanto está visível
/// (a tela Receber não atualiza com a Home aberta). Os links são constantes https e saem por um lançador injetado (D8): nenhum processo nos testes.
/// </summary>
public sealed partial class HomeViewModel : ObservableObject
{
    public const string SendingText = "Enviando áudio";
    public const string StopReceptionHint = "Escolher aqui encerra a recepção (pede confirmação).";
    public const string StopSendingHint = "Escolher aqui encerra o envio (pede confirmação).";

    private readonly ShellViewModel _shell;
    private readonly SettingsService _settings;
    private readonly Func<int?> _receivingSenders;
    private readonly Func<bool> _isSending;
    private readonly Action<string> _openUri;
    private readonly string? _siteUrl;
    private bool _applying;

    /// <param name="receivingSenders">Quantos emissores a recepção vê, ou nulo se ela não está rodando.</param>
    /// <param name="isSending">O envio está iniciando ou rodando.</param>
    public HomeViewModel(ShellViewModel shell, SettingsService settings, Func<int?> receivingSenders, Func<bool> isSending, Action<string> openUri, string? siteUrl = ProjectLinks.Site)
    {
        _shell = shell;
        _settings = settings;
        _receivingSenders = receivingSenders;
        _isSending = isSending;
        _openUri = openUri;
        _siteUrl = siteUrl;
        settings.Changed += SyncShowOnStart;
        SyncShowOnStart();
        Refresh();
    }

    /// <summary>"Se não conectar": a porta padrão vem do Core, não de um número escrito na tela.</summary>
    public static string FirewallText => $"Libere a entrada UDP na porta que aparece na tela Receber ({PacketHeader.DefaultPort} por padrão), no perfil de rede Privado. O EarMerge não cria essa regra: ela pede administrador.";

    public static string ReceivingText(int senders) => senders switch
    {
        0 => "Recebendo: nenhum emissor ainda",
        1 => "Recebendo: 1 emissor",
        _ => $"Recebendo: {senders} emissores",
    };

    /// <summary>Escolher um papel: o cartão inteiro chama isto com <see cref="AppRole.Sender"/> ou <see cref="AppRole.Receiver"/>.</summary>
    public IRelayCommand<AppRole> SelectRoleCommand => _shell.SelectRoleCommand;

    /// <summary>"Enviando áudio" no cartão Enviar enquanto o envio roda, senão nulo.</summary>
    [ObservableProperty]
    public partial string? SendStateText { get; private set; }

    /// <summary>"Recebendo: N emissores" no cartão Receber enquanto a recepção roda, senão nulo.</summary>
    [ObservableProperty]
    public partial string? ReceiveStateText { get; private set; }

    /// <summary>No cartão Enviar, com a recepção ativa: escolher aqui encerra a recepção.</summary>
    [ObservableProperty]
    public partial string? SendHintText { get; private set; }

    /// <summary>No cartão Receber, com o envio ativo: escolher aqui encerra o envio.</summary>
    [ObservableProperty]
    public partial string? ReceiveHintText { get; private set; }

    /// <summary>Descrição lida ao focar o cartão Enviar (estado e aviso): o Narrador não lê o texto de dentro do botão sozinho.</summary>
    public string? SendCardHelp => Join(SendStateText, SendHintText);

    /// <summary>Descrição lida ao focar o cartão Receber (estado e aviso).</summary>
    public string? ReceiveCardHelp => Join(ReceiveStateText, ReceiveHintText);

    private static string? Join(string? a, string? b) => a is null ? b : b is null ? a : $"{a}. {b}";

    partial void OnSendStateTextChanged(string? value) => OnPropertyChanged(nameof(SendCardHelp));
    partial void OnSendHintTextChanged(string? value) => OnPropertyChanged(nameof(SendCardHelp));
    partial void OnReceiveStateTextChanged(string? value) => OnPropertyChanged(nameof(ReceiveCardHelp));
    partial void OnReceiveHintTextChanged(string? value) => OnPropertyChanged(nameof(ReceiveCardHelp));

    /// <summary>A caixa "Mostrar esta tela ao abrir": a mesma opção de Configurações (<see cref="AppSettings.ShowHomeOnStart"/>), uma só fonte.</summary>
    [ObservableProperty]
    public partial bool ShowOnStart { get; set; }

    /// <summary>O botão "Abrir o site do EarMerge" só existe com o endereço definido (D8).</summary>
    public bool HasSite => ProjectLinks.IsOpenable(_siteUrl);

    partial void OnShowOnStartChanged(bool value)
    {
        if (!_applying) _settings.Update(s => s with { ShowHomeOnStart = value });
    }

    /// <summary>Atualiza o estado dos cartões. Só da thread da interface.</summary>
    public void Refresh()
    {
        var active = _shell.ActiveRole;
        ReceiveStateText = _receivingSenders() is { } senders ? ReceivingText(senders) : null;
        SendStateText = _isSending() ? SendingText : null;
        SendHintText = active == AppRole.Receiver ? StopReceptionHint : null;
        ReceiveHintText = active == AppRole.Sender ? StopSendingHint : null;
    }

    private void SyncShowOnStart()
    {
        _applying = true;
        try
        {
            ShowOnStart = _settings.Current.ShowHomeOnStart;
        }
        finally
        {
            _applying = false;
        }
    }

    [RelayCommand]
    private void OpenCablePage() => Open(VirtualCable.OfficialPage);

    [RelayCommand]
    private void OpenGitHub() => Open(ProjectLinks.Repository);

    [RelayCommand]
    private void OpenIssues() => Open(ProjectLinks.Issues);

    [RelayCommand]
    private void OpenSite() => Open(_siteUrl);

    // Só https: qualquer outro esquema, ou endereço vazio, não sai do app.
    private void Open(string? url)
    {
        if (!ProjectLinks.IsOpenable(url))
        {
            LinkError = "Este endereço não pode ser aberto pelo EarMerge.";
            return;
        }

        try
        {
            _openUri(url!);
            LinkError = null;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            LinkError = $"Não foi possível abrir o navegador. Endereço: {url}";
        }
    }

    /// <summary>Aviso embaixo dos links quando o Windows não abriu o endereço (sem navegador padrão, por exemplo). Nulo some.</summary>
    [ObservableProperty]
    public partial string? LinkError { get; set; }
}
