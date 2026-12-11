using System.Net;
using System.Net.Sockets;

namespace EarMerge.Core;

/// <summary>Uma interface de rede do PC, como o app a leu do Windows. <paramref name="HasDefaultGateway"/>: tem rota padrão (gateway IPv4).</summary>
public sealed record LocalInterface(string Name, bool IsUp, bool HasDefaultGateway, IReadOnlyList<IPAddress> Addresses);

/// <summary>Um endereço IPv4 do PC para o usuário digitar no emissor. <paramref name="IsLikely"/>: o mais provável de ser o certo.</summary>
public sealed record LocalAddress(string Address, string InterfaceName, bool IsLikely);

/// <summary>
/// Lista de IPs do PC (Etapa 6, parte 2a, D9). Função pura: só IPv4 (o protocolo é só IPv4), de interface ativa, sem loopback, sem link-local (169.254.0.0/16)
/// e sem 0.0.0.0. Os endereços da interface com rota padrão vêm primeiro e o primeiro deles é o provável; com mais de uma rota padrão só a primeira da entrada
/// conta (o Windows escolhe pela métrica, que esta função não vê). Depois vêm as outras interfaces na ordem da entrada. A escolha da ordem é do projeto, sem fonte.
/// </summary>
public static class LocalAddresses
{
    public static IReadOnlyList<LocalAddress> Order(IEnumerable<LocalInterface> interfaces)
    {
        var usable = new List<(LocalInterface Interface, List<IPAddress> Addresses)>();
        foreach (var item in interfaces)
        {
            if (!item.IsUp) continue;
            var addresses = item.Addresses.Where(IsUsable).ToList();
            if (addresses.Count > 0) usable.Add((item, addresses));
        }

        var first = usable.FindIndex(u => u.Interface.HasDefaultGateway);
        var ordered = first < 0 ? usable : [usable[first], .. usable.Where((_, i) => i != first)];

        var result = new List<LocalAddress>();
        var seen = new HashSet<string>();
        foreach (var (item, addresses) in ordered)
        {
            foreach (var address in addresses)
            {
                var text = address.ToString();
                if (!seen.Add(text)) continue;
                result.Add(new LocalAddress(text, item.Name, IsLikely: first >= 0 && result.Count == 0));
            }
        }

        return result;
    }

    private static bool IsUsable(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any)) return false;
        var bytes = address.GetAddressBytes();
        return !(bytes[0] == 169 && bytes[1] == 254);
    }
}
