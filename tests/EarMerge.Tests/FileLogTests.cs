using System.IO;
using EarMerge.App.Services;

namespace EarMerge.Tests;

// Log em arquivo (Etapa 6, parte 3b, D6a). Sempre numa pasta temporária: nada vai para o %APPDATA% real.
public sealed class FileLogTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "EarMergeLogTests-" + Guid.NewGuid().ToString("N"), "logs");
    private readonly DateTime _agora = new(2026, 12, 14, 22, 0, 0);

    public void Dispose()
    {
        var raiz = Path.GetDirectoryName(_dir)!;
        if (Directory.Exists(raiz)) Directory.Delete(raiz, recursive: true);
    }

    private FileLog Novo(Func<string, string>? limpa = null) => new(_dir, limpa ?? (t => t), () => _agora);

    [Fact]
    public void Grava_no_arquivo_do_dia_com_hora_e_cria_a_pasta()
    {
        using var log = Novo();

        log.Write("captura aberta");
        log.Flush();

        var arquivo = Assert.Single(Directory.GetFiles(_dir));
        Assert.Equal("earmerge-20261214.log", Path.GetFileName(arquivo));
        Assert.Equal("22:00:00.000 captura aberta\n", File.ReadAllText(arquivo));
        Assert.Null(log.LastWriteError);
    }

    [Fact]
    public void Texto_passa_pela_limpeza_antes_de_ir_para_o_disco_e_para_a_memoria()
    {
        using var log = Novo(t => t.Replace("192.168.0.107", "<ip>"));

        log.Write("destino 192.168.0.107");
        log.Flush();

        Assert.DoesNotContain("192.168", File.ReadAllText(Directory.GetFiles(_dir).Single()));
        Assert.DoesNotContain("192.168", log.Tail(5).Single());
    }

    [Fact]
    public void Quebra_de_linha_dentro_do_texto_nao_vira_linha_nova()
    {
        using var log = Novo();

        log.Write("erro\r\nsegunda linha");
        log.Flush();

        Assert.Single(File.ReadAllLines(Directory.GetFiles(_dir).Single()));
    }

    [Fact]
    public void Arquivo_cheio_continua_no_seguinte_do_mesmo_dia()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllBytes(Path.Combine(_dir, "earmerge-20261214.log"), new byte[FileLog.MaxFileBytes]);
        using var log = Novo();

        log.Write("depois do limite");
        log.Flush();

        Assert.Equal(FileLog.MaxFileBytes, new FileInfo(Path.Combine(_dir, "earmerge-20261214.log")).Length);
        Assert.Contains("depois do limite", File.ReadAllText(Path.Combine(_dir, "earmerge-20261214-2.log")));
    }

    [Fact]
    public void Mantem_no_maximo_sete_arquivos_e_apaga_o_mais_antigo()
    {
        Directory.CreateDirectory(_dir);
        for (var dia = 1; dia <= 9; dia++) File.WriteAllText(Path.Combine(_dir, $"earmerge-202612{dia:00}.log"), "x\n");
        File.WriteAllText(Path.Combine(_dir, "outro.txt"), "não é log do app");
        using var log = Novo();

        log.Write("novo dia"); // 14/12: cria o décimo arquivo e dispara a limpeza
        log.Flush();

        var nomes = Directory.GetFiles(_dir, "earmerge-*.log").Select(Path.GetFileName).Order().ToList();
        Assert.Equal(FileLog.MaxFiles, nomes.Count);
        Assert.Equal("earmerge-20261214.log", nomes[^1]);
        Assert.DoesNotContain("earmerge-20261201.log", nomes);
        Assert.DoesNotContain("earmerge-20261203.log", nomes);
        Assert.Contains("earmerge-20261205.log", nomes);
        Assert.True(File.Exists(Path.Combine(_dir, "outro.txt"))); // só apaga o que é do app
    }

    [Fact]
    public void Falha_de_escrita_nao_lanca_e_a_linha_continua_na_memoria()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_dir)!);
        File.WriteAllText(_dir, "um arquivo no lugar da pasta"); // a pasta de logs não pode ser criada
        using var log = Novo();

        log.Write("linha perdida no disco");
        log.Flush();

        Assert.NotNull(log.LastWriteError);
        Assert.Contains("linha perdida no disco", log.Tail(5).Single());
    }

    [Fact]
    public void Log_que_falha_volta_a_gravar_quando_o_disco_volta()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_dir)!);
        File.WriteAllText(_dir, "bloqueio");
        using var log = Novo();
        log.Write("primeira");
        log.Flush();
        Assert.NotNull(log.LastWriteError);

        File.Delete(_dir);
        log.Write("segunda");
        log.Flush();

        Assert.Null(log.LastWriteError);
        Assert.Contains("segunda", File.ReadAllText(Directory.GetFiles(_dir).Single()));
    }

    [Fact]
    public void Limpeza_que_lanca_nao_derruba_quem_escreve()
    {
        using var log = Novo(_ => throw new InvalidOperationException("falha na limpeza"));

        log.Write("qualquer coisa");
        log.Flush();

        Assert.Empty(log.Tail(5));
    }

    [Fact]
    public void Escrever_depois_do_Dispose_e_ignorado_sem_lancar()
    {
        var log = Novo();
        log.Dispose();

        log.Write("tarde demais");
        log.Flush();
        log.Dispose();

        Assert.Empty(log.Tail(5));
    }

    [Fact]
    public void Memoria_guarda_as_ultimas_linhas_na_ordem()
    {
        using var log = Novo();

        for (var i = 1; i <= 250; i++) log.Write($"linha {i}");
        log.Flush();

        var cauda = log.Tail(3);
        Assert.Equal(["22:00:00.000 linha 248", "22:00:00.000 linha 249", "22:00:00.000 linha 250"], cauda);
        Assert.Equal(200, log.Tail(1000).Count);
    }

    [Fact]
    public void Varias_threads_escrevendo_nao_perdem_linhas_nem_quebram()
    {
        using var log = Novo();

        Parallel.For(0, 8, t => { for (var i = 0; i < 50; i++) log.Write($"t{t} {i}"); });
        log.Flush();

        Assert.Equal(400, Directory.GetFiles(_dir).Sum(f => File.ReadAllLines(f).Length));
    }
}
