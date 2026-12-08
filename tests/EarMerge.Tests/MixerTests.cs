using System.Buffers.Binary;
using System.Diagnostics;
using EarMerge.Core;
using Xunit.Abstractions;

namespace EarMerge.Tests;

/// <summary>Registro e mixer com tempo virtual de 1000 ticks por segundo: cada bloco de 5 ms avança 5 ticks.</summary>
internal sealed class Cenario
{
    public const long Tps = 1000;
    public const int Block = JitterTestSupport.Block;

    public Cenario(params SenderKey[] chaves)
    {
        Chaves = chaves;
        Registro = new SenderRegistry(30, Tps);
        Mixer = new Mixer(Registro);
    }

    public SenderKey[] Chaves { get; }
    public SenderRegistry Registro { get; }
    public Mixer Mixer { get; }
    public int Bloco { get; private set; }
    public long Agora => Bloco * 5L;

    /// <summary>Empurra o bloco <see cref="Bloco"/> de cada emissor que passa no filtro. <paramref name="amostra"/>: índice do emissor e quadro global.</summary>
    public void Empurrar(Func<int, int, short> amostra, Func<int, bool>? fala = null)
    {
        for (var e = 0; e < Chaves.Length; e++)
        {
            if (fala is not null && !fala(e)) continue;
            var inicio = Bloco * Block;
            var emissor = e;
            var payload = JitterTestSupport.Payload(Block, j => amostra(emissor, inicio + j));
            Registro.Push(Chaves[e], JitterTestSupport.Header((uint)Bloco, (uint)inicio, payload.Length), payload, Agora);
        }
    }

    /// <summary>Lê um bloco de 5 ms e avança o tempo.</summary>
    public byte[] LerBloco()
    {
        var destino = new byte[Block * 4];
        Mixer.Read(destino, Agora);
        Bloco++;
        return destino;
    }

    /// <summary>Empurra blocos sem ler (padrão 6, o alvo de 30 ms): depois, cada passo é empurrar um bloco e ler um bloco.</summary>
    public void PreEncher(Func<int, int, short> amostra, Func<int, bool>? fala = null, int blocos = 6)
    {
        for (var i = 0; i < blocos; i++)
        {
            Empurrar(amostra, fala);
            Bloco++;
        }
    }
}

public class MixerTests(ITestOutputHelper saida)
{
    private const int Block = Cenario.Block;

    private static short Seno(double amplitude, int quadro, double hz = 440) =>
        (short)Math.Round(amplitude * Math.Sin(2 * Math.PI * hz * quadro / 48000));

    private static short[] Amostras(byte[] bytes)
    {
        var s = new short[bytes.Length / 2];
        for (var i = 0; i < s.Length; i++) s[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(i * 2));
        return s;
    }

    private static List<short> Rodar(Cenario c, Func<int, int, short> amostra, int blocos, Func<int, bool>? fala = null)
    {
        c.PreEncher(amostra, fala);
        var saida = new List<short>();
        for (var i = 0; i < blocos; i++)
        {
            c.Empurrar(amostra, fala);
            saida.AddRange(Amostras(c.LerBloco()));
        }
        return saida;
    }

    private static readonly SenderKey A = new(1, 1000);
    private static readonly SenderKey B = new(1, 1001);

    [Fact]
    public void Sem_emissor_escreve_silencio_mesmo_sobre_lixo()
    {
        var mixer = new Mixer(new SenderRegistry(30, Cenario.Tps));
        var destino = new byte[1000];
        destino.AsSpan().Fill(0x55);

        mixer.Read(destino, 0);

        Assert.All(destino, b => Assert.Equal(0, b));
        Assert.Equal(0, mixer.LimitedFrames);
    }

