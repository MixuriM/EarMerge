using EarMerge.Core;

namespace EarMerge.Tests;

// Decisão de abertura (Etapa 6, parte 3c, D3): função pura, todas as 16 combinações.
public sealed class StartupPolicyTests
{
    // autostart, minimizado, mostrar a Home, último papel -> papel a abrir (nulo = Home)
    public static TheoryData<bool, bool, bool, AppRole?, AppRole?> Combinacoes()
    {
        var dados = new TheoryData<bool, bool, bool, AppRole?, AppRole?>();
        foreach (var autostart in new[] { false, true })
            foreach (var minimizado in new[] { false, true })
                foreach (var mostrarHome in new[] { false, true })
                    foreach (AppRole? ultimo in new AppRole?[] { null, AppRole.Sender, AppRole.Receiver })
                    {
                        // Iniciado pelo Windows ou minimizado: a Home nunca abre sozinha, vai para o último papel. Sem último papel não há o que retomar.
                        // Aberto à mão: a Home se a caixa está ligada; desligada, o último papel; sem último papel, a Home mesmo assim.
                        AppRole? esperado = autostart || minimizado ? ultimo : mostrarHome ? null : ultimo;
                        dados.Add(autostart, minimizado, mostrarHome, ultimo, esperado);
                    }

        return dados;
    }

    [Theory]
    [MemberData(nameof(Combinacoes))]
    public void Decide_o_papel_de_abertura(bool autostart, bool minimizado, bool mostrarHome, AppRole? ultimo, AppRole? esperado) =>
        Assert.Equal(esperado, StartupPolicy.RoleToOpen(autostart, minimizado, mostrarHome, ultimo));

    [Fact]
    public void Casos_de_referencia_escritos_a_mao()
    {
        Assert.Null(StartupPolicy.RoleToOpen(false, false, true, AppRole.Sender));              // Home ligada: Home
        Assert.Equal(AppRole.Sender, StartupPolicy.RoleToOpen(false, false, false, AppRole.Sender)); // desligada: último papel
        Assert.Null(StartupPolicy.RoleToOpen(false, false, false, null));                         // desligada sem último papel: Home
        Assert.Equal(AppRole.Receiver, StartupPolicy.RoleToOpen(true, false, true, AppRole.Receiver)); // autostart ignora a caixa
        Assert.Equal(AppRole.Receiver, StartupPolicy.RoleToOpen(false, true, true, AppRole.Receiver)); // minimizado também
    }
}
