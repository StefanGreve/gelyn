using BenchmarkDotNet.Attributes;

using Gelyn.Benchmarks.Fixtures;
using Gelyn.Core.Yaml;

namespace Gelyn.Benchmarks.Core.Yaml;

/// <summary>
///     Benchmarks for the <see cref="FrontMatterParser"/> class.
/// </summary>
public class FrontMatterParserBenchmarks
{
    private string _block = string.Empty;

    /// <summary>
    ///     The name of the front matter block to parse.
    /// </summary>
    [Params("n100", "wiki", "lists")]
    public string Input { get; set; } = string.Empty;

    /// <summary>
    ///     Checks the garbage collector and selects the block that <see cref="Input"/> names.
    /// </summary>
    [GlobalSetup]
    public void SelectInput()
    {
        ShippedRuntime.EnsureBatchLatencyMode();
        this._block = FrontMatterBlocks.SelectBlock(this.Input);
    }

    /// <summary>
    ///     Parses the block with its delimiters, as <c>MarkdownRenderer</c> passes it.
    /// </summary>
    [Benchmark]
    public object? Parse()
    {
        return FrontMatterParser.Parse(this._block, out _, out _);
    }
}
