using EarMerge.App.Services;
using EarMerge.Core;

namespace EarMerge.Tests;

// Serviço de configurações editáveis (Etapa 6, parte 2a, D6). Repositório falso: nada vai para o %APPDATA% real.
public class SettingsServiceTests
{
    [Fact]
    public void Mudanca_grava_e_avisa_com_o_valor_novo_ja_em_Current()
    {
        var store = new FakeStore();
        var service = new SettingsService(store, AppSettings.Defaults);
        AppSettings? vista = null;
        service.Changed += () => vista = service.Current;

        service.Update(s => s with { OutputDeviceId = "fone" });

        Assert.Equal("fone", service.Current.OutputDeviceId);
        Assert.Equal("fone", vista!.OutputDeviceId);
        Assert.Equal("fone", store.Saved.Single().OutputDeviceId);
        Assert.Null(service.LastSaveError);
    }

    [Fact]
    public void Mudanca_igual_nao_grava_nem_avisa()
    {
        var store = new FakeStore();
        var service = new SettingsService(store, AppSettings.Defaults);
        var avisos = 0;
        service.Changed += () => avisos++;

        service.Update(s => s with { Port = s.Port });

        Assert.Empty(store.Saved);
        Assert.Equal(0, avisos);
    }

    [Fact]
    public void Chave_dos_contadores_grava_uma_vez_e_valor_igual_nao_grava_de_novo()
    {
        var store = new FakeStore();
        var service = new SettingsService(store, AppSettings.Defaults);

        service.Update(s => s with { ShowPacketCounters = true });
        service.Update(s => s with { ShowPacketCounters = true });
        service.Update(s => s with { ShowPacketCounters = false });
        service.Update(s => s with { ShowPacketCounters = false });

        Assert.Equal([true, false], store.Saved.Select(s => s.ShowPacketCounters));
    }

    [Fact]
    public void Falha_ao_gravar_mantem_na_memoria_avisa_e_nao_lanca()
    {
        var store = new FakeStore { Fail = true };
        var service = new SettingsService(store, AppSettings.Defaults);
        string? motivo = null;
        var avisos = 0;
        service.SaveFailed += m => motivo = m;
        service.Changed += () => avisos++;

        service.Update(s => s with { MicrophoneId = "usb" });

        Assert.Equal("usb", service.Current.MicrophoneId);
        Assert.Contains("disco cheio", motivo);
        Assert.Equal(motivo, service.LastSaveError);
        Assert.Equal(1, avisos);
    }

    [Fact]
    public void Excecao_de_gravacao_de_qualquer_tipo_vira_aviso_e_nao_derruba()
    {
        var service = new SettingsService(new ThrowingStore(), AppSettings.Defaults);
        string? motivo = null;
        service.SaveFailed += m => motivo = m;

        service.Update(s => s with { LastRole = AppRole.Sender });

        Assert.Equal(AppRole.Sender, service.Current.LastRole);
        Assert.Contains("caminho", motivo);
    }

    private sealed class ThrowingStore : ISettingsStore
    {
        public SettingsLoadResult Load() => new(AppSettings.Defaults, []);
        public void Save(AppSettings settings) => throw new NotSupportedException("caminho sem suporte");
    }

    [Fact]
    public void Gravacao_que_volta_a_funcionar_limpa_o_aviso()
    {
        var store = new FakeStore { Fail = true };
        var service = new SettingsService(store, AppSettings.Defaults);
        service.Update(s => s with { MicrophoneId = "usb" });

        store.Fail = false;
        service.Update(s => s with { MicrophoneId = "outro" });

        Assert.Null(service.LastSaveError);
        Assert.Equal("outro", store.Saved.Single().MicrophoneId);
    }
}
