namespace EarMerge.Core;

/// <summary>
/// Endereços fixos que a Home abre no navegador (Etapa 6, parte 3c, D8). Só <c>https</c>, escritos aqui e nunca vindos de rede ou de arquivo. O app abre cada um só quando o usuário clica.
/// </summary>
public static class ProjectLinks
{
    public const string Repository = "https://github.com/MixuriM/EarMerge";

    /// <summary>Página de issues do repositório (as issues estão habilitadas: conferido com <c>gh repo view</c> em 16/12/2026).</summary>
    public const string Issues = Repository + "/issues";

    /// <summary>Site do EarMerge. Nulo enquanto o endereço não existir: a Home não mostra o botão (nunca desativado, nunca inventado). Só o Marcos decide o valor.</summary>
    public const string? Site = null;

    /// <summary>Só endereço absoluto <c>https</c> pode ser aberto.</summary>
    public static bool IsOpenable(string? url) =>
        url is not null && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
