using System.Text.RegularExpressions;

namespace EarMerge.Tests;

/// <summary>
/// Etapa 6, parte 3c (D5): texto de tela fala "computador emissor" e "computador receptor", nunca "PC" nem "notebook". O teste lê o código-fonte do App e do Core e olha só literais de texto e atributos
/// do XAML (comentários, nomes de código e o nome do computador vindo do Windows ficam de fora). As telas montadas são conferidas em <c>HomePageTests</c>.
/// </summary>
public class NeutralWordsTests
{
    private static readonly Regex Forbidden = new(@"\bPCs?\b|notebook", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CsLiteral = new("\"(?:[^\"\\\\]|\\\\.)*\"", RegexOptions.Compiled);
    private static readonly Regex XamlText = new("=\"([^\"]*)\"", RegexOptions.Compiled);

    private static string Root()
    {
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "EarMerge.sln"))) dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("EarMerge.sln não achado");
    }

    private static IEnumerable<string> Files(string pattern, params string[] folders) =>
        folders.SelectMany(f => Directory.EnumerateFiles(Path.Combine(Root(), f), pattern, SearchOption.AllDirectories))
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

    // Corta o comentário de fim de linha só quando o "//" está fora de aspas (um "https://" dentro de texto não é comentário).
    private static string SemComentario(string linha)
    {
        var dentro = false;
        for (var i = 0; i < linha.Length - 1; i++)
        {
            if (linha[i] == '\\' && dentro) { i++; continue; }
            if (linha[i] == '"') dentro = !dentro;
            else if (!dentro && linha[i] == '/' && linha[i + 1] == '/') return linha[..i];
        }

        return linha;
    }

    [Fact]
    public void Corte_de_comentario_respeita_aspas()
    {
        Assert.Equal("var a = \"Veja https://x no PC\"; ", SemComentario("var a = \"Veja https://x no PC\"; // fim"));
    }

    [Fact]
    public void Literais_de_texto_do_codigo_nao_usam_PC_nem_notebook()
    {
        var achados = new List<string>();
        foreach (var arquivo in Files("*.cs", "src/EarMerge.App", "src/EarMerge.Core"))
        {
            var linhas = File.ReadAllLines(arquivo);
            for (var i = 0; i < linhas.Length; i++)
            {
                var linha = linhas[i].TrimStart();
                if (linha.StartsWith("//")) continue;
                var semComentario = SemComentario(linhas[i]);
                foreach (Match m in CsLiteral.Matches(semComentario))
                    if (Forbidden.IsMatch(m.Value)) achados.Add($"{Path.GetFileName(arquivo)}:{i + 1}: {m.Value}");
            }
        }

        Assert.True(achados.Count == 0, string.Join(Environment.NewLine, achados));
    }

    [Fact]
    public void Atributos_do_xaml_nao_usam_PC_nem_notebook()
    {
        var achados = new List<string>();
        foreach (var arquivo in Files("*.xaml", "src/EarMerge.App"))
        {
            var texto = Regex.Replace(File.ReadAllText(arquivo), "<!--.*?-->", "", RegexOptions.Singleline);
            foreach (Match m in XamlText.Matches(texto))
                if (Forbidden.IsMatch(m.Groups[1].Value)) achados.Add($"{Path.GetFileName(arquivo)}: {m.Value}");
            foreach (Match m in Regex.Matches(texto, ">([^<>]+)<"))
                if (Forbidden.IsMatch(m.Groups[1].Value)) achados.Add($"{Path.GetFileName(arquivo)}: {m.Value.Trim()}");
        }

        Assert.True(achados.Count == 0, string.Join(Environment.NewLine, achados));
    }
}
