using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using Gelyn.Components;
using Gelyn.Core.Context;
using Gelyn.Core.Internals.Primitives;
using Gelyn.Model;
using Gelyn.Model.Options;

namespace Gelyn.Tests.Components;

/// <summary>
///     Unit tests for the <see cref="HeadComponent"/> class.
/// </summary>
[Category(Categories.Internal)]
public class HeadComponentTests
{
    #region Author Tests

    /// <summary>
    ///     Verifies that a configured author is stated as metadata, escaped for the attribute it sits in.
    /// </summary>
    [Test]
    public async Task Render_Test_Author_IsStatedWhenConfigured()
    {
        // Arrange
        var options = new SiteOptions { Author = "Ann & Bob" };

        // Act
        string head = Render(options);

        // Assert
        await Assert.That(head).Contains("""<meta name="author" content="Ann &amp; Bob">""");
    }

    /// <summary>
    ///     Verifies that an author nobody configured is left out and never stated as an empty value.
    /// </summary>
    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Render_Test_BlankAuthor_IsOmitted(string? author)
    {
        // Arrange
        var options = new SiteOptions { Author = author };

        // Act
        string head = Render(options);

        // Assert
        await Assert.That(head).DoesNotContain("name=\"author\"");
    }

    #endregion // Author Tests

    #region Description Tests