    [Fact]
    public void Um_emissor_sai_identico_bit_a_bit_ao_jitter_buffer_lido_sozinho()
    {
        var c = new Cenario(A);
        var sozinho = new JitterBuffer(30, Cenario.Tps);
        static short Amostra(int _, int q) => Seno(12000, q);
        c.PreEncher(Amostra);
        for (var i = 0; i < 6; i++)
        {
            var p = JitterTestSupport.Payload(Block, j => Amostra(0, i * Block + j));
            sozinho.Push(JitterTestSupport.Header((uint)i, (uint)(i * Block), p.Length), p, i * 5L);
        }

        for (var i = 0; i < 300; i++)
        {
            c.Empurrar(Amostra);
            var p = JitterTestSupport.Payload(Block, j => Amostra(0, c.Bloco * Block + j));
            sozinho.Push(JitterTestSupport.Header((uint)c.Bloco, (uint)(c.Bloco * Block), p.Length), p, c.Agora);
            var esperado = new byte[Block * 4];
            sozinho.Read(esperado, c.Agora);
            Assert.Equal(esperado, c.LerBloco());
        }

        Assert.Equal(0, c.Mixer.LimitedFrames);
        Assert.Equal(1.0, c.Mixer.Gain);
    }

    [Fact]
    public void Dois_emissores_baixos_somam_exatamente()
    {
        var c = new Cenario(A, B);
        static short Amostra(int e, int q) => e == 0 ? Seno(5000, q) : Seno(7000, q, 1000);
        var mix = Rodar(c, Amostra, 200);

        var soA = Rodar(new Cenario(A), Amostra, 200);
        var soB = Rodar(new Cenario(A), (_, q) => Amostra(1, q), 200);

        Assert.Equal(soA.Count, mix.Count);
        for (var i = 0; i < mix.Count; i++) Assert.True(mix[i] == soA[i] + soB[i], $"amostra {i}: {mix[i]} != {soA[i]} + {soB[i]}");
        Assert.Equal(0, c.Mixer.LimitedFrames);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(8)]
    public void Tons_a_08_da_escala_cheia_nunca_dao_a_volta_no_sinal(int emissores)
    {
        var chaves = Enumerable.Range(0, emissores).Select(i => new SenderKey(1, (ushort)(2000 + i))).ToArray();
        var c = new Cenario(chaves);
        static short Amostra(int _, int q) => Seno(0.8 * 32767, q);
        var mix = Rodar(c, Amostra, 400);

        // Sem o limitador a soma passaria de 16 bits e daria a volta: o sinal trocaria de sinal. Todos os emissores estão em fase.
        var soUm = Rodar(new Cenario(A), Amostra, 400);
        var estourou = 0;
        for (var i = 0; i < mix.Count; i++)
        {
            Assert.True(Math.Sign(mix[i]) == Math.Sign(soUm[i]) || mix[i] == 0 || soUm[i] == 0, $"amostra {i}: o sinal virou ({mix[i]} contra {soUm[i]})");
            if (Math.Abs((int)mix[i]) >= 32767) estourou++;
        }
        Assert.True(c.Mixer.LimitedFrames > 0);
        Assert.True(estourou > 0, "o pico deve encostar no limite, sem passar");
    }

    [Fact]
    public void Limitador_sem_degrau_o_salto_entre_amostras_vizinhas_nao_passa_do_natural()
    {
        var c = new Cenario(A, B);
        static short Amostra(int _, int q) => Seno(0.8 * 32767, q);
        var mix = Rodar(c, Amostra, 400);

        // Salto natural: o maior passo entre amostras vizinhas de um dos tons, vezes dois emissores. Com ataque imediato e sem lookahead
        // o ganho cai nas amostras que passam do limite, onde o sinal sobe devagar, então o salto não pode passar de 1,25 vezes esse valor.
        var natural = 2 * (int)(2 * Math.PI * 440 / 48000 * 0.8 * 32767) + 2;
        var maior = 0;
        for (var i = 1; i < mix.Count; i++) maior = Math.Max(maior, Math.Abs(mix[i] - mix[i - 1]));
        saida.WriteLine($"maior salto {maior}, natural {natural}");
        Assert.True(maior <= natural * 1.25, $"degrau de {maior} (natural {natural})");
    }

