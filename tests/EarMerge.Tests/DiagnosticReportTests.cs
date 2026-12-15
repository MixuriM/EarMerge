using System.Diagnostics;
using System.IO;
using EarMerge.App.Services;

namespace EarMerge.Tests;

// Texto do "Copiar diagnóstico" e do "Abrir pasta de logs" (Etapa 6, parte 3b, D6b e D6c). Nenhum processo é iniciado.
public sealed class DiagnosticReportTests : IDisposable
{
    private static readonly PrivacyScrubber Limpador = new("MarcosCastelli", "NOTEBOOK-MARCOS", @"C:\Users\MarcosCastelli");
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "EarMergeOpenerTests-" + Guid.NewGuid().ToString("N"), "logs");

    public void Dispose()
    {
        var raiz = Path.GetDirectoryName(_pasta)!;
        if (Directory.Exists(raiz)) Directory.Delete(raiz, recursive: true);
    }

    private static DiagnosticInfo Info(IReadOnlyList<string>? log = null, IReadOnlyList<string>? contadores = null) => new(
        "0.4.0", "10.0.26300 (build 26300)", "Receptor", 45555, 30, "Escuro", "rodando", "parado", contadores ?? ["Pacotes inválidos: 0"], log ?? ["22:00:00.000 captura aberta"]);

    [Fact]
    public void Traz_versoes_papel_porta_atraso_tema_estados_contadores_e_log()
    {
        var texto = DiagnosticReport.Build(Info(), Limpador);

        Assert.Contains("Versão do app: 0.4.0", texto);
        Assert.Contains("Windows: 10.0.26300 (build 26300)", texto);
        Assert.Contains("Papel: Receptor", texto);
        Assert.Contains("Porta UDP: 45555", texto);
        Assert.Contains("Atraso do receptor: 30 ms", texto);
        Assert.Contains("Tema: Escuro", texto);
        Assert.Contains("Recepção: rodando", texto);
        Assert.Contains("Envio: parado", texto);
        Assert.Contains("  Pacotes inválidos: 0", texto);
        Assert.Contains("  22:00:00.000 captura aberta", texto);
        Assert.DoesNotContain("\r", texto);
    }

    [Fact]
    public void Leva_so_as_ultimas_20_linhas_do_log()
    {
        var log = Enumerable.Range(1, 30).Select(i => $"linha {i}").ToList();

        var texto = DiagnosticReport.Build(Info(log), Limpador);

        Assert.DoesNotContain("linha 10\n", texto);
        Assert.Contains("linha 11\n", texto);
        Assert.Contains("linha 30\n", texto);
        Assert.Equal(20, texto.Split('\n').Count(l => l.StartsWith("  linha ")));
    }

    [Fact]
    public void Sem_contador_nem_log_diz_isso_em_vez_de_deixar_em_branco()
    {
        var texto = DiagnosticReport.Build(Info([], []), Limpador);

        Assert.Contains("nenhum (sessão parada)", texto);
        Assert.Contains("(log vazio)", texto);
    }

    [Fact]
    public void Nada_pessoal_sai_nem_vindo_do_log_nem_dos_contadores()
    {
        var log = new[]
        {
            "falha ao falar com 192.168.0.107:45555",
            @"exceção em C:\Users\MarcosCastelli\Documents\EarMerge\x.cs",
            "saída {0.0.0.00000000}.{8e7bd3a1-1c2d-4e5f-9a6b-7c8d9e0f1a2b} fechou",
            "NOTEBOOK-MARCOS pediu",
        };

        var texto = DiagnosticReport.Build(Info(log, ["último erro: 192.168.0.137 recusou"]), Limpador);

        Assert.DoesNotContain("192.168", texto);
        Assert.DoesNotContain("Marcos", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("{0.0.0", texto);
        Assert.Contains("<ip>", texto);
        Assert.Contains("<dispositivo>", texto);
    }

    [Fact]
    public void Abrir_pasta_cria_a_pasta_e_inicia_o_Explorer_pelo_caminho_completo_do_Windows()
    {
        ProcessStartInfo? pedido = null;
        var abridor = new LogFolderOpener(_pasta, () => @"C:\Windows", p => pedido = p);

        var ok = abridor.Open();

        Assert.True(ok);
        Assert.True(Directory.Exists(_pasta));
        Assert.Equal(@"C:\Windows\explorer.exe", pedido!.FileName);
        Assert.True(Path.IsPathFullyQualified(pedido.FileName));
        Assert.False(pedido.UseShellExecute);
        Assert.Equal([_pasta], pedido.ArgumentList);
    }

    [Fact]
    public void Abrir_pasta_que_nao_da_para_criar_ou_abrir_devolve_falso_sem_lancar()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_pasta)!);
        File.WriteAllText(_pasta, "arquivo no lugar da pasta");

        Assert.False(new LogFolderOpener(_pasta, () => @"C:\Windows", _ => { }).Open());

        File.Delete(_pasta);
        Assert.False(new LogFolderOpener(_pasta, () => @"C:\Windows", _ => throw new System.ComponentModel.Win32Exception("sem Explorer")).Open());
    }
}
