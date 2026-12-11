namespace EarMerge.Core;

/// <summary>Resultado de <see cref="ISettingsStore.Load"/>: as configurações (sempre válidas) e os avisos para mostrar ao usuário.</summary>
public sealed record SettingsLoadResult(AppSettings Settings, IReadOnlyList<string> Warnings);

public interface ISettingsStore
{
    /// <summary>Nunca lança por conteúdo ruim: arquivo ausente ou corrompido devolve os padrões.</summary>
    SettingsLoadResult Load();

    void Save(AppSettings settings);
}
