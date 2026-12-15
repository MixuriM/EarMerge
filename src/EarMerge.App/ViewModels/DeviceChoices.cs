using System.Collections.ObjectModel;
using EarMerge.Core;

namespace EarMerge.App.ViewModels;

/// <summary>
/// As listas de saída e microfone das telas Receber e Configurações (Etapa 6, parte 3b, D4): uma só fonte e um só jeito de montar, para as duas telas nunca divergirem.
/// A lista que já está na tela não é refeita quando nada mudou (refazer esvazia a caixa por um quadro e aparece como piscada).
/// </summary>
public static class DeviceChoices
{
    /// <summary>Monta a lista de escolhas (padrão do Windows primeiro, depois os ativos, depois o salvo que sumiu) e seleciona a que combina com <paramref name="savedId"/>. Quem chama liga <c>_applying</c> antes, para a seleção não virar gravação.</summary>
    public static void Fill(ObservableCollection<DeviceChoice> target, IReadOnlyList<AudioEndpoint> found, string? savedId, Action<DeviceChoice> select, string defaultName = ReceiveViewModel.DefaultDeviceName)
    {
        var wanted = new List<DeviceChoice> { new(null, defaultName, Kind: found.FirstOrDefault(d => d.IsDefault).Kind) };
        foreach (var device in found) wanted.Add(new DeviceChoice(device.Id, device.Name, Kind: device.Kind));

        // Dispositivo salvo que não está mais ativo: a escolha continua visível, marcada, em vez de parecer "padrão" enquanto a sessão tenta o dispositivo antigo.
        if (savedId is not null && wanted.All(c => c.Id != savedId)) wanted.Add(new DeviceChoice(savedId, ReceiveViewModel.UnavailableDeviceName, Available: false));

        // Lista igual à que já está na tela: não mexe. Abrir a saída e o microfone ao iniciar a recepção faz o Windows avisar de dispositivos, e refazer a lista (Clear) esvazia
        // a caixa por um quadro, que aparece como uma piscada.
        if (!target.SequenceEqual(wanted))
        {
            target.Clear();
            foreach (var choice in wanted) target.Add(choice);
        }

        select(target.First(c => c.Id == savedId));
    }
}
