using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;

namespace Gelyn.Benchmarks;

/// <summary>
///     Provides the configuration of every benchmark in this project.
/// </summary>
internal static class BenchmarkConfig
{
    /// <summary>
    ///     Creates the configuration.
    /// </summary>
    /// <returns>
    ///     The default configuration with background garbage collection turned off on every job, as
    ///     <c>Gelyn.csproj</c> turns it off, and with the minimum, the allocation per operation and the full JSON
    ///     report added.
    /// </returns>
    internal static IConfig Create()
    {
        return ManualConfig.Create(DefaultConfig.Instance)
            .AddJob(Job.Default.WithGcConcurrent(false).AsMutator())
            .AddDiagnoser(MemoryDiagnoser.Default)
            .AddColumn(StatisticColumn.Min)
            .AddExporter(JsonExporter.Full);
    }
}
