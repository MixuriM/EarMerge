using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

// Diagnóstico descartável da tarefa 0.4 da Etapa 0. Não faz parte do app.
//   NetTest echo <porta>                  escuta UDP e devolve cada pacote ao remetente
//   NetTest ping <ip> <porta> [quantidade] envia pacotes, espera o eco e mede ida e volta

if (args.Length >= 2 && args[0] == "echo" && int.TryParse(args[1], out var echoPort))
{
    return Echo(echoPort);
}

if (args.Length >= 3 && args[0] == "ping" && int.TryParse(args[2], out var pingPort))
{
    var count = args.Length >= 4 && int.TryParse(args[3], out var c) ? c : 20;
    return Ping(args[1], pingPort, count);
}

Console.WriteLine("Uso: NetTest echo <porta> | NetTest ping <ip> <porta> [quantidade]");
return 1;

static int Echo(int port)
{
    using var udp = new UdpClient(port);
    Console.WriteLine($"echo: escutando UDP na porta {port}. Ctrl+C para sair.");
    while (true)
    {
        var remote = new IPEndPoint(IPAddress.Any, 0);
        var data = udp.Receive(ref remote);
        Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} recebido {data.Length} bytes de {remote}");
        udp.Send(data, data.Length, remote);
    }
}

static int Ping(string ip, int port, int count)
{
    using var udp = new UdpClient();
    udp.Client.ReceiveTimeout = 1000;
    udp.Connect(ip, port);

    var rtts = new List<double>();
    var refused = 0;
    for (var seq = 1; seq <= count; seq++)
    {
        var payload = BitConverter.GetBytes(seq);
        var sw = Stopwatch.StartNew();
        udp.Send(payload, payload.Length);
        var remote = new IPEndPoint(IPAddress.Any, 0);
        try
        {
            // Descarta ecos atrasados de pacotes anteriores até achar o desta sequência.
            while (BitConverter.ToInt32(udp.Receive(ref remote)) != seq) { }
            var ms = sw.Elapsed.TotalMilliseconds;
            rtts.Add(ms);
            Console.WriteLine($"seq {seq}: {ms:F2} ms");
        }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.TimedOut)
        {
            Console.WriteLine($"seq {seq}: sem resposta em 1 s (perdido ou bloqueado pelo firewall)");
        }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset)
        {
            refused++;
            Console.WriteLine($"seq {seq}: recusado (a máquina respondeu, mas ninguém escuta na porta {port})");
        }
        Thread.Sleep(100);
    }

    Console.WriteLine($"enviados {count}, recebidos {rtts.Count}, recusados {refused}, perda {100.0 * (count - rtts.Count) / count:F1}%");
    if (rtts.Count > 0)
    {
        Console.WriteLine($"ida e volta: min {rtts.Min():F2} ms, média {rtts.Average():F2} ms, max {rtts.Max():F2} ms");
    }

    return rtts.Count == count ? 0 : 2;
}
