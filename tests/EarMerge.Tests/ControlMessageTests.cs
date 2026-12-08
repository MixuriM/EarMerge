using EarMerge.Core;

namespace EarMerge.Tests;

public class ControlMessageTests
{
    private static byte[] Bytes(ControlMessage mensagem)
    {
        var bytes = new byte[ControlMessage.PayloadSize];
        mensagem.Write(bytes);
        return bytes;
    }

    [Theory]
    [InlineData(ControlType.Ping, 0u, 0L, 0u)]
    [InlineData(ControlType.Ping, uint.MaxValue, long.MaxValue, 1234u)]
    [InlineData(ControlType.Echo, uint.MaxValue, long.MaxValue, ControlMessage.RttNotMeasured)]
    [InlineData(ControlType.Echo, 7u, 123456789012345L, 0u)]
    public void Mensagem_montada_e_lida_de_volta_com_todos_os_campos(ControlType tipo, uint id, long instante, uint rtt)
    {
        var original = new ControlMessage(tipo, id, instante, rtt);

        Assert.True(ControlMessage.TryParse(Bytes(original), out var lida));

        Assert.Equal(original, lida);
    }

    [Fact]
    public void Layout_e_little_endian_e_tem_tamanho_fixo_de_17_bytes()
    {
        var bytes = Bytes(new ControlMessage(ControlType.Ping, 0x04030201, 0x0C0B0A0908070605, 0x100F0E0D));

        Assert.Equal(17, ControlMessage.PayloadSize);
        Assert.Equal(new byte[] { 1, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 }, bytes);
    }

    [Fact]
    public void Eco_a_partir_do_ping_tem_o_mesmo_tamanho_o_tipo_trocado_e_os_campos_preservados()
    {
        var ping = new ControlMessage(ControlType.Ping, 99, 5_000_000_000L, 4321);

        var eco = ping.ToEcho();

        Assert.Equal(ControlType.Echo, eco.Type);
        Assert.Equal((ping.Id, ping.SentTicks, ping.RttMicros), (eco.Id, eco.SentTicks, eco.RttMicros));
        Assert.Equal(Bytes(ping).Length, Bytes(eco).Length);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(ControlMessage.PayloadSize - 1)]
    [InlineData(ControlMessage.PayloadSize + 1)]
    [InlineData(32)]
    [InlineData(1400)]
    public void Tamanho_diferente_do_fixo_e_invalido_sem_excecao(int tamanho)
    {
        var payload = new byte[tamanho];
        if (tamanho > 0) payload[0] = (byte)ControlType.Ping;

        Assert.False(ControlMessage.TryParse(payload, out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(255)]
    public void Tipo_desconhecido_e_invalido(byte tipo)
    {
        var bytes = Bytes(new ControlMessage(ControlType.Ping, 1, 1, 1));
        bytes[0] = tipo;

        Assert.False(ControlMessage.TryParse(bytes, out _));
    }

    [Fact]
    public void Bytes_aleatorios_nunca_lancam()
    {
        var aleatorio = new Random(12345);
        var bytes = new byte[ControlMessage.PayloadSize];
        var validos = 0;
        for (var i = 0; i < 20_000; i++)
        {
            aleatorio.NextBytes(bytes);
            if (ControlMessage.TryParse(bytes, out var m)) validos++; // só tipo 1 ou 2 no primeiro byte passa
            else Assert.Equal(default, m);
        }

        Assert.InRange(validos, 1, 20_000 / 20); // cerca de 2 em 256: existe e é raro
    }

    [Fact]
    public void Montar_e_ler_nao_aloca()
    {
        var bytes = new byte[ControlMessage.PayloadSize];
        var soma = 0L;
        for (var i = 0; i < 100; i++) // aquece o JIT
        {
            new ControlMessage(ControlType.Ping, (uint)i, i, 1).Write(bytes);
            ControlMessage.TryParse(bytes, out var aquecimento);
            soma += aquecimento.Id;
        }

        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10_000; i++)
        {
            new ControlMessage(ControlType.Ping, (uint)i, i, (uint)i).Write(bytes);
            if (ControlMessage.TryParse(bytes, out var m)) soma += m.ToEcho().Id;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - antes);
        Assert.True(soma > 0);
    }
}
