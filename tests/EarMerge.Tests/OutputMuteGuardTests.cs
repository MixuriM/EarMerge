using EarMerge.Core;

namespace EarMerge.Tests;

public class OutputMuteGuardTests
{
    private const string A = "A";
    private const string B = "B";

    private sealed class FakeDevices : IMuteDevices
    {
        private readonly object _lock = new();
        public Dictionary<string, bool> Muted { get; } = new(); // só os dispositivos presentes
        public string? Default { get; set; }
        public bool FailMute { get; set; }
        public bool FailUnmute { get; set; }
        public Action<string, bool>? Before { get; set; }
        public int SetCalls { get; private set; }
        public int UnmuteCalls { get; private set; }

        public string? GetDefaultOutputId() => Default;

        public bool GetMute(string deviceId) =>
            Muted.TryGetValue(deviceId, out var m) ? m : throw new DeviceNotActiveException("dispositivo ausente");

        public void SetMute(string deviceId, bool muted)
        {
            Before?.Invoke(deviceId, muted);
            lock (_lock)
            {
                SetCalls++;
                if (!muted) UnmuteCalls++;
            }

            if (!Muted.ContainsKey(deviceId)) throw new DeviceNotActiveException("dispositivo ausente");
            if (muted && FailMute) throw new InvalidOperationException("falha ao silenciar");
            if (!muted && FailUnmute) throw new InvalidOperationException("falha ao restaurar");
            Muted[deviceId] = muted;
        }

        public string DescribeDevice(string deviceId) => "nome de " + deviceId;
    }

    private sealed class FakeStore : IPendingMuteStore
    {
        public Dictionary<string, bool> Disco { get; set; } = new();
        public bool Corrompido { get; set; }
        public bool FalhaAoGravar { get; set; }
        public bool FalhaAoLer { get; set; }

        public IReadOnlyDictionary<string, bool> Load() =>
            FalhaAoLer ? throw new IOException("acesso negado") :
            Corrompido ? throw new PendingStoreCorruptedException("arquivo ilegível") : new Dictionary<string, bool>(Disco);

        public void Save(IReadOnlyDictionary<string, bool> entries)
        {
            if (FalhaAoGravar) throw new IOException("disco cheio");
            Disco = new Dictionary<string, bool>(entries);
        }
    }

    private sealed class Cenario
    {
        public FakeDevices Devices { get; } = new();
        public FakeStore Store { get; } = new();
        public List<string> Log { get; } = [];

        public Cenario(bool aMudo = false, bool comB = false)
        {
            Devices.Muted[A] = aMudo;
            if (comB) Devices.Muted[B] = false;
            Devices.Default = A;
        }

        // Cada chamada simula uma nova abertura do app (a guarda antiga morreu sem restaurar).
        public OutputMuteGuard NovaGuarda() => new(Devices, Store, Log.Add);
    }

    [Fact]
    public void Grava_a_entrada_antes_de_silenciar()
    {
        var c = new Cenario();
        bool? gravadaNoMomento = null;
        c.Devices.Before = (id, mudo) => { if (mudo) gravadaNoMomento = c.Store.Disco.ContainsKey(id); };

        Assert.True(c.NovaGuarda().Engage());

        Assert.True(gravadaNoMomento);
        Assert.True(c.Devices.Muted[A]);
        Assert.False(c.Store.Disco[A]);
    }

    [Fact]
    public void Pendencia_de_dispositivo_ausente_e_marcada_como_ausente_e_falha_comum_nao()
    {
        var c = new Cenario(comB: true);
        c.NovaGuarda().Engage();
        c.Devices.Default = B;
        c.NovaGuarda().Engage(); // A e B pendentes (queda)
        c.Devices.Muted.Remove(A); // A desconectou
        c.Devices.FailUnmute = true; // B está presente, mas a devolução falha
        var g = c.NovaGuarda();

        Assert.Equal(2, g.RestorePending());

        var porNome = g.Unrestored().ToDictionary(p => p.Name, p => p.Absent);
        Assert.True(porNome["nome de " + A]);
        Assert.False(porNome["nome de " + B]);
    }

