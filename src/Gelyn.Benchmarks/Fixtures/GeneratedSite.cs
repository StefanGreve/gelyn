using System;
using System.Globalization;
using System.IO;
using System.IO.Abstractions;

using Gelyn.Model.Options;
using Gelyn.Services;

using Microsoft.Extensions.Logging.Abstractions;

using Testably.Abstractions;

namespace Gelyn.Benchmarks.Fixtures;

/// <summary>
///     A site in the shape of a corpus of <c>..\gelyn-bench</c>, written below the temporary directory.
/// </summary>
internal sealed class GeneratedSite : IDisposable
{
    // The body that gen_corpora.py gives every page of the n10 and n100 corpora.
    private const string Body = "\n## Heading\n\n- one\n- two\n- three\n\n> A quote of modest length.\n\n```csharp\nConsole.WriteLine(\"hi\");\n```\n";

    private GeneratedSite(string root, string corpus, int pageCount)
    {
        this.Root = root;
        this.Options = new SiteOptions { Title = corpus };
        this.PageCount = pageCount;
    }

    /// <summary>
    ///     The directory holding the site.
    /// </summary>
    public string Root { get; }

    /// <summary>
    ///     The settings of the site, with the title that <c>gen_corpora.py</c> writes into its <c>gelyn.json</c>.
    /// </summary>
    public SiteOptions Options { get; }

    /// <summary>
    ///     The number of Markdown pages the site holds, which a build publishes as HTML pages.
    /// </summary>
    public int PageCount { get; }

    /// <summary>
    ///     The real file system the site is written to.
    /// </summary>
    public IFileSystem FileSystem { get; } = new RealFileSystem();

    /// <summary>
    ///     Writes a site in the shape of a corpus.
    /// </summary>
    /// <param name="corpus">
    ///     <c>n10</c> for 10 sections of 10 posts, 111 pages in all, or <c>n100</c> for 100 sections of 20 posts,
    ///     2,101 pages in all.
    /// </param>
    /// <returns>
    ///     The site, which its disposal deletes.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     No corpus has the given name.
    /// </exception>
    internal static GeneratedSite Create(string corpus)
    {
        (int sections, int posts) = corpus switch
        {
            "n10" => (10, 10),
            "n100" => (100, 20),
            _ => throw new ArgumentOutOfRangeException(nameof(corpus), corpus, "No corpus has this name."),
        };

        string root = Path.Combine(Path.GetTempPath(), $"gelyn-bench-{Guid.NewGuid():N}");
        var site = new GeneratedSite(root, corpus, 1 + (sections * (1 + posts)));
        site.WriteSections(sections, posts);

        return site;
    }

    /// <summary>
    ///     Composes a page as <c>page()</c> of <c>gen_corpora.py</c> writes it.
    /// </summary>
    /// <param name="title">
    ///     The title of the page.
    /// </param>
    /// <param name="day">
    ///     The number of the page, which dates it that many days after 2026-01-01, modulo 300.
    /// </param>
    /// <returns>
    ///     The front matter and the body of the page, with LF line endings.
    /// </returns>
    internal static string ComposePage(string title, int day)
    {
        string date = new DateOnly(2026, 1, 1).AddDays(day % 300).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return $"---\ntitle: {title}\ndate: {date}\ndescription: Page {title}\n---\n{Body}";
    }

    /// <summary>
    ///     Creates a pipeline over the site.
    /// </summary>
    /// <returns>
    ///     The pipeline, which reads the site through <see cref="FileSystem"/>.
    /// </returns>
    internal ContentPipeline CreatePipeline()
    {
        return new ContentPipeline(this.Root, this.FileSystem);
    }

    /// <summary>
    ///     Creates a builder over the site, which logs nothing.
    /// </summary>
    /// <returns>
    ///     The builder, which writes the site below the output directory of <see cref="Options"/>.
    /// </returns>
    internal SiteBuilder CreateBuilder()
    {
        return new SiteBuilder(this.CreatePipeline(), this.Root, this.FileSystem, NullLogger<SiteBuilder>.Instance);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Directory.Delete(this.Root, recursive: true);
    }

    private void WriteSections(int sections, int posts)
    {
        string content = Path.Combine(this.Root, this.Options.ContentDirectory);

        Directory.CreateDirectory(content);
        WritePage(content, "index.md", "Home", 0);

        for (int section = 0; section < sections; section++)
        {
            string folder = Path.Combine(content, $"section-{section:D3}");

            Directory.CreateDirectory(folder);
            WritePage(folder, "index.md", $"Section {section}", section);

            for (int post = 0; post < posts; post++)
                WritePage(folder, $"post-{post:D3}.md", $"Post {section}-{post}", (section * posts) + post);
        }
    }

    private static void WritePage(string folder, string name, string title, int day)
    {
        File.WriteAllText(Path.Combine(folder, name), ComposePage(title, day));
    }
}
