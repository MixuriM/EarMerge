using System.IO;
using EarMerge.Core;

namespace EarMerge.App.Services;

/// <summary>
/// Guarda as configurações em uso e as grava pelo <see cref="ISettingsStore"/> na hora da mudança (Etapa 6, parte 2a, D6): a escolha de saída ou microfone é um evento raro.
/// O atraso de 500 ms dos campos de texto da tela Configurações fica no <c>SettingsViewModel</c>; aqui toda mudança grava na hora.
/// Falha ao gravar não derruba o app: o valor novo fica na memória, <see cref="LastSaveError"/> e
/// <see cref="SaveFailed"/> avisam, e a próxima mudança tenta gravar de novo. Só a thread da interface chama <see cref="Update"/>; os eventos rodam nela.
/// </summary>
public sealed class SettingsService(ISettingsStore store, AppSettings initial)
{
    private volatile string? _lastSaveError;

    public AppSettings Current { get; private set; } = initial;

    /// <summary>Mensagem da última falha de gravação, ou nulo se a última gravação deu certo.</summary>
    public string? LastSaveError => _lastSaveError;

    /// <summary>As configurações em uso mudaram (já com o valor novo em <see cref="Current"/>).</summary>
    public event Action? Changed;

    /// <summary>A gravação falhou; o argumento é o motivo.</summary>
    public event Action<string>? SaveFailed;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        var next = change(Current);
        if (next == Current) return;

        Current = next;
        try
        {
            store.Save(next);
            _lastSaveError = null;
        }
        catch (Exception e) when (e is not OutOfMemoryException) // qualquer falha de gravação vira aviso: o chamador (ex.: troca de papel) já mudou o estado
        {
            _lastSaveError = e.Message;
            SaveFailed?.Invoke(e.Message);
        }

        Changed?.Invoke();
    }
}
