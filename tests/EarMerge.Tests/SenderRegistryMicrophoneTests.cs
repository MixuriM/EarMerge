using EarMerge.Core;

namespace EarMerge.Tests;

// Etapa 4, parte 1: ping de chave nova cria entrada (D1) e chave do microfone por emissor (D2, D4). Tempo virtual: 1000 ticks por segundo.
public class SenderRegistryMicrophoneTests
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

    private static bool Ping(SenderRegistry registro, SenderKey chave, long agora)
    {
        var payload = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Ping, 1, agora, ControlMessage.RttNotMeasured).Write(payload);
        return registro.Push(chave, ControlHeader(payload.Length), payload, agora);
    }

    private static PacketHeader ControlHeader(int tamanho) =>
        JitterTestSupport.Header(0, 0, tamanho) with { Channel = PacketChannel.Control };

    private static SenderSnapshot Foto(SenderRegistry registro, SenderKey chave, long agora) =>
        registro.GetSnapshots(agora, 0).Single(s => s.Key == chave).Snapshot;

    // ---- D1: ping de chave desconhecida cria a entrada ----

    [Fact]
    public void Ping_de_chave_nova_cria_entrada_Idle_sem_esvaziamento_nem_perda()
    {
        var registro = Novo();
        var a = Chave(1, 1);

        Assert.True(Ping(registro, a, 0));

        Assert.Equal(1, registro.Count);
        Assert.Equal(1, registro.Created);
        Assert.Equal(1, registro.ControlUnknownSender);
        Assert.Equal(0, registro.ControlPings);
        Assert.Equal(0, registro.Rejected);
        var foto = Foto(registro, a, 1);
        Assert.Equal(SenderState.Idle, foto.State);
        Assert.Equal(0, foto.Received);
        Assert.Equal(0, foto.Lost);
        Assert.Equal(0, foto.Underruns);
        Assert.Equal(0, foto.Overflows);
        Assert.Equal(0, foto.LateDiscarded);
    }

    [Fact]
    public void Entrada_criada_por_ping_fica_Idle_enquanto_o_ping_continua_e_nao_conta_esvaziamento_lendo_o_mixer()
    {
        var registro = Novo();
        var mixer = new Mixer(registro);
        var a = Chave(1, 1);
        var saida = new byte[480 * JitterBuffer.BytesPerFrame];

        for (var segundo = 0; segundo < 20; segundo++)
        {
            Ping(registro, a, segundo * Tps);
            for (var leitura = 0; leitura < 10; leitura++) mixer.Read(saida, segundo * Tps + leitura * 10);
        }

        var foto = Foto(registro, a, 19 * Tps + 100);
        Assert.Equal(SenderState.Idle, foto.State);
        Assert.Equal(0, foto.Underruns);
        Assert.Equal(1, registro.Count);
        Assert.Equal(0, registro.Expired);
    }

    [Fact]
    public void Mixer_com_entrada_criada_por_ping_da_a_mesma_saida_bit_a_bit_que_sem_ela()
    {
        var sem = Novo();
        var com = Novo();
        var mixerSem = new Mixer(sem);
        var mixerCom = new Mixer(com);
        var x = Chave(1, 1);
        var quieto = Chave(1, 2);
        Ping(com, quieto, 0);
        var saidaSem = new byte[480 * JitterBuffer.BytesPerFrame];
        var saidaCom = new byte[saidaSem.Length];

        for (var i = 0; i < 40; i++)
        {
            Audio(sem, x, i, i * Block, i * 5L, (short)(1000 + i));
            Audio(com, x, i, i * Block, i * 5L, (short)(1000 + i));
            mixerSem.Read(saidaSem, i * 5L);
            mixerCom.Read(saidaCom, i * 5L);
            Assert.Equal(saidaSem, saidaCom);
        }

        Assert.Contains(saidaCom, b => b != 0); // o teste só vale se tocou áudio de verdade
        Assert.Equal(1.0, mixerCom.Gain);
    }

    [Fact]
    public void Mixer_so_com_entrada_criada_por_ping_escreve_silencio_exato()
    {
        var registro = Novo();
        var mixer = new Mixer(registro);
        Ping(registro, Chave(1, 1), 0);
        var saida = new byte[960 * JitterBuffer.BytesPerFrame];
        Array.Fill(saida, (byte)0x55);

        mixer.Read(saida, 5);

        Assert.All(saida, b => Assert.Equal(0, b));
        Assert.Equal(1.0, mixer.Gain);
        Assert.Equal(0, mixer.LimitedFrames);
    }

    [Fact]
    public void Audio_que_chega_depois_do_ping_entra_na_mesma_entrada_com_pre_enchimento_normal()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Ping(registro, a, 0);
        var entradaAntes = registro.Entries.Single();

        for (var i = 0; i < 3; i++) Audio(registro, a, i, i * Block, 100 + i * 5L);
        Assert.Equal(SenderState.Connecting, Foto(registro, a, 120).State); // 3 blocos de 5 ms: abaixo do alvo de 30 ms, ainda enchendo
        for (var i = 3; i < 10; i++) Audio(registro, a, i, i * Block, 100 + i * 5L);

        var foto = Foto(registro, a, 150);
        Assert.Equal(SenderState.Active, foto.State);
        Assert.Equal(10, foto.Received);
        Assert.Equal(1, registro.Created);
        Assert.Equal(1, registro.Count);
        Assert.Equal(entradaAntes.Buffer, registro.Entries.Single().Buffer);
    }

    [Fact]
    public void Entrada_criada_por_ping_sem_novo_ping_nem_audio_sai_aos_dez_segundos_e_um_tick_antes_nao_sai()
    {
        var registro = Novo();
        Ping(registro, Chave(1, 1), 0);

        registro.Sweep(DezSegundos - 1);
        Assert.Equal(1, registro.Count);

        registro.Sweep(DezSegundos);
        Assert.Equal(0, registro.Count);
        Assert.Equal(1, registro.Expired);
    }

    [Fact]
    public void Nono_emissor_por_ping_e_rejeitado_e_contado_e_nao_cria_entrada()
    {
        var registro = Novo();
        for (ushort porta = 1; porta <= SenderRegistry.MaxSenders; porta++) Assert.True(Ping(registro, Chave(1, porta), 0));

        Assert.False(Ping(registro, Chave(9, 9), 10));

        Assert.Equal(SenderRegistry.MaxSenders, registro.Count);
        Assert.Equal(SenderRegistry.MaxSenders, registro.Created);
        Assert.Equal(1, registro.Rejected);
        Assert.False(registro.SetMicrophone(Chave(9, 9), true));
    }

    [Fact]
    public void Ping_invalido_nao_cria_entrada()
    {
        var registro = Novo();
        var audio = JitterTestSupport.Constant(5);
        var eco = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Echo, 1, 0, 0).Write(eco);
        var tipoDesconhecido = new byte[ControlMessage.PayloadSize];
        tipoDesconhecido[0] = 9;

        Assert.False(registro.Push(Chave(1, 1), ControlHeader(audio.Length), audio, 0)); // tamanho de áudio no canal de controle
        Assert.False(registro.Push(Chave(1, 2), ControlHeader(eco.Length), eco, 0)); // eco no lugar de ping
        Assert.False(registro.Push(Chave(1, 3), ControlHeader(0), [], 0));
        Assert.False(registro.Push(Chave(1, 4), ControlHeader(tipoDesconhecido.Length), tipoDesconhecido, 0));

        Assert.Equal(0, registro.Count);
        Assert.Equal(0, registro.Created);
        Assert.Equal(4, registro.ControlInvalid);
        Assert.Equal(0, registro.ControlUnknownSender);
    }

    // ---- D2: chave do microfone ----

    [Fact]
    public void Chave_do_microfone_nasce_desligada_por_audio_e_por_ping()
    {
        var registro = Novo();
        var porAudio = Chave(1, 1);
        var porPing = Chave(1, 2);
        Audio(registro, porAudio, 0, 0, 0);
        Ping(registro, porPing, 0);

        Assert.False(registro.IsMicrophoneEnabled(porAudio));
        Assert.False(registro.IsMicrophoneEnabled(porPing));
        Assert.False(registro.AnyMicrophoneEnabled);
        Assert.All(registro.Entries, e => Assert.False(e.Microphone.Enabled));
    }

    [Fact]
    public void Chave_liga_e_desliga_com_a_sessao_rodando_e_so_afeta_o_emissor_escolhido()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        var b = Chave(1, 2);
        Audio(registro, a, 0, 0, 0);
        Audio(registro, b, 0, 0, 0);

        Assert.True(registro.SetMicrophone(a, true));
        Assert.True(registro.IsMicrophoneEnabled(a));
        Assert.False(registro.IsMicrophoneEnabled(b));
        Assert.True(registro.SetMicrophone(a, false));
        Assert.False(registro.IsMicrophoneEnabled(a));
        Assert.False(registro.SetMicrophone(Chave(7, 7), true)); // emissor que não está na lista
        Assert.False(registro.IsMicrophoneEnabled(Chave(7, 7)));
    }

    [Fact]
    public void Chave_volta_desligada_depois_que_a_entrada_expira_e_a_rota_antiga_fica_desligada()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Audio(registro, a, 0, 0, 0);
        registro.SetMicrophone(a, true);
        var rotaAntiga = registro.Entries.Single().Microphone;

        registro.Sweep(DezSegundos);

        Assert.Equal(0, registro.Count);
        Assert.False(rotaAntiga.Enabled); // quem ainda segura a lista antiga não envia mais para uma entrada removida
        Assert.False(registro.AnyMicrophoneEnabled);

        Assert.True(Ping(registro, a, DezSegundos + 1));
        Assert.False(registro.IsMicrophoneEnabled(a));
        Assert.False(registro.AnyMicrophoneEnabled);
        Assert.NotSame(rotaAntiga, registro.Entries.Single().Microphone);
    }

    // ---- D4: aviso de "alguma chave ligada" ----

    [Fact]
    public void Aviso_dispara_so_quando_o_estado_de_alguma_chave_ligada_muda()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        var b = Chave(1, 2);
        Audio(registro, a, 0, 0, 0);
        Audio(registro, b, 0, 0, 0);
        var avisos = new List<bool>();
        registro.AnyMicrophoneEnabledChanged += () => avisos.Add(registro.AnyMicrophoneEnabled);

        registro.SetMicrophone(a, true);
        registro.SetMicrophone(a, true); // igual: sem aviso
        registro.SetMicrophone(b, true); // já havia uma ligada: sem aviso
        registro.SetMicrophone(a, false); // ainda resta b: sem aviso
        registro.SetMicrophone(b, false);
        registro.SetMicrophone(b, false);

        Assert.Equal([true, false], avisos);
    }

    [Fact]
    public void Aviso_dispara_quando_a_ultima_entrada_ligada_expira_e_nao_quando_expira_uma_desligada()
    {
        var registro = Novo();
        var ligada = Chave(1, 1);
        var desligada = Chave(1, 2);
        Audio(registro, ligada, 0, 0, 0);
        Audio(registro, desligada, 0, 0, 0);
        registro.SetMicrophone(ligada, true);
        var avisos = new List<bool>();
        registro.AnyMicrophoneEnabledChanged += () => avisos.Add(registro.AnyMicrophoneEnabled);

        Ping(registro, ligada, 5000); // a desligada expira aos 10 s, a ligada fica viva pelo ping
        registro.Sweep(DezSegundos);
        Assert.Equal(1, registro.Count);
        Assert.Empty(avisos);
        Assert.True(registro.AnyMicrophoneEnabled);

        registro.Sweep(5000 + DezSegundos);

        Assert.Equal(0, registro.Count);
        Assert.Equal([false], avisos);
        Assert.False(registro.AnyMicrophoneEnabled);
    }

    // ---- concorrência: ligar chave, expirar e criar ----

    [Fact]
    public void Ligar_chave_expirar_e_criar_ao_mesmo_tempo_nao_lanca_e_o_estado_final_e_coerente()
    {
        var registro = new SenderRegistry(30, Tps);
        long agora = 0;
        var parar = false;
        Exception? erro = null;
        var rotasVistas = new System.Collections.Concurrent.ConcurrentBag<MicrophoneRoute>();
        var avisos = 0;
        registro.AnyMicrophoneEnabledChanged += () =>
        {
            _ = registro.AnyMicrophoneEnabled;
            Interlocked.Increment(ref avisos);
        };

        Thread Roda(Action corpo) => new(() =>
        {
            try
            {
                corpo();
            }
            catch (Exception e)
            {
                erro = e;
            }
        });

        var criador = Roda(() =>
        {
            var acaso = new Random(1);
            var contador = new Dictionary<int, int>();
            while (!Volatile.Read(ref parar))
            {
                var instante = Volatile.Read(ref agora);
                var n = (int)(instante / 3000) + acaso.Next(0, 6);
                contador.TryGetValue(n, out var indice);
                contador[n] = indice + 1;
                if (acaso.Next(0, 2) == 0) Ping(registro, Chave(1, (ushort)n), instante);
                else Audio(registro, Chave(1, (ushort)n), indice, indice * (long)Block, instante);
                Volatile.Write(ref agora, instante + 40);
            }
        });
        var religador = Roda(() =>
        {
            var acaso = new Random(2);
            while (!Volatile.Read(ref parar))
            {
                var entradas = registro.Entries;
                foreach (var entrada in entradas) rotasVistas.Add(entrada.Microphone);
                registro.SetMicrophone(Chave(1, (ushort)(Volatile.Read(ref agora) / 3000 + acaso.Next(0, 6))), acaso.Next(0, 2) == 0);
                _ = registro.AnyMicrophoneEnabled;
            }
        });
        var varredor = Roda(() =>
        {
            while (!Volatile.Read(ref parar)) registro.GetSnapshots(Volatile.Read(ref agora), 0);
        });

        criador.Start();
        religador.Start();
        varredor.Start();
        Thread.Sleep(1500);
        Volatile.Write(ref parar, true);
        criador.Join();
        religador.Join();
        varredor.Join();

        Assert.Null(erro);
        Assert.True(registro.Created > SenderRegistry.MaxSenders, "o teste precisa ter criado e expirado emissores");
        Assert.True(avisos > 0, "o teste precisa ter ligado e desligado alguma chave");
        Assert.Equal(registro.Entries.Any(e => e.Microphone.Enabled), registro.AnyMicrophoneEnabled);
        var atuais = registro.Entries.Select(e => e.Microphone).ToHashSet();
        Assert.All(rotasVistas.Where(r => !atuais.Contains(r)), r => Assert.False(r.Enabled)); // entrada removida nunca fica ligada
    }
}
