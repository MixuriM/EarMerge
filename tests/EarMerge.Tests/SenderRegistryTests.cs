using System.Buffers.Binary;
using EarMerge.Core;

namespace EarMerge.Tests;

public class SenderRegistryTests
{
    private const long Tps = 1000; // tempo virtual: 1000 ticks por segundo
    private const long DezSegundos = 10 * Tps;
    private const int Block = JitterTestSupport.Block;

    private static SenderKey Chave(uint ip, ushort porta) => new(ip, porta);

    private static SenderRegistry Novo() => new(30, Tps);

    private static bool Enviar(SenderRegistry registro, SenderKey chave, int indice, long agora, short valor = 1000, PacketChannel canal = PacketChannel.System)
    {
        var payload = JitterTestSupport.Constant(valor);
        var cabecalho = JitterTestSupport.Header((uint)indice, (uint)(indice * Block), payload.Length) with { Channel = canal };
        return registro.Push(chave, cabecalho, payload, agora);
    }

    private static SenderSnapshot Foto(SenderRegistry registro, SenderKey chave, long agora) =>
        registro.GetSnapshots(agora, 0).Single(s => s.Key == chave).Snapshot;

    [Fact]
    public void Primeiro_pacote_valido_cria_o_emissor_e_o_mesmo_ip_e_porta_reaproveita()
    {
        var registro = Novo();
        var a = Chave(0x7F000001, 5000);

        Assert.True(Enviar(registro, a, 0, 0));
        Assert.True(Enviar(registro, a, 1, 5));

        Assert.Equal(1, registro.Count);
        Assert.Equal(1, registro.Created);
        Assert.Equal(2, Foto(registro, a, 10).Received);
    }

    [Fact]
    public void Mesmo_ip_com_porta_diferente_e_outro_emissor_com_contadores_independentes()
    {
        var registro = Novo();
        var a = Chave(0x7F000001, 5000);
        var b = Chave(0x7F000001, 5001);

        for (var i = 0; i < 3; i++) Enviar(registro, a, i, i);
        for (var i = 0; i < 5; i++) Enviar(registro, b, i, i);
        Enviar(registro, b, 7, 6); // salta 2 na sequência de b: perda só em b

        Assert.Equal(2, registro.Count);
        Assert.Equal(3, Foto(registro, a, 10).Received);
        Assert.Equal(0, Foto(registro, a, 10).Lost);
        Assert.Equal(6, Foto(registro, b, 10).Received);
        Assert.Equal(2, Foto(registro, b, 10).Lost);
    }

    [Fact]
    public void Pacote_de_microfone_nao_cria_emissor_e_e_contado_e_controle_nao_cria_tambem()
    {
        var registro = Novo();
        var a = Chave(1, 1);

        Assert.False(Enviar(registro, a, 0, 0, canal: PacketChannel.Microphone));
        Assert.False(Enviar(registro, a, 1, 0, canal: PacketChannel.Control)); // payload de áudio no canal de controle: controle inválido

        Assert.Equal(0, registro.Count);
        Assert.Equal(1, registro.IgnoredChannel);
        Assert.Equal(1, registro.ControlInvalid);
        Assert.Equal(0, registro.Created);
    }

    [Fact]
    public void Limite_de_oito_o_nono_e_ignorado_e_contado_e_entra_quando_um_expira()
    {
        var registro = Novo();
        for (ushort porta = 1; porta <= SenderRegistry.MaxSenders; porta++) Assert.True(Enviar(registro, Chave(1, porta), 0, 0));

        Assert.False(Enviar(registro, Chave(1, 9), 0, 0));
        Assert.Equal(SenderRegistry.MaxSenders, registro.Count);
        Assert.Equal(1, registro.Rejected);

        // Os oito seguem normais.
        Assert.True(Enviar(registro, Chave(1, 1), 1, 100));
        Assert.Equal(2, Foto(registro, Chave(1, 1), 100).Received);

        // O emissor 1 cala depois dos 100 ticks; os outros falam aos 5 s e de novo quando o 1 completa 10 s de silêncio.
        var expira = 100 + DezSegundos;
        for (ushort porta = 2; porta <= SenderRegistry.MaxSenders; porta++) Enviar(registro, Chave(1, porta), 1, 5000);
        for (ushort porta = 2; porta <= SenderRegistry.MaxSenders; porta++) Enviar(registro, Chave(1, porta), 2, expira);

        Assert.Equal(7, registro.Count);
        Assert.Equal(1, registro.Expired);
        Assert.True(Enviar(registro, Chave(1, 9), 1, expira + 1));
        Assert.Equal(SenderRegistry.MaxSenders, registro.Count);
        Assert.Equal(1, registro.Rejected);
    }

