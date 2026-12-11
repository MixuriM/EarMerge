using System.Net;
using EarMerge.Core;
using EarMerge.Network;

namespace EarMerge.Tests;

// Nome do emissor ponta a ponta em 127.0.0.1, sem áudio, porta escolhida pelo sistema (Etapa 6, parte 2a, D7).
public class SenderNameNetworkTests
{
    private sealed class Receptor : IDisposable
    {
        public readonly ControlEchoResponder Responsavel = new();
        public readonly SenderRegistry Registro = new();
        public readonly UdpAudioReceiver Receiver;

        public Receptor()
        {
            Receiver = new UdpAudioReceiver(0, Responsavel.Respond);
            Receiver.PacketReceived += (SenderKey chave, in PacketHeader cabecalho, ReadOnlySpan<byte> payload, long instante) =>
                Registro.Push(chave, cabecalho, payload, instante);
            Receiver.Start();
        }

        public void Dispose() => Receiver.Dispose();
    }

    private static void Esperar(Func<bool> condicao) =>
        Assert.True(SpinWait.SpinUntil(condicao, TimeSpan.FromSeconds(5)), "tempo esgotado esperando o nome em 127.0.0.1");

    [Fact]
    public void Emissor_com_nome_aparece_com_o_nome_no_receptor_e_o_receptor_nao_responde_ao_nome()
    {
        using var receptor = new Receptor();
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.Receiver.LocalPort);
        using var pinger = new ControlPinger(emissor, new RttTracker(System.Diagnostics.Stopwatch.Frequency), intervalMs: 50, name: "NOTEBOOK-TESTE", nameIntervalMs: 50);

        pinger.Start();

        Esperar(() => receptor.Registro.Entries.Length == 1 && receptor.Registro.Entries[0].Control.Name == "NOTEBOOK-TESTE");
        var status = receptor.Registro.GetSnapshots(System.Diagnostics.Stopwatch.GetTimestamp(), 0).Single();
        Assert.Equal("NOTEBOOK-TESTE", status.Name);
        Assert.Equal(emissor.LocalPort, status.Key.Port);
        Assert.Equal(0, pinger.InvalidEchoes); // só ecos de ping voltam: o nome não gera resposta
        Assert.Equal(0, receptor.Responsavel.Invalid);
        Assert.Equal(0, receptor.Registro.ControlInvalid);
        Assert.Equal(1, receptor.Registro.NameUpdates);
    }

    [Fact]
    public void Nome_no_limite_de_32_bytes_chega_inteiro_e_nao_derruba_o_emissor()
    {
        var nome = new string('é', 16); // 32 bytes em UTF-8, o maior nome aceito
        using var receptor = new Receptor();
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.Receiver.LocalPort);
        using var pinger = new ControlPinger(emissor, new RttTracker(System.Diagnostics.Stopwatch.Frequency), intervalMs: 50, name: nome, nameIntervalMs: 50);

        pinger.Start();

        Esperar(() => receptor.Registro.Entries.Length == 1 && receptor.Registro.Entries[0].Control.Name == nome);
        Thread.Sleep(200); // o pinger segue vivo e os pings seguintes continuam chegando
        Assert.Equal(0, receptor.Registro.NameRejected);
    }

    [Fact]
    public void Emissor_antigo_sem_nome_fica_com_nome_nulo_e_o_resto_funciona()
    {
        using var receptor = new Receptor();
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.Receiver.LocalPort);
        var rastreador = new RttTracker(System.Diagnostics.Stopwatch.Frequency);
        using var pinger = new ControlPinger(emissor, rastreador, intervalMs: 50);

        pinger.Start();

        Esperar(() => rastreador.EchoesReceived >= 2);
        var status = receptor.Registro.GetSnapshots(System.Diagnostics.Stopwatch.GetTimestamp(), 0).Single();
        Assert.Null(status.Name);
        Assert.Equal(0, receptor.Registro.NameUpdates);
        Assert.Equal(0, receptor.Registro.NameRejected);
    }

    [Fact]
    public void Nome_com_texto_perigoso_chega_limpo_ao_registro()
    {
        using var receptor = new Receptor();
        using var emissor = new UdpAudioSender(IPAddress.Loopback, receptor.Receiver.LocalPort);
        using var pinger = new ControlPinger(emissor, new RttTracker(System.Diagnostics.Stopwatch.Frequency), intervalMs: 50, name: "\u202Eevil\u0007 PC", nameIntervalMs: 50);

        pinger.Start();

        Esperar(() => receptor.Registro.Entries.Length == 1 && receptor.Registro.Entries[0].Control.Name is not null);
        Assert.Equal("evil PC", receptor.Registro.Entries[0].Control.Name);
    }
}
