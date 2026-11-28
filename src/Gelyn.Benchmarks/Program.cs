using System;
using System.Linq;

using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;

namespace Gelyn.Benchmarks;

/// <summary>
///     Entry point for the benchmarks of <c>gelyn</c>.
/// </summary>
internal static class Program
{
    private static readonly string[] RunlessOptions =
    [
        "--help",
        "--info",
        "--list",
        "--version",
    ];

    /// <summary>
    ///     Runs the benchmarks that the arguments select.
    /// </summary>
    /// <param name="args">
    ///     Command line arguments passed to BenchmarkDotNet, such as <c>--filter</c>, <c>--job</c> or <c>--list</c>.
    /// </param>
    /// <returns>
    ///     <c>0</c> when every selected benchmark ran or the arguments request no run, and <c>1</c> when an argument
    ///     is invalid, the filter matches no benchmark, a validation error stopped the run, or a benchmark failed.
    /// </returns>
    internal static int Main(string[] args)
    {
        Summary[] summaries = BenchmarkSwitcher
            .FromAssembly(typeof(Program).Assembly)
            .Run(args, BenchmarkConfig.Create())
            .ToArray();

        // BenchmarkDotNet returns no summary for these options, and also for an invalid argument or an empty filter.
        if (summaries.Length == 0)
            return args.Intersect(RunlessOptions, StringComparer.OrdinalIgnoreCase).Any() ? 0 : 1;

        bool failed = summaries.Any(static summary =>
            summary.HasCriticalValidationErrors || summary.Reports.Any(static report => !report.Success)
        );

        return failed ? 1 : 0;
    }
}
