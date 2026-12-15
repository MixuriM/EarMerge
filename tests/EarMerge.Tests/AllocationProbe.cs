using System.Runtime;

namespace EarMerge.Tests;

internal static class AllocationProbe
{
    private static readonly Lock Gate = new(); // só uma região sem GC por vez no processo

    /// <summary>
    /// Bytes alocados pela thread atual ao rodar <paramref name="action"/>, dentro de uma região sem GC. Sem isso, um GC disparado por outro teste em
    /// paralelo no meio da medição desloca <c>GetAllocatedBytesForCurrentThread</c> em até um contexto de alocação (visto: 5464, 7504 e 8072 bytes
    /// em testes que não alocam). Causa provável, não provada. Uma alocação real por chamada continua aparecendo: são 10 mil chamadas contra um teto de 8 MB.
    /// </summary>
    public static long Measure(Action action)
    {
        lock (Gate)
        {
            EndRegion(); // região sobrando (de uma medição anterior que o runtime não encerrou) derruba o TryStartNoGCRegion com "already in progress"
            var started = GC.TryStartNoGCRegion(8 * 1024 * 1024);
            try
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                action();
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }
            finally
            {
                if (started) EndRegion();
            }
        }
    }

    // O runtime sai da região sozinho se algo aloca mais que o teto (outra thread conta); aí o EndNoGCRegion lança.
    private static void EndRegion()
    {
        if (GCSettings.LatencyMode != GCLatencyMode.NoGCRegion) return;
        try { GC.EndNoGCRegion(); }
        catch (InvalidOperationException) { }
    }
}
