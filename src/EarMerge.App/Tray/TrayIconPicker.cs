namespace EarMerge.App.Tray;

/// <summary>Escolhe o PNG do ícone: estado, tema da BARRA DE TAREFAS do Windows (não o do app) e tamanho pelo DPI do sistema. "clara" e "escura" nos nomes são a cor da barra.</summary>
public static class TrayIconPicker
{
    /// <summary>Tamanhos exportados do design (16, 20, 24 e 32 px: SM_CXSMICON em 100%, 125%, 150% e 200%).</summary>
    public static readonly int[] Sizes = [16, 20, 24, 32];

    /// <summary>O menor tamanho exportado que não é menor que o pedido; acima de 32 usa o 32.</summary>
    public static int NearestSize(int pixels) => Sizes.FirstOrDefault(s => s >= pixels, Sizes[^1]);

    public static string FileName(TrayIconState state, bool lightTaskbar, int pixels)
    {
        var name = state switch { TrayIconState.Active => "ativo", TrayIconState.Microphone => "microfone", _ => "inativo" };
        return $"earmerge-bandeja-{name}-{(lightTaskbar ? "clara" : "escura")}-{NearestSize(pixels)}.png";
    }
}
