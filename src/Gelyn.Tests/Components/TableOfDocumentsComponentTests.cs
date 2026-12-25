using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

using Gelyn.Components;
using Gelyn.Core.Context;
using Gelyn.Core.Internals.Primitives;
using Gelyn.Model;
using Gelyn.Model.Options;

namespace Gelyn.Tests.Components;

/// <summary>
///     Unit tests for the <see cref="TableOfDocumentsComponent"/> class.
/// </summary>
[Category(Categories.Internal)]
public partial class TableOfDocumentsComponentTests
{
    #region Scope Tests

    /// <summary>
    ///     Verifies that a page inside a directory below the marker is left out, the directory's own index
    ///     standing for it instead, so that the table reads as a listing of one directory.
    /// </summary>
    [Test]
    public async Task Render_Test_NestedPage_IsNotListed()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"),
            Page("blog/2026/index.html", "Year 2026", "2026-06-01"),
            Page("blog/2026/retro.html", "Retro", "2026-07-01"));

        // Assert
        await Assert.That(Links(table)).IsEqualTo("/blog/2026/index.html,/blog/hello.html");
    }

    /// <summary>
    ///     Verifies that an index more than one directory below the marker is left out as well, so that a
    ///     table never reaches past the directories it lists.
    /// </summary>
    [Test]
    public async Task Render_Test_IndexTwoDirectoriesDown_IsNotListed()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/2026/index.html", "Year 2026", "2026-06-01"),
            Page("blog/2026/q3/index.html", "Q3", "2026-07-01"));

        // Assert
        await Assert.That(Links(table)).IsEqualTo("/blog/2026/index.html");
    }

    /// <summary>
    ///     Verifies that a directory whose index declares no date is absent from the table along with
    ///     everything inside it, the index being the only row that stands for the directory.
    /// </summary>
    /// <remarks>
    ///     This is the sharpest consequence of listing one level at a time: the draft rule applied to a
    ///     section index takes the whole section out of the listings, not one page.
    /// </remarks>
    [Test]
    public async Task Render_Test_DirectoryWithADraftIndex_IsNotListed()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"),
            Page("blog/2026/index.html", "Year 2026"),
            Page("blog/2026/retro.html", "Retro", "2026-07-01"));

        // Assert
        await Assert.That(Links(table)).IsEqualTo("/blog/hello.html");
    }

    /// <summary>
    ///     Verifies that the marker's own page is never an entry in its own table.
    /// </summary>
    [Test]
    public async Task Render_Test_MarkerPage_IsNotListed()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"));

        // Assert
        await Assert.That(Links(table)).IsEqualTo("/blog/hello.html");
    }

    /// <summary>
    ///     Verifies that a page above the marker's own directory is left out, so that a section index does
    ///     not reach back up the tree.
    /// </summary>
    [Test]
    public async Task Render_Test_PageAboveTheMarker_IsNotListed()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("index.html", "Home", "2026-01-01"),
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"));

        // Assert
        await Assert.That(Links(table)).IsEqualTo("/blog/hello.html");
    }

    /// <summary>
    ///     Verifies that a directory whose name merely begins with the marker's own is out of scope, the
    ///     prefix test running on whole segments and not on characters.
    /// </summary>
    [Test]
    public async Task Render_Test_SiblingDirectorySharingAPrefix_IsNotListed()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"),
            Page("blogs/other.html", "Other", "2026-04-01"));

        // Assert
        await Assert.That(Links(table)).IsEqualTo("/blog/hello.html");
    }

    /// <summary>
    ///     Verifies that a marker on the landing page lists the root of the site, the content root resolving
    ///     to the empty prefix every page carries.
    /// </summary>
    [Test]
    public async Task Render_Test_MarkerOnTheLandingPage_ListsTheRoot()
    {
        // Act
        string table = Render(
            "index.html",
            Page("index.html", "Home", "2026-01-01"),
            Page("about.html", "About", "2026-01-15"),
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"));

        // Assert
        await Assert.That(Links(table)).IsEqualTo("/blog/index.html,/about.html");
    }

    #endregion // Scope Tests

    #region Ordering Tests

    /// <summary>
    ///     Verifies that entries are ordered by declared date, newest first, and not by the order the scan
    ///     located them in.
    /// </summary>
    [Test]
    public async Task Render_Test_Entries_AreOrderedNewestFirst()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/middle.html", "Middle", "2026-05-01"),
            Page("blog/oldest.html", "Oldest", "2026-03-01"),
            Page("blog/newest.html", "Newest", "2026-09-01"));

        // Assert
        await Assert.That(Titles(table)).IsEqualTo("Newest,Middle,Oldest");
    }

    /// <summary>
    ///     Verifies that two pages declaring the same date are ordered by title, so that the order does not
    ///     fall back on a file name the author never chose.
    /// </summary>
    /// <remarks>
    ///     The two tied pages are declared in the order the tie-break has to reverse, because the primary
    ///     sort is stable and would otherwise return them already in the expected order on its own.
    /// </remarks>
    [Test]
    public async Task Render_Test_EntriesSharingADate_AreOrderedByTitle()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/alpha.html", "Zulu", "2026-03-01"),
            Page("blog/zulu.html", "Alpha", "2026-03-01"));

        // Assert
        await Assert.That(Titles(table)).IsEqualTo("Alpha,Zulu");
    }

    #endregion // Ordering Tests

    #region Draft Tests

    /// <summary>
    ///     Verifies that a page declaring no date is a draft and reaches no table.
    /// </summary>
    [Test]
    public async Task Render_Test_DatelessPage_IsNotListed()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"),
            Page("blog/draft.html", "Draft"));

        // Assert
        await Assert.That(Links(table)).IsEqualTo("/blog/hello.html");
    }

    /// <summary>
    ///     Verifies that a directory with nothing to list renders nothing at all, not an empty table.
    /// </summary>
    [Test]
    public async Task Render_Test_NothingToList_RendersNothing()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("index.html", "Home", "2026-01-01"),
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/draft.html", "Draft"));

        // Assert
        await Assert.That(table).IsEmpty();
    }

    #endregion // Draft Tests

    #region Escaping Tests

    /// <summary>
    ///     Verifies that a title is escaped for the element body it sits in, the value coming from front
    ///     matter and so from the author.
    /// </summary>
    [Test]
    public async Task Render_Test_Title_IsEscaped()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Tags <b> & \"quotes\"", "2026-03-01"));

        // Assert
        await Assert.That(table).Contains("Tags &lt;b&gt; &amp; &quot;quotes&quot;</a>");
    }

    /// <summary>
    ///     Verifies that a URL is escaped for the attribute it sits in.
    /// </summary>
    [Test]
    public async Task Render_Test_Href_IsEscaped()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/a&b.html", "Ampersand", "2026-03-01"));

        // Assert
        await Assert.That(table).Contains("""<a href="/blog/a&amp;b.html">""");
    }

    #endregion // Escaping Tests

    #region Item Type Tests

    /// <summary>
    ///     Verifies that an index one directory below the marker is marked as a folder while every entry
    ///     beside the marker is marked as a file, which is the distinction the shipped themes style.
    /// </summary>
    [Test]
    public async Task Render_Test_NestedIndex_IsMarkedAsAFolder()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/later.html", "Later", "2026-07-01"),
            Page("blog/2026/index.html", "Year 2026", "2026-06-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"));

        // Assert
        await Assert.That(Types(table)).IsEqualTo("file,folder,file");
    }

    /// <summary>
    ///     Verifies that a page whose name merely ends with the index file name does not stand for its
    ///     directory, the segment having to match in full.
    /// </summary>
    [Test]
    public async Task Render_Test_NestedPageNamedLikeAnIndex_IsNotListed()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"),
            Page("blog/2026/myindex.html", "My Index", "2026-07-01"));

        // Assert
        await Assert.That(Links(table)).IsEqualTo("/blog/hello.html");
    }

    /// <summary>
    ///     Verifies that an index sitting beside the marker is marked as a file, a folder row standing for a
    ///     directory the marker's own directory contains.
    /// </summary>
    [Test]
    public async Task Render_Test_IndexBesideTheMarker_IsMarkedAsAFile()
    {
        // Act
        string table = Render(
            "blog/hello.html",
            Page("blog/hello.html", "Hello", "2026-03-01"),
            Page("blog/index.html", "Blog", "2026-02-01"));

        // Assert
        await Assert.That(Types(table)).IsEqualTo("file");
    }

    #endregion // Item Type Tests

    #region Markup Tests

    /// <summary>
    ///     Verifies that the table carries one header cell per column and that a row carries as many cells as
    ///     the header does.
    /// </summary>
    [Test]
    public async Task Render_Test_Table_CarriesAHeaderPerColumn()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Headers(table)).IsEqualTo("Date,Title");
            await Assert.That(Count(table, "<td>")).IsEqualTo(Count(table, "<th>"));
        }
    }

    /// <summary>
    ///     Verifies that the table is wrapped in a labeled navigation landmark, the banner carrying the other
    ///     one on the same page.
    /// </summary>
    [Test]
    public async Task Render_Test_Table_SitsInALabeledLandmark()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(table).StartsWith("""<nav aria-label="documents">""");
            await Assert.That(table.TrimEnd()).EndsWith("</nav>");
        }
    }

    /// <summary>
    ///     Verifies that a listed date is written as an ISO calendar date, carried both as the element's text
    ///     and as the machine-readable attribute beside it.
    /// </summary>
    [Test]
    public async Task Render_Test_Date_CarriesAMachineReadableAttribute()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01"));

        // Assert
        await Assert.That(table).Contains("""<time datetime="2026-03-01">2026-03-01</time>""");
    }

    /// <summary>
    ///     Verifies that the title cell of a page that declares categories carries them in an attribute, that
    ///     the title cell of a page that declares none carries no attribute, and that the columns stay the same.
    /// </summary>
    [Test]
    public async Task Render_Test_TitleCell_CarriesTheDeclaredCategories()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01", ["a", "b"]),
            Page("blog/later.html", "Later", "2026-04-01"));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(table).Contains("""<td data-categories="a, b"><a href="/blog/hello.html">Hello</a></td>""");
            await Assert.That(table).Contains("""<td><a href="/blog/later.html">Later</a></td>""");
            await Assert.That(Headers(table)).IsEqualTo("Date,Title");
        }
    }

    /// <summary>
    ///     Verifies that a category is escaped inside the attribute, so that a quote in it cannot end the value.
    /// </summary>
    [Test]
    public async Task Render_Test_Categories_AreEscapedInTheAttribute()
    {
        // Act
        string table = Render(
            "blog/index.html",
            Page("blog/index.html", "Blog", "2026-02-01"),
            Page("blog/hello.html", "Hello", "2026-03-01", ["a\"b", "c&d", "e<f"]));

        // Assert
        await Assert.That(table).Contains("""<td data-categories="a&quot;b, c&amp;d, e&lt;f">""");
    }

    #endregion // Markup Tests

    #region Helpers

    private static string Render(string currentPath, params ContentPage[] pages)
    {
        string current = Native(currentPath);

        using var buffer = new PageBuffer();
        TableOfDocumentsComponent.Render(new LayoutContext(new SiteOptions(), pages), pages.Single(page => string.Equals(page.OutputPath, current, StringComparison.Ordinal)), buffer);

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static ContentPage Page(string outputPath, string title, string? date = null, IReadOnlyList<string>? categories = null) =>
        new()
        {
            SourcePath = Native(Path.ChangeExtension(outputPath, ".md")),
            OutputPath = Native(outputPath),
            Href = $"/{outputPath}",
            Title = title,
            Description = null,
            Categories = categories ?? [],
            Date = Parse(date),

            // The fallback a page declaring no revision carries. The table reads the publication date alone,
            // so no assertion in this class depends on the value.
            Revised = Parse(date),
            EnableMathRendering = false,
            EnableDiagramRendering = false,
            EnableSyntaxHighlighting = false,
            EnableComments = false,
            Body = ReadOnlyMemory<byte>.Empty,
            MarkdownBody = ReadOnlyMemory<byte>.Empty,
            InNavigation = false,
            IsNotFoundPage = false,
            InFeed = false,
            Stylesheets = [],
            Scripts = [],
            Favicon = null,
            UnknownKeys = [],
            InvalidValues = [],
        };

    private static DateOnly? Parse(string? date) =>
        date is null ? null : DateOnly.Parse(date, CultureInfo.InvariantCulture);

    // The component scopes by output path, which carries the native separator wherever the suite runs.
    private static string Native(string path) =>
        path.Replace('/', Path.DirectorySeparatorChar);

    // Joined instead of returned as a sequence, because IsEquivalentTo disregards the order under test.
    private static string Links(string table) =>
        Joined(RowLink(), table, "href");

    private static string Titles(string table) =>
        Joined(RowLink(), table, "title");

    private static string Types(string table) =>
        Joined(RowType(), table, "type");

    private static string Headers(string table) =>
        Joined(HeaderCell(), table, "header");

    private static string Joined(Regex pattern, string table, string group) =>
        string.Join(',', pattern.Matches(table).Select(match => match.Groups[group].Value));

    private static int Count(string table, string value) =>
        table.Split(value, StringSplitOptions.None).Length - 1;

    [GeneratedRegex("""<a href="(?<href>[^"]*)">(?<title>[^<]*)</a>""")]
    private static partial Regex RowLink();

    [GeneratedRegex("""<tr data-type="(?<type>[^"]*)">""")]
    private static partial Regex RowType();

    [GeneratedRegex("<th>(?<header>[^<]*)</th>")]
    private static partial Regex HeaderCell();

    #endregion
}
