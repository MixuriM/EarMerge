using EarMerge.Core;

namespace EarMerge.Tests;

// Etapa 4, parte 1: pipeline do microfone no Core (D3, D5, D6). Sem dispositivo de áudio: o "microfone" são floats gerados no teste e o envio é um registrador.
public class MicrophoneReturnTests
{
    private const long Tps = 1000;
    private const int Block = PcmBlockFragmenter.FramesPerBlock;
    private const int FloatsPerBlock = PcmBlockFragmenter.SamplesPerBlock;

    private sealed class Registrador
    {
        public readonly List<(SenderKey Para, PacketHeader Cabecalho, byte[] Pacote)> Pacotes = [];
        public bool Falhar;

        public bool Enviar(SenderKey para, ReadOnlySpan<byte> pacote)
        {
            if (Falhar) return false;
            Assert.True(PacketHeader.TryParse(pacote, out var cabecalho));
            Pacotes.Add((para, cabecalho, pacote.ToArray()));
            return true;
        }

        public PacketHeader[] De(SenderKey chave) => Pacotes.Where(p => p.Para == chave).Select(p => p.Cabecalho).ToArray();
    }

    private static SenderKey Chave(ushort porta) => new(1, porta);

    private static SenderRegistry RegistroCom(params SenderKey[] chaves)
    {
        var registro = new SenderRegistry(30, Tps);
        var payload = JitterTestSupport.Constant(1000);
        foreach (var chave in chaves) registro.Push(chave, JitterTestSupport.Header(0, 0, payload.Length), payload, 0);
        return registro;
    }

    private static float[] Blocos(int quantidade, float valor) => Enumerable.Repeat(valor, quantidade * FloatsPerBlock).ToArray();

    [Fact]
    public void Sem_nenhuma_chave_ligada_nao_sai_nenhum_pacote()
    {
        var (a, b, c) = (Chave(1), Chave(2), Chave(3));
        var registro = RegistroCom(a, b, c);
        var registrador = new Registrador();
        var retorno = new MicrophoneReturn(registro, registrador.Enviar);

        retorno.Write(Blocos(500, 0.25f));

        Assert.Empty(registrador.Pacotes);
        Assert.All(registro.Entries, e => Assert.Equal(0, e.Microphone.Sent));
        Assert.False(retorno.IsSending);
    }

    [Fact]
    public void So_os_emissores_com_a_chave_ligada_recebem_cada_um_com_o_endereco_certo()
    {
        var (a, b, c) = (Chave(1), Chave(2), Chave(3));
        var registro = RegistroCom(a, b, c);
        registro.SetMicrophone(a, true);
        registro.SetMicrophone(c, true);
        var registrador = new Registrador();
        var retorno = new MicrophoneReturn(registro, registrador.Enviar);

        retorno.Write(Blocos(20, 0.25f));

        Assert.Equal(20, registrador.De(a).Length);
        Assert.Empty(registrador.De(b));
        Assert.Equal(20, registrador.De(c).Length);
        Assert.Equal(40, registrador.Pacotes.Count);
        Assert.True(retorno.IsSending);
    }

    [Fact]
    public void Cada_pacote_e_de_canal_2_com_960_bytes_de_PCM16_de_240_quadros()
    {
        var a = Chave(1);
        var registro = RegistroCom(a);
        registro.SetMicrophone(a, true);
        var registrador = new Registrador();
        var retorno = new MicrophoneReturn(registro, registrador.Enviar);

        retorno.Write(Blocos(3, 0.5f));

        Assert.Equal(3, registrador.Pacotes.Count);
        foreach (var (_, cabecalho, pacote) in registrador.Pacotes)
        {
            Assert.Equal(PacketChannel.Microphone, cabecalho.Channel);
            Assert.Equal(960, cabecalho.PayloadSize);
            Assert.Equal(PacketHeader.Size + 960, pacote.Length);
            Assert.Equal(16384, System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(pacote.AsSpan(PacketHeader.Size))); // 0,5 em PCM 16 bits
        }
    }

