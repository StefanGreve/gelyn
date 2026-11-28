using System;
using System.Runtime;

namespace Gelyn.Benchmarks.Fixtures;

/// <summary>
///     Checks that a benchmark runs with the runtime settings of the shipped tool.
/// </summary>
internal static class ShippedRuntime
{
    /// <summary>
    ///     Ensures that background garbage collection is off, as <c>Gelyn.csproj</c> turns it off.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     The garbage collector runs in a latency mode other than <see cref="GCLatencyMode.Batch"/>.
    /// </exception>
    internal static void EnsureBatchLatencyMode()
    {
        if (GCSettings.LatencyMode is not GCLatencyMode.Batch)
            throw new InvalidOperationException($"The garbage collector runs in {GCSettings.LatencyMode} mode instead of Batch. The job does not carry ConcurrentGarbageCollection=false from Gelyn.csproj.");
    }
}
