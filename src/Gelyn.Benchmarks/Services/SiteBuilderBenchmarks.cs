using System;
using System.Threading;
using System.Threading.Tasks;

using BenchmarkDotNet.Attributes;

using Gelyn.Benchmarks.Fixtures;
using Gelyn.Model;
using Gelyn.Services;

namespace Gelyn.Benchmarks.Services;

/// <summary>
///     Benchmarks for the <see cref="SiteBuilder"/> class.
/// </summary>
public class SiteBuilderBenchmarks
{
    private GeneratedSite? _site;
    private SiteBuilder? _builder;

    /// <summary>
    ///     The name of the corpus the site is shaped after.
    /// </summary>
    [Params("n10", "n100")]
    public string Corpus { get; set; } = string.Empty;

    /// <summary>
    ///     Writes the site and builds it once, so that every measured build is a warm one, and checks the number of
    ///     pages that first build published.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     The first build published another number of pages than the site holds.
    /// </exception>
    [GlobalSetup]
    public void PrepareSite()
    {
        ShippedRuntime.EnsureBatchLatencyMode();

        var site = GeneratedSite.Create(this.Corpus);
        this._site = site;

        SiteBuilder builder = site.CreateBuilder();
        this._builder = builder;

        BuildReport report = builder.BuildAsync(site.Options, CancellationToken.None).GetAwaiter().GetResult();

        if (report.Pages.Count != site.PageCount)
            throw new InvalidOperationException($"The first build published {report.Pages.Count} pages, but the {this.Corpus} site holds {site.PageCount}.");
    }

    /// <summary>
    ///     Deletes the site.
    /// </summary>
    [GlobalCleanup]
    public void DeleteSite()
    {
        this._site?.Dispose();
    }

    /// <summary>
    ///     Builds the whole site again over the output of the previous build.
    /// </summary>
    [Benchmark]
    public Task Build()
    {
        if (this._site is not { } site || this._builder is not { } builder)
            throw new InvalidOperationException("The global setup has not run.");

        return builder.BuildAsync(site.Options, CancellationToken.None);
    }
}
