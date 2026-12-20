using EarMerge.Core;

namespace EarMerge.App.Tray;

/// <summary>Os três ícones do design (Etapa 5): inativo (cinza), ativo (turquesa) e microfone transmitindo (turquesa com ponto laranja). Erro não é um quarto ícone: vai no tooltip e na notificação (D3).</summary>
public enum TrayIconState { Inactive, Active, Microphone }

public enum TrayRunState { Stopped, Running, Error }

/// <summary>O que a bandeja precisa saber do app, já reduzido a valores simples. <paramref name="Senders"/> só vale para o Receptor.</summary>
public sealed record TrayStatus(AppRole? Role, TrayRunState Run, int Senders, bool MicrophoneTransmitting);

public static class TrayText
{
    /// <summary>NOTIFYICONDATA.szTip tem 128 caracteres contando o terminador (documentação do Windows): o texto cabe em 127.</summary>
    public const int TooltipLimit = 128;

    public static TrayIconState IconState(TrayStatus status) => status.Run != TrayRunState.Running
        ? TrayIconState.Inactive
        : status.MicrophoneTransmitting ? TrayIconState.Microphone : TrayIconState.Active;

    /// <summary>Papel e estado no formato do mockup ("EarMerge - Receptor: ativo, 2 emissores"). Sem IP, nome de máquina nem de usuário.</summary>
    public static string Tooltip(TrayStatus status)
    {
        if (status.Role is not { } role) return "EarMerge: parado"; // sem fonte: a Home não tem texto no mockup

        var name = role == AppRole.Sender ? "Emissor" : "Receptor";
        var state = status.Run switch
        {
            TrayRunState.Error => "erro, abra a janela para ver o motivo", // sem fonte
            TrayRunState.Stopped => "parado",
            _ when status.MicrophoneTransmitting => "microfone transmitindo",
            _ when role == AppRole.Sender => "enviando", // sem fonte
            _ => status.Senders switch { 0 => "ativo, sem emissores", 1 => "ativo, 1 emissor", var n => $"ativo, {n} emissores" },
        };
        return $"EarMerge - {name}: {state}";
    }
}

public enum TrayCommand { Open, StartStop, Exit }

/// <summary>Um item do menu da bandeja. <see cref="Command"/> nulo é separador ou texto informativo.</summary>
public sealed record TrayMenuItem(TrayCommand? Command, string Text, bool Enabled = true, bool Separator = false);

public static class TrayMenu
{
    /// <summary>Itens e ordem do mockup: Abrir, Iniciar ou Parar, papel atual (só informativo: a troca de papel fica na janela), Sair.</summary>
    public static IReadOnlyList<TrayMenuItem> Build(TrayStatus status)
    {
        var running = status.Run == TrayRunState.Running;
        var start = status.Role switch
        {
            AppRole.Sender => new TrayMenuItem(TrayCommand.StartStop, running ? "Parar envio" : "Iniciar envio"),
            AppRole.Receiver => new TrayMenuItem(TrayCommand.StartStop, running ? "Parar recepção" : "Iniciar recepção"),
            _ => new TrayMenuItem(TrayCommand.StartStop, "Iniciar ou parar", Enabled: false), // sem fonte: sem papel, nada para iniciar
        };
        var role = status.Role switch { AppRole.Sender => "Emissor", AppRole.Receiver => "Receptor", _ => "nenhum" };
        return
        [
            new(TrayCommand.Open, "Abrir EarMerge"),
            start,
            new(null, "", Separator: true),
            new(null, $"Papel atual: {role}", Enabled: false),
            new(null, "", Separator: true),
            new(TrayCommand.Exit, "Sair"),
        ];
    }
}
