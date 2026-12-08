using EarMerge.Core;

namespace EarMerge.Tests;

public class PacketHeaderTests
{
    private static readonly PacketHeader Conhecido = new(PacketChannel.System, 0x01020304, 0x0A0B0C0D, 48000, 2, 1, 960);

    // Cabeçalho conhecido do protocolo (D1), campos de mais de um byte em little-endian.
    private static readonly byte[] BytesConhecidos =
    [
        0x45, 0x4D, 0x01, 0x01,
        0x04, 0x03, 0x02, 0x01,
        0x0D, 0x0C, 0x0B, 0x0A,
        0x80, 0xBB, 0x00, 0x00,
        0x02, 0x01,
        0xC0, 0x03,
    ];

    private static byte[] PacoteValido(int payload = 960)
    {
        var bytes = new byte[PacketHeader.Size + payload];
        new PacketHeader(PacketChannel.System, 7, 1200, 48000, 2, 1, (ushort)payload).Write(bytes);
        return bytes;
    }

    [Fact]
    public void Constantes_do_protocolo()
    {
        Assert.Equal(20, PacketHeader.Size);
        Assert.Equal(1400, PacketHeader.MaxPayload);
        Assert.Equal(45555, PacketHeader.DefaultPort);
    }

    [Fact]
    public void Write_produz_os_bytes_exatos_do_cabecalho_conhecido()
    {
        var destino = new byte[PacketHeader.Size];

        Conhecido.Write(destino);

        Assert.Equal(BytesConhecidos, destino);
    }

    [Fact]
    public void Write_nao_mexe_alem_dos_20_bytes()
    {
        var destino = new byte[PacketHeader.Size + 3];
        destino.AsSpan(PacketHeader.Size).Fill(0xAA);

        Conhecido.Write(destino);

        Assert.Equal(new byte[] { 0xAA, 0xAA, 0xAA }, destino[PacketHeader.Size..]);
    }

    [Fact]
    public void Write_em_destino_pequeno_lanca_ArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Conhecido.Write(new byte[PacketHeader.Size - 1]));
    }

    [Fact]
    public void TryParse_le_os_bytes_exatos_do_cabecalho_conhecido()
    {
        var pacote = new byte[PacketHeader.Size + 960];
        BytesConhecidos.CopyTo(pacote, 0);

        Assert.True(PacketHeader.TryParse(pacote, out var lido));
        Assert.Equal(Conhecido, lido);
    }

    [Theory]
    [InlineData(PacketChannel.System, 0u, 0u)]
    [InlineData(PacketChannel.Microphone, 1u, 240u)]
    [InlineData(PacketChannel.Control, uint.MaxValue, uint.MaxValue)]
    [InlineData(PacketChannel.System, 0x80000000u, 0x7FFFFFFFu)]
    public void Ida_e_volta_de_todos_os_campos(PacketChannel canal, uint sequencia, uint timestamp)
    {
        var original = new PacketHeader(canal, sequencia, timestamp, 48000, 2, 1, 960);
        var pacote = new byte[PacketHeader.Size + 960];
        original.Write(pacote);

        Assert.True(PacketHeader.TryParse(pacote, out var lido));
        Assert.Equal(original, lido);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(19)]
    public void Truncado_e_invalido(int tamanho)
    {
        Assert.False(PacketHeader.TryParse(PacoteValido().AsSpan(0, tamanho), out _));
    }

    [Fact]
    public void Pacote_vazio_e_invalido()
    {
        Assert.False(PacketHeader.TryParse([], out _));
    }

    [Theory]
    [InlineData(0, 0x00)] // marcador, 1o byte
    [InlineData(0, 0x4D)]
    [InlineData(1, 0x58)] // marcador, 2o byte
    [InlineData(2, 0)] // versão
    [InlineData(2, 2)] // versão futura
    [InlineData(2, 255)]
    [InlineData(3, 0)] // canal desconhecido
    [InlineData(3, 4)]
    [InlineData(3, 255)]
    [InlineData(12, 0x81)] // sample rate diferente de 48000
    [InlineData(13, 0x00)]
    [InlineData(14, 0x01)]
    [InlineData(15, 0x01)]
    [InlineData(16, 1)] // canais diferente de 2
    [InlineData(16, 3)]
    [InlineData(17, 0)] // formato diferente de 1
    [InlineData(17, 2)]
    public void Campo_fora_do_aceito_e_invalido(int indice, byte valor)
    {
        var pacote = PacoteValido();
        pacote[indice] = valor;

        Assert.False(PacketHeader.TryParse(pacote, out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(960)]
    [InlineData(1400)]
    public void Payload_ate_1400_com_tamanho_coerente_e_valido(int payload)
    {
        Assert.True(PacketHeader.TryParse(PacoteValido(payload), out var lido));
        Assert.Equal(payload, lido.PayloadSize);
    }

    [Fact]
    public void Payload_maior_que_1400_e_invalido_mesmo_coerente()
    {
        Assert.False(PacketHeader.TryParse(PacoteValido(1401), out _));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(-960)]
    [InlineData(1000)]
    public void Tamanho_declarado_diferente_do_que_chegou_e_invalido(int diferenca)
    {
        var declarado = PacoteValido(960);
        var pacote = new byte[declarado.Length + diferenca];
        declarado.AsSpan(0, Math.Min(declarado.Length, pacote.Length)).CopyTo(pacote);

        Assert.False(PacketHeader.TryParse(pacote, out _));
    }

    [Fact]
    public void Tamanho_declarado_ffff_nao_lanca()
    {
        var pacote = PacoteValido();
        pacote[18] = 0xFF;
        pacote[19] = 0xFF;

        Assert.False(PacketHeader.TryParse(pacote, out _));
    }

    [Fact]
    public void Conteudo_aleatorio_nunca_lanca()
    {
        var aleatorio = new Random(12345);
        var buffer = new byte[1500];
        for (var i = 0; i < 20000; i++)
        {
            var tamanho = aleatorio.Next(0, buffer.Length + 1);
            aleatorio.NextBytes(buffer);
            PacketHeader.TryParse(buffer.AsSpan(0, tamanho), out _);
        }
    }

    [Fact]
    public void Write_e_TryParse_nao_alocam()
    {
        var pacote = new byte[PacketHeader.Size + 960];
        Conhecido.Write(pacote);
        PacketHeader.TryParse(pacote, out _); // aquece

        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            Conhecido.Write(pacote);
            PacketHeader.TryParse(pacote, out _);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - antes);
    }
}
