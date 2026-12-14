using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using Gelyn.Core;
using Gelyn.Model;
using Gelyn.Model.Options;

namespace Gelyn.Tests.Core;

/// <summary>
///     Unit tests for the <see cref="LlmsTxt"/> class.
/// </summary>
[Category(Categories.Internal)]
public class LlmsTxtTests
{
    #region Header Tests

    /// <summary>
    ///     Verifies that a site with neither a description nor a base URL opens on the title alone, the one part
    ///     the proposal requires.
    /// </summary>
    [Test]
    public async Task Render_Test_BareSite_OpensOnTheTitleAlone()
    {
        // Arrange
        var options = new SiteOptions { Title = "Docs" };

        // Act
        string text = Render(options, [Page("index.html", "Home")]);

        // Assert
        await Assert.That(text).IsEqualTo("# Docs\n\n## Pages\n\n- [Home](index.md)\n");
    }

    /// <summary>
    ///     Verifies that the site description becomes the blockquote and the base URL the line that relative
    ///     links resolve against, ending on a slash as a directory does.
    /// </summary>
    [Test]
    public async Task Render_Test_DescriptionAndBaseUrl_FollowTheTitle()
    {
        // Arrange
        var options = new SiteOptions
        {
            Title = "Docs",
            Description = "A site.",
            BaseUrl = new Uri("https://example.com/gelyn", UriKind.Absolute),
        };

        // Act
        string text = Render(options, [Page("index.html", "Home") with { Href = "/gelyn/index.html" }]);

        // Assert
        await Assert.That(text).IsEqualTo(
            "# Docs\n\n> A site.\n\nBase URL: https://example.com/gelyn/\n\n## Pages\n\n- [Home](index.md)\n");
    }

    /// <summary>
    ///     Verifies that every line of a description holding a line break carries the blockquote marker, so that
    ///     the quote does not end at the break.
    /// </summary>
    [Test]
    public async Task Render_Test_MultilineDescription_QuotesEveryLine()
    {
        // Arrange
        var options = new SiteOptions { Title = "Docs", Description = "First line.\r\n\r\nSecond line." };

        // Act
        string text = Render(options, []);

        // Assert
        await Assert.That(text).IsEqualTo("# Docs\n\n> First line.\n>\n> Second line.\n");
    }

    #endregion // Header Tests

    #region Section Tests

    /// <summary>
    ///     Verifies that the pages are listed in the order given, which is scan order, and that the not-found
    ///     page is left out, because it has no address of its own to list.
    /// </summary>
    [Test]
    public async Task Render_Test_Pages_KeepTheirOrderWithoutTheNotFoundPage()
    {
        // Arrange
        ContentPage[] pages =
        [
            Page("index.html", "Home"),
            Page("zebra.html", "Zebra"),
            Page("404.html", "Not found") with { IsNotFoundPage = true },
            Page("apple.html", "Apple"),
        ];

        // Act
        string text = Render(new SiteOptions(), pages);

        // Assert
        await Assert.That(text).EndsWith(
            "## Pages\n\n- [Home](index.md)\n- [Zebra](zebra.md)\n- [Apple](apple.md)\n");
    }

    /// <summary>
    ///     Verifies that each top-level directory gets a section headed by the title of its index, that a
    ///     directory without an index is headed by its name, and that a nested directory stays inside the
    ///     section of its top-level directory.
    /// </summary>
    [Test]
    public async Task Render_Test_TopLevelDirectories_FormSections()
    {
        // Arrange
        ContentPage[] pages =
        [
            Page("index.html", "Home"),
            Page(Native("blog/index.html"), "Blog"),
            Page(Native("blog/hello.html"), "Hello"),
            Page(Native("blog/2026/retro.html"), "Retro"),
            Page(Native("notes/one.html"), "One"),
        ];

        // Act
        string text = Render(new SiteOptions(), pages);

        // Assert
        await Assert.That(text).EndsWith(
            "## Pages\n\n- [Home](index.md)\n\n" +
            "## Blog\n\n- [Blog](blog/index.md)\n- [Hello](blog/hello.md)\n- [Retro](blog/2026/retro.md)\n\n" +
            "## notes\n\n- [One](notes/one.md)\n");
    }

    /// <summary>
    ///     Verifies that a site without root pages writes no root section, a heading without entries telling an
    ///     agent nothing.
    /// </summary>
    [Test]
    public async Task Render_Test_NoRootPages_WritesNoRootSection()
    {
        // Act
        string text = Render(new SiteOptions { Title = "Docs" }, [Page(Native("blog/hello.html"), "Hello")]);

        // Assert
        await Assert.That(text).IsEqualTo("# Docs\n\n## blog\n\n- [Hello](blog/hello.md)\n");
    }

    #endregion // Section Tests

    #region Entry Tests

    /// <summary>
    ///     Verifies that a page's description becomes the note of its entry.
    /// </summary>
    [Test]
    public async Task Render_Test_PageDescription_BecomesTheNote()
    {
        // Act
        string text = Render(new SiteOptions(), [Page("cli.html", "CLI") with { Description = "Every command." }]);

        // Assert
        await Assert.That(text).EndsWith("- [CLI](cli.md): Every command.\n");
    }

    /// <summary>
    ///     Verifies that the note is left out while the page declares no description, or one equal to the
    ///     site's, which the blockquote carries already.
    /// </summary>
    [Test]
    [Arguments(null)]
    [Arguments(" ")]
    [Arguments("A site.")]
    public async Task Render_Test_Note_IsLeftOutWhenItAddsNothing(string? description)
    {
        // Arrange
        var options = new SiteOptions { Description = "A site." };

        // Act
        string text = Render(options, [Page("index.html", "Home") with { Description = description }]);

        // Assert
        await Assert.That(text).EndsWith("- [Home](index.md)\n");
    }