    [Fact]
    public void Sequencia_e_timestamp_sao_por_emissor_e_ligar_ou_desligar_um_nao_abre_buraco_na_sequencia_do_outro()
    {
        var (a, b) = (Chave(1), Chave(2));
        var registro = RegistroCom(a, b);
        registro.SetMicrophone(a, true);
        registro.SetMicrophone(b, true);
        var registrador = new Registrador();
        var retorno = new MicrophoneReturn(registro, registrador.Enviar);

        retorno.Write(Blocos(10, 0.1f));
        registro.SetMicrophone(b, false);
        retorno.Write(Blocos(10, 0.1f));
        registro.SetMicrophone(b, true);
        retorno.Write(Blocos(10, 0.1f));

        var deA = registrador.De(a);
        Assert.Equal(Enumerable.Range(0, 30).Select(i => (uint)i), deA.Select(h => h.Sequence));
        Assert.Equal(Enumerable.Range(0, 30).Select(i => (uint)(i * Block)), deA.Select(h => h.Timestamp));

        var deB = registrador.De(b);
        Assert.Equal(20, deB.Length);
        Assert.Equal(Enumerable.Range(0, 20).Select(i => (uint)i), deB.Select(h => h.Sequence)); // sem salto: a sequência avança só em pacote enviado
        Assert.Equal(Enumerable.Range(0, 10).Select(i => (uint)(i * Block)), deB.Take(10).Select(h => h.Timestamp));
        Assert.Equal(Enumerable.Range(20, 10).Select(i => (uint)(i * Block)), deB.Skip(10).Select(h => h.Timestamp)); // o tempo passou: o buraco é só de timestamp, que é silêncio
    }

    [Fact]
    public void Mudo_nao_envia_nada_e_avanca_so_o_timestamp()
    {
        var a = Chave(1);
        var registro = RegistroCom(a);
        registro.SetMicrophone(a, true);
        var registrador = new Registrador();
        var retorno = new MicrophoneReturn(registro, registrador.Enviar);

        retorno.Write(Blocos(2, 0.2f));
        retorno.Muted = true;
        Assert.False(retorno.IsSending);
        retorno.Write(Blocos(3, 0.2f));
        Assert.Equal(2, registrador.Pacotes.Count);
        retorno.Muted = false;
        retorno.Write(Blocos(1, 0.2f));

        var cabecalhos = registrador.De(a);
        Assert.Equal(3, cabecalhos.Length);
        Assert.Equal(2u, cabecalhos[2].Sequence); // sem buraco na sequência
        Assert.Equal((uint)(5 * Block), cabecalhos[2].Timestamp); // 2 enviados + 3 mudos
        Assert.True(retorno.IsSending);
    }

    [Fact]
    public void Erro_de_envio_nao_lanca_e_a_sequencia_nao_avanca()
    {
        var a = Chave(1);
        var registro = RegistroCom(a);
        registro.SetMicrophone(a, true);
        var registrador = new Registrador();
        var retorno = new MicrophoneReturn(registro, registrador.Enviar);

        retorno.Write(Blocos(2, 0.2f));
        registrador.Falhar = true;
        retorno.Write(Blocos(1, 0.2f));
        registrador.Falhar = false;
        retorno.Write(Blocos(1, 0.2f));

        var cabecalhos = registrador.De(a);
        Assert.Equal([0u, 1u, 2u], cabecalhos.Select(h => h.Sequence));
        Assert.Equal((uint)(3 * Block), cabecalhos[2].Timestamp);
        Assert.Equal(1, registro.Entries.Single().Microphone.Errors);
        Assert.Equal(3, registro.Entries.Single().Microphone.Sent);
    }

    [Fact]
    public void Medidor_de_nivel_mede_cada_bloco_inclusive_com_o_mudo_ligado_e_com_nenhuma_chave()
    {
        var registro = RegistroCom(Chave(1));
        var retorno = new MicrophoneReturn(registro, new Registrador().Enviar);
        Assert.Equal(default, retorno.Level);

        retorno.Write(Blocos(1, 0.5f));
        Assert.Equal(0.5f, retorno.Level.Peak, 3);
        Assert.Equal(0.5f, retorno.Level.Rms, 3);

        retorno.Muted = true; // LevelMeter.Measure é puro: com o mudo ligado o medidor segue mostrando o microfone, e a interface decide como indicar
        retorno.Write(Blocos(1, 0.25f));
        Assert.Equal(0.25f, retorno.Level.Peak, 3);

        retorno.Write(Blocos(1, 0f));
        Assert.Equal(0f, retorno.Level.Peak);
    }

