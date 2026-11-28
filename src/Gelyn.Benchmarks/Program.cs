using System.Collections.Generic;
using System.Linq;

using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;

namespace Gelyn.Benchmarks;

/// <summary>
///     Entry point for the benchmarks of <c>gelyn</c>.
/// </summary>
internal static class Program
{
    /// <summary>
    ///     Runs the benchmarks that the arguments select.
    /// </summary>
    /// <param name="args">
    ///     Command line arguments passed to BenchmarkDotNet, such as <c>--filter</c>, <c>--job</c> or <c>--list</c>.
    /// </param>
    /// <returns>
    ///     <c>0</c> when every selected benchmark ran, and <c>1</c> when a validation error stopped the run or a
    ///     benchmark failed.
    /// </returns>
    internal static int Main(string[] args)
    {
        IEnumerable<Summary> summaries = BenchmarkSwitcher
            .FromAssembly(typeof(Program).Assembly)
            .Run(args, BenchmarkConfig.Create());

        bool failed = summaries.Any(static summary =>
            summary.HasCriticalValidationErrors || summary.Reports.Any(static report => !report.Success)
        );

        return failed ? 1 : 0;
    }
}