    /// <summary>
    ///     Verifies that a description holding line breaks is folded onto the entry's line, since a break
    ///     would end the list item.
    /// </summary>
    [Test]
    public async Task Render_Test_MultilineNote_IsFoldedOntoOneLine()
    {
        // Act
        string text = Render(new SiteOptions(), [Page("a.html", "A") with { Description = "One\r\ntwo\nthree " }]);

        // Assert
        await Assert.That(text).EndsWith("- [A](a.md): One two three\n");
    }

    /// <summary>
    ///     Verifies that a backslash or a bracket in a title is escaped, so that it cannot end the link text
    ///     early.
    /// </summary>
    [Test]
    public async Task Render_Test_BracketsInATitle_AreEscaped()
    {
        // Act
        string text = Render(new SiteOptions(), [Page("a.html", @"Arrays [] and \ paths")]);

        // Assert
        await Assert.That(text).EndsWith(@"- [Arrays \[\] and \\ paths](a.md)" + "\n");
    }

    /// <summary>
    ///     Verifies that a link keeps the percent-encoding of the href, so that a name holding a space or a
    ///     reserved character still addresses its page.
    /// </summary>
    [Test]
    public async Task Render_Test_PercentEncodedHref_KeepsItsEncoding()
    {
        // Arrange
        ContentPage page = Page(Native("c# tips/a b.html"), "Tips") with { Href = "/c%23%20tips/a%20b.html" };

        // Act
        string text = Render(new SiteOptions(), [page]);

        // Assert
        await Assert.That(text).EndsWith("- [Tips](c%23%20tips/a%20b.md)\n");
    }

    /// <summary>
    ///     Verifies that the path of the base URL, which every href opens with, is removed from each link, so
    ///     that the link is relative to the document at the output root.
    /// </summary>
    [Test]
    [Arguments("https://example.com/gelyn/docs")]
    [Arguments("https://example.com/gelyn/docs/")]
    public async Task Render_Test_BaseUrlPath_IsRemovedFromEveryLink(string baseUrl)
    {
        // Arrange
        var options = new SiteOptions { BaseUrl = new Uri(baseUrl, UriKind.Absolute) };
        ContentPage page = Page(Native("blog/hello.html"), "Hello") with { Href = "/gelyn/docs/blog/hello.html" };

        // Act
        string text = Render(options, [page]);

        // Assert
        await Assert.That(text).EndsWith("- [Hello](blog/hello.md)\n");
    }

    #endregion // Entry Tests

    #region Determinism Tests

    /// <summary>
    ///     Verifies that the document ends every line on a line feed alone, ends on exactly one, and carries no
    ///     byte order mark.
    /// </summary>
    [Test]
    public async Task Render_Test_Document_UsesLineFeedsWithoutAByteOrderMark()
    {
        // Arrange
        var options = new SiteOptions { Description = "A site.", BaseUrl = new Uri("https://example.com") };

        // Act
        byte[] document = LlmsTxt.Render(options, [Page("index.html", "Home"), Page(Native("a/b.html"), "B")]);
        string text = Encoding.UTF8.GetString(document);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(document[0]).IsEqualTo((byte)'#');
            await Assert.That(text).DoesNotContain("\r");
            await Assert.That(text).EndsWith("\n");
            await Assert.That(text).DoesNotEndWith("\n\n");
        }
    }

    /// <summary>
    ///     Verifies that the same input renders to the same bytes, so that a build of unchanged content leaves
    ///     the document as the build before it wrote it.
    /// </summary>
    [Test]
    public async Task Render_Test_SameInput_ProducesIdenticalBytes()
    {
        // Arrange
        var options = new SiteOptions { Description = "A site." };
        ContentPage[] pages = [Page("index.html", "Home"), Page(Native("blog/index.html"), "Blog")];

        // Act and Assert
        // Compared as base64, which is sensitive to the order of the bytes where IsEquivalentTo is not.
        string first = Convert.ToBase64String(LlmsTxt.Render(options, pages));
        string second = Convert.ToBase64String(LlmsTxt.Render(options, pages));

        await Assert.That(first).IsEqualTo(second);
    }

    #endregion // Determinism Tests

    #region Helpers

    private static string Native(string outputPath) =>
        outputPath.Replace('/', Path.DirectorySeparatorChar);

    private static ContentPage Page(string outputPath, string title) =>
        new()
        {
            SourcePath = Path.ChangeExtension(outputPath, ".md"),
            OutputPath = outputPath,
            Href = $"/{outputPath.Replace(Path.DirectorySeparatorChar, '/')}",
            Title = title,
            Description = null,
            Date = null,
            Revised = null,
            EnableMathRendering = false,
            EnableDiagramRendering = false,
            EnableSyntaxHighlighting = false,
            EnableComments = false,
            Body = ReadOnlyMemory<byte>.Empty,
            MarkdownBody = ReadOnlyMemory<byte>.Empty,
            InNavigation = true,
            IsNotFoundPage = false,
            InFeed = false,
            Stylesheets = [],
            Scripts = [],
            Favicon = null,
            UnknownKeys = [],
            InvalidValues = [],
        };

    private static string Render(SiteOptions options, IReadOnlyList<ContentPage> pages) =>
        Encoding.UTF8.GetString(LlmsTxt.Render(options, pages));

    #endregion
}
