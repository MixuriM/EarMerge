namespace EarMerge.Core;

/// <summary>
/// Tipo do dispositivo para escolher o ícone, como a janela Som do Windows faz. Vem do formato físico do Windows (<c>PKEY_AudioEndpoint_FormFactor</c>,
/// valores de <c>EndpointFormFactor</c> da documentação da Microsoft). Só decide o desenho, nunca o comportamento.
/// </summary>
public enum EndpointKind { Unknown, Speakers, Headphones, Headset, Microphone, Display }

public static class EndpointKinds
{
    /// <summary>
    /// Tipo pelo ícone que o Windows usa na janela Som (propriedade <c>IconPath</c> do dispositivo, "%windir%\system32\mmres.dll,-3015"). É o que o Windows realmente desenha,
    /// e pode diferir do formato físico: o Headset L80PRO apareceu como alto-falante pelo formato físico. Só os recursos do mmres.dll conferidos a olho em 13/12/2026:
    /// 3010, 3019 e 3030 alto-falante, 3011 fones, 3014 e 3021 microfone, 3015 fone com microfone, 3017 tela. Outro arquivo ou outro número devolve Unknown (o chamador usa o formato físico).
    /// </summary>
    public static EndpointKind FromIconPath(string? iconPath)
    {
        if (string.IsNullOrWhiteSpace(iconPath)) return EndpointKind.Unknown;
        var comma = iconPath.LastIndexOf(',');
        if (comma < 0 || !iconPath[..comma].EndsWith("mmres.dll", StringComparison.OrdinalIgnoreCase)) return EndpointKind.Unknown;
        if (!int.TryParse(iconPath[(comma + 1)..].Trim(), out var id)) return EndpointKind.Unknown;
        // Número negativo é o id do recurso; positivo é a posição do ícone no arquivo (o L80PRO e os alto-falantes do PC vêm como "mmres.dll,6" e "mmres.dll,10").
        // A posição vale para o mmres.dll do Windows 10.0.26300 (conferido a olho no notebook): é a ordem crescente dos ids 3004, 3010 a 3021 e 3030.
        if (id >= 0)
        {
            int[] idsByPosition = [3004, 3010, 3011, 3012, 3013, 3014, 3015, 3016, 3017, 3018, 3019, 3020, 3021, 3030];
            if (id >= idsByPosition.Length) return EndpointKind.Unknown;
            id = -idsByPosition[id];
        }

        return id switch
        {
            -3010 or -3019 or -3030 => EndpointKind.Speakers,
            -3011 => EndpointKind.Headphones,
            -3014 or -3021 => EndpointKind.Microphone,
            -3015 => EndpointKind.Headset,
            -3017 => EndpointKind.Display,
            _ => EndpointKind.Unknown,
        };
    }

    /// <summary>Converte o valor de <c>EndpointFormFactor</c>: 1 alto-falantes, 2 entrada de linha, 3 fones, 4 microfone, 5 fone com microfone, 6 monofone, 9 HDMI. O resto (rede, S/PDIF, digital, desconhecido) fica Unknown.</summary>
    public static EndpointKind FromFormFactor(uint formFactor) => formFactor switch
    {
        1 or 2 or 6 => EndpointKind.Speakers,
        3 => EndpointKind.Headphones,
        4 => EndpointKind.Microphone,
        5 => EndpointKind.Headset,
        9 => EndpointKind.Display,
        _ => EndpointKind.Unknown,
    };
}

/// <summary>Dispositivo de áudio visto de fora do Windows: identificador, nome amigável, tipo e se é o padrão do Windows (saída: papel Multimedia; entrada: papel Console).</summary>
public readonly record struct AudioEndpoint(string Id, string Name, EndpointKind Kind = EndpointKind.Unknown, bool IsDefault = false);

