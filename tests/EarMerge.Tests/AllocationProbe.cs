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
            var started = GC.TryStartNoGCRegion(8 * 1024 * 1024);
            try
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                action();
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }
            finally
            {
                if (started && GCSettings.LatencyMode == GCLatencyMode.NoGCRegion) GC.EndNoGCRegion();
            }
        }
    }
}
