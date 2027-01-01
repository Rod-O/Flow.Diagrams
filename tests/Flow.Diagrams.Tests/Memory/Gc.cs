using System.Diagnostics;

namespace Flow.Diagrams.Tests.Memory;

/// <summary>
/// Forces collections until a weakly referenced object is gone. Create the object in a separate
/// <c>[MethodImpl(MethodImplOptions.NoInlining)]</c> method that returns only the <see cref="WeakReference"/>, so no
/// local of the test (which Debug builds keep alive to the end of the method) roots it.
/// </summary>
internal static class Gc
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public static bool IsCollected(WeakReference reference) => IsCollected(reference, Stopwatch.StartNew());

    /// <summary>The names of the references whose objects survive forced collections.</summary>
    public static List<string> Uncollected(IEnumerable<(string Name, WeakReference Reference)> references)
    {
        var elapsed = Stopwatch.StartNew();
        return references.Where(r => !IsCollected(r.Reference, elapsed)).Select(r => r.Name).ToList();
    }

    // bUnit can hold a disposed tree for a moment after Dispose returns, up to a second on a busy machine; a leak never goes away.
    private static bool IsCollected(WeakReference reference, Stopwatch elapsed)
    {
        do
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            if (!reference.IsAlive)
                return true;

            Thread.Sleep(10);
        } while (elapsed.Elapsed < Timeout);

        return false;
    }
}
