using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

using Gelyn.Core;
using Gelyn.Model;
using Gelyn.Model.Options;

namespace Gelyn.Tests.Core;

/// <summary>
///     Unit tests for the <see cref="AtomFeed"/> class.
/// </summary>
[Category(Categories.Internal)]
public class AtomFeedTests
{
    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";

    #region Gate Tests

    /// <summary>
    ///     Verifies that no document is produced when no page qualifies, a feed with no entry having nothing
    ///     to put in the date it is required to carry.
    /// </summary>
    [Test]
    public async Task Render_Test_NoQualifyingPage_WritesNothing()
    {
        // Act
        byte[]? feed = Feed(Options(), [Page("post.html", "Post", "2026-01-01")]);

        // Assert
        await Assert.That(feed).IsNull();
    }

    /// <summary>
    ///     Verifies that a dated not-found page that opts into the feed does not make the feed qualify on its
    ///     own, so that a site without any other entry writes no feed.
    /// </summary>
    [Test]
    public async Task Render_Test_OnlyTheNotFoundPageQualifying_WritesNothing()
    {
        // Arrange
        ContentPage notFound = Page("404.html", "Not Found", "2026-01-01", inFeed: true) with { IsNotFoundPage = true };

        // Act
        byte[]? feed = Feed(Options(), [notFound]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(feed).IsNull();
            await Assert.That(AtomFeed.HasEntries([notFound])).IsFalse();
        }
    }

    #endregion // Gate Tests

    #region Membership Tests

    /// <summary>
    ///     Verifies that a page is an entry only when it opts in, and only when it declares a date.
    /// </summary>
    /// <remarks>
    ///     The dateless page declares the opt-in, which is the conflict only the opt-in model can express:
    ///     RFC 4287 requires an instant of every entry, so the page cannot become one however it asks.
    /// </remarks>
    [Test]
    public async Task Render_Test_Entries_RequireBothTheOptInAndADate()
    {
        // Arrange
        ContentPage[] pages =
        [
            Page("in.html", "In", "2026-01-01", inFeed: true),
            Page("out.html", "Out", "2026-01-02"),
            Page("dateless.html", "Dateless", date: null, inFeed: true),
        ];

        // Act
        string titles = Titles(Render(Options(), pages));

        // Assert
        await Assert.That(titles).IsEqualTo("In");
    }

    /// <summary>
    ///     Verifies that the not-found page is left out even when it opts in and declares a date, because the
    ///     host serves it at whichever address missed and it has no address of its own to link.
    /// </summary>
    [Test]
    public async Task Render_Test_NotFoundPage_IsLeftOut()
    {
        // Arrange
        ContentPage[] pages =
        [
            Page("in.html", "In", "2026-01-01", inFeed: true),
            Page("404.html", "Not Found", "2026-01-02", inFeed: true) with { IsNotFoundPage = true },
        ];

        // Act
        string titles = Titles(Render(Options(), pages));

        // Assert
        await Assert.That(titles).IsEqualTo("In");
    }

    /// <summary>
    ///     Verifies that entries run newest first, and that two entries sharing a date are ordered by title.
    /// </summary>
    [Test]
    public async Task Render_Test_Entries_AreOrderedNewestFirst()
    {
        // Arrange
        ContentPage[] pages =
        [
            Page("beta.html", "Beta", "2026-01-01", inFeed: true),
            Page("newest.html", "Newest", "2026-03-01", inFeed: true),
            Page("alpha.html", "Alpha", "2026-01-01", inFeed: true),
        ];

        // Act
        string titles = Titles(Render(Options(), pages));

        // Assert
        await Assert.That(titles).IsEqualTo("Newest,Alpha,Beta");
    }

    #endregion // Membership Tests

    #region Document Tests

    /// <summary>
    ///     Verifies that the elements RFC 4287 requires of a feed are all present.
    /// </summary>
    [Test]
    public async Task Render_Test_RequiredFeedElements_ArePresent()
    {
        // Act
        XElement feed = Render(Options(), [Page("post.html", "Post", "2026-01-01", inFeed: true)]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(feed.Name).IsEqualTo(Atom + "feed");
            await Assert.That(Value(feed, "id")).IsEqualTo("https://example.com/blog/");
            await Assert.That(Value(feed, "title")).IsEqualTo("Gelyn");
            await Assert.That(Value(feed, "updated")).IsEqualTo("2026-01-01T00:00:00Z");
            await Assert.That(feed.Element(Atom + "author")?.Element(Atom + "name")?.Value).IsEqualTo("Author");
        }
    }

