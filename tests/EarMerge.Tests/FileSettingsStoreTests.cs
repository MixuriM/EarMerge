using EarMerge.Core;

namespace EarMerge.Tests;

public sealed class FileSettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "EarMergeTests-" + Guid.NewGuid().ToString("N"));
    private string Caminho => Path.Combine(_dir, "settings.json");
    private FileSettingsStore Novo() => new(Caminho);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private void Escrever(string json)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Caminho, json);
    }

    [Fact]
    public void Padroes_seguros()
    {
        var p = AppSettings.Defaults;

        Assert.Null(p.LastRole);
        Assert.True(p.ShowHomeOnStart);
        Assert.Equal("", p.PcAddress);
        Assert.Equal(PacketHeader.DefaultPort, p.Port);
        Assert.Null(p.OutputDeviceId);
        Assert.Null(p.MicrophoneId);
        Assert.Equal(30, p.ReceiverDelayMs);
        Assert.Equal(AppTheme.Dark, p.Theme);
        Assert.False(p.StartWithWindows);
        Assert.False(p.StartMinimized);
        Assert.False(p.CloseToTray);
        Assert.False(p.AutoUpdate);
        Assert.False(p.ShowPacketCounters);
    }

    [Fact]
    public void Arquivo_inexistente_devolve_padroes_sem_aviso()
    {
        var r = Novo().Load();

        Assert.Equal(AppSettings.Defaults, r.Settings);
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Grava_e_le_de_volta_todos_os_campos_e_cria_a_pasta()
    {
        var s = new AppSettings
        {
            LastRole = AppRole.Sender,
            ShowHomeOnStart = false,
            PcAddress = "192.168.0.20",
            Port = 47000,
            OutputDeviceId = "{0.0.0.00000000}.{aaaa}",
            MicrophoneId = "{0.0.1.00000000}.{bbbb}",
            ReceiverDelayMs = 40,
            Theme = AppTheme.Auto,
            StartWithWindows = true,
            StartMinimized = true,
            CloseToTray = true,
            AutoUpdate = true,
            ShowPacketCounters = true,
        };
        Novo().Save(s);

        var r = Novo().Load();

        Assert.Equal(s, r.Settings);
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Arquivo_antigo_sem_os_campos_novos_carrega_com_os_padroes_e_sem_aviso()
    {
        // settings.json de antes da parte 3b: nenhum campo de contadores.
        Escrever("""{ "versao": 1, "papel": "emissor", "ipDoPc": "192.168.0.20", "porta": 47000, "atrasoMs": 35, "tema": "claro" }""");

        var r = Novo().Load();

        Assert.False(r.Settings.ShowPacketCounters);
        Assert.Equal(AppRole.Sender, r.Settings.LastRole);
        Assert.Equal(47000, r.Settings.Port);
        Assert.Equal(35, r.Settings.ReceiverDelayMs);
        Assert.Empty(r.Warnings);
    }

    // Migração do settings.json de antes da parte 3c (D2): sempre com arquivo temporário, nunca o do %APPDATA%.
    [Fact]
    public void Arquivo_antigo_com_papel_emissor_vira_o_ultimo_papel_usado()
    {
        Escrever("""{ "versao": 1, "papel": "emissor", "porta": 47000 }""");

        var r = Novo().Load();

        Assert.Equal(AppRole.Sender, r.Settings.LastRole);
        Assert.Equal(47000, r.Settings.Port);
        Assert.Empty(r.Warnings);
    }

    // "receptor" era o padrão do arquivo antigo, quase nunca uma escolha: sem "retomarUltimoPapel" ligado não vira último papel.
    [Theory]
    [InlineData("""{ "versao": 1, "papel": "receptor", "porta": 47000 }""")]
    [InlineData("""{ "versao": 1, "papel": "receptor", "retomarUltimoPapel": false, "porta": 47000 }""")]
    public void Arquivo_antigo_com_papel_receptor_sem_retomar_nao_vira_ultimo_papel(string json)
    {
        Escrever(json);

        var r = Novo().Load();

        Assert.Null(r.Settings.LastRole);
        Assert.Equal(47000, r.Settings.Port);
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Arquivo_antigo_com_papel_receptor_e_retomar_ligado_vira_o_ultimo_papel_usado()
    {
        Escrever("""{ "versao": 1, "papel": "receptor", "retomarUltimoPapel": true }""");

        var r = Novo().Load();

        Assert.Equal(AppRole.Receiver, r.Settings.LastRole);
        Assert.False(r.Settings.ShowHomeOnStart);
        Assert.Empty(r.Warnings);
    }

    [Theory]
    [InlineData("false", true)]
    [InlineData("true", false)]
    public void Arquivo_antigo_retomarUltimoPapel_vira_o_oposto_de_mostrar_a_Home(string retomar, bool mostrarHome)
    {
        Escrever($$"""{ "versao": 1, "papel": "receptor", "retomarUltimoPapel": {{retomar}} }""");

        var r = Novo().Load();

        Assert.Equal(mostrarHome, r.Settings.ShowHomeOnStart);
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Arquivo_antigo_regravado_sai_no_formato_novo_sem_papel_e_sem_retomar()
    {
        Escrever("""{ "versao": 1, "papel": "emissor", "retomarUltimoPapel": true, "porta": 47000 }""");
        var carregado = Novo().Load().Settings;

        Novo().Save(carregado);

        var texto = File.ReadAllText(Caminho);
        Assert.DoesNotContain("\"papel\"", texto);
        Assert.DoesNotContain("retomarUltimoPapel", texto);
        var de_novo = Novo().Load();
        Assert.Equal(carregado, de_novo.Settings);
        Assert.Equal(AppRole.Sender, de_novo.Settings.LastRole);
        Assert.False(de_novo.Settings.ShowHomeOnStart);
    }

    [Fact]
    public void Campo_antigo_invalido_nao_gera_aviso_quando_o_novo_existe()
    {
        Escrever("""{ "papel": "lixo", "ultimoPapel": "emissor", "retomarUltimoPapel": 7, "mostrarTelaInicial": false }""");

        var r = Novo().Load();

        Assert.Empty(r.Warnings);
        Assert.Equal(AppRole.Sender, r.Settings.LastRole);
        Assert.False(r.Settings.ShowHomeOnStart);
    }

    [Fact]
    public void Campos_novos_vencem_os_antigos_quando_os_dois_existem()
    {
        Escrever("""{ "papel": "emissor", "ultimoPapel": "receptor", "retomarUltimoPapel": true, "mostrarTelaInicial": true }""");

        var r = Novo().Load();

        Assert.Equal(AppRole.Receiver, r.Settings.LastRole);
        Assert.True(r.Settings.ShowHomeOnStart);
    }

    [Fact]
    public void Arquivo_sem_nenhum_dos_campos_abre_na_Home_sem_ultimo_papel()
    {
        Escrever("""{ "versao": 1, "porta": 47000 }""");

        var r = Novo().Load();

        Assert.Null(r.Settings.LastRole);
        Assert.True(r.Settings.ShowHomeOnStart);
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Ultimo_papel_vazio_e_gravado_como_nulo_e_volta_nulo()
    {
        Novo().Save(AppSettings.Defaults with { LastRole = null });

        Assert.Null(Novo().Load().Settings.LastRole);
    }

    [Fact]
    public void Papel_antigo_invalido_volta_ao_padrao_com_aviso_e_campo_desconhecido_e_ignorado()
    {
        Escrever("""{ "papel": "maestro", "campoQueNaoExiste": 1 }""");

        var r = Novo().Load();

        Assert.Null(r.Settings.LastRole);
        Assert.Contains("papel", Assert.Single(r.Warnings));
    }

    [Fact]
    public void Contadores_com_valor_que_nao_e_booleano_voltam_ao_padrao_com_aviso()
    {
        Escrever("""{ "mostrarContadoresEnvio": "sim" }""");

        var r = Novo().Load();

        Assert.False(r.Settings.ShowPacketCounters);
        Assert.Contains("mostrarContadoresEnvio", Assert.Single(r.Warnings));
    }

    [Fact]
    public void Arquivo_gravado_usa_nomes_em_portugues_para_editar_a_mao()
    {
        var s = AppSettings.Defaults with { Theme = AppTheme.Light, LastRole = AppRole.Sender };
        Novo().Save(s);

        var texto = File.ReadAllText(Caminho);

        Assert.Contains("\"tema\": \"claro\"", texto);
        Assert.Contains("\"ultimoPapel\": \"emissor\"", texto);
        Assert.DoesNotContain("\"papel\"", texto);
        Assert.DoesNotContain("retomarUltimoPapel", texto);
    }

    [Fact]
    public void Regravar_substitui_o_conteudo_e_nao_deixa_temporario()
    {
        Novo().Save(AppSettings.Defaults with { Port = 46000 });
        Novo().Save(AppSettings.Defaults with { Port = 47000 });

        Assert.Equal(47000, Novo().Load().Settings.Port);
        Assert.Equal([Caminho], Directory.GetFiles(_dir));
    }

    [Fact]
    public void Falha_ao_gravar_mantem_o_arquivo_antigo()
    {
        Novo().Save(AppSettings.Defaults with { Port = 46000 });
        using (new FileStream(Caminho + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
        {
            Assert.Throws<IOException>(() => Novo().Save(AppSettings.Defaults with { Port = 47000 }));
        }

        Assert.Equal(46000, Novo().Load().Settings.Port);
    }

    [Theory]
    [InlineData("isto nao e json")]
    [InlineData("[1,2,3]")]
    [InlineData("")]
    public void Arquivo_corrompido_vira_padroes_e_fica_guardado_ao_lado(string conteudo)
    {
        Escrever(conteudo);

        var r = Novo().Load();

        Assert.Equal(AppSettings.Defaults, r.Settings);
        Assert.Single(r.Warnings);
        Assert.False(File.Exists(Caminho));
        var guardado = Assert.Single(Directory.GetFiles(_dir, "settings.json.corrompido-*"));
        Assert.Equal(conteudo, File.ReadAllText(guardado));
    }

    [Fact]
    public void Arquivo_travado_vira_padroes_com_aviso_e_continua_no_lugar()
    {
        Escrever("""{"porta":47000}""");
        using (new FileStream(Caminho, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var r = Novo().Load();

            Assert.Equal(AppSettings.Defaults, r.Settings);
            Assert.Single(r.Warnings);
        }

        Assert.True(File.Exists(Caminho));
        Assert.Equal(47000, Novo().Load().Settings.Port);
    }

    [Fact]
    public void Depois_de_corrompido_o_proximo_Save_funciona()
    {
        Escrever("lixo");
        Novo().Load();

        Novo().Save(AppSettings.Defaults with { Port = 47000 });

        Assert.Equal(47000, Novo().Load().Settings.Port);
    }

    [Fact]
    public void Campo_desconhecido_e_ignorado_e_o_resto_vale()
    {
        Escrever("""{"versao":1,"cor":"verde","porta":47000,"extra":{"a":1},"tema":"claro"}""");

        var r = Novo().Load();

        Assert.Equal(47000, r.Settings.Port);
        Assert.Equal(AppTheme.Light, r.Settings.Theme);
        Assert.Empty(r.Warnings);
        Assert.Empty(Directory.GetFiles(_dir, "*.corrompido-*"));
    }

    [Theory]
    [InlineData("""{"porta":80}""")]
    [InlineData("""{"porta":70000}""")]
    [InlineData("""{"porta":"45555"}""")]
    [InlineData("""{"porta":45555.5}""")]
    public void Porta_invalida_volta_ao_padrao_so_ela(string json)
    {
        Escrever(json.Replace("}", ",\"tema\":\"claro\"}"));

        var r = Novo().Load();

        Assert.Equal(PacketHeader.DefaultPort, r.Settings.Port);
        Assert.Equal(AppTheme.Light, r.Settings.Theme);
        Assert.Single(r.Warnings);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(25 + 1)]
    [InlineData(45)]
    [InlineData(100)]
    public void Atraso_fora_de_20_a_40_ou_fora_do_passo_volta_a_30(int atraso)
    {
        Escrever($$"""{"atrasoMs":{{atraso}},"porta":47000}""");

        var r = Novo().Load();

        Assert.Equal(30, r.Settings.ReceiverDelayMs);
        Assert.Equal(47000, r.Settings.Port);
        Assert.Single(r.Warnings);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(25)]
    [InlineData(35)]
    [InlineData(40)]
    public void Atraso_valido_e_mantido(int atraso)
    {
        Escrever($$"""{"atrasoMs":{{atraso}}}""");

        Assert.Equal(atraso, Novo().Load().Settings.ReceiverDelayMs);
    }

    [Theory]
    [InlineData("""{"tema":"roxo"}""")]
    [InlineData("""{"tema":3}""")]
    [InlineData("""{"papel":"outro"}""")]
    [InlineData("""{"ipDoPc":"abc"}""")]
    [InlineData("""{"ipDoPc":"1.2.3"}""")]
    [InlineData("""{"ipDoPc":"::1"}""")]
    [InlineData("""{"iniciarComWindows":"sim"}""")]
    [InlineData("""{"saidaId":5}""")]
    public void Valor_invalido_volta_ao_padrao_com_aviso(string json)
    {
        Escrever(json);

        var r = Novo().Load();

        Assert.Equal(AppSettings.Defaults, r.Settings);
        Assert.Single(r.Warnings);
    }

    [Fact]
    public void Ip_valido_e_ids_vazios_viram_nulo()
    {
        Escrever("""{"ipDoPc":"10.0.0.5","saidaId":"","microfoneId":null}""");

        var r = Novo().Load();

        Assert.Equal("10.0.0.5", r.Settings.PcAddress);
        Assert.Null(r.Settings.OutputDeviceId);
        Assert.Null(r.Settings.MicrophoneId);
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Gravar_valor_invalido_na_memoria_nao_corrompe_a_leitura()
    {
        Novo().Save(AppSettings.Defaults with { Port = 5, ReceiverDelayMs = 33 });

        var r = Novo().Load();

        Assert.Equal(PacketHeader.DefaultPort, r.Settings.Port);
        Assert.Equal(30, r.Settings.ReceiverDelayMs);
    }
}
