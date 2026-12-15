using System.Text.RegularExpressions;

namespace EarMerge.App.Services;

/// <summary>
/// Tira de um texto o que o Marcos não quer em log nem em diagnóstico colado em issue pública (Etapa 6, parte 3b, D6): endereço IP, identificador de dispositivo de áudio,
/// caminho do perfil, nome do usuário e nome da máquina. Cada um vira um marcador (<c>&lt;ip&gt;</c>, <c>&lt;dispositivo&gt;</c>, <c>&lt;perfil&gt;</c>, <c>&lt;usuario&gt;</c>, <c>&lt;maquina&gt;</c>).
/// O perfil sai antes do nome do usuário porque o contém; o nome completo e a máquina saem antes das palavras soltas do nome. Nomes de uma ou duas letras não são trocados: trocariam pedaços de outras palavras.
/// </summary>
public sealed partial class PrivacyScrubber
{
    private readonly (Regex Pattern, string Marker)[] _personal;

    /// <param name="profilePath">Pasta do perfil do usuário (<c>C:\Users\nome</c>); vazio não troca nada.</param>
    public PrivacyScrubber(string userName, string machineName, string profilePath)
    {
        var list = new List<(Regex, string)>();
        Add(list, profilePath, "<perfil>", wordBoundary: false);
        Add(list, userName, "<usuario>", wordBoundary: true);
        Add(list, machineName, "<maquina>", wordBoundary: true);
        // Por último: a máquina costuma conter uma palavra do usuário ("NOTEBOOK-MARCOS") e tem de sair inteira como <maquina>.
        // Nome de dispositivo costuma levar só o primeiro nome ("Fone de Marcos"): cada palavra do nome do usuário também sai.
        foreach (var word in userName.Split([' ', '.', '_', '-'], StringSplitOptions.RemoveEmptyEntries))
            Add(list, word, "<usuario>", wordBoundary: true);
        _personal = [.. list];
    }

    /// <summary>O usuário, a máquina e o perfil desta execução.</summary>
    public static PrivacyScrubber ForCurrentUser() => new(Environment.UserName, Environment.MachineName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public string Clean(string text)
    {
        if (text.Length == 0) return text;
        foreach (var (pattern, marker) in _personal) text = pattern.Replace(text, marker);
        text = DeviceId().Replace(text, "<dispositivo>");
        text = Ipv4().Replace(text, "<ip>");
        text = Ipv6().Replace(text, "<ip>");
        return text;
    }

    private static void Add(List<(Regex, string)> list, string value, string marker, bool wordBoundary)
    {
        if (value.Trim().Length < 3) return;
        var escaped = Regex.Escape(value.Trim().TrimEnd('\\', '/'));
        list.Add((new Regex(wordBoundary ? $@"(?<![\w]){escaped}(?![\w])" : escaped, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), marker));
    }

    // {0.0.0.00000000}.{guid}: identificador de ponto de extremidade de áudio do Windows.
    [GeneratedRegex(@"\{\d\.\d\.\d\.[0-9A-Fa-f]{8}\}\.\{[0-9A-Fa-f\-]{36}\}")]
    private static partial Regex DeviceId();

    // Quatro grupos de até três dígitos. Versões do app e do Windows saem com três partes, para não caírem aqui.
    [GeneratedRegex(@"(?<![\d.])(?:\d{1,3}\.){3}\d{1,3}(?![\d.]*\d)")]
    private static partial Regex Ipv4();

    // Completo (seis a oito grupos) ou abreviado com "::": uma hora (12:34:56) ou ":45555" depois de um IP nunca casam.
    [GeneratedRegex(@"(?<![\w:])(?:[0-9A-Fa-f]{1,4}:){5,7}[0-9A-Fa-f]{1,4}(?![\w:])|(?<![\w:])[0-9A-Fa-f]{1,4}(?::[0-9A-Fa-f]{1,4}){0,6}::(?:[0-9A-Fa-f]{1,4}(?::[0-9A-Fa-f]{1,4}){0,6})?(?![\w:])|(?<![\w:])::[0-9A-Fa-f]{1,4}(?::[0-9A-Fa-f]{1,4}){0,6}(?![\w:])")]
    private static partial Regex Ipv6();
}
