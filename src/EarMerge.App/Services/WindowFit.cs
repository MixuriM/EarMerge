namespace EarMerge.App.Services;

/// <summary>Tamanho inicial da janela: o padrão, limitado a 90% da área útil do monitor.</summary>
public static class WindowFit
{
    /// <param name="workPixelsWidth">Largura da área útil em pixels físicos.</param>
    /// <param name="workPixelsHeight">Altura da área útil em pixels físicos.</param>
    /// <param name="scale">Escala do monitor (1,5 para 150%): converte pixels em unidades do WPF.</param>
    public static (double Width, double Height) Fit(double desiredWidth, double desiredHeight, double workPixelsWidth, double workPixelsHeight, double scale) =>
        (Math.Min(desiredWidth, workPixelsWidth / scale * 0.9), Math.Min(desiredHeight, workPixelsHeight / scale * 0.9));
}