    [Fact]
    public void Depois_do_pico_o_ganho_volta_a_1_com_a_constante_de_liberacao()
    {
        var c = new Cenario(A, B);
        static short Alto(int _, int q) => Seno(0.8 * 32767, q);
        Rodar(c, Alto, 100);
        var g0 = c.Mixer.Gain;
        Assert.True(g0 < 0.7, $"o pico deveria ter baixado o ganho, está em {g0}");

        // Silêncio do tom: um sinal baixo constante. Em uma constante de tempo (200 ms = 40 blocos) o desvio cai a cerca de 1/e.
        static short Baixo(int _, int __) => 1000;
        for (var i = 0; i < 40; i++)
        {
            c.Empurrar(Baixo);
            c.LerBloco();
        }
        var razao = (1 - c.Mixer.Gain) / (1 - g0);
        saida.WriteLine($"ganho no pico {g0:F4}, razão do desvio depois de 200 ms {razao:F3}");
        Assert.InRange(razao, 0.25, 0.55);

        for (var i = 0; i < 600; i++) // mais 3 s
        {
            c.Empurrar(Baixo);
            c.LerBloco();
        }
        Assert.Equal(1.0, c.Mixer.Gain);
        c.Empurrar(Baixo);
        var ultimo = Amostras(c.LerBloco());
        Assert.All(ultimo, a => Assert.Equal(2000, a));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(240)]
    [InlineData(960)]
    [InlineData(1441)]
    [InlineData(4096)]
    public void Leituras_de_qualquer_tamanho_dao_o_mesmo_audio_que_uma_leitura_unica(int quadrosPorLeitura)
    {
        const int total = 2882;
        static short Amostra(int e, int q) => e == 0 ? Seno(9000, q, 300) : Seno(8000, q, 1700);

        byte[] Montar(int porLeitura)
        {
            var c = new Cenario(A, B);
            c.PreEncher(Amostra, blocos: 40); // 9600 quadros na fila: a média da deriva não anda o bastante para corrigir nada em 2882 quadros
            return LerTudo(c, porLeitura);
        }

        byte[] LerTudo(Cenario c, int porLeitura)
        {
            var saida = new byte[total * 4];
            var lidos = 0;
            while (lidos < total)
            {
                var n = Math.Min(porLeitura, total - lidos);
                c.Mixer.Read(saida.AsSpan(lidos * 4, n * 4), c.Agora);
                lidos += n;
            }
            return saida;
        }

        Assert.Equal(Montar(total), Montar(quadrosPorLeitura));
    }

    [Fact]
    public void Emissor_que_cala_nao_altera_nem_atrasa_os_outros_e_ao_voltar_refaz_o_pre_enchimento()
    {
        static short Amostra(int e, int q) => e == 0 ? Seno(9000, q, 300) : Seno(8000, q, 1700);

        // B fala até o bloco 19, cala por 11 s (passa por Idle e Disconnected, e sai do registro) e volta no bloco 2200.
        var c = new Cenario(A, B);
        var referencia = new Cenario(A);
        static bool Fala(int e, int bloco) => e == 0 || bloco < 20 || bloco >= 2200;
        c.PreEncher(Amostra, e => Fala(e, c.Bloco));
        referencia.PreEncher(Amostra);

        var estados = new Dictionary<int, SenderState>();
        for (var i = 0; i < 2300; i++)
        {
            var bloco = c.Bloco;
            c.Empurrar(Amostra, e => Fala(e, bloco));
            referencia.Empurrar(Amostra);
            var mix = Amostras(c.LerBloco());
            var so = Amostras(referencia.LerBloco());

            if (bloco is 50 or 500 or 2100 or 2204 or 2205)
            {
                var b = c.Registro.GetSnapshots(c.Agora, 0, null).Where(s => s.Key == B).Select(s => s.Snapshot.State).ToArray();
                estados[bloco] = b.Length == 0 ? SenderState.Disconnected : b[0];
            }

            // B toca até o fim do que tinha na fila (bloco 26, com a cauda do fade) e de novo a partir do 2205, quando o sexto bloco fecha o pré-enchimento.
            if (bloco is >= 30 and < 2205)
                Assert.True(mix.SequenceEqual(so), $"bloco {bloco}: a mistura mudou com B calado ou ainda em pré-enchimento");
            if (bloco == 2210) Assert.False(mix.SequenceEqual(so), "B voltou e deveria estar soando");
        }

        Assert.Equal(SenderState.Active, estados[50]); // último pacote no bloco 19: ainda dentro dos 2 s
        Assert.Equal(SenderState.Idle, estados[500]); // 2,4 s de silêncio
        Assert.Equal(SenderState.Disconnected, estados[2100]); // 10,4 s: saiu do registro
        Assert.Equal(SenderState.Connecting, estados[2204]);
        Assert.Equal(SenderState.Active, estados[2205]);
        Assert.Equal(1, c.Registro.Expired);
        Assert.Equal(3, c.Registro.Created); // A, B e B de novo como emissor novo
    }

