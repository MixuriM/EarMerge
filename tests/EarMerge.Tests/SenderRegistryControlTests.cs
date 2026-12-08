using System.Buffers.Binary;
using EarMerge.Core;

namespace EarMerge.Tests;

// Vida do emissor pelo canal de controle e RTT no registro (Etapa 3, parte 3, D5 e D6). Tempo virtual: 1000 ticks por segundo.
public class SenderRegistryControlTests
{
    private const long Tps = 1000;
    private const long DezSegundos = 10 * Tps;
    private const int Block = JitterTestSupport.Block;

    private static SenderKey Chave(uint ip, ushort porta) => new(ip, porta);

    private static SenderRegistry Novo() => new(30, Tps);

    private static bool Audio(SenderRegistry registro, SenderKey chave, long sequencia, long timestamp, long agora, short valor = 1000)
    {
        var payload = JitterTestSupport.Constant(valor);
        return registro.Push(chave, JitterTestSupport.Header((uint)sequencia, (uint)timestamp, payload.Length), payload, agora);
    }

    private static bool Ping(SenderRegistry registro, SenderKey chave, long agora, uint rttMicros = ControlMessage.RttNotMeasured, uint id = 1)
    {
        var payload = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Ping, id, agora, rttMicros).Write(payload);
        return registro.Push(chave, ControlHeader(payload.Length), payload, agora);
    }

    private static PacketHeader ControlHeader(int tamanho) =>
        JitterTestSupport.Header(0, 0, tamanho) with { Channel = PacketChannel.Control };

    private static SenderSnapshot Foto(SenderRegistry registro, SenderKey chave, long agora, double saidaMs = 0) =>
        registro.GetSnapshots(agora, saidaMs).Single(s => s.Key == chave).Snapshot;

    [Fact]
    public void Emissor_calado_que_manda_ping_a_cada_segundo_segue_na_lista_como_Idle_e_nunca_Disconnected()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        for (var i = 0; i < 8; i++) Audio(registro, a, i, i * Block, i * 5);
        var recebidosAntes = Foto(registro, a, 40).Received;

        for (var segundo = 1; segundo <= 30; segundo++)
        {
            var agora = segundo * Tps;
            Assert.True(Ping(registro, a, agora));
            var foto = Foto(registro, a, agora);
            Assert.Equal(1, registro.Count);
            Assert.NotEqual(SenderState.Disconnected, foto.State);
            if (segundo >= 3) Assert.Equal(SenderState.Idle, foto.State); // o último áudio foi aos 35 ms: Idle a partir de 2 s depois
        }

        Assert.Equal(0, registro.Expired);
        Assert.Equal(recebidosAntes, Foto(registro, a, 30 * Tps).Received);

        // O áudio volta: refaz o pré-enchimento (Connecting) e os contadores seguem.
        Assert.True(Audio(registro, a, 8, 30 * 48000, 30 * Tps + 500));
        var depois = Foto(registro, a, 30 * Tps + 500);
        Assert.Equal(SenderState.Connecting, depois.State);
        Assert.Equal(recebidosAntes + 1, depois.Received);
        Assert.Equal(1, registro.Created);
    }

    [Fact]
    public void Emissor_calado_sem_ping_sai_aos_dez_segundos_e_um_tick_antes_nao_sai()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Audio(registro, a, 0, 0, 0);

        registro.Sweep(DezSegundos - 1);
        Assert.Equal(1, registro.Count);

        registro.Sweep(DezSegundos);
        Assert.Equal(0, registro.Count);
        Assert.Equal(1, registro.Expired);
    }

    [Fact]
    public void Com_controle_a_entrada_so_sai_depois_de_dez_segundos_sem_ping_tambem()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Audio(registro, a, 0, 0, 0);
        Ping(registro, a, 9000); // último ping aos 9 s

        registro.Sweep(9000 + DezSegundos - 1);
        Assert.Equal(1, registro.Count);
        Assert.Equal(SenderState.Idle, Foto(registro, a, 9000 + DezSegundos - 1).State);

        registro.Sweep(9000 + DezSegundos);
        Assert.Equal(0, registro.Count);
        Assert.Equal(1, registro.Expired);
    }

    [Fact]
    public void Ping_de_chave_desconhecida_com_o_registro_cheio_e_rejeitado_e_contado_como_o_audio_do_nono()
    {
        // Etapa 4, D1: antes o ping de chave desconhecida nunca criava entrada. Agora cria (SenderRegistryMicrophoneTests); com os 8 lugares ocupados vale a regra do 9º.
        var registro = Novo();
        for (ushort porta = 1; porta <= SenderRegistry.MaxSenders; porta++) Audio(registro, Chave(1, porta), 0, 0, 0);

        Assert.False(Ping(registro, Chave(9, 9), 10));

        Assert.Equal(SenderRegistry.MaxSenders, registro.Count);
        Assert.Equal(SenderRegistry.MaxSenders, registro.Created);
        Assert.Equal(1, registro.Rejected);
        Assert.Equal(1, registro.ControlUnknownSender);
        Assert.Equal(0, registro.ControlPings);
    }

    [Fact]
    public void Ping_nao_mexe_no_jitter_buffer_contadores_estado_e_pre_enchimento_ficam_iguais()
    {
        var com = Novo();
        var sem = Novo();
        var a = Chave(1, 1);
        for (var i = 0; i < 40; i++)
        {
            var agora = i * 5L;
            Audio(com, a, i, i * Block, agora);
            Audio(sem, a, i, i * Block, agora);
            if (i % 3 == 0) Ping(com, a, agora, 1500);
            if (i == 4) Assert.Equal(Foto(sem, a, agora).State, Foto(com, a, agora).State);
        }

        var fotoCom = Foto(com, a, 200);
        var fotoSem = Foto(sem, a, 200);
        Assert.Equal(fotoSem, fotoCom with { RttMs = null, EstimatedLatencyMs = fotoSem.EstimatedLatencyMs });
        Assert.Equal(40, fotoCom.Received);
    }

    [Fact]
    public void Ping_durante_o_pre_enchimento_nao_o_encerra_nem_o_refaz()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Audio(registro, a, 0, 0, 0);

        Ping(registro, a, 1);

        Assert.Equal(SenderState.Connecting, Foto(registro, a, 2).State);
        Assert.Equal(1, Foto(registro, a, 2).Received);
    }

    [Fact]
    public void Ultimo_RTT_informado_aparece_no_snapshot_e_a_latencia_estimada_soma_a_metade()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Audio(registro, a, 0, 0, 0);
        Assert.Null(Foto(registro, a, 0).RttMs);

        Ping(registro, a, 1000, 40_000);
        var foto = Foto(registro, a, 1000, saidaMs: 10);

        Assert.Equal(40, foto.RttMs);
        Assert.Equal(foto.BufferDelayMs + 10 + 20, foto.EstimatedLatencyMs, 6);
    }

    [Fact]
    public void RTT_some_depois_de_cinco_segundos_sem_ping_com_RTT_e_o_ping_sem_medida_tambem_apaga()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Audio(registro, a, 0, 0, 0);
        Ping(registro, a, 1000, 40_000);

        Assert.Equal(40, Foto(registro, a, 6000).RttMs); // exatamente 5 s: ainda vale
        Assert.Null(Foto(registro, a, 6001).RttMs);

        Ping(registro, a, 6002, 25_000);
        Assert.Equal(25, Foto(registro, a, 6002).RttMs);
        Ping(registro, a, 7000, ControlMessage.RttNotMeasured);
        Assert.Null(Foto(registro, a, 7000).RttMs);
    }

    [Fact]
    public void Dois_emissores_tem_RTTs_independentes()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        var b = Chave(1, 2);
        Audio(registro, a, 0, 0, 0);
        Audio(registro, b, 0, 0, 0);

        Ping(registro, a, 100, 30_000);
        Ping(registro, b, 100, 80_000);

        Assert.Equal(30, Foto(registro, a, 100).RttMs);
        Assert.Equal(80, Foto(registro, b, 100).RttMs);
    }

    [Fact]
    public void IgnoredChannel_conta_so_o_microfone_e_o_controle_tem_contadores_proprios()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Audio(registro, a, 0, 0, 0);
        var audio = JitterTestSupport.Constant(5);
        var microfone = JitterTestSupport.Header(0, 0, audio.Length) with { Channel = PacketChannel.Microphone };
        var eco = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Echo, 1, 0, 0).Write(eco);

        Assert.False(registro.Push(a, microfone, audio, 1));
        Assert.True(Ping(registro, a, 2, 500));
        Assert.True(Ping(registro, Chave(2, 2), 3)); // Etapa 4, D1: ping de chave nova cria a entrada (Idle), antes devolvia falso
        Assert.False(registro.Push(a, ControlHeader(audio.Length), audio, 4)); // tamanho de áudio no canal de controle
        Assert.False(registro.Push(a, ControlHeader(eco.Length), eco, 5)); // eco no lugar de ping
        Assert.False(registro.Push(a, ControlHeader(0), [], 6));

        Assert.Equal(1, registro.IgnoredChannel);
        Assert.Equal(1, registro.ControlPings);
        Assert.Equal(1, registro.ControlUnknownSender);
        Assert.Equal(3, registro.ControlInvalid);
        Assert.Equal(2, registro.Count);
    }

    [Fact]
    public void Zero_alocacao_por_ping_de_emissor_ja_registrado()
    {
        var registro = new SenderRegistry();
        var chaves = Enumerable.Range(1, SenderRegistry.MaxSenders).Select(p => Chave(1, (ushort)p)).ToArray();
        foreach (var chave in chaves) Audio(registro, chave, 0, 0, 0);
        var payload = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Ping, 1, 5, 2000).Write(payload);
        var cabecalho = ControlHeader(payload.Length);
        for (var i = 0; i < 100; i++) registro.Push(chaves[i % 8], cabecalho, payload, i);

        var alocado = AllocationProbe.Measure(() =>
        {
            for (var i = 100; i < 10_100; i++) registro.Push(chaves[i % 8], cabecalho, payload, i);
        });

        Assert.Equal(0, alocado);
        Assert.Equal(10_100, registro.ControlPings);
    }

    [Fact]
    public void Recepcao_com_audio_e_ping_criando_e_removendo_enquanto_a_thread_de_audio_percorre_nao_lanca_nem_rasga_quadros()
    {
        var registro = new SenderRegistry(30, Tps);
        long agora = 0;
        var parar = false;
        Exception? erro = null;

        var recepcao = new Thread(() =>
        {
            try
            {
                var acaso = new Random(2);
                var contador = new Dictionary<int, int>();
                while (!Volatile.Read(ref parar))
                {
                    var n = (int)(Volatile.Read(ref agora) / 3000) + acaso.Next(0, 6);
                    contador.TryGetValue(n, out var indice);
                    contador[n] = indice + 1;
                    var instante = Volatile.Read(ref agora);
                    if (acaso.Next(0, 4) == 0) Ping(registro, Chave(1, (ushort)n), instante, (uint)acaso.Next(0, 100_000));
                    else Audio(registro, Chave(1, (ushort)n), indice, indice * (long)Block, instante, (short)(1 + indice % 30000));
                    Volatile.Write(ref agora, instante + 40);
                }
            }
            catch (Exception e)
            {
                erro = e;
            }
        });
        var audio = new Thread(() =>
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

                    registro.GetSnapshots(Volatile.Read(ref agora), 0);
                }
            }
            catch (Exception e)
            {
                erro = e;
            }
        });

        recepcao.Start();
        audio.Start();
        Thread.Sleep(2000);
        Volatile.Write(ref parar, true);
        recepcao.Join();
        audio.Join();

        Assert.Null(erro);
        Assert.True(registro.Created > SenderRegistry.MaxSenders, "o teste precisa ter criado emissores");
        Assert.True(registro.ControlPings > 0);
    }
}
