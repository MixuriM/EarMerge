using EarMerge.App.Tray;

namespace EarMerge.Tests;

// Etapa 6, parte 4a, D1: o PNG certo para cada estado, barra de tarefas e DPI. Os 24 arquivos têm de existir como recurso do App.
public class TrayIconPickerTests
{
    [Theory]
    [InlineData(10, 16)]
    [InlineData(16, 16)]
    [InlineData(17, 20)]
    [InlineData(20, 20)]
    [InlineData(24, 24)]
    [InlineData(25, 32)]
    [InlineData(32, 32)]
    [InlineData(48, 32)]
    public void Tamanho_e_o_menor_exportado_que_nao_e_menor_que_o_pedido(int pedido, int esperado) =>
        Assert.Equal(esperado, TrayIconPicker.NearestSize(pedido));

    [Theory]
    [InlineData(TrayIconState.Inactive, false, 16, "earmerge-bandeja-inativo-escura-16.png")]
    [InlineData(TrayIconState.Active, true, 24, "earmerge-bandeja-ativo-clara-24.png")]
    [InlineData(TrayIconState.Microphone, false, 32, "earmerge-bandeja-microfone-escura-32.png")]
    public void Nome_do_arquivo_segue_estado_barra_e_tamanho(TrayIconState state, bool light, int size, string esperado) =>
        Assert.Equal(esperado, TrayIconPicker.FileName(state, light, size));

    [Fact]
    public void Todos_os_24_icones_existem_no_recurso_do_app()
    {
        var app = typeof(TrayIconPicker).Assembly;
        var resources = new HashSet<string>(ResourceNames(app), StringComparer.OrdinalIgnoreCase);
        foreach (var state in Enum.GetValues<TrayIconState>())
            foreach (var light in new[] { false, true })
                foreach (var size in TrayIconPicker.Sizes)
                    Assert.Contains($"assets/tray/{TrayIconPicker.FileName(state, light, size)}", resources);
    }

    private static IEnumerable<string> ResourceNames(System.Reflection.Assembly assembly)
    {
        var name = assembly.GetName().Name + ".g.resources";
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new System.Resources.ResourceReader(stream);
        foreach (System.Collections.DictionaryEntry entry in reader) yield return (string)entry.Key;
    }
}