    [Fact]
    public void Zero_alocacao_com_oito_emissores_depois_do_aquecimento()
    {
        var chaves = Enumerable.Range(0, 8).Select(i => new SenderKey(1, (ushort)(3000 + i))).ToArray();
        var c = new Cenario(chaves);
        var payloads = new byte[8][];
        for (var e = 0; e < 8; e++)
        {
            var emissor = e;
            payloads[e] = JitterTestSupport.Payload(Block, j => Seno(2000, j, 200 + emissor * 100));
        }
        var mixer = c.Mixer;
        var destino = new byte[Block * 4];
        var bloco = 0;

        void Passo()
        {
            for (var e = 0; e < 8; e++)
            {
                c.Registro.Push(chaves[e], JitterTestSupport.Header((uint)bloco, (uint)(bloco * Block), payloads[e].Length), payloads[e], bloco * 5L);
            }
            mixer.Read(destino, bloco * 5L);
            bloco++;
        }

        for (var i = 0; i < 400; i++) Passo(); // aquecimento
        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10_000; i++) Passo();
        var depois = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, depois - antes);
    }

    [Fact]
    public void Duracao_das_leituras_com_produtor_e_consumidor_em_threads_so_informativa()
    {
        var chaves = Enumerable.Range(0, 4).Select(i => new SenderKey(1, (ushort)(4000 + i))).ToArray();
        var registro = new SenderRegistry(30); // relógio real
        var mixer = new Mixer(registro);
        var parar = false;
        var payload = JitterTestSupport.Payload(Block, j => Seno(3000, j));

        var produtor = new Thread(() =>
        {
            var inicio = Stopwatch.GetTimestamp();
            for (var bloco = 0; !Volatile.Read(ref parar); bloco++)
            {
                foreach (var chave in chaves)
                    registro.Push(chave, JitterTestSupport.Header((uint)bloco, (uint)(bloco * Block), payload.Length), payload, Stopwatch.GetTimestamp());
                var alvo = inicio + (bloco + 1) * 5 * Stopwatch.Frequency / 1000;
                while (Stopwatch.GetTimestamp() < alvo && !Volatile.Read(ref parar)) Thread.Sleep(0);
            }
        });
        var duracoes = new List<double>();
        var consumidor = new Thread(() =>
        {
            var destino = new byte[480 * 4]; // 10 ms
            var inicio = Stopwatch.GetTimestamp();
            for (var n = 0; !Volatile.Read(ref parar); n++)
            {
                var t0 = Stopwatch.GetTimestamp();
                mixer.Read(destino, t0);
                duracoes.Add((Stopwatch.GetTimestamp() - t0) * 1e6 / Stopwatch.Frequency);
                var alvo = inicio + (n + 1) * 10 * Stopwatch.Frequency / 1000;
                while (Stopwatch.GetTimestamp() < alvo && !Volatile.Read(ref parar)) Thread.Sleep(0);
            }
        });

        produtor.Start();
        consumidor.Start();
        Thread.Sleep(2000);
        Volatile.Write(ref parar, true);
        produtor.Join();
        consumidor.Join();

        duracoes.Sort();
        saida.WriteLine($"leituras {duracoes.Count}, mediana {duracoes[duracoes.Count / 2]:F1} us, p99 {duracoes[(int)(duracoes.Count * 0.99)]:F1} us, máxima {duracoes[^1]:F1} us (informativo, sem limite afirmado)");
        Assert.True(duracoes.Count > 100);
    }
}
