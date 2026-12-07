using EarMerge.Core;

namespace EarMerge.Tests;

public sealed class FilePendingMuteStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "EarMergeTests-" + Guid.NewGuid().ToString("N"));
    private string CaminhoDoArquivo => Path.Combine(_dir, "mudo-pendente.json");
    private FilePendingMuteStore Novo() => new(CaminhoDoArquivo);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Arquivo_inexistente_e_lista_vazia()
    {
        Assert.Empty(Novo().Load());
    }

    [Fact]
    public void Grava_e_le_de_volta_incluindo_identificadores_do_windows()
    {
        var id = "{0.0.0.00000000}.{8c3f2a1e-1b2c-4d5e-9f00-aabbccddeeff}";
        Novo().Save(new Dictionary<string, bool> { [id] = false, ["outro"] = true });

        var lido = Novo().Load();

        Assert.Equal(2, lido.Count);
        Assert.False(lido[id]);
        Assert.True(lido["outro"]);
    }

    [Fact]
    public void Regravar_substitui_o_conteudo_e_nao_deixa_temporario()
    {
        var s = Novo();
        s.Save(new Dictionary<string, bool> { ["A"] = false });
        s.Save(new Dictionary<string, bool> { ["B"] = false });

        Assert.Equal(["B"], s.Load().Keys);
        Assert.Equal([CaminhoDoArquivo], Directory.GetFiles(_dir));
    }

    [Fact]
    public void Gravar_vazio_apaga_o_arquivo()
    {
        var s = Novo();
        s.Save(new Dictionary<string, bool> { ["A"] = false });

        s.Save(new Dictionary<string, bool>());

        Assert.False(File.Exists(CaminhoDoArquivo));
        Assert.Empty(s.Load());
    }

    [Theory]
    [InlineData("isto não é json")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{\"versao\":99,\"dispositivos\":{}}")]
    [InlineData("{\"versao\":1,\"dispositivos\":{\"A\":\"talvez\"}}")]
    public void Conteudo_ilegivel_lanca_corrompido_e_guarda_o_arquivo_ao_lado(string conteudo)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(CaminhoDoArquivo, conteudo);
        var s = Novo();

        Assert.Throws<PendingStoreCorruptedException>(() => s.Load());

        Assert.False(File.Exists(CaminhoDoArquivo));
        var guardado = Assert.Single(Directory.GetFiles(_dir, "*.corrompido-*"));
        Assert.Equal(conteudo, File.ReadAllText(guardado));
        Assert.Empty(s.Load()); // a próxima leitura já não acha o arquivo ruim
    }
}
