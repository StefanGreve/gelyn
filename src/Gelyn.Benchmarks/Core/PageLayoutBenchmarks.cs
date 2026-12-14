using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using BenchmarkDotNet.Attributes;

using Gelyn.Benchmarks.Fixtures;
using Gelyn.Core;
using Gelyn.Core.Context;
using Gelyn.Core.Internals.Primitives;
using Gelyn.Model;
using Gelyn.Services;

namespace Gelyn.Benchmarks.Core;

/// <summary>
///     Benchmarks for the <see cref="PageLayout"/> class.
/// </summary>
public class PageLayoutBenchmarks
{
    // The first post of the first section, in the native separator that ContentPage.OutputPath uses.
    private static readonly string MeasuredPage = Path.Combine("section-000", "post-000.html");

    private GeneratedSite? _site;
    private PageBodies? _bodies;
    private LayoutContext? _layout;
    private ContentPage? _page;

    /// <summary>
    ///     The name of the corpus the site is shaped after.
    /// </summary>
    [Params("n10", "n100")]
    public string Corpus { get; set; } = string.Empty;

    /// <summary>
    ///     Writes the site, renders its pages as a build does, and checks the measured page against the file that a
    ///     build writes for it.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     The measured page renders differently from the file that the build wrote.
    /// </exception>
    [GlobalSetup]
    public void PrepareSite()
    {
        ShippedRuntime.EnsureBatchLatencyMode();

        var site = GeneratedSite.Create(this.Corpus);
        this._site = site;

        _ = site.CreateBuilder().BuildAsync(site.Options, CancellationToken.None).GetAwaiter().GetResult();

        ContentPipeline pipeline = site.CreatePipeline();
        var bodies = new PageBodies();
        this._bodies = bodies;

        IReadOnlyList<ContentPage> pages = pipeline.Render(pipeline.Scan(site.Options), bodies, keepMarkdown: false, CancellationToken.None);
        var layout = new LayoutContext(site.Options, pages);
        ContentPage page = pages.Single(static candidate => candidate.OutputPath == MeasuredPage);

        this._layout = layout;
        this._page = page;

        using var buffer = new PageBuffer();
        PageLayout.Render(layout, page, buffer);

        byte[] written = File.ReadAllBytes(Path.Combine(site.Root, site.Options.OutputDirectory, MeasuredPage));

        if (!buffer.WrittenSpan.SequenceEqual(written))
            throw new InvalidOperationException($"The render of {MeasuredPage} differs from the file that the build wrote.");
    }

    /// <summary>
    ///     Frees the page bodies and deletes the site.
    /// </summary>
    [GlobalCleanup]
    public void DeleteSite()
    {
        this._bodies?.Dispose();
        this._site?.Dispose();
    }

    /// <summary>
    ///     Lays out the measured page into a new buffer, as a build does for every page.
    /// </summary>
    [Benchmark]
    public int Render()
    {
        if (this._layout is not { } layout || this._page is not { } page)
            throw new InvalidOperationException("The global setup has not run.");

        using var buffer = new PageBuffer();
        PageLayout.Render(layout, page, buffer);

        return buffer.Length;
    }
}
