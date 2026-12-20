using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.Tests;

// Adaptadores do alternador de papel e o instantâneo do diagnóstico (Etapa 6, parte 3b, D6b e D8). Sessões com falsos: nada abre áudio nem mexe no mudo real.
public class RoleSessionTests
{
    [Fact]
    public async Task Envio_ativo_parado_pelo_alternador_devolve_o_mudo_e_confirma()
    {
        using var rig = new SenderRig();
        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());
        var papel = new SenderRoleSession(rig.Session);
        Assert.True(papel.IsActive);

        var ok = papel.Stop();

        Assert.True(ok);
        Assert.False(papel.IsActive);
        Assert.False(rig.Devices.Muted["fone"]);
    }

    [Fact]
    public async Task Envio_que_nao_consegue_devolver_o_mudo_diz_que_falhou_para_o_papel_nao_trocar()
    {
        using var rig = new SenderRig();
        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());
        rig.Devices.FailUnmute = true;

        Assert.False(new SenderRoleSession(rig.Session).Stop());
    }

    [Fact]
    public void Envio_parado_nao_esta_ativo()
    {
        using var rig = new SenderRig();

        Assert.False(new SenderRoleSession(rig.Session).IsActive);
    }

    [Fact]
    public void Recepcao_ativa_e_parada_pelo_alternador()
    {
        using var rig = new SessionRig();
        var papel = new ReceiverRoleSession(rig.Session);
        Assert.False(papel.IsActive);

        rig.Session.Start();
        Assert.True(papel.IsActive);

        Assert.True(papel.Stop());
        Assert.False(papel.IsActive);
        Assert.True(rig.Outputs.Single().Disposed);
    }

    [Fact]
    public async Task Troca_de_papel_com_envio_que_falha_ao_devolver_o_mudo_nao_troca_e_avisa()
    {
        using var rig = new SenderRig();
        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());
        rig.Devices.FailUnmute = true;
        var shell = new ShellViewModel(AppRole.Sender, [], new Dictionary<AppRole, IRoleSession> { [AppRole.Sender] = new SenderRoleSession(rig.Session) }, _ => true);

        shell.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal(AppRole.Sender, shell.Role);
        Assert.Equal([ShellViewModel.SwitchFailedText], shell.Notices);
        Assert.Equal(1, rig.Session.UnrestoredMutes);
    }

    [Fact]
    public async Task Segundo_clique_depois_da_falha_ainda_confirma_tenta_de_novo_e_troca_quando_o_mudo_volta()
    {
        using var rig = new SenderRig();
        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());
        rig.Devices.FailUnmute = true;
        var perguntas = 0;
        var shell = new ShellViewModel(AppRole.Sender, [], new Dictionary<AppRole, IRoleSession> { [AppRole.Sender] = new SenderRoleSession(rig.Session) }, _ =>
        {
            perguntas++;
            return true;
        });

        shell.SelectRoleCommand.Execute(AppRole.Receiver);
        Assert.Equal(AppRole.Sender, shell.Role);

        rig.Devices.FailUnmute = false; // o usuário tirou o mudo ou o dispositivo voltou
        shell.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal(2, perguntas); // a segunda troca não passa sem perguntar
        Assert.Equal(AppRole.Receiver, shell.Role);
        Assert.Equal(0, rig.Session.UnrestoredMutes);
    }

    [Fact]
    public void Excecao_ao_parar_conta_como_falha_e_o_papel_nao_troca()
    {
        var shell = new ShellViewModel(AppRole.Receiver, [], new Dictionary<AppRole, IRoleSession> { [AppRole.Receiver] = new ThrowingRole() }, _ => true);

        shell.SelectRoleCommand.Execute(AppRole.Sender);

        Assert.Equal(AppRole.Receiver, shell.Role);
        Assert.Equal([ShellViewModel.SwitchFailedText], shell.Notices);
    }

    [Fact]
    public void Excecao_ao_parar_vai_para_o_log()
    {
        var log = new List<string>();
        var shell = new ShellViewModel(AppRole.Receiver, [], new Dictionary<AppRole, IRoleSession> { [AppRole.Receiver] = new ThrowingRole() }, _ => true, log.Add);

        shell.SelectRoleCommand.Execute(AppRole.Sender);

        var linha = Assert.Single(log);
        Assert.Contains("InvalidOperationException", linha);
        Assert.Contains("falha ao parar (falsa)", linha);
    }

    private sealed class ThrowingRole : IRoleSession
    {
        public bool IsActive => true;

        public bool Stop() => throw new InvalidOperationException("falha ao parar (falsa)");
    }

    [Fact]
    public async Task Troca_de_papel_com_envio_ativo_e_confirmada_devolve_o_mudo_antes_de_trocar()
    {
        using var rig = new SenderRig();
        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());
        var mudoNaTroca = (bool?)null;
        ShellViewModel? shell = null;
        shell = new ShellViewModel(AppRole.Sender, [], new Dictionary<AppRole, IRoleSession> { [AppRole.Sender] = new SenderRoleSession(rig.Session) }, _ => true);
        shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellViewModel.Role)) mudoNaTroca = rig.Devices.Muted["fone"];
        };

        shell.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal(AppRole.Receiver, shell.Role);
        Assert.False(mudoNaTroca); // o som já tinha voltado quando o papel mudou
    }

    [Fact]
    public async Task Diagnostico_junta_estado_das_sessoes_sem_dado_pessoal()
    {
        using var rig = new SenderRig();
        using var receiver = new SessionRig();
        receiver.Session.Start();
        await rig.Session.StartAsync(SenderRig.Loopback, SenderRig.FreePort());

        var info = DiagnosticSnapshot.Collect("0.4.0", new Version(10, 0, 26300, 0), AppRole.Receiver, receiver.Settings.Current, receiver.Session, rig.Session, ["linha do log"]);
        var texto = DiagnosticReport.Build(info, new PrivacyScrubber("MarcosCastelli", "NOTEBOOK-MARCOS", @"C:\Users\MarcosCastelli"));

        Assert.Equal("10.0 (build 26300)", info.WindowsVersion);
        Assert.Equal("Receptor", info.Role);
        Assert.Equal("rodando", info.ReceiverState);
        Assert.Equal("rodando", info.SenderState);
        Assert.Contains(info.Counters, c => c.StartsWith("Pacotes enviados:"));
        Assert.Contains(info.Counters, c => c.StartsWith("Emissores:"));
        Assert.Contains("linha do log", texto);
        Assert.DoesNotContain("127.0.0.1", texto);
    }

    [Fact]
    public void Diagnostico_com_tudo_parado_traz_estado_parado_e_sem_contadores()
    {
        using var rig = new SenderRig();
        using var receiver = new SessionRig();

        var info = DiagnosticSnapshot.Collect("0.4.0", new Version(10, 0, 19045, 0), AppRole.Sender, receiver.Settings.Current with { Theme = AppTheme.Auto }, receiver.Session, rig.Session, []);

        Assert.Equal("parada", info.ReceiverState);
        Assert.Equal("parado", info.SenderState);
        Assert.Equal("Emissor", info.Role);
        Assert.Equal("Automático", info.Theme);
        Assert.Empty(info.Counters);
    }

    [Fact]
    public void Diagnostico_com_recepcao_em_erro_traz_o_motivo_e_o_scrubber_tira_o_ip_dele()
    {
        using var ocupante = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp);
        ocupante.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0));
        using var receiver = new SessionRig(((System.Net.IPEndPoint)ocupante.LocalEndPoint!).Port);
        using var sender = new SenderRig();
        receiver.Session.Start();

        var info = DiagnosticSnapshot.Collect("0.4.0", new Version(10, 0, 26300, 0), AppRole.Receiver, receiver.Settings.Current, receiver.Session, sender.Session, []);

        Assert.StartsWith("erro PortInUse: SocketException", info.ReceiverState);
        Assert.Equal("<ip>", new PrivacyScrubber("", "", "").Clean("192.168.0.107"));
    }
}
