using System.Net;
using EarMerge.App.Services;
using EarMerge.Core;

namespace EarMerge.Tests;

// Lista de IPs atualizada pela mudança de rede (Etapa 6, parte 2a, D9, item 6.7). Leitura e aviso do Windows falsos.
public class LocalAddressProviderTests
{
    private static LocalInterface Wifi(string ip) => new("Wi-Fi", true, true, [IPAddress.Parse(ip)]);

    private sealed class Rede
    {
        public IReadOnlyList<LocalInterface> Atual { get; set; } = [];
        public Action? Aviso { get; private set; }
        public bool Desligado { get; private set; }
        public Func<Action, IDisposable> Assinar => aviso =>
        {
            Aviso = aviso;
            return new Desligar(() => Desligado = true);
        };

        private sealed class Desligar(Action acao) : IDisposable
        {
            public void Dispose() => acao();
        }
    }

    [Fact]
    public void Le_na_criacao_e_ordena_pela_funcao_do_Core()
    {
        var rede = new Rede { Atual = [Wifi("192.168.0.10")] };

        using var provedor = new LocalAddressProvider(() => rede.Atual, rede.Assinar);

        Assert.Equal("192.168.0.10", provedor.Addresses.Single().Address);
        Assert.True(provedor.Addresses[0].IsLikely);
    }

    [Fact]
    public void Mudanca_de_rede_atualiza_e_avisa_uma_vez()
    {
        var rede = new Rede { Atual = [Wifi("192.168.0.10")] };
        using var provedor = new LocalAddressProvider(() => rede.Atual, rede.Assinar);
        var avisos = 0;
        provedor.Changed += () => avisos++;

        rede.Atual = [Wifi("10.0.0.7")];
        rede.Aviso!();

        Assert.Equal("10.0.0.7", provedor.Addresses.Single().Address);
        Assert.Equal(1, avisos);
    }

    [Fact]
    public void Aviso_sem_mudanca_real_nao_avisa()
    {
        var rede = new Rede { Atual = [Wifi("192.168.0.10")] };
        using var provedor = new LocalAddressProvider(() => rede.Atual, rede.Assinar);
        var avisos = 0;
        provedor.Changed += () => avisos++;

        rede.Aviso!();
        rede.Aviso!();

        Assert.Equal(0, avisos);
    }

    [Fact]
    public void Falha_de_leitura_mantem_a_lista_anterior()
    {
        var rede = new Rede { Atual = [Wifi("192.168.0.10")] };
        var falha = false;
        using var provedor = new LocalAddressProvider(() => falha ? throw new InvalidOperationException() : rede.Atual, rede.Assinar);

        falha = true;
        rede.Aviso!();

        Assert.Equal("192.168.0.10", provedor.Addresses.Single().Address);
    }

    [Fact]
    public void Dispose_desliga_o_aviso_do_Windows()
    {
        var rede = new Rede();
        var provedor = new LocalAddressProvider(() => rede.Atual, rede.Assinar);

        provedor.Dispose();

        Assert.True(rede.Desligado);
    }

    [Fact]
    public void Leitura_real_das_interfaces_nao_lanca_e_so_devolve_IPv4_utilizavel()
    {
        var lista = LocalAddresses.Order(LocalAddressProvider.ReadSystemInterfaces());

        Assert.All(lista, e => Assert.True(IPAddress.TryParse(e.Address, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork));
    }
}
