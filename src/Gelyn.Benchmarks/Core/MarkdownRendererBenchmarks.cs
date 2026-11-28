using BenchmarkDotNet.Attributes;

using Gelyn.Benchmarks.Fixtures;
using Gelyn.Core;
using Gelyn.Core.Internals.Primitives;
using Gelyn.Model;

namespace Gelyn.Benchmarks.Core;

/// <summary>
///     Benchmarks for the <see cref="MarkdownRenderer"/> class.
/// </summary>
public class MarkdownRendererBenchmarks
{
    private string _page = string.Empty;

    /// <summary>
    ///     The name of the page to render.
    /// </summary>
    [Params("post", "long")]
    public string Input { get; set; } = string.Empty;

    /// <summary>
    ///     Checks the garbage collector and selects the page that <see cref="Input"/> names.
    /// </summary>
    [GlobalSetup]
    public void SelectInput()
    {
        ShippedRuntime.EnsureBatchLatencyMode();
        this._page = MarkdownPages.SelectPage(this.Input);
    }

    /// <summary>
    ///     Renders the page into an owner of its own, as a build renders its pages into one owner per build.
    /// </summary>
    [Benchmark]
    public int Render()
    {
        // A shared owner keeps an entry for every released body, so it would grow with every invocation.
        using var bodies = new PageBodies();
        RenderedMarkdown rendered = MarkdownRenderer.Render(this._page, bodies);

        return rendered.Body.Length;
    }
}