    /// <summary>
    ///     Verifies that a page describing itself overrides the description the site carries, so that one
    ///     page can state what it is about on a site that states something broader.
    /// </summary>
    [Test]
    public async Task Render_Test_PageDescription_OverridesTheSiteDescription()
    {
        // Arrange
        var options = new SiteOptions { Description = "Notes about software" };

        // Act
        string head = Render(options, pageDescription: "About the author");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(head).Contains("""<meta name="description" content="About the author">""");
            await Assert.That(head).DoesNotContain("Notes about software");
        }
    }

    /// <summary>
    ///     Verifies that a page describing nothing falls back to the description the site carries.
    /// </summary>
    [Test]
    public async Task Render_Test_AbsentPageDescription_FallsBackToTheSite()
    {
        // Arrange
        var options = new SiteOptions { Description = "Notes about software" };

        // Act
        string head = Render(options);

        // Assert
        await Assert.That(head).Contains("""<meta name="description" content="Notes about software">""");
    }

    /// <summary>
    ///     Verifies that a description neither the page nor the site carries is left out altogether.
    /// </summary>
    [Test]
    public async Task Render_Test_AbsentDescription_IsOmitted()
    {
        // Act
        string head = Render(new SiteOptions());

        // Assert
        await Assert.That(head).DoesNotContain("name=\"description\"");
    }

    #endregion // Description Tests

    #region Favicon Tests

    /// <summary>
    ///     Verifies that the icon resolved for a page is linked explicitly, which is what reaches an icon a
    ///     browser would not request of its own accord.
    /// </summary>
    [Test]
    public async Task Render_Test_Favicon_IsLinkedWhenResolved()
    {
        // Act
        string head = Render(new SiteOptions(), favicon: "/blog/favicon.ico");

        // Assert
        await Assert.That(head).Contains("""<link rel="icon" href="/blog/favicon.ico">""");
    }

    /// <summary>
    ///     Verifies that an icon path is escaped for the attribute it sits in.
    /// </summary>
    [Test]
    public async Task Render_Test_Favicon_IsEscaped()
    {
        // Act
        string head = Render(new SiteOptions(), favicon: "/a&b/favicon.ico");

        // Assert
        await Assert.That(head).Contains("""<link rel="icon" href="/a&amp;b/favicon.ico">""");
    }

    /// <summary>
    ///     Verifies that a site carrying no icon emits no link, not even an empty one.
    /// </summary>
    [Test]
    public async Task Render_Test_AbsentFavicon_IsOmitted()
    {
        // Act
        string head = Render(new SiteOptions());

        // Assert
        await Assert.That(head).DoesNotContain("rel=\"icon\"");
    }

    #endregion // Favicon Tests

    #region Revision Tests

    /// <summary>
    ///     Verifies that a page declaring a revision states that date and not the one it was published on.
    /// </summary>
    [Test]
    public async Task Render_Test_Revision_IsStatedOverThePublicationDate()
    {
        // Act
        string head = Render(new SiteOptions(), date: "2026-09-14", revised: "2026-10-08");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(head).Contains("""<meta name="revised" content="2026-10-08">""");
            await Assert.That(head).DoesNotContain("2026-09-14");
        }
    }

    /// <summary>
    ///     Verifies that a page declaring no revision states its publication date, a page published and never
    ///     revised since having been last revised on the day it went out.
    /// </summary>
    [Test]
    public async Task Render_Test_AbsentRevision_FallsBackToThePublicationDate()
    {
        // Act
        string head = Render(new SiteOptions(), date: "2026-09-14");

        // Assert
        await Assert.That(head).Contains("""<meta name="revised" content="2026-09-14">""");
    }

    /// <summary>
    ///     Verifies that a page declaring neither date states no revision at all, never an empty value.
    /// </summary>
    [Test]
    public async Task Render_Test_UndatedPage_StatesNoRevision()
    {
        // Act
        string head = Render(new SiteOptions());

        // Assert
        await Assert.That(head).DoesNotContain("""name="revised""");
    }

    #endregion // Revision Tests

    #region Not Found Tests

    /// <summary>
    ///     Verifies that every other page is canonical at its own address and carries no robots directive.
    /// </summary>
    [Test]
    public async Task Render_Test_Page_IsCanonicalAndIndexable()
    {
        // Act
        string head = Render(new SiteOptions { BaseUrl = new Uri("https://example.com/blog") });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(head).Contains("""<link rel="canonical" href="https://example.com/index.html">""");
            await Assert.That(head).DoesNotContain("""name="robots""");
            await Assert.That(head).DoesNotContain("<base");
        }
    }

    /// <summary>
    ///     Verifies that the not-found page resolves its relative links against the site root, because the host
    ///     serves it at whichever address missed, however deep that is.
    /// </summary>
    [Test]
    [Arguments("https://example.com/blog", """<base href="/blog/">""")]
    [Arguments("https://example.com", """<base href="/">""")]
    [Arguments(null, """<base href="/">""")]
    public async Task Render_Test_NotFoundPage_ResolvesLinksAgainstTheRoot(string? baseUrl, string expected)
    {
        // Arrange
        var options = new SiteOptions { BaseUrl = baseUrl is null ? null : new Uri(baseUrl) };

        // Act
        string head = Render(options, isNotFound: true);

        // Assert
        await Assert.That(head).Contains(expected);
    }

    /// <summary>
    ///     Verifies that the not-found page names no canonical address and asks not to be indexed, because the
    ///     host serves it at whichever address missed.
    /// </summary>
    [Test]
    public async Task Render_Test_NotFoundPage_IsNeitherCanonicalNorIndexed()
    {
        // Act
        string head = Render(new SiteOptions { BaseUrl = new Uri("https://example.com/blog") }, isNotFound: true);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(head).DoesNotContain("""rel="canonical""");
            await Assert.That(head).Contains("""<meta name="robots" content="noindex">""");
        }
    }

    #endregion // Not Found Tests

    #region Feed Tests

    /// <summary>
    ///     Verifies that a site publishing a feed points every page at it, which is how a reader and a
    ///     browser extension find the file.
    /// </summary>
    [Test]
    public async Task Render_Test_Feed_IsAnnouncedWhenPublished()
    {
        // Arrange
        var options = new SiteOptions
        {
            Title = "Gelyn",
            BaseUrl = new Uri("https://example.com", UriKind.Absolute),
            EnableFeed = true,
        };

        // Act
        string head = Render(options, hasFeedEntry: true);

        // Assert
        await Assert.That(head).Contains(
            """<link rel="alternate" type="application/atom+xml" href="https://example.com/feed.xml" title="Gelyn">""");
    }

    /// <summary>
    ///     Verifies that the link addresses the feed below the path the base URL names, a site served from a
    ///     subdirectory publishing its feed there and not at the root of the domain.
    /// </summary>
    /// <remarks>
    ///     The regression this guards is the one the renderer documents: <c>feed.xml</c> is a relative
    ///     reference, so resolving it against a base URL naming no directory drops that URL's last segment.
    /// </remarks>
    [Test]
    public async Task Render_Test_Feed_KeepsThePathOfTheBaseUrl()
    {
        // Arrange
        var options = new SiteOptions
        {
            BaseUrl = new Uri("https://example.com/gelyn/docs", UriKind.Absolute),
            EnableFeed = true,
        };

        // Act
        string head = Render(options, hasFeedEntry: true);

        // Assert
        await Assert.That(head)
            .Contains("https://example.com/gelyn/docs/feed.xml")
            .And.DoesNotContain("https://example.com/feed.xml");
    }

    /// <summary>
    ///     Verifies that no page announces a feed unless both switches are on, the file being written only
    ///     when both are, even with an entry to publish, and that a page announces none by default.
    /// </summary>
    [Test]
    [Arguments(null, true)]
    [Arguments("https://example.com", false)]
    [Arguments(null, false)]
    public async Task Render_Test_Feed_IsAnnouncedByNeitherSwitchAlone(string? baseUrl, bool enableFeed)
    {
        // Arrange
        var options = new SiteOptions
        {
            BaseUrl = baseUrl is null ? null : new Uri(baseUrl, UriKind.Absolute),
            EnableFeed = enableFeed,
        };

        // Act
        string head = Render(options, hasFeedEntry: true);

        // Assert
        await Assert.That(head).DoesNotContain("""rel="alternate""");
    }

    /// <summary>
    ///     Verifies that a site with both switches on announces nothing while no page qualifies as an entry,
    ///     the build writing no document for such a site to point at.
    /// </summary>
    [Test]
    public async Task Render_Test_Feed_IsNotAnnouncedWithoutAnEntry()
    {
        // Arrange
        var options = new SiteOptions
        {
            BaseUrl = new Uri("https://example.com", UriKind.Absolute),
            EnableFeed = true,
        };

        // Act
        string head = Render(options);

        // Assert
        await Assert.That(head).DoesNotContain("""rel="alternate""");
    }

    /// <summary>
    ///     Verifies that a site title is escaped for the attribute it is written into.
    /// </summary>
    [Test]
    public async Task Render_Test_Feed_EscapesTheSiteTitle()
    {
        // Arrange
        var options = new SiteOptions
        {
            Title = "Ann & Bob",
            BaseUrl = new Uri("https://example.com", UriKind.Absolute),
            EnableFeed = true,
        };

        // Act
        string head = Render(options, hasFeedEntry: true);

        // Assert
        await Assert.That(head).Contains("""title="Ann &amp; Bob">""");
    }

    #endregion // Feed Tests

    #region Markdown Version Tests

    /// <summary>
    ///     Verifies that a page announces its Markdown version at its own path with the extension replaced,
    ///     keeping the path of the base URL as every root-relative link does.
    /// </summary>
    [Test]
    public async Task Render_Test_MarkdownVersion_IsAnnouncedBesideThePage()
    {
        // Arrange
        var options = new SiteOptions { BaseUrl = new Uri("https://example.com/gelyn"), EnableLlmsTxt = true };

        // Act
        string head = Render(options, outputPath: Path.Combine("blog", "hello.html"), href: "/gelyn/blog/hello.html");

        // Assert
        await Assert.That(head).Contains("""<link rel="alternate" type="text/markdown" href="/gelyn/blog/hello.md">""");
    }

    /// <summary>
    ///     Verifies that the announcement keeps the percent-encoding of the href, so that a name holding a space
    ///     or a reserved character still addresses its version.
    /// </summary>
    [Test]
    public async Task Render_Test_MarkdownVersion_KeepsThePercentEncoding()
    {
        // Act
        string head = Render(new SiteOptions { EnableLlmsTxt = true }, href: "/c%23%20tips/a%20b.html");

        // Assert
        await Assert.That(head).Contains("""href="/c%23%20tips/a%20b.md">""");
    }

    /// <summary>
    ///     Verifies that no version is announced while the setting is off, the build writing none.
    /// </summary>
    [Test]
    public async Task Render_Test_MarkdownVersion_IsNotAnnouncedWhileTheSettingIsOff()
    {
        // Act
        string head = Render(new SiteOptions { BaseUrl = new Uri("https://example.com") });

        // Assert
        await Assert.That(head).DoesNotContain("text/markdown");
    }

    /// <summary>
    ///     Verifies that the not-found page announces no version, because it has no address of its own and the
    ///     build writes none for it.
    /// </summary>
    [Test]
    public async Task Render_Test_MarkdownVersion_IsNotAnnouncedOnTheNotFoundPage()
    {
        // Act
        string head = Render(new SiteOptions { EnableLlmsTxt = true }, isNotFound: true, outputPath: "404.html");

        // Assert
        await Assert.That(head).DoesNotContain("text/markdown");
    }

    #endregion // Markdown Version Tests

    #region Title Tests

    /// <summary>
    ///     Verifies that the landing page is titled after the site alone.
    /// </summary>
    [Test]
    public async Task Render_Test_Title_LandingPage_IsTheSiteTitle()
    {
        // Arrange
        var options = new SiteOptions { Title = "Gelyn" };

        // Act
        string head = Render(options);

        // Assert
        await Assert.That(head).Contains("<title>Gelyn</title>");
    }

    /// <summary>
    ///     Verifies that every other page follows its own title with the site title, a section index included.
    /// </summary>
    [Test]
    [Arguments("about.html", "About", "About - Gelyn")]
    [Arguments("blog/index.html", "Blog", "Blog - Gelyn")]
    public async Task Render_Test_Title_OtherPage_EndsWithTheSiteTitle(string outputPath, string pageTitle, string expected)
    {
        // Arrange
        var options = new SiteOptions { Title = "Gelyn" };

        // Act
        string head = Render(options, outputPath: Path.Combine(outputPath.Split('/')), pageTitle: pageTitle);

        // Assert
        await Assert.That(head).Contains($"<title>{expected}</title>");
    }

    /// <summary>
    ///     Verifies that both titles are escaped for the element they are written into.
    /// </summary>
    [Test]
    public async Task Render_Test_Title_EscapesBothTitles()
    {
        // Arrange
        var options = new SiteOptions { Title = "Ann & Bob" };

        // Act
        string head = Render(options, outputPath: "faq.html", pageTitle: "Q&A");

        // Assert
        await Assert.That(head).Contains("<title>Q&amp;A - Ann &amp; Bob</title>");
    }

    #endregion // Title Tests

    #region Helpers

    private static DateOnly? Parse(string? date) =>
        date is null ? null : DateOnly.Parse(date, CultureInfo.InvariantCulture);

    private static string Render(
        SiteOptions options,
        string? pageDescription = null,
        string? favicon = null,
        string? date = null,
        string? revised = null,
        bool hasFeedEntry = false,
        bool isNotFound = false,
        string outputPath = "index.html",
        string pageTitle = "Home",
        string? href = null)
    {
        var page = new ContentPage
        {
            SourcePath = "index.md",
            OutputPath = outputPath,
            Href = href ?? $"/{outputPath.Replace('\\', '/')}",
            Title = pageTitle,
            Description = pageDescription,
            Date = Parse(date),
            Revised = Parse(revised) ?? Parse(date),
            EnableMathRendering = false,
            EnableDiagramRendering = false,
            EnableSyntaxHighlighting = false,
            EnableComments = false,
            Body = "<p>Home</p>"u8.ToArray(),
            MarkdownBody = ReadOnlyMemory<byte>.Empty,
            InNavigation = true,
            IsNotFoundPage = isNotFound,
            InFeed = false,
            Stylesheets = [],
            Scripts = [],
            Favicon = favicon,
            UnknownKeys = [],
            InvalidValues = [],
        };

        // The entry sits on a second page, so the announcement is shown to follow the site and not the page.
        IReadOnlyList<ContentPage> documents = hasFeedEntry
            ? [page, page with { Href = "/post.html", InFeed = true, Date = new DateOnly(2026, 1, 1) }]
            : [page];

        using var buffer = new PageBuffer();
        HeadComponent.Render(new LayoutContext(options, documents), page, buffer);

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    #endregion
}