    [Fact]
    public void Dispositivo_que_volta_e_restaurado_e_sai_da_lista()
    {
        var c = new Cenario();
        c.NovaGuarda().Engage();
        c.Devices.Muted.Remove(A);
        var g = c.NovaGuarda();
        Assert.Equal(1, g.RestorePending());

        c.Devices.Muted[A] = true; // o fone reconectou, ainda mudo
        Assert.Equal(0, g.RestorePending());

        Assert.False(c.Devices.Muted[A]);
        Assert.Empty(g.Unrestored());
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void ForgetAll_apaga_a_pendencia_sem_mexer_no_mudo()
    {
        var c = new Cenario();
        c.NovaGuarda().Engage();
        c.Devices.Muted.Remove(A);
        var g = c.NovaGuarda();
        g.RestorePending();
        var chamadas = c.Devices.SetCalls;

        Assert.Equal(0, g.ForgetAll());

        Assert.Empty(c.Store.Disco);
        Assert.Empty(g.Unrestored());
        Assert.Equal(chamadas, c.Devices.SetCalls); // nenhum SetMute: o mudo não foi tocado
    }

    [Fact]
    public void ForgetAll_com_falha_ao_gravar_mantem_a_pendencia()
    {
        var c = new Cenario();
        c.NovaGuarda().Engage();
        c.Devices.Muted.Remove(A);
        var g = c.NovaGuarda();
        g.RestorePending();
        c.Store.FalhaAoGravar = true;

        Assert.Equal(1, g.ForgetAll());

        Assert.True(c.Store.Disco.ContainsKey(A));
        Assert.Single(g.Unrestored());
    }

    [Fact]
    public void Release_devolve_o_estado_e_apaga_a_entrada()
    {
        var c = new Cenario();
        var g = c.NovaGuarda();
        g.Engage();

        Assert.Equal(0, g.Release());

        Assert.False(c.Devices.Muted[A]);
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Queda_e_reabertura_restauram_a_pendencia()
    {
        var c = new Cenario();
        c.NovaGuarda().Engage(); // processo morto à força: sem Release

        Assert.True(c.Devices.Muted[A]);
        Assert.Equal(0, c.NovaGuarda().RestorePending());

        Assert.False(c.Devices.Muted[A]);
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Queda_duas_vezes_seguidas_nao_perde_o_original()
    {
        var c = new Cenario();
        c.NovaGuarda().Engage(); // queda 1
        c.NovaGuarda().Engage(); // reabre sem restaurar: o dispositivo já está mudo pela queda anterior
        Assert.False(c.Store.Disco[A]); // o original continua sendo "não mudo"

        c.NovaGuarda().RestorePending();

        Assert.False(c.Devices.Muted[A]);
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Dispositivo_que_ja_estava_mudo_continua_mudo_e_nao_gera_entrada()
    {
        var c = new Cenario(aMudo: true);
        var g = c.NovaGuarda();

        Assert.True(g.Engage());
        Assert.Empty(c.Store.Disco);
        Assert.Equal(0, c.Devices.SetCalls);

        g.Release();

        Assert.True(c.Devices.Muted[A]);
        Assert.Equal(0, c.Devices.UnmuteCalls);
    }

    [Fact]
    public void Pendencia_de_dispositivo_ausente_fica_ate_ele_voltar()
    {
        var c = new Cenario();
        c.Store.Disco[A] = false;
        c.Devices.Muted.Remove(A); // fone desconectado

        Assert.Equal(1, c.NovaGuarda().RestorePending());
        Assert.True(c.Store.Disco.ContainsKey(A));

        c.Devices.Muted[A] = true; // fone voltou, ainda mudo da sessão anterior
        Assert.Equal(0, c.NovaGuarda().RestorePending());

        Assert.False(c.Devices.Muted[A]);
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Troca_de_A_para_B_e_de_volta_nao_perde_o_original_de_nenhum()
    {
        var c = new Cenario(comB: true);
        var g = c.NovaGuarda();
        g.Engage();

        c.Devices.Default = B;
        g.OnDefaultChanged();
        Assert.False(c.Devices.Muted[A]);
        Assert.True(c.Devices.Muted[B]);
        Assert.Equal([B], c.Store.Disco.Keys);

        c.Devices.Default = A;
        g.OnDefaultChanged();
        Assert.True(c.Devices.Muted[A]);
        Assert.False(c.Devices.Muted[B]);
        Assert.Equal([A], c.Store.Disco.Keys);

        g.Release();
        Assert.False(c.Devices.Muted[A]);
        Assert.False(c.Devices.Muted[B]);
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Troca_silencia_o_novo_antes_de_restaurar_o_antigo_para_nao_vazar_som()
    {
        var c = new Cenario(comB: true);
        var g = c.NovaGuarda();
        g.Engage();
        var ordem = new List<string>();
        c.Devices.Before = (id, mudo) => ordem.Add($"{id}:{mudo}");

        c.Devices.Default = B;
        g.OnDefaultChanged();

        Assert.Equal([$"{B}:True", $"{A}:False"], ordem);
    }

    [Fact]
    public void Troca_com_o_antigo_ausente_mantem_a_entrada_dele_e_volta_com_o_original()
    {
        var c = new Cenario(comB: true);
        var g = c.NovaGuarda();
        g.Engage();

        c.Devices.Muted.Remove(A); // A some junto com a troca
        c.Devices.Default = B;
        g.OnDefaultChanged();
        Assert.True(c.Devices.Muted[B]);
        Assert.False(c.Store.Disco[A]); // não restaurado, entrada mantida

        c.Devices.Muted[A] = true; // A volta ainda mudo
        c.Devices.Default = A;
        g.OnDefaultChanged();
        Assert.False(c.Store.Disco[A]); // não vira "estava mudo"

        g.Release();
        Assert.False(c.Devices.Muted[A]);
        Assert.False(c.Devices.Muted[B]);
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Dispositivo_pendente_que_volta_e_restaurado_sem_tocar_no_que_esta_silenciado()
    {
        var c = new Cenario(comB: true);
        c.Store.Disco[A] = false; // pendência de uma queda anterior
        c.Devices.Muted[A] = true;
        c.Devices.Muted.Remove(A); // fone ausente na abertura
        var g = c.NovaGuarda();
        Assert.Equal(1, g.RestorePending());
        c.Devices.Default = B;
        g.Engage();

        c.Devices.Muted[A] = true; // o fone volta ainda mudo
        g.OnDefaultChanged(); // aviso de dispositivo novo, padrão continua B

        Assert.False(c.Devices.Muted[A]);
        Assert.True(c.Devices.Muted[B]);
        Assert.Equal([B], c.Store.Disco.Keys);
    }

    [Fact]
    public void Troca_a_partir_de_dispositivo_que_ja_estava_mudo_silencia_o_novo_e_mantem_o_antigo_mudo()
    {
        var c = new Cenario(aMudo: true, comB: true);
        var g = c.NovaGuarda();
        g.Engage(); // A já mudo: sem entrada

        c.Devices.Default = B;
        g.OnDefaultChanged();

        Assert.True(c.Devices.Muted[A]); // D6
        Assert.True(c.Devices.Muted[B]);
        Assert.Equal([B], c.Store.Disco.Keys);
        g.Release();
        Assert.True(c.Devices.Muted[A]);
        Assert.False(c.Devices.Muted[B]);
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Arquivo_ilegivel_na_restauracao_nao_diz_que_esta_tudo_certo()
    {
        var c = new Cenario();
        c.Store.FalhaAoLer = true;
        var g = c.NovaGuarda();

        Assert.True(g.RestorePending() > 0);
        Assert.True(g.Release() > 0);
    }

    [Fact]
    public void Falha_ao_silenciar_devolve_falso_e_mantem_a_entrada_para_restaurar()
    {
        var c = new Cenario();
        c.Devices.FailMute = true;
        var g = c.NovaGuarda();

        Assert.False(g.Engage());
        Assert.True(c.Store.Disco.ContainsKey(A));

        Assert.Equal(0, g.Release());
        Assert.Empty(c.Store.Disco);
        Assert.False(c.Devices.Muted[A]);
    }

    [Fact]
    public void Falha_ao_restaurar_mantem_a_entrada_e_a_proxima_tentativa_funciona()
    {
        var c = new Cenario();
        var g = c.NovaGuarda();
        g.Engage();
        c.Devices.FailUnmute = true;

        Assert.Equal(1, g.Release());
        Assert.True(c.Store.Disco.ContainsKey(A));
        Assert.True(c.Devices.Muted[A]);

        c.Devices.FailUnmute = false;
        Assert.Equal(0, g.Release());
        Assert.False(c.Devices.Muted[A]);
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Falha_ao_apagar_a_entrada_depois_de_restaurar_conta_como_pendente()
    {
        var c = new Cenario();
        var g = c.NovaGuarda();
        g.Engage();
        c.Store.FalhaAoGravar = true;

        Assert.Equal(1, g.Release());
        Assert.False(c.Devices.Muted[A]);
        Assert.True(c.Store.Disco.ContainsKey(A));

        c.Store.FalhaAoGravar = false;
        Assert.Equal(0, g.Release());
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Arquivo_corrompido_avisa_nao_toca_no_dispositivo_e_nao_trava()
    {
        var c = new Cenario(aMudo: true);
        c.Store.Corrompido = true;
        var g = c.NovaGuarda();

        Assert.Equal(0, g.RestorePending());

        Assert.Equal(0, c.Devices.SetCalls);
        Assert.Contains(c.Log, l => l.Contains("corromp", StringComparison.OrdinalIgnoreCase));
        c.Store.Corrompido = false;
        Assert.True(g.Engage()); // segue funcionando
    }

    [Fact]
    public void Falha_ao_ler_o_arquivo_nao_silencia_porque_pode_haver_pendencia_desconhecida()
    {
        var c = new Cenario();
        c.Store.FalhaAoLer = true;
        var g = c.NovaGuarda();

        Assert.False(g.Engage());
        Assert.Equal(0, c.Devices.SetCalls);

        c.Store.FalhaAoLer = false;
        Assert.True(g.Engage()); // a leitura é tentada de novo
    }

    [Fact]
    public void Falha_ao_gravar_o_arquivo_nao_silencia()
    {
        var c = new Cenario();
        c.Store.FalhaAoGravar = true;
        var g = c.NovaGuarda();

        Assert.False(g.Engage());

        Assert.False(c.Devices.Muted[A]);
        Assert.Equal(0, c.Devices.SetCalls);
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Sem_dispositivo_padrao_nao_faz_nada()
    {
        var c = new Cenario();
        c.Devices.Default = null;

        Assert.False(c.NovaGuarda().Engage());
        Assert.Equal(0, c.Devices.SetCalls);
    }

    [Fact]
    public void Release_chamado_duas_vezes_restaura_uma_vez()
    {
        var c = new Cenario();
        var g = c.NovaGuarda();
        g.Engage();

        g.Release();
        Assert.Equal(0, g.Release());

        Assert.Equal(1, c.Devices.UnmuteCalls);
    }

    [Fact]
    public void Release_em_duas_threads_restaura_uma_vez()
    {
        var c = new Cenario();
        var g = c.NovaGuarda();
        g.Engage();
        c.Devices.Before = (_, mudo) => { if (!mudo) Thread.Sleep(50); };

        Parallel.Invoke(() => g.Release(), () => g.Release());

        Assert.Equal(1, c.Devices.UnmuteCalls);
        Assert.False(c.Devices.Muted[A]);
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Mudo_tirado_a_mao_nao_e_forcado_de_novo_e_o_original_e_devolvido()
    {
        var c = new Cenario();
        var g = c.NovaGuarda();
        g.Engage();
        c.Devices.Muted[A] = false; // Marcos tirou o mudo à mão
        var chamadas = c.Devices.SetCalls;

        g.OnDefaultChanged(); // mesmo dispositivo padrão

        Assert.Equal(chamadas, c.Devices.SetCalls);
        Assert.False(c.Devices.Muted[A]);
        g.Release();
        Assert.False(c.Devices.Muted[A]);
        Assert.Empty(c.Store.Disco);
    }

    [Fact]
    public void Depois_do_Release_uma_troca_atrasada_nao_silencia_nada()
    {
        var c = new Cenario(comB: true);
        var g = c.NovaGuarda();
        g.Engage();
        g.Release();

        c.Devices.Default = B;
        g.OnDefaultChanged();

        Assert.False(c.Devices.Muted[B]);
        Assert.Empty(c.Store.Disco);
    }
}