    [Fact]
    public void Blocos_entram_em_pedacos_de_qualquer_tamanho_e_so_saem_inteiros()
    {
        var a = Chave(1);
        var registro = RegistroCom(a);
        registro.SetMicrophone(a, true);
        var registrador = new Registrador();
        var retorno = new MicrophoneReturn(registro, registrador.Enviar);
        var amostras = Blocos(4, 0.3f);

        for (var i = 0; i < amostras.Length; i += 100) retorno.Write(amostras.AsSpan(i, Math.Min(100, amostras.Length - i)));

        Assert.Equal(4, registrador.Pacotes.Count);
    }

    private static long _contadorEstatico;

    private static bool Conta(SenderKey para, ReadOnlySpan<byte> pacote)
    {
        Interlocked.Increment(ref _contadorEstatico);
        return true;
    }

    [Fact]
    public void Zero_alocacao_por_bloco_em_regime_com_oito_emissores_ligados()
    {
        var chaves = Enumerable.Range(1, SenderRegistry.MaxSenders).Select(p => Chave((ushort)p)).ToArray();
        var registro = RegistroCom(chaves);
        foreach (var chave in chaves) registro.SetMicrophone(chave, true);
        var retorno = new MicrophoneReturn(registro, Conta);
        var bloco = Blocos(1, 0.3f);
        for (var i = 0; i < 200; i++) retorno.Write(bloco);
        var antes = Interlocked.Read(ref _contadorEstatico);

        var alocado = AllocationProbe.Measure(() =>
        {
            for (var i = 0; i < 10_000; i++) retorno.Write(bloco);
        });

        Assert.Equal(0, alocado);
        Assert.Equal(10_000L * chaves.Length, Interlocked.Read(ref _contadorEstatico) - antes);
    }

    [Fact]
    public void Zero_alocacao_com_o_mudo_ligado()
    {
        var a = Chave(1);
        var registro = RegistroCom(a);
        registro.SetMicrophone(a, true);
        var retorno = new MicrophoneReturn(registro, Conta) { Muted = true };
        var bloco = Blocos(1, 0.3f);
        for (var i = 0; i < 200; i++) retorno.Write(bloco);

        var alocado = AllocationProbe.Measure(() =>
        {
            for (var i = 0; i < 10_000; i++) retorno.Write(bloco);
        });

        Assert.Equal(0, alocado);
    }

    [Fact]
    public void Depois_de_desligar_a_chave_nenhum_bloco_novo_sai_mesmo_com_a_captura_rodando_em_outra_thread()
    {
        var a = Chave(1);
        var registro = RegistroCom(a);
        var rota = registro.Entries.Single().Microphone;
        var retorno = new MicrophoneReturn(registro, (SenderKey _, ReadOnlySpan<byte> _) => true);
        var bloco = Blocos(1, 0.3f);
        var parar = false;
        Exception? erro = null;
        var captura = new Thread(() =>
        {
            try
            {
                while (!Volatile.Read(ref parar)) retorno.Write(bloco);
            }
            catch (Exception e)
            {
                erro = e;
            }
        });
        captura.Start();

        for (var i = 0; i < 300; i++)
        {
            registro.SetMicrophone(a, true);
            Thread.Sleep(1);
            registro.SetMicrophone(a, false);
            var depois = rota.Sent;
            Thread.Sleep(1); // a captura segue chamando Write sem parar: qualquer bloco que escapasse apareceria aqui
            Assert.Equal(depois, rota.Sent);
        }

        Volatile.Write(ref parar, true);
        captura.Join();
        Assert.Null(erro);
        Assert.True(rota.Sent > 0, "o teste precisa ter enviado blocos enquanto a chave estava ligada");
    }

    [Fact]
    public void Depois_que_a_entrada_expira_nenhum_bloco_novo_sai_para_ela()
    {
        var a = Chave(1);
        var registro = RegistroCom(a);
        registro.SetMicrophone(a, true);
        var rota = registro.Entries.Single().Microphone;
        var retorno = new MicrophoneReturn(registro, (SenderKey _, ReadOnlySpan<byte> _) => true);
        var bloco = Blocos(1, 0.3f);
        var parar = false;
        var captura = new Thread(() =>
        {
            while (!Volatile.Read(ref parar)) retorno.Write(bloco);
        });
        captura.Start();
        Assert.True(SpinWait.SpinUntil(() => rota.Sent > 0, TimeSpan.FromSeconds(5)));

        registro.Sweep(10 * Tps);
        var depois = rota.Sent;
        Thread.Sleep(20);

        Volatile.Write(ref parar, true);
        captura.Join();
        Assert.Equal(0, registro.Count);
        Assert.Equal(depois, rota.Sent);
    }
}
