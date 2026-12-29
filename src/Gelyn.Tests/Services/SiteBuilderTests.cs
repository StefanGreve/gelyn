using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

using Gelyn.Core;
using Gelyn.Core.Context;
using Gelyn.Diagnostics;
using Gelyn.Exceptions;
using Gelyn.Model;
using Gelyn.Model.Options;
using Gelyn.Services;
using Gelyn.Tests.Fixtures;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

using TUnit.Assertions.Enums;

namespace Gelyn.Tests.Services;

/// <summary>
///     Unit tests for the <see cref="SiteBuilder"/> class.
/// </summary>
[Category(Categories.Internal)]
public partial class SiteBuilderTests
{
    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";
    private static readonly XNamespace Sitemaps = "http://www.sitemaps.org/schemas/sitemap/0.9";

    #region BuildAsync Tests

    /// <summary>
    ///     Verifies that the landing page is reported before every other page, although pages are written
    ///     several at a time.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_LandingPage_IsReportedFirst()
    {
        // Arrange
        var fixture = ContentFixture.Create();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Pages.Count).IsEqualTo(6);
            await Assert.That(report.Pages[0]).IsEqualTo("index.html");
        }
    }

    /// <summary>
    ///     Verifies that a file which is not Markdown is copied to the mirrored output path with its text
    ///     intact, and reported apart from the pages that were rendered.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_MiscFile_IsCopiedToTheMirroredPath()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create()
            .WriteFile("robots.txt", "User-agent: *")
            .WriteFile("blog/notice.txt", "Archived.");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Copies)
                .IsEquivalentTo(["robots.txt", Path.Combine("blog", "notice.txt")]);

            await Assert.That(report.Pages.Count).IsEqualTo(6);

            await Assert.That(fixture.ReadOutput(Path.Combine(fixture.OutputRoot, "robots.txt")))
                .IsEqualTo("User-agent: *");

            await Assert.That(fixture.ReadOutput(Path.Combine(fixture.OutputRoot, "blog", "notice.txt")))
                .IsEqualTo("Archived.");
        }
    }

    /// <summary>
    ///     Verifies that a copy carries the last write time of its source, so that a deploy tool which compares
    ///     times still skips an unchanged file.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Copy_CarriesTheLastWriteTimeOfItsSource()
    {
        // Arrange
        var written = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        ContentFixture fixture = ContentFixture.Create().WriteFile("robots.txt", "User-agent: *");
        fixture.FileSystem.File.SetLastWriteTimeUtc(Path.Combine(fixture.ContentRoot, "robots.txt"), written);

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(fixture.FileSystem.File.GetLastWriteTimeUtc(Path.Combine(fixture.OutputRoot, "robots.txt"))).IsEqualTo(written);
    }

    /// <summary>
    ///     Verifies that a read-only source yields a writable copy, so that a second build can overwrite it,
    ///     while the source keeps the attribute its owner set.
    /// </summary>
    /// <remarks>
    ///     Driven against the real file system, because the operating system decides which attributes a copy
    ///     inherits.
    /// </remarks>
    [Test]
    [Category(Categories.Integration)]
    public async Task BuildAsync_Test_ReadOnlySource_LeavesTheCopyWritable()
    {
        // Arrange
        using DiskFixture fixture = DiskFixture.Create()
            .Write("index.md", "---\ntitle: Home\n---")
            .WriteReadOnly("logo.png", "png");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(File.GetAttributes(Path.Combine(fixture.OutputRoot, "logo.png")).HasFlag(FileAttributes.ReadOnly)).IsFalse();
            await Assert.That(File.GetAttributes(Path.Combine(fixture.ContentRoot, "logo.png")).HasFlag(FileAttributes.ReadOnly)).IsTrue();
        }
    }

    /// <summary>
    ///     Verifies that a binary file survives the copy byte for byte, which is what the copy buys over
    ///     reading the file as text and writing it back out.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_BinaryFile_IsCopiedByteForByte()
    {
        // Arrange
        byte[] expected = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0xFF];
        ContentFixture fixture = ContentFixture.Create().WriteBytes("logo.png", expected);

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        byte[] actual = await fixture.FileSystem.File
            .ReadAllBytesAsync(Path.Combine(fixture.OutputRoot, "logo.png"), CancellationToken.None);

        await Assert.That(actual).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    /// <summary>
    ///     Verifies that a page links every stylesheet that applies to it, in the order the cascade requires,
    ///     and that a page above them links only what applies at its own level.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_StylesheetLinks_AreEmittedOutermostFirst()
    {
        // Arrange
        var fixture = ContentFixture.CreateStyled();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ReadStylesheets(fixture, "index.html")).IsEqualTo("/styles.css");

            await Assert.That(ReadStylesheets(fixture, Path.Combine("blog", "2026", "index.html")))
                .IsEqualTo("/styles.css,/blog/blog.css,/blog/2026/year.css");
        }
    }

    /// <summary>
    ///     Verifies that a page emits one deferred tag per script that applies to it, in the order the cascade
    ///     requires, and that a page above them emits only what applies at its own level.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_ScriptTags_AreDeferredAndOutermostFirst()
    {
        // Arrange
        var fixture = ContentFixture.CreateScripted();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ReadScripts(fixture, "index.html")).IsEqualTo("/app.js");

            await Assert.That(ReadScripts(fixture, Path.Combine("blog", "2026", "index.html")))
                .IsEqualTo("/app.js,/blog/blog.js,/blog/2026/year.js");

            await Assert.That(ReadPage(fixture, "index.html")).Contains("""<script defer src="/app.js">""");
        }
    }

    /// <summary>
    ///     Verifies that a script is published alongside the pages loading it, which the copy loop has to
    ///     cover for the tags to resolve to anything.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Script_IsCopiedBesideThePagesThatLoadIt()
    {
        // Arrange
        var fixture = ContentFixture.CreateScripted();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Copies).IsEquivalentTo([
                "app.js",
                Path.Combine("blog", "blog.js"),
                Path.Combine("blog", "2026", "year.js"),
            ]);

            await Assert.That(fixture.ReadOutput(Path.Combine(fixture.OutputRoot, "app.js")))
                .IsEqualTo("globalThis.app = 1");
        }
    }

    /// <summary>
    ///     Verifies that a page enabling math rendering loads the KaTeX stylesheet, the library and the
    ///     auto-render extension that activates it.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_MathRenderer_IsLoadedByThePageThatEnablesIt()
    {
        // Arrange
        var fixture = ContentFixture.CreateMathematical();
        string katex = Package("katex", fixture.Options.KaTeXVersion);

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string page = Path.Combine("blog", "index.html");

        using (Assert.Multiple())
        {
            await Assert.That(ReadMathAssets(fixture, page))
                .IsEqualTo($"{katex}/katex.min.css,{katex}/katex.min.js,{katex}/contrib/auto-render.min.js");

            await Assert.That(ReadPage(fixture, page))
                .Contains("""onload="renderMathInElement(document.body);"></script>""");
        }
    }

    /// <summary>
    ///     Verifies that math rendering applies to the page declaring it alone, neither to the pages beside it
    ///     nor to the pages below it.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_MathRenderer_IsInheritedByNoPage()
    {
        // Arrange
        var fixture = ContentFixture.CreateMathematical();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ReadMathAssets(fixture, "index.html")).IsEmpty();
            await Assert.That(ReadMathAssets(fixture, Path.Combine("blog", "hello.html"))).IsEmpty();
            await Assert.That(ReadMathAssets(fixture, Path.Combine("blog", "2026", "index.html"))).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that the configured version is the one requested, so that a newer KaTeX needs no new build
    ///     of the tool.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_MathRenderer_RequestsTheConfiguredVersion()
    {
        // Arrange
        var fixture = ContentFixture.CreateMathematical();
        fixture.Options.KaTeXVersion = "1.2.3";

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(ReadMathAssets(fixture, Path.Combine("blog", "index.html")))
            .DoesNotContain("0.19.0")
            .And.StartsWith(Package("katex", "1.2.3"));
    }

    /// <summary>
    ///     Verifies that the math renderer precedes the resources the content tree supplies, so that a
    ///     stylesheet of the author's overrides KaTeX and a script of the author's runs once it has loaded.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_MathRenderer_PrecedesTheCascadedResources()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateMathematical()
            .WriteFile("styles.css", "body{margin:0}")
            .WriteFile("app.js", "globalThis.app = 1");

        string katex = Package("katex", fixture.Options.KaTeXVersion);

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string page = Path.Combine("blog", "index.html");

        using (Assert.Multiple())
        {
            await Assert.That(ReadStylesheets(fixture, page)).IsEqualTo($"{katex}/katex.min.css,/styles.css");
            await Assert.That(ReadScripts(fixture, page)).IsEqualTo($"{katex}/katex.min.js,/app.js");
        }
    }

    /// <summary>
    ///     Verifies that a page enabling diagram rendering imports Mermaid as a module and initializes it.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_DiagramRenderer_IsLoadedByThePageThatEnablesIt()
    {
        // Arrange
        var fixture = ContentFixture.CreateDiagrammatic();
        string mermaid = Package("mermaid", fixture.Options.MermaidVersion);

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string page = Path.Combine("blog", "index.html");

        using (Assert.Multiple())
        {
            await Assert.That(ReadDiagramImport(fixture, page)).IsEqualTo($"{mermaid}/mermaid.esm.min.mjs");

            await Assert.That(ReadPage(fixture, page))
                .Contains("""<script type="module">""")
                .And.Contains("mermaid.initialize({ startOnLoad: true });");
        }
    }

    /// <summary>
    ///     Verifies that the renderer reaches the window and precedes the resources the content tree supplies,
    ///     so that a script of the author's configures Mermaid before it draws on the load event.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_DiagramRenderer_PrecedesTheCascadedResources()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateDiagrammatic()
            .WriteFile("app.js", "globalThis.app = 1");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string markup = ReadPage(fixture, Path.Combine("blog", "index.html"));

        using (Assert.Multiple())
        {
            await Assert.That(markup).Contains("window.mermaid = mermaid;");

            await Assert.That(markup.IndexOf("window.mermaid = mermaid;", StringComparison.Ordinal))
                .IsLessThan(markup.IndexOf("/app.js", StringComparison.Ordinal));
        }
    }

    /// <summary>
    ///     Verifies that diagram rendering applies to the page declaring it alone, neither to the pages beside
    ///     it nor to the pages below it.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_DiagramRenderer_IsInheritedByNoPage()
    {
        // Arrange
        var fixture = ContentFixture.CreateDiagrammatic();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ReadDiagramImport(fixture, "index.html")).IsNull();
            await Assert.That(ReadDiagramImport(fixture, Path.Combine("blog", "hello.html"))).IsNull();
            await Assert.That(ReadDiagramImport(fixture, Path.Combine("blog", "2026", "index.html"))).IsNull();
        }
    }

    /// <summary>
    ///     Verifies that the configured version is the one imported, so that a newer Mermaid needs no new build
    ///     of the tool.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_DiagramRenderer_RequestsTheConfiguredVersion()
    {
        // Arrange
        var fixture = ContentFixture.CreateDiagrammatic();
        fixture.Options.MermaidVersion = "11.0.0";

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(ReadDiagramImport(fixture, Path.Combine("blog", "index.html")))
            .IsEqualTo($"{Package("mermaid", "11.0.0")}/mermaid.esm.min.mjs");
    }

    /// <summary>
    ///     Verifies that a page enabling syntax highlighting imports Shiki as a module, highlights with the
    ///     JavaScript engine and leaves the colors to the stylesheet.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Highlighter_IsLoadedByThePageThatEnablesIt()
    {
        // Arrange
        var fixture = ContentFixture.CreateHighlighted();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string page = Path.Combine("blog", "index.html");

        using (Assert.Multiple())
        {
            await Assert.That(ReadHighlighterImport(fixture, page)).IsEqualTo(Module("shiki", fixture.Options.ShikiVersion));

            await Assert.That(ReadPage(fixture, page))
                .Contains("""<script type="module">""")
                .And.Contains("engine: createJavaScriptRegexEngine()")
                .And.Contains("defaultColor: false");
        }
    }

    /// <summary>
    ///     Verifies that the highlighter precedes the resources the content tree supplies, so that it starts
    ///     before any script of the author's runs.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Highlighter_PrecedesTheCascadedResources()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateHighlighted()
            .WriteFile("app.js", "globalThis.app = 1");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string markup = ReadPage(fixture, Path.Combine("blog", "index.html"));

        int shiki = markup.IndexOf("/shiki@", StringComparison.Ordinal);
        int app = markup.IndexOf("/app.js", StringComparison.Ordinal);

        using (Assert.Multiple())
        {
            await Assert.That(shiki).IsGreaterThanOrEqualTo(0);
            await Assert.That(app).IsGreaterThan(shiki);
        }
    }

    /// <summary>
    ///     Verifies that syntax highlighting applies to the page declaring it alone, neither to the pages
    ///     beside it nor to the pages below it.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Highlighter_IsInheritedByNoPage()
    {
        // Arrange
        var fixture = ContentFixture.CreateHighlighted();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ReadHighlighterImport(fixture, "index.html")).IsNull();
            await Assert.That(ReadHighlighterImport(fixture, Path.Combine("blog", "hello.html"))).IsNull();
            await Assert.That(ReadHighlighterImport(fixture, Path.Combine("blog", "2026", "index.html"))).IsNull();
        }
    }

    /// <summary>
    ///     Verifies that the configured version is the one imported, so that a newer Shiki needs no new build
    ///     of the tool.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Highlighter_RequestsTheConfiguredVersion()
    {
        // Arrange
        var fixture = ContentFixture.CreateHighlighted();
        fixture.Options.ShikiVersion = "1.2.3";

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(ReadHighlighterImport(fixture, Path.Combine("blog", "index.html")))
            .IsEqualTo(Module("shiki", "1.2.3"));
    }

    /// <summary>
    ///     Verifies that each renderer answers to its own key, so that a page carrying math pays nothing for
    ///     diagrams or highlighting, and the same for the other two.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Renderers_AreEnabledIndependently()
    {
        // Arrange
        var mathematical = ContentFixture.CreateMathematical();
        var diagrammatic = ContentFixture.CreateDiagrammatic();
        var highlighted = ContentFixture.CreateHighlighted();
        string page = Path.Combine("blog", "index.html");

        // Act
        await mathematical.Builder.BuildAsync(mathematical.Options, CancellationToken.None);
        await diagrammatic.Builder.BuildAsync(diagrammatic.Options, CancellationToken.None);
        await highlighted.Builder.BuildAsync(highlighted.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ReadDiagramImport(mathematical, page)).IsNull();
            await Assert.That(ReadHighlighterImport(mathematical, page)).IsNull();
            await Assert.That(ReadMathAssets(diagrammatic, page)).IsEmpty();
            await Assert.That(ReadHighlighterImport(diagrammatic, page)).IsNull();
            await Assert.That(ReadMathAssets(highlighted, page)).IsEmpty();
            await Assert.That(ReadDiagramImport(highlighted, page)).IsNull();
        }
    }

    /// <summary>
    ///     Verifies that a stylesheet is published alongside the pages linking it, which the copy loop has to
    ///     cover for the links to resolve to anything.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Stylesheet_IsCopiedBesideThePagesThatLinkIt()
    {
        // Arrange
        var fixture = ContentFixture.CreateStyled();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Copies).IsEquivalentTo([
                "styles.css",
                Path.Combine("blog", "blog.css"),
                Path.Combine("blog", "2026", "year.css"),
            ]);

            await Assert.That(fixture.ReadOutput(Path.Combine(fixture.OutputRoot, "styles.css")))
                .IsEqualTo("body{margin:0}");
        }
    }

    /// <summary>
    ///     Verifies that the navigation links the landing page, every root-level page and the index of
    ///     each top-level section, that nothing nested more deeply is linked, and that the landing page
    ///     comes first.
    /// </summary>
    /// <remarks>
    ///     Asserted against the rendered markup because the render context never leaves
    ///     <see cref="SiteBuilder"/>: the layout is a static class, so there is no seam through which the
    ///     navigation could be observed directly. The order matters because the header reads the first
    ///     entry to link the site title.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Navigation_LinksTopLevelPagesOnly()
    {
        // Arrange
        var fixture = ContentFixture.Create();
        string[] expected = ["/index.html", "/about.html", "/blog/index.html"];

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(fixture.EnumerateOutput().Count()).IsEqualTo(6);

        foreach (string page in fixture.EnumerateOutput())
        {
            string[] navigation = [.. ReadNavigation(fixture, page)];

            using (Assert.Multiple())
            {
                await Assert.That(navigation).IsEquivalentTo(expected);
                await Assert.That(navigation[0]).IsEqualTo("/index.html");
            }
        }
    }

    /// <summary>
    ///     Verifies that the banner names the landing page after the site and every other entry after its page, so
    ///     that the configured title labels the banner on every page.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Navigation_NamesTheLandingPageAfterTheSite()
    {
        // Arrange
        var fixture = ContentFixture.Create();
        fixture.Options.Title = "My Notebook";
        string[] expected = ["My Notebook", "About", "Blog"];

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(fixture.EnumerateOutput().Count()).IsEqualTo(6);

        foreach (string page in fixture.EnumerateOutput())
        {
            await Assert.That(ReadNavigationTitles(fixture, page)).IsEquivalentTo(expected, CollectionOrdering.Matching);
        }
    }

    /// <summary>
    ///     Verifies that the navigation orders its entries by their declared navigation order, lower values first
    ///     and a page declaring none at 0, that entries of equal order keep the order of the scan, and that a
    ///     section can move ahead of the root-level pages.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Navigation_FollowsTheDeclaredOrderAndThenTheScan()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .Write("about.md", "About")
            .WriteFile("usage.md", string.Join(Environment.NewLine, "---", "title: Usage", "navigationOrder: -1", "---"))
            .WriteFile("development.md", string.Join(Environment.NewLine, "---", "title: Development", "navigationOrder: 1", "---"))
            .WriteFile("configuration.md", string.Join(Environment.NewLine, "---", "title: Configuration", "navigationOrder: 1", "---"))
            .WriteFile("blog/index.md", string.Join(Environment.NewLine, "---", "title: Blog", "navigationOrder: -2", "---"))
            .WriteFile("blog/post.md", string.Join(Environment.NewLine, "---", "title: Post", "navigationOrder: -3", "---"));

        string[] expected = ["/index.html", "/blog/index.html", "/usage.html", "/about.html", "/configuration.html", "/development.html"];

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string[] navigation = [.. ReadNavigation(fixture, Path.Combine(fixture.OutputRoot, "index.html"))];

        using (Assert.Multiple())
        {
            await Assert.That(navigation).IsEquivalentTo(expected, CollectionOrdering.Matching);
            await Assert.That(Reports(fixture, EventIds.FRONT_MATTER_VALUE_IGNORED)).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that a navigation order declared by the landing page is reported at its line and ignored, so
    ///     that the landing page stays the first entry, which the banner labels with the site title.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_NavigationOrderOfTheLandingPage_IsReportedAndIgnored()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteFile("index.md", string.Join(Environment.NewLine, "---", "title: Home", "navigationOrder: 5", "---"))
            .WriteFile("about.md", string.Join(Environment.NewLine, "---", "title: About", "navigationOrder: 1", "---"));

        string source = Path.Combine(fixture.ContentRoot, "index.md");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        FakeLogRecord warning = Reported(fixture, EventIds.FRONT_MATTER_VALUE_IGNORED);
        string[] navigation = [.. ReadNavigation(fixture, Path.Combine(fixture.OutputRoot, "index.html"))];

        using (Assert.Multiple())
        {
            await Assert.That(warning.GetStructuredStateValue("Key")).IsEqualTo("navigationOrder");
            await Assert.That(warning.GetStructuredStateValue("Line")).IsEqualTo("3");
            await Assert.That(warning.GetStructuredStateValue("Path")).IsEqualTo(source);
            await Assert.That(warning.GetStructuredStateValue("Reason")).IsEqualTo("the landing page always comes first in the navigation");
            await Assert.That(navigation).IsEquivalentTo(["/index.html", "/about.html"], CollectionOrdering.Matching);
        }
    }

    #endregion // BuildAsync Tests

    #region Comments Tests

    /// <summary>
    ///     Verifies that a page enabling comments on a site configuring a backend carries the thread.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Comments_AreRenderedByThePageThatEnablesThem()
    {
        // Arrange
        var fixture = ContentFixture.CreateCommented();
        fixture.Options.Giscus = Commented();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(ReadPage(fixture, Path.Combine("blog", "index.html")))
            .Contains("""<section class="giscus" aria-label="Comments">""")
            .And.Matches(GiscusScript());
    }

    /// <summary>
    ///     Verifies that the thread follows the content and precedes the footer, outside <c>main</c>.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Comments_FollowTheContent()
    {
        // Arrange
        var fixture = ContentFixture.CreateCommented();
        fixture.Options.Giscus = Commented();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string markup = ReadPage(fixture, Path.Combine("blog", "index.html"));
        int script = GiscusScript().Match(markup).Index;

        using (Assert.Multiple())
        {
            await Assert.That(script).IsGreaterThan(markup.IndexOf("</main>", StringComparison.Ordinal));
            await Assert.That(script).IsLessThan(markup.LastIndexOf("<hr />", StringComparison.Ordinal));
        }
    }

    /// <summary>
    ///     Verifies that the flag applies to the page declaring it alone, reaching neither a sibling nor a page
    ///     below it.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Comments_AreInheritedByNoPage()
    {
        // Arrange
        var fixture = ContentFixture.CreateCommented();
        fixture.Options.Giscus = Commented();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string[] pages = ["index.html", Path.Combine("blog", "hello.html"), Path.Combine("blog", "2026", "index.html")];

        using (Assert.Multiple())
        {
            foreach (string page in pages)
                await Assert.That(ReadPage(fixture, page)).DoesNotMatch(GiscusScript());
        }
    }

    /// <summary>
    ///     Verifies that a page enabling comments on a site configuring no backend renders nothing at all.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Comments_AreSilentWithoutConfiguration()
    {
        // Arrange
        var fixture = ContentFixture.CreateCommented();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(fixture.EnumerateOutput().Count()).IsEqualTo(4);

            foreach (string page in fixture.EnumerateOutput())
            {
                await Assert.That(fixture.ReadOutput(page))
                    .DoesNotMatch(GiscusScript())
                    .And.DoesNotContain("class=\"giscus\"");
            }
        }
    }

    #endregion // Comments Tests

    #region Shared Fragment Tests

    /// <summary>
    ///     Verifies that every page marks its own navigation entry as current and no other, and that a page the
    ///     navigation leaves out marks none at all.
    /// </summary>
    /// <remarks>
    ///     The banner is rendered once per variant and not once per page, so this is what prevents one
    ///     page's current entry from being served to the rest of the site.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Header_MarksTheCurrentPageOnly()
    {
        // Arrange
        var fixture = ContentFixture.Create();
        string nested = fixture.FileSystem.Path.Combine("blog", "hello.html");
        string section = fixture.FileSystem.Path.Combine("blog", "index.html");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(CurrentEntry(fixture, "index.html")).IsEqualTo("/index.html");
            await Assert.That(CurrentEntry(fixture, "about.html")).IsEqualTo("/about.html");
            await Assert.That(CurrentEntry(fixture, section)).IsEqualTo("/blog/index.html");
            await Assert.That(CurrentEntry(fixture, nested)).IsNull();
        }
    }

    /// <summary>
    ///     Verifies that a page's footer carries the date that page declares, and that a page declaring none
    ///     carries no date at all, never one taken from elsewhere.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Footer_CarriesThePageDate()
    {
        // Arrange
        var fixture = ContentFixture.CreateDated();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string undated = ReadFooter(fixture, Path.Combine("blog", "hello.html"));

        using (Assert.Multiple())
        {
            await Assert.That(ReadFooter(fixture, "index.html"))
                .Contains("""last revised <time datetime="2026-02-01">Feb 1, 2026</time>""");
            await Assert.That(ReadFooter(fixture, Path.Combine("blog", "index.html")))
                .Contains("""last revised <time datetime="2026-03-15">Mar 15, 2026</time>""");
            await Assert.That(undated).Contains("Built with Gelyn");
            await Assert.That(undated).DoesNotContain("last revised");
        }
    }

    /// <summary>
    ///     Verifies that a page declaring a revision dates its footer and its listing from different dates:
    ///     the footer from the revision, the table of documents from the publication.
    /// </summary>
    /// <remarks>
    ///     The one case that tells the two dates apart end to end. Every other page in the suite declares a
    ///     publication date alone, where the fallback makes the two indistinguishable.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Revision_DatesTheFooterAndNotTheListing()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteDated("index.md", "Home", "2026-01-01", "[TOD]")
            .WriteRevised("about.md", "About", "2026-02-01", "2026-08-20");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ReadFooter(fixture, "about.html"))
                .Contains("""last revised <time datetime="2026-08-20">Aug 20, 2026</time>""");

            await Assert.That(ReadTable(fixture, "index.html"))
                .Contains("""<time datetime="2026-02-01">2026-02-01</time>""")
                .And.DoesNotContain("2026-08-20");
        }
    }

    /// <summary>
    ///     Verifies that two pages declaring the same date carry the same footer while pages declaring
    ///     different dates do not, so the footer varies by the declared date and by nothing else.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Footer_VariesByDateAlone()
    {
        // Arrange
        var fixture = ContentFixture.CreateDated();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string home = ReadFooter(fixture, "index.html");
        string about = ReadFooter(fixture, "about.html");
        string section = ReadFooter(fixture, Path.Combine("blog", "index.html"));
        string undated = ReadFooter(fixture, Path.Combine("blog", "hello.html"));

        string[] footers = [home, about, section, undated];

        using (Assert.Multiple())
        {
            await Assert.That(about).IsEqualTo(home);
            await Assert.That(footers.Distinct().Count()).IsEqualTo(3);
        }
    }

    /// <summary>
    ///     Verifies that a configured footer link lands in the footer of a dated and of an undated page,
    ///     which are rendered once each and so cannot share the link by way of the same cached footer.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_FooterLink_LandsInEveryFooter()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateDated()
            .WithFooterLinks(new FooterLink { Label = "GitHub", Url = new Uri("https://github.com/octocat") });

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        const string anchor = """<li><a href="https://github.com/octocat">GitHub</a></li>""";

        using (Assert.Multiple())
        {
            await Assert.That(ReadFooter(fixture, "index.html")).Contains(anchor);
            await Assert.That(ReadFooter(fixture, Path.Combine("blog", "hello.html"))).Contains(anchor);
        }
    }

    /// <summary>
    ///     Verifies that the banner precedes the content and the footer follows it.
    /// </summary>
    /// <remarks>
    ///     Both fragments are arguments now, so the layout can no longer guarantee their order by construction:
    ///     passing them the wrong way round compiles and produces a document that is still well formed.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_SharedFragments_SurroundTheContent()
    {
        // Arrange
        var fixture = ContentFixture.Create();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string html = ReadPage(fixture, "index.html");

        int header = html.IndexOf("<header>", StringComparison.Ordinal);
        int main = html.IndexOf("<main>", StringComparison.Ordinal);
        int footer = html.IndexOf("<footer>", StringComparison.Ordinal);

        using (Assert.Multiple())
        {
            await Assert.That(header).IsGreaterThanOrEqualTo(0);
            await Assert.That(main).IsGreaterThan(header);
            await Assert.That(footer).IsGreaterThan(main);
        }
    }

    #endregion // Shared Fragment Tests

    #region Table Of Documents Tests

    /// <summary>
    ///     Verifies that a marker is replaced by a table listing the marker's own directory, newest first,
    ///     with nothing of the marker left behind.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Marker_IsReplacedByTheTable()
    {
        // Arrange
        var fixture = ContentFixture.CreateTabulated();
        string section = Path.Combine("blog", "index.html");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(TableLinks(fixture, section))
                .IsEqualTo("/blog/2026/index.html,/blog/hello.html");

            await Assert.That(ReadPage(fixture, section)).DoesNotContain("[TOD]");
        }
    }

    /// <summary>
    ///     Verifies that a page carrying two markers gets the same table at both, with nothing of either marker
    ///     left behind.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_TwoMarkers_GetTheSameTableTwice()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteDated("index.md", "Home", "2026-01-01", "[TOD]\n\nBetween\n\n[TOD]")
            .WriteDated("post.md", "Post", "2026-02-01");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string page = ReadPage(fixture, "index.html");
        const string opening = """<nav aria-label="documents">""";
        int first = page.IndexOf(opening, StringComparison.Ordinal);
        int second = page.IndexOf(opening, first + 1, StringComparison.Ordinal);

        using (Assert.Multiple())
        {
            await Assert.That(second).IsGreaterThan(first);
            await Assert.That(TableAt(page, second)).IsEqualTo(TableAt(page, first));
            await Assert.That(TableAt(page, first)).Contains("/post.html");
            await Assert.That(page).DoesNotContain("[TOD]");
        }
    }

    /// <summary>
    ///     Verifies that an index one directory below the marker is marked as a folder while every entry
    ///     beside the marker is marked as a file, which is the only automated check the theme rules have.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_NestedIndex_IsMarkedAsAFolder()
    {
        // Arrange
        var fixture = ContentFixture.CreateTabulated();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(TableTypes(fixture, Path.Combine("blog", "index.html")))
            .IsEqualTo("folder,file");
    }

    /// <summary>
    ///     Verifies that a marker on one page leaves every other page of the site byte for byte as it was.
    /// </summary>
    /// <remarks>
    ///     The substitution runs during compose, which every page passes through, so this is what keeps one
    ///     page's table from reaching the rest of the site.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_PagesWithoutAMarker_AreUnchanged()
    {
        // Arrange
        var marked = ContentFixture.CreateTabulated();
        ContentFixture plain = ContentFixture.CreateTabulated().WriteDated("blog/index.md", "Blog", "2026-02-01");
        string section = Path.Combine("blog", "index.html");

        string[] others =
        [
            "index.html",
            "about.html",
            Path.Combine("blog", "hello.html"),
            Path.Combine("blog", "draft.html"),
            Path.Combine("blog", "2026", "index.html"),
            Path.Combine("blog", "2026", "retro.html"),
            Path.Combine("blogs", "other.html"),
        ];

        // Act
        await marked.Builder.BuildAsync(marked.Options, CancellationToken.None);
        await plain.Builder.BuildAsync(plain.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            foreach (string path in others)
                await Assert.That(ReadPage(marked, path)).IsEqualTo(ReadPage(plain, path));

            // Without this the test would pass just as well on a build that substituted nothing anywhere.
            await Assert.That(ReadPage(marked, section)).IsNotEqualTo(ReadPage(plain, section));
        }
    }

    /// <summary>
    ///     Verifies that a marker written inside a fenced block or a code span is left alone while a real
    ///     marker on the same page is still expanded.
    /// </summary>
    /// <remarks>
    ///     The whole choice of matching the rendered HTML rests on this: Markdig escapes the brackets of both
    ///     forms, so a marker shown as an example in the documentation cannot be substituted.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_EscapedMarker_IsLeftAlone()
    {
        // Arrange
        string body = string.Join(
            Environment.NewLine,
            "[TOD]",
            string.Empty,
            "An inline `[TOD]` stays code.",
            string.Empty,
            "```",
            "[TOD]",
            "```");

        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteDated("index.md", "Home", "2026-01-01", body)
            .WriteDated("about.md", "About", "2026-01-15");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string html = ReadPage(fixture, "index.html");

        using (Assert.Multiple())
        {
            await Assert.That(TableLinks(fixture, "index.html")).IsEqualTo("/about.html");
            await Assert.That(html).Contains("<code>[TOD]</code>");
            await Assert.That(html).Contains("<pre><code>[TOD]");
        }
    }

    #endregion // Table Of Documents Tests

    #region Canonical Tests

    /// <summary>
    ///     Verifies that each page states its own absolute address once a base URL is configured, and that the
    ///     address agrees with the path prefix the same base URL puts on every link.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Canonical_AddressesEachPageAbsolutely()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().WithBaseUrl("https://example.com/gelyn/docs");
        string deep = fixture.FileSystem.Path.Combine("blog", "2026", "q3", "deep.html");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ReadCanonical(fixture, "index.html"))
                .IsEqualTo("https://example.com/gelyn/docs/index.html");

            await Assert.That(ReadCanonical(fixture, deep))
                .IsEqualTo("https://example.com/gelyn/docs/blog/2026/q3/deep.html");
        }
    }

    /// <summary>
    ///     Verifies that no page states a canonical address when no base URL is configured, because a relative
    ///     one carries no meaning and a guessed one would be worse than none.
    /// </summary>
    /// <remarks>
    ///     The count is pinned before the loop, because an empty output would satisfy the loop on its own.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Canonical_IsOmittedWithoutABaseUrl()
    {
        // Arrange
        var fixture = ContentFixture.Create();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(fixture.EnumerateOutput().Count()).IsEqualTo(6);

            foreach (string page in fixture.EnumerateOutput())
                await Assert.That(Canonical(fixture.ReadOutput(page))).IsNull();
        }
    }

    #endregion // Canonical Tests

    #region Feed Tests

    /// <summary>
    ///     Verifies that the feed is written beside the pages, carries the pages that opt into it newest
    ///     first, and is reported apart from them.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Feed_PublishesThePagesThatOptIn()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithFeed();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).IsEquivalentTo(["feed.xml"]);
            await Assert.That(fixture.OutputHolds("feed.xml")).IsTrue();
            await Assert.That(EntryTitles(fixture)).IsEqualTo("Later,Hello");

            await Assert.That(EntryLinks(fixture))
                .IsEqualTo("https://example.com/blog/later.html,https://example.com/blog/hello.html");
        }
    }

    /// <summary>
    ///     Verifies that the feed is counted among the files the build produced, so that the total the command
    ///     prints accounts for the output no source stands behind.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Feed_IsCountedAmongTheFilesWritten()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithFeed();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        int written = report.Pages.Count + report.Generated.Count;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Pages.Count).IsEqualTo(5);
            await Assert.That(report.FileCount).IsEqualTo(written);
            await Assert.That(Count(fixture, EventIds.WRITE_COMPLETED, "FileCount")).IsEqualTo(written);
            await Assert.That(Count(fixture, EventIds.BUILD_COMPLETED, "FileCount")).IsEqualTo(written);
        }
    }

    /// <summary>
    ///     Verifies that a page opting into the feed produces nothing while the setting is off, which is the
    ///     default, and that the build says nothing about it either.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Feed_IsNotWrittenWhileTheSettingIsOff()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished().WithBaseUrl("https://example.com");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).IsEmpty();
            await Assert.That(fixture.OutputHolds("feed.xml")).IsFalse();
            await Assert.That(Warnings(fixture)).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that a feed asked for without a base URL is skipped with one warning naming that reason,
    ///     and that the build still succeeds, because the workflows supply the base URL per run.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Feed_IsSkippedWithoutABaseUrl()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished().WithFeed();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).IsEmpty();
            await Assert.That(fixture.OutputHolds("feed.xml")).IsFalse();
            await Assert.That(report.Pages.Count).IsEqualTo(5);

            await Assert.That(Reported(fixture, EventIds.FEED_SKIPPED_WITHOUT_BASE_URL).Level)
                .IsEqualTo(LogLevel.Warning);

            // The missing origin is what the author fixes, so the pages are not worth a warning of their own.
            await Assert.That(Reports(fixture, EventIds.FEED_ENTRY_SKIPPED)).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that a feed no page opts into is skipped with one warning naming that reason, which is the
    ///     other way the feature produces nothing while it is switched on.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Feed_IsSkippedWhenNoPageOptsIn()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateDated()
            .WithBaseUrl("https://example.com")
            .WithFeed();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).IsEmpty();
            await Assert.That(fixture.OutputHolds("feed.xml")).IsFalse();

            await Assert.That(Reported(fixture, EventIds.FEED_SKIPPED_WITHOUT_ENTRIES).Level)
                .IsEqualTo(LogLevel.Warning);
        }
    }

    /// <summary>
    ///     Verifies that a page opting into the feed without declaring a date is named by a warning of its
    ///     own, and left out of the feed the pages beside it still fill.
    /// </summary>
    /// <remarks>
    ///     The warning names the source file and not the generated one, because the declaration is edited
    ///     there. It is the only reason <see cref="Gelyn.Model.ContentPage"/> carries a source path at all.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Feed_WarnsAboutAPageDeclaringNoDate()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithFeed();

        string source = Path.Combine(fixture.ContentRoot, "blog", "draft.md");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        FakeLogRecord warning = Reported(fixture, EventIds.FEED_ENTRY_SKIPPED);

        using (Assert.Multiple())
        {
            await Assert.That(warning.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(warning.GetStructuredStateValue("Path")).IsEqualTo(source);
            await Assert.That(EntryTitles(fixture)).DoesNotContain("Draft");
        }
    }

    /// <summary>
    ///     Verifies that the feed survives the build that follows the one writing it, which no source
    ///     accounts for and the prune would otherwise delete.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Feed_SurvivesTheNextBuild()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithFeed();

        BuildReport first = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        string before = ReadFeed(fixture);

        // Act
        BuildReport second = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(second.Removed).IsEmpty();
            await Assert.That(second.Generated).IsEquivalentTo(first.Generated);
            await Assert.That(fixture.OutputHolds("feed.xml")).IsTrue();

            // Dated from the newest entry and never from the clock, which is what keeps the bytes identical.
            await Assert.That(ReadFeed(fixture)).IsEqualTo(before);
        }
    }

    /// <summary>
    ///     Verifies that a feed left behind by a build that had the setting on is deleted once it is off,
    ///     because the seam exempts the output the build generated and not whatever happens to carry the name.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Feed_IsRemovedOnceTheSettingIsOff()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithFeed();

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.Options.EnableFeed = false;

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed).IsEquivalentTo(["feed.xml"]);
            await Assert.That(fixture.OutputHolds("feed.xml")).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that a root file named like the feed, in any case, stops the build while the feed is on, since
    ///     both would publish one path and a disk that ignores case would let the copy overwrite the feed.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_RootFileNamedLikeTheFeed_StopsTheBuild()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithFeed()
            .WriteFile("Feed.xml", "<feed/>");

        // Act and Assert
        await Assert.That(async () => { await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None); })
            .ThrowsExactly<BuildException>()
            .WithMessageContaining("and the generated feed both publish 'feed.xml'");
    }

    /// <summary>
    ///     Verifies that a root file named like the feed is copied while the feed is off, which is how a site
    ///     publishes a feed of its own.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_RootFileNamedLikeTheFeed_IsCopiedWhileTheFeedIsOff()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WriteFile("feed.xml", "<feed/>");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Copies).IsEquivalentTo(["feed.xml"]);
            await Assert.That(fixture.ReadOutput(Path.Combine(fixture.OutputRoot, "feed.xml"))).IsEqualTo("<feed/>");
        }
    }

    #endregion // Feed Tests

    #region Sitemap Tests

    /// <summary>
    ///     Verifies that the sitemap is written beside the pages, lists every one of them, and is reported
    ///     apart from them.
    /// </summary>
    /// <remarks>
    ///     The fixture is the one the feed tests use, so the same tree that publishes two of its five pages
    ///     puts all five here. No front matter key decides membership, and a draft is listed like the rest.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Sitemap_ListsEveryPage()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithSitemap();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).IsEquivalentTo(["sitemap.xml"]);
            await Assert.That(fixture.OutputHolds("sitemap.xml")).IsTrue();

            await Assert.That(SitemapLocations(fixture)).IsEquivalentTo([
                "https://example.com/index.html",
                "https://example.com/blog/index.html",
                "https://example.com/blog/hello.html",
                "https://example.com/blog/later.html",
                "https://example.com/blog/draft.html",
            ]);
        }
    }

    /// <summary>
    ///     Verifies that each page is dated from its revision, and that the one page declaring neither date
    ///     is listed without the element.
    /// </summary>
    /// <remarks>
    ///     What <see cref="Gelyn.Tests.Core.SitemapTests"/> assumes of the mapper, confirmed against it: a
    ///     page published and never corrected dates from its publication, so four of the five carry a date.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Sitemap_DatesEachPageFromItsRevision()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithSitemap();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(SitemapRevisions(fixture))
            .IsEquivalentTo(["2026-01-01", "2026-02-01", "2026-03-01", "2026-04-01"]);
    }

    /// <summary>
    ///     Verifies that every location agrees with the canonical link of the page it stands for, because a
    ///     sitemap disagreeing with the canonical tag is the standard way to report one page as two.
    /// </summary>
    /// <remarks>
    ///     The base URL carries a path, which is the case that catches a prefix applied twice in one of the
    ///     two places and once in the other.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Sitemap_AgreesWithTheCanonicalLinks()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com/gelyn/docs")
            .WithSitemap();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string[] canonical = [.. report.Pages.Select(page => ReadCanonical(fixture, page) ?? string.Empty)];

        await Assert.That(SitemapLocations(fixture)).IsEquivalentTo(canonical);
    }

    /// <summary>
    ///     Verifies that the sitemap is counted among the files the build produced, so that the total the
    ///     command prints accounts for the output no source stands behind.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Sitemap_IsCountedAmongTheFilesWritten()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithSitemap();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        int written = report.Pages.Count + report.Generated.Count;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Pages.Count).IsEqualTo(5);
            await Assert.That(report.FileCount).IsEqualTo(written);
            await Assert.That(Count(fixture, EventIds.WRITE_COMPLETED, "FileCount")).IsEqualTo(written);
            await Assert.That(Count(fixture, EventIds.BUILD_COMPLETED, "FileCount")).IsEqualTo(written);
        }
    }

    /// <summary>
    ///     Verifies that nothing is written while the setting is off, which is the default, and that the
    ///     build says nothing about it either.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Sitemap_IsNotWrittenWhileTheSettingIsOff()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished().WithBaseUrl("https://example.com");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).IsEmpty();
            await Assert.That(fixture.OutputHolds("sitemap.xml")).IsFalse();
            await Assert.That(Warnings(fixture)).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that a sitemap asked for without a base URL is skipped with one warning naming that
    ///     reason, and that the build still succeeds, because the workflows supply the base URL per run.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Sitemap_IsSkippedWithoutABaseUrl()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished().WithSitemap();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).IsEmpty();
            await Assert.That(fixture.OutputHolds("sitemap.xml")).IsFalse();
            await Assert.That(report.Pages.Count).IsEqualTo(5);

            await Assert.That(Reported(fixture, EventIds.SITEMAP_SKIPPED_WITHOUT_BASE_URL).Level)
                .IsEqualTo(LogLevel.Warning);
        }
    }

    /// <summary>
    ///     Verifies that the sitemap survives the build that follows the one writing it, which no source
    ///     accounts for and the prune would otherwise delete.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Sitemap_SurvivesTheNextBuild()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithSitemap();

        BuildReport first = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        string before = ReadSitemap(fixture);

        // Act
        BuildReport second = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(second.Removed).IsEmpty();
            await Assert.That(second.Generated).IsEquivalentTo(first.Generated);
            await Assert.That(fixture.OutputHolds("sitemap.xml")).IsTrue();

            // Dated from the pages and never from the clock, which is what keeps the bytes identical.
            await Assert.That(ReadSitemap(fixture)).IsEqualTo(before);
        }
    }

    /// <summary>
    ///     Verifies that a sitemap left behind by a build that had the setting on is deleted once it is off,
    ///     because the seam exempts the output the build generated and not whatever carries the name.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Sitemap_IsRemovedOnceTheSettingIsOff()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithSitemap();

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.Options.EnableSitemap = false;

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed).IsEquivalentTo(["sitemap.xml"]);
            await Assert.That(fixture.OutputHolds("sitemap.xml")).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that a root file named like the sitemap stops the build while the sitemap is on, since both
    ///     would publish one path.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_RootFileNamedLikeTheSitemap_StopsTheBuild()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithSitemap()
            .WriteFile("sitemap.xml", "<urlset/>");

        // Act and Assert
        await Assert.That(async () => { await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None); })
            .ThrowsExactly<BuildException>()
            .WithMessageContaining("and the generated sitemap both publish 'sitemap.xml'");
    }

    /// <summary>
    ///     Verifies that a page that cannot be written surfaces ahead of a generated document that cannot be
    ///     written, as a sequential pass over the pages and then the documents would report it.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_FailingPage_WinsOverAFailingDocument()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithBaseUrl("https://example.com")
            .WithSitemap();

        foreach (string name in new[] { "index.html", Sitemap.FileName })
        {
            fixture.WriteOutput(name, "stale");
            fixture.FileSystem.File.SetAttributes(Path.Combine(fixture.OutputRoot, name), FileAttributes.ReadOnly);
        }

        // Act and Assert
        await Assert.That(async () => { await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None); })
            .ThrowsExactly<UnauthorizedAccessException>()
            .WithMessageContaining("index.html");
    }

    #endregion // Sitemap Tests

    #region llms.txt Tests

    /// <summary>
    ///     Verifies that llms.txt is written beside the pages, lists every page but the not-found page in scan
    ///     order, links the Markdown version of each relative to itself, and is reported apart from the pages.
    /// </summary>
    /// <remarks>
    ///     The base URL carries a path, which every href holds and no link in the document may repeat.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_LlmsTxt_ListsEveryPageInScanOrder()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .Write("404.md", "Not found")
            .WithBaseUrl("https://example.com/gelyn/docs")
            .WithLlmsTxt();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string expected = string.Join(',', report.Pages
            .Where(static page => page != "404.html")
            .Select(static page => Path.ChangeExtension(page, ".md").Replace(Path.DirectorySeparatorChar, '/')));

        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).Contains("llms.txt");
            await Assert.That(report.Pages).Contains("404.html");
            await Assert.That(LlmsTxtLinks(fixture)).IsEqualTo(expected);
            await Assert.That(ReadLlmsTxt(fixture)).Contains("\nBase URL: https://example.com/gelyn/docs/\n");
        }
    }

    /// <summary>
    ///     Verifies that the root pages form one section and each top-level directory another, headed by the
    ///     title of its index or by its name without one, and that a nested directory stays in its top-level
    ///     section.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_LlmsTxt_GroupsPagesByTopLevelDirectory()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateTabulated().WithLlmsTxt();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string text = ReadLlmsTxt(fixture);
        int blog = text.IndexOf("\n## Blog\n", StringComparison.Ordinal);
        int retro = text.IndexOf("(blog/2026/retro.md)", StringComparison.Ordinal);
        int blogs = text.IndexOf("\n## blogs\n", StringComparison.Ordinal);

        using (Assert.Multiple())
        {
            await Assert.That(LlmsTxtHeadings(fixture)).IsEqualTo("Pages,Blog,blogs");
            await Assert.That(retro).IsGreaterThan(blog);
            await Assert.That(blogs).IsGreaterThan(retro);
        }
    }

    /// <summary>
    ///     Verifies that llms.txt is written without a base URL and without a warning, because its links are
    ///     relative to the document.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_LlmsTxt_IsWrittenWithoutABaseUrl()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished().WithLlmsTxt();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).Contains("llms.txt");
            await Assert.That(ReadLlmsTxt(fixture)).DoesNotContain("Base URL:");
            await Assert.That(Warnings(fixture)).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that llms.txt and the Markdown versions are counted among the files the build produced, so
    ///     that the total the command prints accounts for them.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_LlmsTxt_IsCountedAmongTheFilesWritten()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished().WithLlmsTxt();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        int written = report.Pages.Count + report.Generated.Count;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated.Count).IsEqualTo(report.Pages.Count + 1);
            await Assert.That(report.FileCount).IsEqualTo(written);
            await Assert.That(Count(fixture, EventIds.WRITE_COMPLETED, "FileCount")).IsEqualTo(written);
            await Assert.That(Count(fixture, EventIds.BUILD_COMPLETED, "FileCount")).IsEqualTo(written);
        }
    }

    /// <summary>
    ///     Verifies that nothing is written while the setting is off, which is the default.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_LlmsTxt_IsNotWrittenWhileTheSettingIsOff()
    {
        // Arrange
        var fixture = ContentFixture.CreatePublished();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).IsEmpty();
            await Assert.That(fixture.OutputHolds("llms.txt")).IsFalse();
            await Assert.That(fixture.OutputHolds("index.md")).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that llms.txt and the Markdown versions survive the build that follows the one writing them,
    ///     which no source accounts for and the prune would otherwise delete, and that they keep their bytes.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_LlmsTxt_SurvivesTheNextBuild()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished().WithLlmsTxt();

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        string before = ReadLlmsTxt(fixture);
        string version = ReadVersion(fixture, "index.md");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed).IsEmpty();
            await Assert.That(ReadLlmsTxt(fixture)).IsEqualTo(before);
            await Assert.That(ReadVersion(fixture, "index.md")).IsEqualTo(version);
        }
    }

    /// <summary>
    ///     Verifies that llms.txt and the Markdown versions left behind by a build that had the setting on are
    ///     deleted once it is off.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_LlmsTxt_IsRemovedOnceTheSettingIsOff()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished().WithLlmsTxt();

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.Options.EnableLlmsTxt = false;

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed).IsEquivalentTo([
                "llms.txt",
                "index.md",
                Path.Combine("blog", "index.md"),
                Path.Combine("blog", "hello.md"),
                Path.Combine("blog", "later.md"),
                Path.Combine("blog", "draft.md"),
            ]);
            await Assert.That(fixture.OutputHolds("llms.txt")).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that a root file named like llms.txt, in any case, stops the build while the setting is on,
    ///     since both would publish one path.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_RootFileNamedLikeLlmsTxt_StopsTheBuild()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WithLlmsTxt()
            .WriteFile("LLMS.txt", "# Hand-written");

        // Act and Assert
        await Assert.That(async () => { await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None); })
            .ThrowsExactly<BuildException>()
            .WithMessageContaining("and the generated llms.txt both publish 'llms.txt'");
    }

    /// <summary>
    ///     Verifies that a root file named like llms.txt is copied while the setting is off, which is how a site
    ///     publishes one of its own.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_RootFileNamedLikeLlmsTxt_IsCopiedWhileTheSettingIsOff()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished().WriteFile("llms.txt", "# Hand-written");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Copies).IsEquivalentTo(["llms.txt"]);
            await Assert.That(ReadLlmsTxt(fixture)).IsEqualTo("# Hand-written");
        }
    }

    /// <summary>
    ///     Verifies that a Markdown version is written beside every page under the page's name, and that none is
    ///     written for the not-found page, which has no address of its own.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_MarkdownVersion_IsWrittenBesideEveryPage()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .Write("404.md", "Not found")
            .WithLlmsTxt();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string[] expected = [.. report.Pages
            .Where(static page => page != "404.html")
            .Select(static page => Path.ChangeExtension(page, ".md"))];

        using (Assert.Multiple())
        {
            await Assert.That(report.Generated.Where(static path => path != "llms.txt")).IsEquivalentTo(expected);
            await Assert.That(fixture.OutputHolds("404.md")).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that a Markdown version holds the source without its front matter and its table of
    ///     contents, with every line ending on a line feed.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_MarkdownVersion_HoldsTheCutSource()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreatePublished()
            .WriteFile("about.md", "---\r\ntitle: About\r\n---\r\n\r\n# About\r\n\r\n[TOC]\r\n\r\n## One\r\n\r\nText.\r\n")
            .WithLlmsTxt();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(ReadVersion(fixture, "about.md")).IsEqualTo("# About\n\n## One\n\nText.\n");
    }

    #endregion // llms.txt Tests

    #region Theme Tests

    /// <summary>
    ///     Verifies that the files of the configured theme are written to the root of the output with the bytes
    ///     the tool embeds, reported as generated and linked by the pages, without a warning.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Theme_IsWrittenWithTheEmbeddedBytes()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().WithTheme("modern");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).IsEquivalentTo(["modern.css", "modern.js"]);
            await Assert.That(ReadStylesheets(fixture, "index.html")).IsEqualTo("/modern.css");
            await Assert.That(ReadScripts(fixture, "index.html")).IsEqualTo("/modern.js");
            await Assert.That(Warnings(fixture)).IsEmpty();

            foreach (ThemeFile file in ThemeCatalog.Files("modern"))
            {
                string expected = Convert.ToBase64String(ThemeCatalog.Read(file));

                await Assert.That(ReadBase64(fixture, file.FileName)).IsEqualTo(expected);
            }
        }
    }

    /// <summary>
    ///     Verifies that the files of the theme survive the build that follows the one writing them, which no
    ///     source accounts for and the prune would otherwise delete.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Theme_SurvivesTheNextBuild()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().WithTheme("modern");

        BuildReport first = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Act
        BuildReport second = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(second.Removed).IsEmpty();
            await Assert.That(second.Generated).IsEquivalentTo(first.Generated);
            await Assert.That(fixture.OutputHolds("modern.css")).IsTrue();
            await Assert.That(fixture.OutputHolds("modern.js")).IsTrue();
        }
    }

    /// <summary>
    ///     Verifies that the files a build wrote for the theme are deleted once the setting is unset, because the
    ///     prune exempts what the build generated and not whatever carries the name of a theme file.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Theme_IsRemovedOnceTheSettingIsUnset()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().WithTheme("modern");

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.Options.Theme = null;

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed).IsEquivalentTo(["modern.css", "modern.js"]);
            await Assert.That(fixture.OutputHolds("modern.css")).IsFalse();
            await Assert.That(fixture.OutputHolds("modern.js")).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that switching to another theme writes its files and deletes those of the previous theme in
    ///     the same build.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Theme_ReplacesThePreviousThemeOnceSwitched()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().WithTheme("modern");

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.Options.Theme = "classic";

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Generated).IsEquivalentTo(["classic.css", "classic.js"]);
            await Assert.That(report.Removed).IsEquivalentTo(["modern.css", "modern.js"]);
        }
    }

    /// <summary>
    ///     Verifies that a file at the root of the content directory sharing its name with a file of the theme
    ///     is copied in its place and reported as a copy, while the other file of the theme is still written,
    ///     and that one warning points at the copy.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Theme_RootFileReplacesTheThemeFile()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create()
            .WriteFile("modern.css", "body{color:teal}")
            .WithTheme("modern");

        string source = Path.Combine(fixture.ContentRoot, "modern.css");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        FakeLogRecord warning = Reported(fixture, EventIds.THEME_FILE_REPLACED);

        using (Assert.Multiple())
        {
            await Assert.That(report.Copies).Contains("modern.css");
            await Assert.That(report.Generated).IsEquivalentTo(["modern.js"]);

            await Assert.That(fixture.ReadOutput(Path.Combine(fixture.OutputRoot, "modern.css")))
                .IsEqualTo("body{color:teal}");

            await Assert.That(ReadStylesheets(fixture, "index.html")).IsEqualTo("/modern.css");
            await Assert.That(warning.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(warning.GetStructuredStateValue("FileName")).IsEqualTo("modern.css");
            await Assert.That(warning.GetStructuredStateValue("Theme")).IsEqualTo("modern");
            await Assert.That(warning.GetStructuredStateValue("Path")).IsEqualTo(source);
        }
    }

    #endregion // Theme Tests

    #region PruneOutput Tests

    /// <summary>
    ///     Verifies that the output of a page whose source is gone is deleted and reported.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_OrphanedPage_IsRemoved()
    {
        // Arrange
        var fixture = ContentFixture.Create();
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.Delete("about.md");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed).IsEquivalentTo(["about.html"]);
            await Assert.That(fixture.OutputHolds("about.html")).IsFalse();
            await Assert.That(fixture.OutputHolds("index.html")).IsTrue();
        }
    }

    /// <summary>
    ///     Verifies that a colocated file is pruned in the same way as a page, because every file the scan
    ///     locates is an output.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_OrphanedCopy_IsRemoved()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().WriteFile("robots.txt", "User-agent: *");
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.Delete("robots.txt");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed).IsEquivalentTo(["robots.txt"]);
            await Assert.That(fixture.OutputHolds("robots.txt")).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that removals are reported in ordinal name order, whatever order the file system enumerates
    ///     them in, so that the removed lines read the same on every file system.
    /// </summary>
    /// <remarks>
    ///     Compared as a joined string, because <c>IsEquivalentTo</c> disregards the order under test.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Removals_AreReportedInOrdinalOrder()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create()
            .WriteOutput("c.txt")
            .WriteOutput("a.txt")
            .WriteOutput("B.txt");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(string.Join(',', report.Removed)).IsEqualTo("B.txt,a.txt,c.txt");
    }

    /// <summary>
    ///     Verifies that a source the exclude patterns start matching has its output removed, which is what
    ///     proves the prune subtracts what the scan reports and not what is still on disk.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_NewlyExcludedSource_HasItsOutputRemoved()
    {
        // Arrange
        var fixture = ContentFixture.Create();
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.WithExcludePatterns("about.md");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed).IsEquivalentTo(["about.html"]);
            await Assert.That(fixture.OutputHolds("about.html")).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that a file no build ever wrote is deleted, so that output placed by hand cannot outlive
    ///     the directory it sits in.
    /// </summary>
    /// <remarks>
    ///     The nested path is composed instead of written out, because the report uses the native separator
    ///     while the fixture takes forward slashes.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_StrayFile_IsRemoved()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create()
            .WriteOutput("leftover.html", "<p>From a build that is no longer the current one.</p>")
            .WriteOutput("blog/leftover.html", "<p>Nested, so the walk has to reach it.</p>");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string nested = fixture.FileSystem.Path.Combine("blog", "leftover.html");

        using (Assert.Multiple())
        {
            await Assert.That(report.Removed).IsEquivalentTo(["leftover.html", nested]);
            await Assert.That(fixture.OutputHolds("leftover.html")).IsFalse();
            await Assert.That(fixture.OutputHolds("blog/leftover.html")).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that a rebuild over an unchanged tree deletes nothing, which is what keeps the prune
    ///     from being destructive in the ordinary case.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_UnchangedTree_RemovesNothing()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().WriteFile("robots.txt", "User-agent: *");
        BuildReport first = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Act
        BuildReport second = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(second.Removed.Count).IsEqualTo(0);
            await Assert.That(second.Pages).IsEquivalentTo(first.Pages);
            await Assert.That(second.Copies).IsEquivalentTo(first.Copies);
            await Assert.That(fixture.EnumerateOutput().Count()).IsEqualTo(6);
        }
    }

    /// <summary>
    ///     Verifies that a directory the prune empties is removed along with the files in it, while the
    ///     directory above it survives because it still holds a page.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_EmptiedDirectory_IsRemoved()
    {
        // Arrange
        var fixture = ContentFixture.Create();
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.Delete("blog/2026/q3/deep.md");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed.Count).IsEqualTo(1);
            await Assert.That(fixture.OutputHoldsDirectory("blog/2026/q3")).IsFalse();
            await Assert.That(fixture.OutputHoldsDirectory("blog/2026")).IsTrue();
            await Assert.That(fixture.OutputHolds("blog/2026/index.html")).IsTrue();
        }
    }

    /// <summary>
    ///     Verifies that a dot-prefixed entry survives at the root and nested, together with everything below
    ///     it. A <c>_site</c> deployed as a git worktree holds <c>.git</c> and a GitHub Pages site holds
    ///     <c>.nojekyll</c>, and deleting either would be reported as a feature.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_DotPrefixedEntry_Survives()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create()
            .WriteOutput(".nojekyll")
            .WriteOutput(".git/HEAD", "ref: refs/heads/gh-pages")
            .WriteOutput("blog/.keep");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed.Count).IsEqualTo(0);
            await Assert.That(fixture.OutputHolds(".nojekyll")).IsTrue();
            await Assert.That(fixture.OutputHolds(".git/HEAD")).IsTrue();
            await Assert.That(fixture.OutputHolds("blog/.keep")).IsTrue();
        }
    }

    /// <summary>
    ///     Verifies that a directory symbolic link in the output is not descended into, so that the prune
    ///     cannot delete a file outside the output directory.
    /// </summary>
    /// <remarks>
    ///     Driven against the real file system, because <c>MockFileSystem</c> does not resolve traversal
    ///     through a link, so it yields nothing on the far side whether the guard is present or not.
    /// </remarks>
    [Test]
    [Category(Categories.Integration)]
    public async Task BuildAsync_Test_DirectorySymlinkInOutput_IsNotFollowed()
    {
        // Arrange
        Skip.Unless(DiskFixture.CanLinkDirectories, "Creating a directory symlink on Windows needs an elevated shell.");

        using DiskFixture fixture = DiskFixture.Create()
            .Write("index.md", "---\ntitle: Home\n---")
            .WriteOutside("outside/keepsake.txt", "Not the build's to delete.")
            .LinkOutputOutside("shared", "outside");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(fixture.Holds("outside/keepsake.txt")).IsTrue();
            await Assert.That(report.Removed.Count).IsEqualTo(0);
        }
    }

    /// <summary>
    ///     Verifies that the build refuses an output directory that is itself a link, before it writes a page,
    ///     so that a link into the content directory can neither receive the output nor lose its sources.
    /// </summary>
    /// <remarks>
    ///     Driven against the real file system for the reason the test above gives.
    /// </remarks>
    [Test]
    [Category(Categories.Integration)]
    public async Task BuildAsync_Test_OutputDirectoryThatIsALink_IsRefused()
    {
        // Arrange
        Skip.Unless(DiskFixture.CanLinkDirectories, "Creating a directory symlink on Windows needs an elevated shell.");

        using DiskFixture fixture = DiskFixture.Create()
            .Write("index.md", "---\ntitle: Home\n---")
            .LinkOutputToContent();

        // Act
        await Assert.That(async () => { await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None); })
            .ThrowsExactly<BuildException>()
            .WithMessageContaining("is a link");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(fixture.Holds("content/index.md")).IsTrue();
            await Assert.That(fixture.Holds("content/index.html")).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that renaming sources in case alone renames their output, copied files and directories alike,
    ///     and reports the old spellings as removed, while a page keeps the lowercase name it is published under.
    ///     Driven against the real disk, because NTFS and APFS keep the old spelling when a copy replaces a file in
    ///     another case, and the volume, not the operating system, decides that.
    /// </summary>
    [Test]
    [Category(Categories.Integration)]
    [Category(Categories.Regression)]
    public async Task BuildAsync_Test_CaseOnlyRename_RenamesTheOutput()
    {
        // Arrange
        using DiskFixture fixture = DiskFixture.Create()
            .Write("index.md", "# Home")
            .Write("About.md", "# About")
            .Write("Blog/index.md", "# Blog")
            .Write("Blog/post.md", "# Post")
            .Write("Style.css", "body { margin: 0; }");

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        RenameInCase(fixture.ContentRoot, "About.md", "about.md");
        RenameInCase(fixture.ContentRoot, "Blog", "blog");
        RenameInCase(fixture.ContentRoot, "Style.css", "style.css");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string[] output = [.. Directory
            .EnumerateFiles(fixture.OutputRoot, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(fixture.OutputRoot, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)];

        using (Assert.Multiple())
        {
            await Assert.That(output).IsEquivalentTo(["about.html", "blog/index.html", "blog/post.html", "index.html", "style.css"], CollectionOrdering.Matching);
            await Assert.That(report.Removed).Contains("Style.css");
        }
    }

    /// <summary>
    ///     Verifies that a directory renamed in case alone takes its new spelling even while an entry starting with
    ///     a dot keeps it, such as the <c>.DS_Store</c> Finder leaves behind, so that its pages are written under the
    ///     published spelling and the next build removes nothing. A disk that respects case keeps the two spellings
    ///     apart, as the dot rule demands, so the test runs where they resolve to one directory alone.
    /// </summary>
    [Test]
    [Category(Categories.Integration)]
    [Category(Categories.Regression)]
    public async Task BuildAsync_Test_CaseOnlyRenameOfADirectoryWithADotEntry_RenamesTheDirectory()
    {
        // Arrange
        Skip.Unless(DiskFixture.IgnoresCase, "Only a disk that ignores case resolves both spellings to one directory.");

        using DiskFixture fixture = DiskFixture.Create()
            .Write("index.md", "# Home")
            .Write("Blog/index.md", "# Blog");

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.WriteOutside(Path.Combine(fixture.Options.OutputDirectory, "Blog", ".DS_Store"), string.Empty);
        RenameInCase(fixture.ContentRoot, "Blog", "blog");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        BuildReport next = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string[] directories = [.. new DirectoryInfo(fixture.OutputRoot).EnumerateDirectories().Select(static directory => directory.Name)];
        string[] kept = [.. new DirectoryInfo(Path.Combine(fixture.OutputRoot, "blog")).EnumerateFiles().Select(static file => file.Name).Order(StringComparer.Ordinal)];

        using (Assert.Multiple())
        {
            await Assert.That(directories).IsEquivalentTo(["blog"]);
            await Assert.That(kept).IsEquivalentTo([".DS_Store", "index.html"], CollectionOrdering.Matching);
            await Assert.That(next.Removed).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that on a disk that respects case, a directory an entry starting with a dot keeps stays apart
    ///     from the new spelling, as the dot rule demands, and that neither is renamed into the other.
    /// </summary>
    [Test]
    [Category(Categories.Integration)]
    [Category(Categories.Regression)]
    public async Task BuildAsync_Test_CaseOnlyRenameOfADirectoryWithADotEntry_KeepsBothSpellingsApart()
    {
        // Arrange
        Skip.When(DiskFixture.IgnoresCase, "A disk that ignores case resolves both spellings to one directory.");

        using DiskFixture fixture = DiskFixture.Create()
            .Write("index.md", "# Home")
            .Write("Blog/index.md", "# Blog");

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.WriteOutside(Path.Combine(fixture.Options.OutputDirectory, "Blog", ".DS_Store"), string.Empty);
        RenameInCase(fixture.ContentRoot, "Blog", "blog");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        BuildReport next = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string[] directories = [.. new DirectoryInfo(fixture.OutputRoot).EnumerateDirectories().Select(static directory => directory.Name).Order(StringComparer.Ordinal)];

        using (Assert.Multiple())
        {
            await Assert.That(directories).IsEquivalentTo(["Blog", "blog"], CollectionOrdering.Matching);
            await Assert.That(File.Exists(Path.Combine(fixture.OutputRoot, "Blog", ".DS_Store"))).IsTrue();
            await Assert.That(File.Exists(Path.Combine(fixture.OutputRoot, "blog", "index.html"))).IsTrue();
            await Assert.That(next.Removed).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that a directory the prune deletes, because every page in it was renamed, is created again for
    ///     the new pages, since only the directories the prune did not find are created.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_DirectoryEmptiedByARename_IsCreatedAgain()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .Write("blog/first.md", "First");

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.Delete("blog/first.md").Write("blog/second.md", "Second");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed).IsEquivalentTo([Path.Combine("blog", "first.html")]);
            await Assert.That(fixture.OutputHolds("blog/second.html")).IsTrue();
        }
    }

    /// <summary>
    ///     Verifies that a page below a directory starting with a dot is written on a warm build, although the prune
    ///     leaves such a directory alone and so never finds it.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_PageBelowADotNamedDirectory_IsWrittenOnAWarmBuild()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .Write(".well-known/notice.md", "Notice");

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        fixture.Write(".well-known/notice.md", "Revised");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Removed).IsEmpty();
            await Assert.That(fixture.ReadOutput(Path.Combine(fixture.OutputRoot, ".well-known", "notice.html"))).Contains("Revised");
        }
    }

    #endregion // PruneOutput Tests

    #region Counter Tests

    /// <summary>
    ///     Verifies that a build below the debug level, which is how every run starts by default, measures no
    ///     phase and still writes and reports exactly what a measured build does.
    /// </summary>
    /// <remarks>
    ///     Every fixture defaults to the debug level, so this is the one test that takes the path a build
    ///     takes when nobody asked for its timings.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_UnmeasuredBuild_MatchesAMeasuredOne()
    {
        // Arrange
        var measured = ContentFixture.Create();
        var unmeasured = ContentFixture.Create(LogLevel.Warning);

        // Act
        BuildReport expected = await measured.Builder.BuildAsync(measured.Options, CancellationToken.None);
        BuildReport actual = await unmeasured.Builder.BuildAsync(unmeasured.Options, CancellationToken.None);

        IReadOnlyDictionary<string, byte[]> expectedOutput = Snapshot(measured);
        IReadOnlyDictionary<string, byte[]> actualOutput = Snapshot(unmeasured);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(actual.Pages).IsEquivalentTo(expected.Pages, CollectionOrdering.Matching);
            await Assert.That(actual.Copies).IsEquivalentTo(expected.Copies, CollectionOrdering.Matching);
            await Assert.That(actualOutput.Keys).IsEquivalentTo(expectedOutput.Keys);
            await Assert.That(Differing(expectedOutput, actualOutput)).IsEmpty();
            await Assert.That(Reports(unmeasured, EventIds.SCAN_COMPLETED)).IsEmpty();
            await Assert.That(Reports(measured, EventIds.SCAN_COMPLETED)).IsNotEmpty();
        }
    }

    /// <summary>
    ///     Verifies that the build reports one counter per phase, in the order the phases run, with the heap
    ///     figures ahead of the total.
    /// </summary>
    /// <remarks>
    ///     Compared as a joined string, because <c>IsEquivalentTo</c> disregards the order under test.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Counters_AreReportedInPhaseOrder()
    {
        // Arrange
        var fixture = ContentFixture.Create();

        int[] phases =
        [
            EventIds.SCAN_COMPLETED,
            EventIds.RENDER_COMPLETED,
            EventIds.REMOVE_COMPLETED,
            EventIds.COMPOSE_COMPLETED,
            EventIds.WRITE_COMPLETED,
            EventIds.GARBAGE_COLLECTED,
            EventIds.BUILD_COMPLETED,
        ];

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string reported = string.Join(',', fixture.Records.Select(static record => record.Id.Id));

        await Assert.That(reported).IsEqualTo(string.Join(',', phases));
    }

    /// <summary>
    ///     Verifies that the render and compose counters report the pages alone while the scan, write and
    ///     build counters report the copies alongside them, so that each counter means what its message says.
    /// </summary>
    /// <remarks>
    ///     Driven against a tree holding something to copy, which is what tells the item count, the page
    ///     count and the file count apart; a tree of pages alone satisfies every counter with one number.
    ///     <see cref="BuildAsync_Test_Counters_CountRemovalsApartFromWrites"/> is the case that separates the
    ///     removals from all three.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Counters_CountCopiesApartFromPages()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create()
            .WriteFile("robots.txt", "User-agent: *")
            .WriteFile("blog/notice.txt", "Archived.");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        int pages = report.Pages.Count;
        int total = pages + report.Copies.Count;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pages).IsEqualTo(6);
            await Assert.That(total).IsEqualTo(8);

            await Assert.That(Count(fixture, EventIds.SCAN_COMPLETED, "ItemCount")).IsEqualTo(total);
            await Assert.That(Count(fixture, EventIds.RENDER_COMPLETED, "PageCount")).IsEqualTo(pages);
            await Assert.That(Count(fixture, EventIds.COMPOSE_COMPLETED, "PageCount")).IsEqualTo(pages);
            await Assert.That(Count(fixture, EventIds.WRITE_COMPLETED, "FileCount")).IsEqualTo(total);
            await Assert.That(Count(fixture, EventIds.REMOVE_COMPLETED, "FileCount")).IsEqualTo(0);
            await Assert.That(Count(fixture, EventIds.BUILD_COMPLETED, "FileCount")).IsEqualTo(total);
        }
    }

    /// <summary>
    ///     Verifies that the write counter reports what was produced while the remove counter reports what
    ///     was deleted, and that the build counter spans both, which is the total the command prints.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Counters_CountRemovalsApartFromWrites()
    {
        // Arrange
        var fixture = ContentFixture.Create();
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        fixture.Delete("about.md");
        fixture.Delete("blog/hello.md");
        fixture.Logger.Collector.Clear();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        int written = report.Pages.Count;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(written).IsEqualTo(4);
            await Assert.That(report.Removed.Count).IsEqualTo(2);

            await Assert.That(Count(fixture, EventIds.WRITE_COMPLETED, "FileCount")).IsEqualTo(4);
            await Assert.That(Count(fixture, EventIds.REMOVE_COMPLETED, "FileCount")).IsEqualTo(2);
            await Assert.That(Count(fixture, EventIds.BUILD_COMPLETED, "FileCount")).IsEqualTo(6);
        }
    }

    /// <summary>
    ///     Verifies that every counter is reported at debug level, so that none of them can be promoted into
    ///     the output of a normal build.
    /// </summary>
    /// <remarks>
    ///     The count is pinned before the loop, because an empty list would satisfy the loop on its own.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Counters_AreReportedAtDebug()
    {
        // Arrange
        var fixture = ContentFixture.Create();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(fixture.Records.Count).IsEqualTo(7);

            foreach (FakeLogRecord record in fixture.Records)
                await Assert.That(record.Level).IsEqualTo(LogLevel.Debug);
        }
    }

    /// <summary>
    ///     Verifies that every phase counter is accumulated and none is left at zero, and that the total is
    ///     at least the sum of the phases it spans.
    /// </summary>
    /// <remarks>
    ///     Does not verify that the total excludes the cost of reporting the other counters, which is why the
    ///     timestamp for it is taken early: <see cref="FakeLogger{T}"/> writes nothing to a console,
    ///     so that regression only shows up against a real sink.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_Counters_AccountForEveryPhase()
    {
        // Arrange
        var fixture = ContentFixture.Create();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        double scan = Elapsed(fixture, EventIds.SCAN_COMPLETED);
        double render = Elapsed(fixture, EventIds.RENDER_COMPLETED);
        double compose = Elapsed(fixture, EventIds.COMPOSE_COMPLETED);
        double write = Elapsed(fixture, EventIds.WRITE_COMPLETED);
        double remove = Elapsed(fixture, EventIds.REMOVE_COMPLETED);

        using (Assert.Multiple())
        {
            await Assert.That(scan).IsGreaterThan(0);
            await Assert.That(render).IsGreaterThan(0);
            await Assert.That(compose).IsGreaterThan(0);
            await Assert.That(write).IsGreaterThan(0);

            // Nonzero even on this tree, because the prune walks the whole output whether it deletes or not.
            await Assert.That(remove).IsGreaterThan(0);

            await Assert.That(Elapsed(fixture, EventIds.BUILD_COMPLETED))
                .IsGreaterThanOrEqualTo(scan + render + compose + write + remove);
        }
    }

    /// <summary>
    ///     Verifies that every counter reports the count and the duration of its own phase, so that no two
    ///     phases can trade values unnoticed.
    /// </summary>
    /// <remarks>
    ///     Driven with hand-picked values, because a build measures with <see cref="Stopwatch.GetTimestamp"/>
    ///     and so leaves the durations to the scheduler: a swap preserves every sum and every lower bound that
    ///     <see cref="BuildAsync_Test_Counters_AccountForEveryPhase"/> asserts, and only distinct values expose
    ///     it. Whole seconds convert to exact milliseconds at every <see cref="Stopwatch.Frequency"/> the
    ///     supported platforms report.
    /// </remarks>
    [Test]
    public async Task ReportCounters_Test_EachCounter_ReportsItsOwnPhase()
    {
        // Arrange
        var fixture = ContentFixture.CreateEmpty();
        long second = Stopwatch.Frequency;

        var counters = new BuildCounterContext
        {
            ItemCount = 11,
            PageCount = 7,
            FileCount = 13,
            RemovedCount = 3,
            ScanTicks = 1 * second,
            RenderTicks = 2 * second,
            ComposeTicks = 3 * second,
            WriteTicks = 4 * second,
            RemoveTicks = 5 * second,
            Elapsed = TimeSpan.FromSeconds(17),
            GarbageCollection = new GarbageCollectionContext
            {
                AllocatedBytes = 6 * 1024 * 1024,
                Gen0Count = 9,
                Gen1Count = 4,
                Gen2Count = 1,
                Pause = TimeSpan.FromMilliseconds(8),
            },
        };

        // Act
        fixture.Builder.ReportCounters(counters);

        // Assert
        FakeLogRecord heap = Reported(fixture, EventIds.GARBAGE_COLLECTED);

        using (Assert.Multiple())
        {
            await Assert.That(Count(fixture, EventIds.SCAN_COMPLETED, "ItemCount")).IsEqualTo(11);
            await Assert.That(Elapsed(fixture, EventIds.SCAN_COMPLETED)).IsEqualTo(1_000);

            await Assert.That(Count(fixture, EventIds.RENDER_COMPLETED, "PageCount")).IsEqualTo(7);
            await Assert.That(Elapsed(fixture, EventIds.RENDER_COMPLETED)).IsEqualTo(2_000);

            await Assert.That(Count(fixture, EventIds.COMPOSE_COMPLETED, "PageCount")).IsEqualTo(7);
            await Assert.That(Elapsed(fixture, EventIds.COMPOSE_COMPLETED)).IsEqualTo(3_000);

            await Assert.That(Count(fixture, EventIds.WRITE_COMPLETED, "FileCount")).IsEqualTo(13);
            await Assert.That(Elapsed(fixture, EventIds.WRITE_COMPLETED)).IsEqualTo(4_000);

            await Assert.That(Count(fixture, EventIds.REMOVE_COMPLETED, "FileCount")).IsEqualTo(3);
            await Assert.That(Elapsed(fixture, EventIds.REMOVE_COMPLETED)).IsEqualTo(5_000);

            await Assert.That(Value<double>(heap, "AllocatedMegabytes")).IsEqualTo(6);
            await Assert.That(Value<double>(heap, "PauseMilliseconds")).IsEqualTo(8);
            await Assert.That(Value<int>(heap, "Gen0Count")).IsEqualTo(9);
            await Assert.That(Value<int>(heap, "Gen1Count")).IsEqualTo(4);
            await Assert.That(Value<int>(heap, "Gen2Count")).IsEqualTo(1);

            await Assert.That(Count(fixture, EventIds.BUILD_COMPLETED, "FileCount")).IsEqualTo(16);
            await Assert.That(Elapsed(fixture, EventIds.BUILD_COMPLETED)).IsEqualTo(17_000);
        }
    }

    /// <summary>
    ///     Verifies that the elapsed time the report carries is the same measurement the build counter
    ///     reports, so that what the command prints and what the counter says cannot drift apart.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Elapsed_IsTheMeasurementTheBuildCounterReports()
    {
        // Arrange
        var fixture = ContentFixture.Create();

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(report.Elapsed).IsGreaterThan(TimeSpan.Zero);

            await Assert.That(report.Elapsed.TotalMilliseconds)
                .IsEqualTo(Elapsed(fixture, EventIds.BUILD_COMPLETED));
        }
    }

    /// <summary>
    ///     Verifies that the build reports what it allocated and how the collector responded, with the three
    ///     generation counts nested the way collections nest.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_GarbageCollection_IsReported()
    {
        // Arrange
        var fixture = ContentFixture.Create();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        FakeLogRecord record = Reported(fixture, EventIds.GARBAGE_COLLECTED);
        int gen0 = Value<int>(record, "Gen0Count");
        int gen1 = Value<int>(record, "Gen1Count");
        int gen2 = Value<int>(record, "Gen2Count");

        using (Assert.Multiple())
        {
            await Assert.That(Value<double>(record, "AllocatedMegabytes")).IsGreaterThan(0);
            await Assert.That(Value<double>(record, "PauseMilliseconds")).IsGreaterThanOrEqualTo(0);
            await Assert.That(gen0).IsGreaterThanOrEqualTo(gen1);
            await Assert.That(gen1).IsGreaterThanOrEqualTo(gen2);
            await Assert.That(gen2).IsGreaterThanOrEqualTo(0);
        }
    }

    #endregion // Counter Tests

    #region Determinism Tests

    /// <summary>
    ///     Verifies that the same tree builds to the same files and the same bytes, whether the same builder
    ///     builds it again, as a rebuild under serve does, or another builder builds it, as the next run of the
    ///     command does.
    /// </summary>
    /// <remarks>
    ///     A page's bytes depend on its own sources and the tool version alone. A counter kept across builds or an
    ///     order taken from a hash would end that without failing any other test, and so would a clock precise
    ///     enough to move between two builds. A coarser one, such as today's date, is left to
    ///     <c>DeterminismTests</c>, since every build here falls on the same day.
    /// </remarks>
    [Test]
    public async Task BuildAsync_Test_SameTree_ProducesIdenticalBytes()
    {
        // Arrange
        ContentFixture fixture = Exhaustive();
        ContentFixture other = Exhaustive();

        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        IReadOnlyDictionary<string, byte[]> first = Snapshot(fixture);

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        await other.Builder.BuildAsync(other.Options, CancellationToken.None);

        // Assert
        IReadOnlyDictionary<string, byte[]> rebuilt = Snapshot(fixture);
        IReadOnlyDictionary<string, byte[]> independent = Snapshot(other);

        using (Assert.Multiple())
        {
            await Assert.That(first.Keys).Contains("feed.xml");
            await Assert.That(first.Keys).Contains("sitemap.xml");
            await Assert.That(rebuilt.Keys).IsEquivalentTo(first.Keys);
            await Assert.That(independent.Keys).IsEquivalentTo(first.Keys);
            await Assert.That(Differing(first, rebuilt)).IsEmpty();
            await Assert.That(Differing(first, independent)).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that a page ends every line on a line feed independent of the source and the host, so that
    ///     a build is byte-identical across platforms and not only across rebuilds on one.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Page_EndsEveryLineOnALineFeed()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteFile("index.md", "---\r\ntitle: Home\r\n---\r\n\r\nHello\r\n\r\n```sh\r\ngelyn build\r\n```\r\n");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string page = ReadPage(fixture, "index.html");

        using (Assert.Multiple())
        {
            await Assert.That(page).DoesNotContain("\r");
            await Assert.That(page).Contains("<pre><code class=\"language-sh\">gelyn build\n</code></pre>");
        }
    }

    #endregion // Determinism Tests

    #region Composition Tests

    /// <summary>
    ///     Verifies that a carriage return in the configuration is folded like one in the content, so that the
    ///     title and a footer label cannot break the line ending of a page.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_CarriageReturnInTheConfiguration_IsFolded()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WithFooterLinks(new FooterLink { Label = "Git\r\nHub", Url = new Uri("https://github.com/octocat") });

        fixture.Options.Title = "My\rNotebook";

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string page = ReadPage(fixture, "index.html");

        using (Assert.Multiple())
        {
            await Assert.That(page).DoesNotContain("\r");
            await Assert.That(page).Contains("<title>My\nNotebook</title>");
            await Assert.That(page).Contains(">Git\nHub</a>");
        }
    }

    /// <summary>
    ///     Verifies that text of more than one byte per character in a title, a body and a footer label reaches
    ///     the disk as UTF-8 without a byte order mark.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_MultiByteText_IsWrittenAsUtf8()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteDated("about.md", "\U000065E5\U0000672C", "2026-01-01", "Gr\U000000FC\U000000DFe \U000020AC \U0001F600")
            .WithFooterLinks(new FooterLink { Label = "\U00000394", Url = new Uri("https://example.com/delta") });

        fixture.Options.Title = "Notes \U000020AC";

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string page = ReadPage(fixture, "about.html");
        byte[] bytes = fixture.FileSystem.File.ReadAllBytes(Path.Combine(fixture.OutputRoot, "about.html"));

        using (Assert.Multiple())
        {
            await Assert.That(page).Contains("<title>\U000065E5\U0000672C - Notes \U000020AC</title>");
            await Assert.That(page).Contains("<p>Gr\U000000FC\U000000DFe \U000020AC \U0001F600</p>");
            await Assert.That(page).Contains(">\U00000394</a>");
            await Assert.That(bytes[0]).IsEqualTo((byte)'<');
            await Assert.That(bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes("<title>\U000065E5\U0000672C"))).IsGreaterThanOrEqualTo(0);
        }
    }

    /// <summary>
    ///     Verifies that a page longer than the first array of the page buffer is written whole, from its first
    ///     paragraph to its closing tag.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_PageLongerThanTheFirstBuffer_IsWrittenWhole()
    {
        // Arrange
        string body = string.Join("\n\n", Enumerable.Range(1, 2_000).Select(static index => $"Paragraph {index} of a long page."));
        ContentFixture fixture = ContentFixture.CreateEmpty().WriteDated("index.md", "Home", "2026-01-01", body);

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string page = ReadPage(fixture, "index.html");

        using (Assert.Multiple())
        {
            await Assert.That(page.Length).IsGreaterThan(64 * 1024);
            await Assert.That(page).Contains("<p>Paragraph 1 of a long page.</p>");
            await Assert.That(page).Contains("<p>Paragraph 2000 of a long page.</p>");
            await Assert.That(page.TrimEnd()).EndsWith("</html>");
        }
    }

    #endregion // Composition Tests

    #region Unknown Key Tests

    /// <summary>
    ///     Verifies that a front matter key no setting reads is named by a warning that points at its file and
    ///     line, and that the page is still written, because a misspelled key costs one setting and not the
    ///     build.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_UnknownKey_IsReportedAndThePageIsWritten()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteFile("about.md", string.Join(Environment.NewLine, "---", "titel: About", "---", "About"));

        string source = Path.Combine(fixture.ContentRoot, "about.md");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        FakeLogRecord warning = Reported(fixture, EventIds.FRONT_MATTER_KEY_IGNORED);

        using (Assert.Multiple())
        {
            await Assert.That(warning.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(warning.GetStructuredStateValue("Key")).IsEqualTo("titel");
            await Assert.That(warning.GetStructuredStateValue("Line")).IsEqualTo("2");
            await Assert.That(warning.GetStructuredStateValue("Path")).IsEqualTo(source);
            await Assert.That(report.Pages).Contains("about.html");
        }
    }

    /// <summary>
    ///     Verifies that the warnings follow the page order and, within a page, the order the keys are
    ///     declared in, although the pages are rendered in parallel.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_UnknownKeys_AreReportedInPageOrder()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteFile("index.md", string.Join(Environment.NewLine, "---", "titel: Home", "---"))
            .WriteFile("about.md", string.Join(Environment.NewLine, "---", "tilte: About", "descripton: Me", "---"));

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        IEnumerable<string?> keys = Reports(fixture, EventIds.FRONT_MATTER_KEY_IGNORED)
            .Select(static record => record.GetStructuredStateValue("Key"));

        await Assert.That(string.Join(',', keys)).IsEqualTo("titel,tilte,descripton");
    }

    /// <summary>
    ///     Verifies that a build whose pages declare recognized keys alone writes no warning about them.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_RecognizedKeys_AreNotReported()
    {
        // Arrange
        var fixture = ContentFixture.Create();

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(Reports(fixture, EventIds.FRONT_MATTER_KEY_IGNORED)).IsEmpty();
    }

    #endregion // Unknown Key Tests

    #region Invalid Value Tests

    /// <summary>
    ///     Verifies that a front matter value its setting rejects is named by a warning that points at its file
    ///     and line and says why, and that the page is still written with the setting's default, because a
    ///     malformed date costs one setting and not the build.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_InvalidValue_IsReportedAndThePageIsWritten()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteFile("about.md", string.Join(Environment.NewLine, "---", "title: About", "date: Sep 13, 2026", "---", "About"));

        string source = Path.Combine(fixture.ContentRoot, "about.md");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        FakeLogRecord warning = Reported(fixture, EventIds.FRONT_MATTER_VALUE_IGNORED);

        using (Assert.Multiple())
        {
            await Assert.That(warning.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(warning.GetStructuredStateValue("Key")).IsEqualTo("date");
            await Assert.That(warning.GetStructuredStateValue("Line")).IsEqualTo("3");
            await Assert.That(warning.GetStructuredStateValue("Path")).IsEqualTo(source);
            await Assert.That(warning.GetStructuredStateValue("Reason")).Contains("Sep 13, 2026");
            await Assert.That(report.Pages).Contains("about.html");
        }
    }

    #endregion // Invalid Value Tests

    #region Categories Tests

    /// <summary>
    ///     Verifies that declared categories reach both the table of documents and the feed, and that an empty
    ///     entry among them is reported at its line while the others are kept.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Categories_ReachTheTableAndTheFeed()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WithBaseUrl("https://example.com")
            .WithFeed()
            .Write("index.md", "Home")
            .WriteFile("blog/index.md", string.Join(Environment.NewLine, "---", "title: Blog", "date: 2026-01-01", "---", "[TOD]"))
            .WriteFile("blog/first.md", string.Join(Environment.NewLine, "---", "title: First", "date: 2026-03-01", "categories: [dotnet, linux]", "enableFeed: true", "---", "First"))
            .WriteFile("blog/second.md", string.Join(Environment.NewLine, "---", "title: Second", "date: 2026-02-01", "categories: [a, \"\"]", "enableFeed: true", "---", "Second"));

        string source = Path.Combine(fixture.ContentRoot, "blog", "second.md");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        string table = ReadTable(fixture, "blog/index.html");
        FakeLogRecord warning = Reported(fixture, EventIds.FRONT_MATTER_VALUE_IGNORED);
        string terms = string.Join(';', FeedEntries(fixture).Select(entry =>
            string.Join(',', entry.Elements(Atom + "category").Select(category => category.Attribute("term")?.Value))));

        using (Assert.Multiple())
        {
            await Assert.That(table).Contains("""<td data-categories="dotnet, linux"><a href="/blog/first.html">""");
            await Assert.That(table).Contains("""<td data-categories="a"><a href="/blog/second.html">""");
            await Assert.That(terms).IsEqualTo("dotnet,linux;a");
            await Assert.That(warning.GetStructuredStateValue("Key")).IsEqualTo("categories");
            await Assert.That(warning.GetStructuredStateValue("Line")).IsEqualTo("4");
            await Assert.That(warning.GetStructuredStateValue("Path")).IsEqualTo(source);
            await Assert.That(warning.GetStructuredStateValue("Reason")).IsEqualTo("an empty entry is not a category");
        }
    }

    #endregion // Categories Tests

    #region Invalid UTF-8 Tests

    /// <summary>
    ///     Verifies that a source with invalid UTF-8 on two lines is reported once, at the line of the first, and
    ///     that its page is still written with U+FFFD in place of the bytes.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_InvalidUtf8_IsReportedOnceAndThePageIsWritten()
    {
        // Arrange
        byte[] bytes = [.. "---\ntitle: About\n---\n\nAbout "u8, 0xFF, .. "\n\nMore "u8, 0xFE];

        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteBytes("about.md", bytes);

        string source = Path.Combine(fixture.ContentRoot, "about.md");

        // Act
        BuildReport report = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        FakeLogRecord warning = Reported(fixture, EventIds.INVALID_UTF8_REPLACED);

        using (Assert.Multiple())
        {
            await Assert.That(warning.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(warning.GetStructuredStateValue("Line")).IsEqualTo("5");
            await Assert.That(warning.GetStructuredStateValue("Path")).IsEqualTo(source);
            await Assert.That(report.Pages).Contains("about.html");
            await Assert.That(fixture.ReadOutput(Path.Combine(fixture.OutputRoot, "about.html"))).Contains("About \U0000FFFD");
        }
    }

    /// <summary>
    ///     Verifies that a build of valid sources reports no invalid UTF-8.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_ValidUtf8_IsNotReported()
    {
        // Arrange
        var fixture = ContentFixture.Create();

        // Act
        _ = await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(Reports(fixture, EventIds.INVALID_UTF8_REPLACED)).IsEmpty();
    }

    #endregion // Invalid UTF-8 Tests

    #region Document Shell Tests

    /// <summary>
    ///     Verifies that every document declares the configured language on its root element.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_Document_DeclaresTheConfiguredLanguage()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty().WriteFile("index.md", "# Home");
        fixture.Options.Language = "de-DE";

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        await Assert.That(ReadPage(fixture, "index.html")).Contains("""<html lang="de-DE">""");
    }

    /// <summary>
    ///     Verifies that a page that declares a language of its own is written with that one, while its sibling
    ///     keeps the configured language.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_DeclaredLanguage_OverridesTheConfiguredOne()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteFile("index.md", "# Home")
            .WriteFile("hallo.md", string.Join('\n', "---", "title: Hallo", "language: de-DE", "---", "Hallo"));

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ReadPage(fixture, "hallo.html")).Contains("""<html lang="de-DE">""");
            await Assert.That(ReadPage(fixture, "index.html")).Contains("""<html lang="en">""");
        }
    }

    /// <summary>
    ///     Verifies that a page whose language is not a BCP 47 tag is written with the configured language, and
    ///     that the value is reported.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_InvalidLanguage_FallsBackToTheConfiguredOne()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteFile("index.md", string.Join('\n', "---", "language: \"de\\\" onload=\\\"x\"", "---", "Home"));

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ReadPage(fixture, "index.html")).Contains("""<html lang="en">""");
            await Assert.That(Reported(fixture, EventIds.FRONT_MATTER_VALUE_IGNORED).GetStructuredStateValue("Key"))
                .IsEqualTo("language");
        }
    }

    /// <summary>
    ///     Verifies that markup characters in a navigation title and in the description reach the page as
    ///     text, so that a title such as <c>Q&amp;A</c> neither breaks the banner nor injects an element.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_TitleAndDescription_AreEscaped()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteFile("index.md", "# Home")
            .WriteFile("about.md", "---\ntitle: \"Q&A <now>\"\n---");

        fixture.Options.Description = "Tips & \"tricks\" <here>";

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        string page = ReadPage(fixture, "index.html");

        // Assert
        await Assert.That(page)
            .Contains(""">Q&amp;A &lt;now&gt;</a>""")
            .And.Contains("""<meta name="description" content="Tips &amp; &quot;tricks&quot; &lt;here&gt;">""")
            .And.DoesNotContain("<now>")
            .And.DoesNotContain("<here>");
    }

    /// <summary>
    ///     Verifies that a file name carrying URL and markup characters reaches every href percent-encoded, so
    ///     that the name neither ends the attribute nor the path.
    /// </summary>
    [Test]
    public async Task BuildAsync_Test_FileNames_ArePercentEncodedInEveryHref()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteFile("index.md", "# Home")
            .WriteFile("q&a.md", "# Questions")
            .WriteFile("a&b'c.css")
            .WriteFile("a&b'c.js");

        // Act
        await fixture.Builder.BuildAsync(fixture.Options, CancellationToken.None);
        string page = ReadPage(fixture, "index.html");

        // Assert
        await Assert.That(page)
            .Contains("""href="/q%26a.html">""")
            .And.Contains("""<link rel="stylesheet" href="/a%26b%27c.css">""")
            .And.Contains("""<script defer src="/a%26b%27c.js"></script>""");
    }

    #endregion // Document Shell Tests

    #region Helpers

    // Through an intermediate name, because a file system that ignores case may take the direct move for a no-op.
    private static void RenameInCase(string directory, string from, string to)
    {
        string source = Path.Combine(directory, from);
        string transit = Path.Combine(directory, $"{from}.tmp");
        string target = Path.Combine(directory, to);

        if (Directory.Exists(source))
        {
            Directory.Move(source, transit);
            Directory.Move(transit, target);
        }
        else
        {
            File.Move(source, transit);
            File.Move(transit, target);
        }
    }

    private static GiscusOptions Commented() => new()
    {
        Repo = "octocat/blog",
        RepoId = "R_kgDOxxxxxxx",
        Category = "Comments",
        CategoryId = "DIC_kwDOxxxxxxxxxxxx",
    };

    private static ContentFixture Exhaustive() =>
        ContentFixture.CreateExhaustive()
            .WithBaseUrl("https://example.com/blog")
            .WithFeed()
            .WithSitemap()
            .WithFooterLinks(new FooterLink { Label = "GitHub", Url = new Uri("https://github.com/octocat") });

    private static IReadOnlyDictionary<string, byte[]> Snapshot(ContentFixture fixture) =>
        fixture.EnumerateOutput("*").ToDictionary(
            path => fixture.FileSystem.Path.GetRelativePath(fixture.OutputRoot, path),
            fixture.FileSystem.File.ReadAllBytes,
            StringComparer.Ordinal);

    // Compared over the paths both hold, because a path only one of them holds fails the comparison of the keys.
    private static IEnumerable<string> Differing(
        IReadOnlyDictionary<string, byte[]> expected,
        IReadOnlyDictionary<string, byte[]> actual) =>
        expected
            .Where(entry => actual.TryGetValue(entry.Key, out byte[]? bytes) && !bytes.SequenceEqual(entry.Value))
            .Select(entry => entry.Key);

    private static IEnumerable<FakeLogRecord> Reports(ContentFixture fixture, int eventId) =>
        fixture.Records.Where(record => record.Id.Id == eventId);

    private static FakeLogRecord Reported(ContentFixture fixture, int eventId) =>
        Reports(fixture, eventId).Single();

    // FakeLogger stringifies the state, so the value is parsed back under the culture it was rendered with.
    private static T Value<T>(FakeLogRecord record, string name) where T : IParsable<T> =>
        T.Parse(record.GetStructuredStateValue(name)!, CultureInfo.InvariantCulture);

    private static int Count(ContentFixture fixture, int eventId, string name) =>
        Value<int>(Reported(fixture, eventId), name);

    private static double Elapsed(ContentFixture fixture, int eventId) =>
        Value<double>(Reported(fixture, eventId), "ElapsedMilliseconds");

    private static IEnumerable<FakeLogRecord> Warnings(ContentFixture fixture) =>
        fixture.Records.Where(static record => record.Level >= LogLevel.Warning);

    private static string ReadFeed(ContentFixture fixture) =>
        fixture.ReadOutput(fixture.FileSystem.Path.Combine(fixture.OutputRoot, "feed.xml"));

    private static IEnumerable<XElement> FeedEntries(ContentFixture fixture) =>
        XElement.Parse(ReadFeed(fixture)).Elements(Atom + "entry");

    // Joined instead of returned as a sequence, because IsEquivalentTo disregards the order under test.
    private static string EntryTitles(ContentFixture fixture) =>
        string.Join(',', FeedEntries(fixture).Select(entry => entry.Element(Atom + "title")?.Value));

    private static string EntryLinks(ContentFixture fixture) =>
        string.Join(',', FeedEntries(fixture).Select(entry => entry.Element(Atom + "id")?.Value));

    private static string ReadSitemap(ContentFixture fixture) =>
        fixture.ReadOutput(fixture.FileSystem.Path.Combine(fixture.OutputRoot, "sitemap.xml"));

    private static string ReadLlmsTxt(ContentFixture fixture) =>
        fixture.ReadOutput(fixture.FileSystem.Path.Combine(fixture.OutputRoot, "llms.txt"));

    private static string ReadVersion(ContentFixture fixture, string relativePath) =>
        fixture.ReadOutput(fixture.FileSystem.Path.Combine(fixture.OutputRoot, relativePath));

    // The target of every entry, joined, because IsEquivalentTo disregards the order under test.
    private static string LlmsTxtLinks(ContentFixture fixture) =>
        string.Join(',', ReadLlmsTxt(fixture).Split('\n')
            .Where(static line => line.StartsWith("- [", StringComparison.Ordinal))
            .Select(static line => line[(line.IndexOf("](", StringComparison.Ordinal) + 2)..line.IndexOf(')', StringComparison.Ordinal)]));

    private static string LlmsTxtHeadings(ContentFixture fixture) =>
        string.Join(',', ReadLlmsTxt(fixture).Split('\n')
            .Where(static line => line.StartsWith("## ", StringComparison.Ordinal))
            .Select(static line => line[3..]));

    private static IEnumerable<XElement> SitemapUrls(ContentFixture fixture) =>
        XElement.Parse(ReadSitemap(fixture)).Elements(Sitemaps + "url");

    private static IEnumerable<string> SitemapLocations(ContentFixture fixture) =>
        SitemapUrls(fixture).Select(url => url.Element(Sitemaps + "loc")?.Value ?? string.Empty);

    // Filtered and not defaulted, because the absent element is what one of the cases is about.
    private static IEnumerable<string> SitemapRevisions(ContentFixture fixture) =>
        SitemapUrls(fixture).Select(url => url.Element(Sitemaps + "lastmod")?.Value).OfType<string>();

    private static string ReadPage(ContentFixture fixture, string outputPath) =>
        fixture.ReadOutput(fixture.FileSystem.Path.Combine(fixture.OutputRoot, outputPath));

    private static string TableAt(string page, int start) =>
        page[start..(page.IndexOf("</nav>", start, StringComparison.Ordinal) + "</nav>".Length)];

    // Encoded as base64, which is sensitive to the order of the bytes where IsEquivalentTo is not.
    private static string ReadBase64(ContentFixture fixture, string outputPath) =>
        Convert.ToBase64String(fixture.FileSystem.File.ReadAllBytes(Path.Combine(fixture.OutputRoot, outputPath)));

    private static string ReadFooter(ContentFixture fixture, string outputPath) =>
        FooterBlock().Match(ReadPage(fixture, outputPath)).Value;

    private static string ReadTable(ContentFixture fixture, string outputPath) =>
        TableBlock().Match(ReadPage(fixture, outputPath)).Value;

    private static string TableLinks(ContentFixture fixture, string outputPath) =>
        string.Join(',', TableLink().Matches(ReadTable(fixture, outputPath)).Select(match => match.Groups["href"].Value));

    private static string TableTypes(ContentFixture fixture, string outputPath) =>
        string.Join(',', TableRow().Matches(ReadTable(fixture, outputPath)).Select(match => match.Groups["type"].Value));

    private static string? ReadCanonical(ContentFixture fixture, string outputPath) =>
        Canonical(ReadPage(fixture, outputPath));

    private static string? Canonical(string html)
    {
        Match match = CanonicalLink().Match(html);

        return match.Success ? match.Groups["href"].Value : null;
    }

    private static string? CurrentEntry(ContentFixture fixture, string outputPath)
    {
        Match match = CurrentLink().Match(ReadPage(fixture, outputPath));

        return match.Success ? match.Groups["href"].Value : null;
    }

    // Joined instead of returned as a sequence, because IsEquivalentTo disregards the order under test.
    private static string ReadStylesheets(ContentFixture fixture, string outputPath) =>
        string.Join(',', StylesheetLink().Matches(ReadPage(fixture, outputPath)).Select(match => match.Groups["href"].Value));

    private static string ReadScripts(ContentFixture fixture, string outputPath) =>
        string.Join(',', ScriptTag().Matches(ReadPage(fixture, outputPath)).Select(match => match.Groups["src"].Value));

    // Matched across both tag shapes, because ScriptTag passes over the auto-render tag's onload attribute.
    private static string ReadMathAssets(ContentFixture fixture, string outputPath) =>
        string.Join(',', MathAsset().Matches(ReadPage(fixture, outputPath)).Select(match => match.Groups["url"].Value));

    private static string? ReadDiagramImport(ContentFixture fixture, string outputPath)
    {
        Match match = DiagramImport().Match(ReadPage(fixture, outputPath));

        return match.Success ? match.Groups["url"].Value : null;
    }

    private static string? ReadHighlighterImport(ContentFixture fixture, string outputPath)
    {
        Match match = HighlighterImport().Match(ReadPage(fixture, outputPath));

        return match.Success ? match.Groups["url"].Value : null;
    }

    private static string Package(string name, string version) =>
        $"https://cdn.jsdelivr.net/npm/{name}@{version}/dist";

    // Shiki's dist entry imports bare specifiers, so the page loads the bundled build jsDelivr serves instead.
    private static string Module(string name, string version) =>
        $"https://cdn.jsdelivr.net/npm/{name}@{version}/+esm";

    [GeneratedRegex("""<link rel="canonical" href="(?<href>[^"]*)">""")]
    private static partial Regex CanonicalLink();

    [GeneratedRegex("""<script defer src="(?<src>[^"]*)"></script>""")]
    private static partial Regex ScriptTag();

    [GeneratedRegex("""<link rel="stylesheet" href="(?<href>[^"]*)">""")]
    private static partial Regex StylesheetLink();

    [GeneratedRegex("(?:href|src)=\"(?<url>https://cdn\\.jsdelivr\\.net/npm/katex@[^\"]*)\"")]
    private static partial Regex MathAsset();

    [GeneratedRegex("import mermaid from \"(?<url>[^\"]*)\"")]
    private static partial Regex DiagramImport();

    [GeneratedRegex("import \\{[^}]*\\} from \"(?<url>[^\"]*/shiki@[^\"]*)\"")]
    private static partial Regex HighlighterImport();

    [GeneratedRegex("<script src=\"https://giscus\\.app/client\\.js\"")]
    private static partial Regex GiscusScript();

    [GeneratedRegex("aria-current=\"page\" href=\"(?<href>[^\"]*)\"")]
    private static partial Regex CurrentLink();

    [GeneratedRegex("<footer>.*?</footer>", RegexOptions.Singleline)]
    private static partial Regex FooterBlock();

    [GeneratedRegex("<table>.*?</table>", RegexOptions.Singleline)]
    private static partial Regex TableBlock();

    [GeneratedRegex("""<tr data-type="(?<type>[^"]*)">""")]
    private static partial Regex TableRow();

    [GeneratedRegex("""<a href="(?<href>[^"]*)">""")]
    private static partial Regex TableLink();

    [GeneratedRegex("<nav>.*?</nav>", RegexOptions.Singleline)]
    private static partial Regex NavigationBlock();

    [GeneratedRegex("href=\"(?<href>[^\"]*)\"")]
    private static partial Regex NavigationLink();

    [GeneratedRegex("<a[^>]*>(?<title>[^<]*)</a>")]
    private static partial Regex NavigationTitle();

    private static IEnumerable<string> ReadNavigation(ContentFixture fixture, string path)
    {
        string navigation = NavigationBlock().Match(fixture.ReadOutput(path)).Value;

        return NavigationLink()
            .Matches(navigation)
            .Select(match => match.Groups["href"].Value);
    }

    private static IEnumerable<string> ReadNavigationTitles(ContentFixture fixture, string path)
    {
        string navigation = NavigationBlock().Match(fixture.ReadOutput(path)).Value;

        return NavigationTitle()
            .Matches(navigation)
            .Select(match => match.Groups["title"].Value);
    }

    #endregion // Helpers
}
