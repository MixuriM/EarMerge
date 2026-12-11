using System.Net.NetworkInformation;
using EarMerge.Core;

namespace EarMerge.App.Services;

/// <summary>
/// Lista de IPs do PC para a tela Receber (Etapa 6, parte 2a, D9). Lê as interfaces por um delegate (o do app é <see cref="ReadSystemInterfaces"/>), ordena e marca pela função
/// pura do Core (<see cref="LocalAddresses.Order"/>) e avisa quando a lista muda. <paramref name="subscribe"/> liga o aviso de mudança de rede (no app, <c>NetworkChange</c>);
/// os testes passam um falso. <see cref="Changed"/> roda na thread do aviso: quem escuta só sinaliza e relê <see cref="Addresses"/>.
/// </summary>
public sealed class LocalAddressProvider : IDisposable
{
    private readonly Func<IReadOnlyList<LocalInterface>> _read;
    private readonly IDisposable? _subscription;
    private volatile IReadOnlyList<LocalAddress> _addresses = [];

    public LocalAddressProvider(Func<IReadOnlyList<LocalInterface>> read, Func<Action, IDisposable>? subscribe = null)
    {
        _read = read;
        Refresh();
        _subscription = subscribe?.Invoke(Refresh);
    }

    public IReadOnlyList<LocalAddress> Addresses => _addresses;

    public event Action? Changed;

    /// <summary>Relê as interfaces. Falha de leitura mantém a lista anterior. Só avisa se a lista mudou.</summary>
    public void Refresh()
    {
        IReadOnlyList<LocalAddress> next;
        try
        {
            next = LocalAddresses.Order(_read());
        }
        catch (Exception e) when (e is not OutOfMemoryException) // roda na thread do pool: exceção solta derrubaria o app
        {
            return;
        }

        if (_addresses.SequenceEqual(next)) return;
        _addresses = next;
        Changed?.Invoke();
    }

    public void Dispose() => _subscription?.Dispose();

    /// <summary>
    /// Interfaces ativas do Windows, menos loopback e túnel. "Rota padrão" é aproximada pelo gateway IPv4 da interface (<c>GatewayAddresses</c>), não pela tabela de rotas:
    /// com duas interfaces com gateway, a ordem é a do Windows. Não verificado em máquina com VPN ou várias placas.
    /// </summary>
    public static IReadOnlyList<LocalInterface> ReadSystemInterfaces()
    {
        var result = new List<LocalInterface>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            var properties = nic.GetIPProperties();
            var gateway = properties.GatewayAddresses.Any(g => g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !g.Address.Equals(System.Net.IPAddress.Any));
            result.Add(new LocalInterface(nic.Name, IsUp: true, gateway, properties.UnicastAddresses.Select(u => u.Address).ToList()));
        }

        return result;
    }

    /// <summary>Liga o aviso de mudança de endereço do Windows (<c>NetworkChange.NetworkAddressChanged</c>, confirmado na documentação do .NET).</summary>
    public static IDisposable SubscribeToSystem(Action onChange)
    {
        var handler = new NetworkAddressChangedEventHandler((_, _) => onChange());
        NetworkChange.NetworkAddressChanged += handler;
        return new Unsubscriber(() => NetworkChange.NetworkAddressChanged -= handler);
    }

    private sealed class Unsubscriber(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
