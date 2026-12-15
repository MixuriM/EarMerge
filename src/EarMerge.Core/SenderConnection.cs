namespace EarMerge.Core;

/// <summary>Estado único da conexão do emissor com o PC (Etapa 6, parte 3a, D3): ainda tentando, conectado ou sem resposta.</summary>
public enum ConnectionState { Connecting, Connected, NoResponse }

/// <summary>
/// Função pura que junta os números do <see cref="RttTracker"/> num estado só, com a regra que a Etapa 3 já fixou: o RTT volta a "não medido" depois de
/// <see cref="RttTracker.MissedPingsBeforeReset"/> pings sem eco, e esse é o mesmo limite de "sem resposta". Nada aqui lê o rastreador nem o relógio:
/// quem chama passa os números. "Sem resposta" não para o envio de áudio (decisão 4 da Etapa 5): o firewall do receptor pode bloquear só a volta.
/// </summary>
public static class SenderConnection
{
    /// <summary>Segundos sem eco, com o RTT ainda medido, para virar "sem resposta". É o limite de pings da Etapa 3 a 1 ping por segundo; cobre o ping parado (suspensão do PC), em que o rastreador não zera sozinho.</summary>
    public const double MaxSecondsWithoutEcho = RttTracker.MissedPingsBeforeReset;

    /// <param name="pingsSent"><see cref="RttTracker.PingsSent"/>.</param>
    /// <param name="echoesReceived"><see cref="RttTracker.EchoesReceived"/>.</param>
    /// <param name="lastRttMs"><see cref="RttTracker.LastRttMs"/>: nulo antes do primeiro eco e depois de 5 pings sem eco.</param>
    /// <param name="secondsSinceLastEcho">Tempo desde o último eco aceito, ou nulo se nenhum chegou ainda ou se quem chama não mede.</param>
    public static ConnectionState Evaluate(long pingsSent, long echoesReceived, double? lastRttMs, double? secondsSinceLastEcho = null)
    {
        if (echoesReceived <= 0) return pingsSent >= RttTracker.MissedPingsBeforeReset ? ConnectionState.NoResponse : ConnectionState.Connecting;
        if (lastRttMs is null) return ConnectionState.NoResponse; // houve eco, mas o rastreador voltou a "não medido": 5 pings sem eco
        return secondsSinceLastEcho >= MaxSecondsWithoutEcho ? ConnectionState.NoResponse : ConnectionState.Connected;
    }
}