    [Fact]
    public void Expiracao_com_tempo_virtual_so_depois_dos_dez_segundos_e_sem_afetar_os_outros()
    {
        var registro = Novo();
        var a = Chave(1, 100);
        var b = Chave(1, 200);
        Enviar(registro, a, 0, 0);
        Enviar(registro, b, 0, 0);
        Enviar(registro, b, 1, DezSegundos - 1);

        registro.Sweep(DezSegundos - 1);
        Assert.Equal(2, registro.Count); // um tick antes: não sai

        registro.Sweep(DezSegundos);
        Assert.Equal(1, registro.Count);
        Assert.Equal(1, registro.Expired);
        Assert.Equal(b, registro.Entries.Single().Key);
        Assert.Equal(2, Foto(registro, b, DezSegundos).Received);

        // Voltando depois, o mesmo IP e porta entra como emissor novo, em Connecting.
        Assert.True(Enviar(registro, a, 5, DezSegundos + 500));
        Assert.Equal(2, registro.Count);
        Assert.Equal(3, registro.Created);
        Assert.Equal(1, registro.Expired);
        var foto = Foto(registro, a, DezSegundos + 500);
        Assert.Equal(SenderState.Connecting, foto.State);
        Assert.Equal(1, foto.Received);
    }

    [Fact]
    public void Emissor_reiniciado_em_porta_nova_coexiste_com_o_antigo_ate_ele_expirar()
    {
        var registro = Novo();
        var antigo = Chave(1, 5000);
        var novo = Chave(1, 5001);
        Enviar(registro, antigo, 0, 0);

        Enviar(registro, novo, 0, 2000);
        Assert.Equal(2, registro.Count);

        Enviar(registro, novo, 1, DezSegundos);
        Assert.Equal(1, registro.Count);
        Assert.Equal(novo, registro.Entries.Single().Key);
    }

    [Fact]
    public void GetSnapshots_devolve_chave_e_fotografia_de_todos_e_dispara_a_varredura()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        var b = Chave(2, 2);
        Enviar(registro, a, 0, 0);
        Enviar(registro, b, 0, 5000);

        var fotos = registro.GetSnapshots(5000, 12.5);
        Assert.Equal(2, fotos.Length);
        Assert.Equal(12.5, fotos.Single(f => f.Key == a).Snapshot.OutputLatencyMs);