    /// <summary>
    ///     Verifies that the elements RFC 4287 requires of an entry are all present, the alternate link among
    ///     them, which an entry carrying no content has to declare.
    /// </summary>
    [Test]
    public async Task Render_Test_RequiredEntryElements_ArePresent()
    {
        // Act
        XElement entry = Entries(Render(Options(), [Page("post.html", "Post", "2026-01-01", inFeed: true)])).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Value(entry, "id")).IsEqualTo("https://example.com/blog/post.html");
            await Assert.That(Value(entry, "title")).IsEqualTo("Post");
            await Assert.That(Value(entry, "updated")).IsEqualTo("2026-01-01T00:00:00Z");
            await Assert.That(Value(entry, "published")).IsEqualTo("2026-01-01T00:00:00Z");
            await Assert.That(Link(entry, "alternate")).IsEqualTo("https://example.com/blog/post.html");
        }
    }

    /// <summary>
    ///     Verifies that the feed links to itself and to the site, which is what lets a reader that was handed
    ///     the document alone find both again.
    /// </summary>
    [Test]
    public async Task Render_Test_FeedLinks_AddressTheFeedAndTheSite()
    {
        // Act
        XElement feed = Render(Options(), [Page("post.html", "Post", "2026-01-01", inFeed: true)]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Link(feed, "self")).IsEqualTo("https://example.com/blog/feed.xml");
            await Assert.That(Link(feed, "alternate")).IsEqualTo("https://example.com/blog/");
        }
    }

    /// <summary>
    ///     Verifies that a base URL addressing the root of a domain is handled as one, so that the feed does
    ///     not address a directory the site has no such thing as.
    /// </summary>
    [Test]
    [Arguments("https://example.com")]
    [Arguments("https://example.com/")]
    public async Task Render_Test_DomainRootBaseUrl_AddressesTheRoot(string baseUrl)
    {
        // Arrange
        SiteOptions options = Options(baseUrl);

        // Act
        XElement feed = Render(options, [Page("post.html", "Post", "2026-01-01", inFeed: true)]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Value(feed, "id")).IsEqualTo("https://example.com/");
            await Assert.That(Link(feed, "self")).IsEqualTo("https://example.com/feed.xml");
        }
    }

    /// <summary>
    ///     Verifies that the declaration states UTF-8, which is what the returned bytes are encoded in.
    /// </summary>
    /// <remarks>
    ///     Building the document over a writer of strings would have declared UTF-16 here, that being the
    ///     encoding of such a writer, and left the declaration contradicting the file written from it.
    /// </remarks>
    [Test]
    public async Task Render_Test_Declaration_StatesUtf8()
    {
        // Act
        string xml = Xml(Options(), [Page("post.html", "Post", "2026-01-01", inFeed: true)]);

        // Assert
        await Assert.That(xml).StartsWith("""<?xml version="1.0" encoding="utf-8"?>""");
    }

    /// <summary>
    ///     Verifies that a value carrying markup is escaped, and reads back as the text that went in.
    /// </summary>
    [Test]
    public async Task Render_Test_MarkupInAValue_IsEscaped()
    {
        // Arrange
        ContentPage page = Page("post.html", "Tom & <Jerry>", "2026-01-01", inFeed: true);

        // Act
        string xml = Xml(Options(), [page]);
        XElement entry = Entries(XElement.Parse(xml)).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(xml).Contains("Tom &amp; &lt;Jerry&gt;");
            await Assert.That(Value(entry, "title")).IsEqualTo("Tom & <Jerry>");
        }
    }

    #endregion // Document Tests

    #region Metadata Tests

    /// <summary>
    ///     Verifies that a site declaring no author, or a blank one, is published as anonymous, RFC 4287
    ///     requiring an author of a feed whose entries declare none and no page carrying one to declare.
    /// </summary>
    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Render_Test_AbsentAuthor_FallsBackToAnonymous(string? author)
    {
        // Arrange
        SiteOptions options = Options();
        options.Author = author;

        // Act
        XElement feed = Render(options, [Page("post.html", "Post", "2026-01-01", inFeed: true)]);

        // Assert
        await Assert.That(feed.Element(Atom + "author")?.Element(Atom + "name")?.Value).IsEqualTo("anonymous");
    }

    /// <summary>
    ///     Verifies that an entry describes itself from the description its own page declares, never from the
    ///     site description, and carries no summary when the page declares none.
    /// </summary>
    /// <remarks>
    ///     So two entries of one feed carry two summaries. The site description reaches the feed's
    ///     <c>subtitle</c> and stops there, which is what keeps it from standing in for a page that says
    ///     nothing about itself.
    /// </remarks>
    [Test]
    [Arguments("Page said it", "Page said it")]
    [Arguments(null, null)]
    [Arguments("", null)]
    [Arguments("   ", null)]
    public async Task Render_Test_Summary_ComesFromThePageDescription(string? pageDescription, string? expected)
    {
        // Arrange
        SiteOptions options = Options();
        options.Description = "Site said it";

        ContentPage page = Page("post.html", "Post", "2026-01-01", inFeed: true) with
        {
            Description = pageDescription,
        };

        // Act
        XElement entry = Entries(Render(options, [page])).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Value(entry, "summary")).IsEqualTo(expected);
            await Assert.That(Value(entry.Parent!, "subtitle")).IsEqualTo("Site said it");
        }
    }

    /// <summary>
    ///     Verifies that each entry carries the summary of the page it stands for, which is what the page
    ///     description buys over one summary repeated across the whole feed.
    /// </summary>
    [Test]
    public async Task Render_Test_Summary_IsWrittenPerEntry()
    {
        // Arrange
        ContentPage[] pages =
        [
            Page("first.html", "First", "2026-02-01", inFeed: true) with { Description = "About the first" },
            Page("second.html", "Second", "2026-01-01", inFeed: true) with { Description = "About the second" },
        ];

        // Act
        XElement feed = Render(Options(), pages);

        // Assert
        string summaries = string.Join(',', Entries(feed).Select(entry => Value(entry, "summary")));

        await Assert.That(summaries).IsEqualTo("About the first,About the second");
    }

    /// <summary>
    ///     Verifies that an entry is published on the date its page declares and updated on the date its page
    ///     was revised, which are the two distinct instants Atom asks for.
    /// </summary>
    [Test]
    public async Task Render_Test_Entry_SeparatesTheRevisionFromThePublication()
    {
        // Arrange
        ContentPage page = Page("post.html", "Post", "2026-01-01", inFeed: true, revised: "2026-03-04");

        // Act
        XElement entry = Entries(Render(Options(), [page])).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Value(entry, "published")).IsEqualTo("2026-01-01T00:00:00Z");
            await Assert.That(Value(entry, "updated")).IsEqualTo("2026-03-04T00:00:00Z");
        }
    }

    /// <summary>
    ///     Verifies that an entry whose page declares no revision carries one instant in both elements.
    /// </summary>
    [Test]
    public async Task Render_Test_Entry_RepeatsThePublicationWithoutARevision()
    {
        // Act
        XElement entry = Entries(Render(Options(), [Page("post.html", "Post", "2026-01-01", inFeed: true)])).Single();

        // Assert
        await Assert.That(Value(entry, "updated")).IsEqualTo(Value(entry, "published"));
    }

    /// <summary>
    ///     Verifies that the feed is dated from the most recent revision among its entries and not from the
    ///     entry it lists first, which is the most recently published one.
    /// </summary>
    /// <remarks>
    ///     The two differ as soon as an older post is revised: the entry order is unchanged, because a reader
    ///     lists by publication, while the feed itself has changed and has to say so.
    /// </remarks>
    [Test]
    public async Task Render_Test_Feed_IsDatedFromTheNewestRevision()
    {
        // Arrange
        ContentPage[] pages =
        [
            Page("new.html", "New", "2026-05-01", inFeed: true),
            Page("old.html", "Old", "2026-01-01", inFeed: true, revised: "2026-09-09"),
        ];

        // Act
        XElement feed = Render(Options(), pages);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Value(feed, "updated")).IsEqualTo("2026-09-09T00:00:00Z");
            await Assert.That(Titles(feed)).IsEqualTo("New,Old");
        }
    }

    /// <summary>
    ///     Verifies that an entry carries one category per category its page declares, in the order declared
    ///     and between the link and the summary, and that an entry whose page declares none carries none.
    /// </summary>
    [Test]
    public async Task Render_Test_Entry_CarriesOneCategoryPerDeclaredCategory()
    {
        // Arrange
        ContentPage[] pages =
        [
            Page("first.html", "First", "2026-02-01", inFeed: true) with { Categories = ["linux", "dotnet"], Description = "About the first" },
            Page("second.html", "Second", "2026-01-01", inFeed: true),
        ];

        // Act
        XElement[] entries = [.. Entries(Render(Options(), pages))];

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Terms(entries[0])).IsEqualTo("linux,dotnet");
            await Assert.That(Terms(entries[1])).IsEmpty();
            await Assert.That(string.Join(',', entries[0].Elements().Select(static element => element.Name.LocalName)))
                .IsEqualTo("id,title,updated,published,link,category,category,summary");
        }
    }

    /// <summary>
    ///     Verifies that markup in a category is escaped, so that the term reads back as the page declares it.
    /// </summary>
    [Test]
    public async Task Render_Test_CategoryTerm_IsEscaped()
    {
        // Arrange
        ContentPage page = Page("post.html", "Post", "2026-01-01", inFeed: true) with { Categories = ["a&b<c\"d"] };

        // Act
        XElement entry = Entries(Render(Options(), [page])).Single();

        // Assert
        await Assert.That(Terms(entry)).IsEqualTo("a&b<c\"d");
    }

    #endregion // Metadata Tests

    #region Determinism Tests

    /// <summary>
    ///     Verifies that the same pages render to the same bytes, so that a build of unchanged content leaves
    ///     the feed as the build before it wrote it.
    /// </summary>
    /// <remarks>
    ///     This is what dating the feed from its newest entry buys, where a build timestamp would have made
    ///     every build differ and cost the output the determinism the rest of it has.
    /// </remarks>
    [Test]
    public async Task Render_Test_SameInput_ProducesIdenticalBytes()
    {
        // Arrange
        ContentPage[] pages = [Page("post.html", "Post", "2026-01-01", inFeed: true)];

        // Act and Assert
        // Compared as base64, which is sensitive to the order of the bytes where IsEquivalentTo is not.
        string first = Convert.ToBase64String(Document(Options(), pages));
        string second = Convert.ToBase64String(Document(Options(), pages));

        await Assert.That(first).IsEqualTo(second);
    }

    #endregion // Determinism Tests

    #region Helpers

    private static SiteOptions Options(string baseUrl = "https://example.com/blog") =>
        new()
        {
            Title = "Gelyn",
            Author = "Author",
            Description = null,
            BaseUrl = new Uri(baseUrl, UriKind.Absolute),
        };

    private static ContentPage Page(
        string outputPath,
        string title,
        string? date,
        bool inFeed = false,
        string? revised = null) =>
        new()
        {
            SourcePath = Path.ChangeExtension(outputPath, ".md"),
            OutputPath = outputPath,
            Href = $"/blog/{outputPath}",
            Title = title,
            Description = null,
            Date = Parse(date),

            // Resolved the way Mapper resolves it, so that a case declaring no revision carries the fallback
            // the renderer is handed in a build and not a null the renderer never sees.
            Revised = Parse(revised) ?? Parse(date),
            EnableMathRendering = false,
            EnableDiagramRendering = false,
            EnableSyntaxHighlighting = false,
            EnableComments = false,
            Body = ReadOnlyMemory<byte>.Empty,
            MarkdownBody = ReadOnlyMemory<byte>.Empty,
            InNavigation = false,
            IsNotFoundPage = false,
            InFeed = inFeed,
            Stylesheets = [],
            Scripts = [],
            Favicon = null,
            UnknownKeys = [],
            InvalidValues = [],
        };

    private static DateOnly? Parse(string? date) =>
        date is null ? null : DateOnly.Parse(date, CultureInfo.InvariantCulture);

    private static byte[]? Feed(SiteOptions options, IReadOnlyList<ContentPage> pages) =>
        AtomFeed.Render(options, options.BaseUrl ?? throw new ArgumentException("Every case declares a base URL.", nameof(options)), pages);

    // A case that inspects the document always has a page that qualifies, so a missing document fails it here.
    private static byte[] Document(SiteOptions options, IReadOnlyList<ContentPage> pages) =>
        Feed(options, pages) ?? throw new InvalidOperationException("No page qualifies for the feed.");

    private static string Xml(SiteOptions options, IReadOnlyList<ContentPage> pages) =>
        Encoding.UTF8.GetString(Document(options, pages));

    private static XElement Render(SiteOptions options, IReadOnlyList<ContentPage> pages) =>
        XElement.Parse(Xml(options, pages));

    private static IEnumerable<XElement> Entries(XElement feed) =>
        feed.Elements(Atom + "entry");

    // Joined instead of compared as a sequence, because IsEquivalentTo disregards the order under test.
    private static string Titles(XElement feed) =>
        string.Join(',', Entries(feed).Select(entry => entry.Element(Atom + "title")?.Value ?? string.Empty));

    private static string Terms(XElement entry) =>
        string.Join(',', entry.Elements(Atom + "category").Select(category => category.Attribute("term")?.Value));

    private static string? Value(XElement parent, string name) =>
        parent.Element(Atom + name)?.Value;

    // Matched on the relation, because a feed and an entry both carry more than one link.
    private static string? Link(XElement parent, string relation) =>
        parent.Elements(Atom + "link").FirstOrDefault(link => Relation(link) == relation)?.Attribute("href")?.Value;

    private static string? Relation(XElement link) =>
        link.Attribute("rel")?.Value;

    #endregion
}
