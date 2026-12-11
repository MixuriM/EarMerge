using System.Net;
using EarMerge.Core;

namespace EarMerge.Tests;

// Ordem e marcação da lista de IPs do PC (Etapa 6, parte 2a, D9). Dados fixos: a leitura das interfaces do Windows fica fora do Core.
public class LocalAddressesTests
{
    private static LocalInterface Placa(string nome, bool gateway, params string[] ips) =>
        new(nome, true, gateway, ips.Select(IPAddress.Parse).ToList());

    [Fact]
    public void Interface_com_rota_padrao_vem_primeiro_e_o_primeiro_endereco_dela_e_o_provavel()
    {
        var lista = LocalAddresses.Order([
            Placa("VirtualBox", false, "192.168.56.1"),
            Placa("Wi-Fi", true, "192.168.0.10", "192.168.0.11"),
            Placa("Ethernet", false, "10.0.0.5"),
        ]);

        Assert.Equal(["192.168.0.10", "192.168.0.11", "192.168.56.1", "10.0.0.5"], lista.Select(e => e.Address));
        Assert.Equal([true, false, false, false], lista.Select(e => e.IsLikely));
        Assert.Equal("Wi-Fi", lista[0].InterfaceName);
    }

    [Fact]
    public void Com_duas_rotas_padrao_so_a_primeira_e_marcada()
    {
        var lista = LocalAddresses.Order([
            Placa("Wi-Fi", true, "192.168.0.10"),
            Placa("Ethernet", true, "192.168.0.20"),
        ]);

        Assert.Equal([true, false], lista.Select(e => e.IsLikely));
        Assert.Equal(["192.168.0.10", "192.168.0.20"], lista.Select(e => e.Address));
    }

    [Fact]
    public void Sem_rota_padrao_ninguem_e_marcado_e_a_ordem_de_entrada_vale()
    {
        var lista = LocalAddresses.Order([Placa("A", false, "10.0.0.1"), Placa("B", false, "10.0.1.1")]);

        Assert.Equal(["10.0.0.1", "10.0.1.1"], lista.Select(e => e.Address));
        Assert.All(lista, e => Assert.False(e.IsLikely));
    }

    [Fact]
    public void Loopback_link_local_e_zero_ficam_de_fora()
    {
        var lista = LocalAddresses.Order([Placa("X", true, "127.0.0.1", "169.254.10.20", "0.0.0.0", "192.168.0.7")]);

        Assert.Equal(["192.168.0.7"], lista.Select(e => e.Address));
    }

    [Fact]
    public void So_IPv4_e_so_interface_ativa()
    {
        var lista = LocalAddresses.Order([
            new LocalInterface("Desligada", false, true, [IPAddress.Parse("192.168.9.9")]),
            Placa("IPv6", true, "fe80::1", "2001:db8::1", "192.168.0.7"),
        ]);

        Assert.Equal(["192.168.0.7"], lista.Select(e => e.Address));
    }

    [Fact]
    public void Endereco_repetido_aparece_uma_vez()
    {
        var lista = LocalAddresses.Order([Placa("A", true, "10.0.0.1"), Placa("B", false, "10.0.0.1")]);

        Assert.Single(lista);
    }

    [Fact]
    public void Sem_interface_a_lista_e_vazia() => Assert.Empty(LocalAddresses.Order([]));

    [Fact]
    public void Rota_padrao_sem_endereco_valido_nao_marca_ninguem()
    {
        var lista = LocalAddresses.Order([Placa("Wi-Fi", true, "169.254.1.1"), Placa("Ethernet", false, "10.0.0.5")]);

        Assert.Equal(["10.0.0.5"], lista.Select(e => e.Address));
        Assert.False(lista[0].IsLikely);
    }
}