/// <summary>Identificadores das saídas padrão nos três papéis do Windows (nulo: nenhum padrão naquele papel).</summary>
public readonly record struct DefaultRenderIds(string? ConsoleId, string? MultimediaId, string? CommunicationsId)
{
    public bool Includes(string id) =>
        string.Equals(ConsoleId, id, StringComparison.OrdinalIgnoreCase)
        || string.Equals(MultimediaId, id, StringComparison.OrdinalIgnoreCase)
        || string.Equals(CommunicationsId, id, StringComparison.OrdinalIgnoreCase);
}

/// <summary>O que a procura achou. <see cref="Names"/> lista todo dispositivo com "CABLE" no nome (inclusive o que não é escolhido), para o registro de diagnóstico.</summary>
public sealed record VirtualCableScan(AudioEndpoint? Input, AudioEndpoint? Output, IReadOnlyList<string> Names)
{
    public bool HasInput => Input is not null;

    public bool HasOutput => Output is not null;
}

public enum CableReturnDecision
{
    /// <summary>Não há "CABLE Input": o retorno do microfone fica desativado e o resto do app segue normal.</summary>
    NoCable,

    /// <summary>O "CABLE Input" é a saída padrão em algum papel: tocar nele formaria laço.</summary>
    RefusedLoop,

    Play,
}

/// <summary>
/// Escolha do dispositivo do VB-Cable e anti-laço (Etapa 4, D6 a D8). Lógica pura, sem dispositivo, para ser testada sem áudio.
/// Nunca muda o dispositivo padrão e não baixa, embute nem executa instalador: só aponta a página oficial.
/// </summary>
public static class VirtualCable
{
    public const string InputNamePart = "CABLE Input";
    public const string OutputNamePart = "CABLE Output";
    public const string OfficialPage = "https://vb-audio.com/Cable/";

    public const string MissingMessage =
        "O VB-Cable não está instalado: o retorno do microfone fica desativado até você instalá-lo pela página oficial da VB-Audio (" + OfficialPage + "), "
        + "que pede permissão de administrador e pode exigir reiniciar o Windows.";

    public const string LoopMessage =
        "O CABLE Input é um dispositivo padrão de reprodução do Windows: o retorno do microfone foi recusado para não formar laço, "
        + "então escolha outro dispositivo padrão e tente de novo.";

    // "CABLE In 16ch" é outro dispositivo do mesmo pacote e não contém "CABLE Input"; a exclusão explícita só protege de um nome futuro parecido.
    private static bool IsInput(string name) =>
        name.Contains(InputNamePart, StringComparison.OrdinalIgnoreCase) && !name.Contains("16ch", StringComparison.OrdinalIgnoreCase);

    private static bool IsOutput(string name) => name.Contains(OutputNamePart, StringComparison.OrdinalIgnoreCase);

    /// <param name="renders">Saídas ativas (onde o "CABLE Input" aparece).</param>
    /// <param name="captures">Entradas ativas (onde o "CABLE Output" aparece).</param>
    public static VirtualCableScan Scan(IEnumerable<AudioEndpoint> renders, IEnumerable<AudioEndpoint> captures)
    {
        var names = new List<string>();
        AudioEndpoint? input = null, output = null;
        foreach (var endpoint in renders)
        {
            if (endpoint.Name.Contains("CABLE", StringComparison.OrdinalIgnoreCase)) names.Add(endpoint.Name);
            if (input is null && IsInput(endpoint.Name)) input = endpoint;
        }

        foreach (var endpoint in captures)
        {
            if (endpoint.Name.Contains("CABLE", StringComparison.OrdinalIgnoreCase)) names.Add(endpoint.Name);
            if (output is null && IsOutput(endpoint.Name)) output = endpoint;
        }

        return new VirtualCableScan(input, output, names);
    }

    /// <summary>D7: recusa se o "CABLE Input" for a saída padrão em QUALQUER papel (Console, Multimedia ou Communications).</summary>
    public static CableReturnDecision Decide(VirtualCableScan scan, DefaultRenderIds defaults)
    {
        if (scan.Input is not { } input) return CableReturnDecision.NoCable;
        return defaults.Includes(input.Id) ? CableReturnDecision.RefusedLoop : CableReturnDecision.Play;
    }
}