        fotos = registro.GetSnapshots(DezSegundos, 0); // a passou dos 10 s: a varredura roda aqui
        Assert.Equal(b, fotos.Single().Key);
        Assert.Equal(1, registro.Expired);
    }

    [Fact]
    public void RestartAll_refaz_o_pre_enchimento_de_todos_sem_perder_contadores()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        var b = Chave(1, 2);
        for (var i = 0; i < 6; i++)
        {
            Enviar(registro, a, i, i);
            Enviar(registro, b, i, i);
        }
        Assert.Equal(SenderState.Active, Foto(registro, a, 10).State);

        registro.RestartAll();

        Assert.All(registro.GetSnapshots(10, 0), f =>
        {
            Assert.Equal(SenderState.Connecting, f.Snapshot.State);
            Assert.Equal(6, f.Snapshot.Received);
        });
    }

    [Fact]
    public void Entrada_hostil_nao_lanca_e_nunca_passa_de_oito_emissores()
    {
        var registro = new SenderRegistry(); // relógio real
        var acaso = new Random(12345);
        var bytes = new byte[PacketHeader.MaxPayload];
        for (var i = 0; i < 20_000; i++)
        {
            acaso.NextBytes(bytes);
            var tamanho = acaso.Next(0, 1401);
            var cabecalho = new PacketHeader((PacketChannel)(i % 7), (uint)acaso.NextInt64(0, uint.MaxValue), (uint)acaso.NextInt64(0, uint.MaxValue),
                PacketHeader.SupportedSampleRate, PacketHeader.SupportedChannels, PacketHeader.FormatPcm16, (ushort)tamanho);
            var chave = new SenderKey((uint)acaso.NextInt64(0, uint.MaxValue), (ushort)acaso.Next(0, 65536));

            registro.Push(chave, cabecalho, bytes.AsSpan(0, tamanho), i * 1_000_000L);

            Assert.True(registro.Count <= SenderRegistry.MaxSenders);
        }
    }

    [Fact]
    public void Zero_alocacao_por_pacote_com_emissores_ja_criados()
    {
        var registro = new SenderRegistry();
        var chaves = Enumerable.Range(1, SenderRegistry.MaxSenders).Select(p => Chave(1, (ushort)p)).ToArray();
        var payload = JitterTestSupport.Constant(500);
        for (var p = 0; p < 2; p++)
            foreach (var chave in chaves) registro.Push(chave, JitterTestSupport.Header((uint)p, (uint)(p * Block), payload.Length), payload, 0);

        for (var i = 2; i < 502; i++) // aquece o JIT (causa suspeita, não provada: o tier-up aloca na thread que o dispara): com só 2 rodadas já falhou duas vezes com 7504 bytes
        {
            var cabecalho = JitterTestSupport.Header((uint)(i / 8), (uint)(i / 8 * Block), payload.Length);
            registro.Push(chaves[i % 8], cabecalho, payload, i);
        }

        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 502; i < 10_502; i++)
        {
            var cabecalho = JitterTestSupport.Header((uint)(i / 8), (uint)(i / 8 * Block), payload.Length);
            registro.Push(chaves[i % 8], cabecalho, payload, i);
        }
        var depois = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, depois - antes);
    }

    [Fact]
    public void Leitor_percorrendo_o_array_enquanto_outra_thread_cria_e_remove_nao_lanca_nem_rasga_quadros()
    {
        var registro = new SenderRegistry(30, Tps);
        long agora = 0;
        var parar = false;
        Exception? erro = null;

        var escritor = new Thread(() =>
        {
            try
            {
                var acaso = new Random(1);
                var contador = new Dictionary<int, int>();
                while (!Volatile.Read(ref parar))
                {
                    // Janela de 6 portas que desliza a cada 3 s virtuais: as antigas calam e expiram, e os retardatários forçam o limite de 8.
                    var n = (int)(Volatile.Read(ref agora) / 3000) + acaso.Next(0, 6);
                    contador.TryGetValue(n, out var indice);
                    contador[n] = indice + 1;
                    Enviar(registro, Chave(1, (ushort)n), indice, Volatile.Read(ref agora), (short)(1 + indice % 30000));
                    Volatile.Write(ref agora, Volatile.Read(ref agora) + 40);
                }
            }
            catch (Exception e)
            {
                erro = e;
            }
        });
        var leitor = new Thread(() =>
        {
            try
            {
                var destino = new byte[480 * 4];
                while (!Volatile.Read(ref parar))
                {
                    foreach (var entrada in registro.Entries)
                    {
                        entrada.Buffer.Read(destino, Volatile.Read(ref agora));
                        for (var i = 0; i < 480; i++)
                        {
                            var e = BinaryPrimitives.ReadInt16LittleEndian(destino.AsSpan(i * 4));
                            var d = BinaryPrimitives.ReadInt16LittleEndian(destino.AsSpan(i * 4 + 2));
                            if (e != d) throw new InvalidOperationException($"quadro rasgado: esquerdo {e}, direito {d}");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                erro = e;
            }
        });

        escritor.Start();
        leitor.Start();
        Thread.Sleep(2000);
        Volatile.Write(ref parar, true);
        escritor.Join();
        leitor.Join();

        Assert.Null(erro);
        Assert.True(registro.Created > SenderRegistry.MaxSenders, "o teste precisa ter criado e removido emissores");
        Assert.True(registro.Expired > 0);
    }
}
