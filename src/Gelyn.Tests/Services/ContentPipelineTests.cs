using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Gelyn.Core.Internals.Primitives;
using Gelyn.Exceptions;
using Gelyn.Model;
using Gelyn.Services;
using Gelyn.Tests.Fixtures;

namespace Gelyn.Tests.Services;

/// <summary>
///     Unit tests for the <see cref="ContentPipeline"/> class.
/// </summary>
[Category(Categories.Internal)]
public class ContentPipelineTests
{
    #region Scan Tests

    /// <summary>
    ///     Verifies that the landing page is the first result, which callers rely on instead of sorting.
    /// </summary>
    [Test]
    public async Task Scan_Test_LandingPage_IsTheFirstResult()
    {
        // Arrange
        var fixture = ContentFixture.Create();

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        await Assert.That(items[0].Href).IsEqualTo("/index.html");
    }

    /// <summary>
    ///     Verifies that only the landing page, root-level pages and the index of a top-level section are
    ///     marked for the navigation.
    /// </summary>
    [Test]
    public async Task Scan_Test_Navigation_CoversTheFirstTwoLevelsOnly()
    {
        // Arrange
        var fixture = ContentFixture.Create();
        string[] expected = ["/index.html", "/about.html", "/blog/index.html"];

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        IEnumerable<string> linked = items
            .Where(item => item.InNavigation)
            .Select(item => item.Href);

        await Assert.That(linked).IsEquivalentTo(expected);
    }

    /// <summary>
    ///     Verifies that <c>404.md</c> at the root is the not-found page and stays out of the navigation, while
    ///     one further down is an ordinary page, no host looking for <c>404.html</c> anywhere but the root.
    /// </summary>
    [Test]
    public async Task Scan_Test_RootNotFoundPage_IsLeftOutOfTheNavigation()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create()
            .Write("404.md", "Page not found")
            .Write("blog/404.md", "A post about status codes");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);
        ContentItem root = items.Single(item => item.Href == "/404.html");
        ContentItem nested = items.Single(item => item.Href == "/blog/404.html");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(root.IsNotFoundPage).IsTrue();
            await Assert.That(root.InNavigation).IsFalse();
            await Assert.That(nested.IsNotFoundPage).IsFalse();
            await Assert.That(items.Single(item => item.Href == "/about.html").InNavigation).IsTrue();
        }
    }

    /// <summary>
    ///     Verifies that a section index is recognized whatever the case of its name, so that it is published as
    ///     <c>index.html</c>, leads its directory and is titled after its folder.
    /// </summary>
    [Test]
    [Arguments("blog/index.MD")]
    [Arguments("blog/Index.md")]
    [Arguments("blog/INDEX.MD")]
    public async Task Scan_Test_IndexInAnyCase_LeadsItsSection(string path)
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .Write("blog/about.md", "About")
            .Write(path);

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);
        ContentItem index = items.Single(item => item.Href == "/blog/index.html");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(string.Join(',', items.Select(item => item.Href))).IsEqualTo("/index.html,/blog/index.html,/blog/about.html");
            await Assert.That(index.FallbackTitle).IsEqualTo("blog");
            await Assert.That(index.InNavigation).IsTrue();
        }
    }

    /// <summary>
    ///     Verifies that <c>404.MD</c> at the root is the not-found page, the case of the extension being
    ///     disregarded for the role as it is for the kind.
    /// </summary>
    [Test]
    public async Task Scan_Test_RootNotFoundPageWithUppercaseExtension_IsTheNotFoundPage()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().Write("404.MD", "Page not found");

        // Act
        ContentItem page = Scan(fixture).Single(item => item.Href == "/404.html");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(page.IsNotFoundPage).IsTrue();
            await Assert.That(page.InNavigation).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that a page is published under its name in lowercase while its fallback title keeps the case,
    ///     and that a directory and a copied file keep their names.
    /// </summary>
    [Test]
    public async Task Scan_Test_PageName_IsPublishedInLowercase()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .Write("Docs/Getting-Started.MD")
            .WriteFile("Docs/Diagram.PNG");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);
        ContentItem page = items.Single(item => item.Href == "/Docs/getting-started.html");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(page.OutputPath).IsEqualTo(Path.Combine("Docs", "getting-started.html"));
            await Assert.That(page.FallbackTitle).IsEqualTo("Getting-Started");
            await Assert.That(items.Select(item => item.Href)).Contains("/Docs/Diagram.PNG");
        }
    }

    /// <summary>
    ///     Verifies that every item carries the last write time of its source, as the directory entry reports it.
    /// </summary>
    [Test]
    public async Task Scan_Test_Item_CarriesTheLastWriteTimeOfItsSource()
    {
        // Arrange
        var written = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteFile("logo.png");
        fixture.FileSystem.File.SetLastWriteTimeUtc(Path.Combine(fixture.ContentRoot, "index.md"), written);
        fixture.FileSystem.File.SetLastWriteTimeUtc(Path.Combine(fixture.ContentRoot, "logo.png"), written.AddDays(1));

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(items.Single(item => item.Kind is ContentKind.Page).SourceLastWriteTimeUtc).IsEqualTo(written);
            await Assert.That(items.Single(item => item.Kind is ContentKind.MiscFile).SourceLastWriteTimeUtc).IsEqualTo(written.AddDays(1));
        }
    }

    /// <summary>
    ///     Verifies that a directory symbolic link is not descended into. A link resolving to an ancestor
    ///     makes the walk unbounded, and any link at all lets it leave the content directory.
    /// </summary>
    /// <remarks>
    ///     Driven against the real file system, because <c>MockFileSystem</c> does not resolve traversal
    ///     through a link: it yields nothing on the far side whether the guard is present or not, so a
    ///     mocked test cannot tell a guarded walk from an unguarded one.
    /// </remarks>
    [Test]
    [Category(Categories.Integration)]
    public async Task Scan_Test_DirectorySymlink_IsNotFollowed()
    {
        // Arrange
        Skip.Unless(DiskFixture.CanLinkDirectories, "Creating a directory symlink on Windows needs an elevated shell.");

        using DiskFixture fixture = DiskFixture.Create()
            .Write("index.md", "---\ntitle: Home\n---")
            .Write("posts/note.md", "# Note")
            .LoopContentIntoItself("loop");

        // Act
        IReadOnlyList<ContentItem> items = fixture.Pipeline.Scan(fixture.Options);

        // Assert
        await Assert.That(items.Select(item => item.Href))
            .IsEquivalentTo(["/index.html", "/posts/note.html"]);
    }

    /// <summary>
    ///     Verifies that two directories whose names differ in case alone end the scan, because a file system that
    ///     ignores case would merge them. Driven against the real disk, where only one that respects case holds both.
    /// </summary>
    [Test]
    [Category(Categories.Integration)]
    public async Task Scan_Test_DirectoriesDifferingInCaseAlone_Throw()
    {
        // Arrange
        Skip.When(DiskFixture.IgnoresCase, "Only a disk that respects case holds both spellings.");

        using DiskFixture fixture = DiskFixture.Create()
            .Write("index.md", "# Home")
            .Write("Blog/index.md", "# Blog")
            .Write("blog/post.md", "# Post");

        // Act and Assert
        await Assert.That(() => fixture.Pipeline.Scan(fixture.Options))
            .ThrowsExactly<BuildException>()
            .WithMessageContaining("both publish 'blog'");
    }

    /// <summary>
    ///     Verifies that a content directory without a landing page is rejected.
    /// </summary>
    [Test]
    public async Task Scan_Test_MissingLandingPage_Throws()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty().Write("about.md", "About");

        // Act and Assert
        await Assert.That(() => Scan(fixture)).Throws<ConfigurationException>();
    }

    /// <summary>
    ///     Verifies that an <c>index.md</c> that is a symbolic link is no landing page, because the walk leaves every
    ///     link out, so the build fails instead of completing without an <c>index.html</c>.
    /// </summary>
    [Test]
    public async Task Scan_Test_LandingPageAsSymbolicLink_Throws()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("about.md", "About")
            .WriteOutside("home.md", "# Home")
            .LinkFile("index.md", "home.md");

        // Act and Assert
        await Assert.That(() => Scan(fixture)).Throws<ConfigurationException>();
    }

    /// <summary>
    ///     Verifies that an <c>index.md</c> an exclude pattern matches is no landing page, so the build fails instead
    ///     of completing without an <c>index.html</c>.
    /// </summary>
    [Test]
    public async Task Scan_Test_ExcludedLandingPage_Throws()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().WithExcludePatterns("index.md");

        // Act and Assert
        await Assert.That(() => Scan(fixture)).Throws<ConfigurationException>();
    }

    /// <summary>
    ///     Verifies that a missing content directory fails like a tree without a landing page.
    /// </summary>
    [Test]
    public async Task Scan_Test_MissingContentDirectory_Throws()
    {
        // Arrange
        var fixture = ContentFixture.CreateEmpty();
        fixture.Options.ContentDirectory = "missing";

        // Act and Assert
        await Assert.That(() => Scan(fixture)).Throws<ConfigurationException>();
    }

    /// <summary>
    ///     Verifies that the landing page is found whatever the case of its name, on a file system that respects
    ///     case as well, because the walk publishes it as <c>index.html</c>.
    /// </summary>
    [Test]
    [Arguments("Index.md")]
    [Arguments("INDEX.MD")]
    public async Task Scan_Test_LandingPageInAnyCase_IsTheFirstResult(string name)
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("about.md", "About")
            .Write(name, "Home");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        await Assert.That(items[0].Href).IsEqualTo("/index.html");
    }

    /// <summary>
    ///     Verifies that a copied file and a page that publish one path end the scan, whatever the case of the copy,
    ///     because a file system that ignores case would merge the two, and that the message names the path.
    /// </summary>
    [Test]
    [Arguments("about.html")]
    [Arguments("ABOUT.HTML")]
    public async Task Scan_Test_CopyAndPagePublishingOnePath_Throws(string copy)
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().WriteFile(copy, "<p>About</p>");

        // Act and Assert
        await Assert.That(() => Scan(fixture))
            .ThrowsExactly<BuildException>()
            .WithMessageContaining("both publish 'about.html'");
    }

    /// <summary>
    ///     Verifies that a page and a directory that publish one path end the scan once the directory publishes
    ///     anything, since the page and the directory cannot both be written under that path.
    /// </summary>
    [Test]
    public async Task Scan_Test_PageAndDirectoryPublishingOnePath_Throws()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create()
            .Write("a.md", "A")
            .WriteFile("a.html/note.txt", "note");

        // Act and Assert
        await Assert.That(() => Scan(fixture))
            .ThrowsExactly<BuildException>()
            .WithMessageContaining("both publish 'a.html'");
    }

    /// <summary>
    ///     Verifies that an empty directory named like a page is no conflict, because a directory that publishes
    ///     nothing is never written.
    /// </summary>
    [Test]
    public async Task Scan_Test_EmptyDirectoryNamedLikeAPage_IsNoConflict()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().Write("a.md", "A");
        fixture.FileSystem.Directory.CreateDirectory(fixture.FileSystem.Path.Combine(fixture.ContentRoot, "a.html"));

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        await Assert.That(items.Select(item => item.Href)).Contains("/a.html");
    }

    /// <summary>
    ///     Verifies that files which are not Markdown are located for copying and never rendered, keeping
    ///     the name they were authored under instead of being renamed to an HTML extension.
    /// </summary>
    [Test]
    public async Task Scan_Test_UnsupportedFiles_AreCopiedNotRendered()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteFile("style.css")
            .WriteBytes("blog/photo.png", [0x89, 0x50, 0x4E, 0x47]);

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(items.Where(item => item.Kind is ContentKind.Page).Select(item => item.Href))
                .IsEquivalentTo(["/index.html"]);

            await Assert.That(items.Where(item => item.Kind is not ContentKind.Page).Select(item => item.Href))
                .IsEquivalentTo(["/style.css", "/blog/photo.png"]);
        }
    }

    /// <summary>
    ///     Verifies that a file the build has no special treatment for is still located, so that a site can
    ///     publish the files a host expects to find beside its pages.
    /// </summary>
    [Test]
    public async Task Scan_Test_MiscFile_IsLocatedAtTheMirroredPath()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteFile("robots.txt", "User-agent: *");

        // Act
        ContentItem robots = Scan(fixture).Single(item => item.Kind is ContentKind.MiscFile);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(robots.OutputPath).IsEqualTo("robots.txt");
            await Assert.That(robots.Href).IsEqualTo("/robots.txt");
            await Assert.That(robots.InNavigation).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that an exclude pattern leaves matching files and directories out whether it names an
    ///     entry exactly, by extension or by suffix, and that a file matching none of them survives.
    /// </summary>
    /// <remarks>
    ///     The patterns are configured and not built in, so a project without them publishes the editor
    ///     and tool droppings below. <c>docs/configuration.md</c> carries the set a project is expected to
    ///     start from.
    /// </remarks>
    [Test]
    public async Task Scan_Test_ExcludePatterns_LeaveMatchingEntriesOut()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WithExcludePatterns(".DS_Store", "*~", "obj", "*.xcf", "drafts")
            .Write("index.md", "Home")
            .WriteFile(".DS_Store")
            .WriteFile("notes.md~")
            .WriteFile("obj/build.log")
            .WriteFile("logo.xcf")
            .Write("drafts/wip.md", "WIP")
            .WriteFile("robots.txt", "User-agent: *");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        await Assert.That(items.Select(item => item.Href))
            .IsEquivalentTo(["/index.html", "/robots.txt"]);
    }

    /// <summary>
    ///     Verifies that HTML in the content tree is left out, since the page rendered from the Markdown
    ///     beside it claims the same output path and the copy would overwrite it.
    /// </summary>
    /// <remarks>
    ///     Only while <c>*.html</c> is configured. Without it the copy runs after the render and publishes
    ///     the stale file over the generated page, which is why <c>gelyn.json</c> ships the pattern.
    /// </remarks>
    [Test]
    public async Task Scan_Test_Html_IsLeftOut()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WithExcludePatterns("*.html")
            .Write("index.md", "Home")
            .Write("about.md", "About")
            .WriteFile("about.html", "<p>stale</p>");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(items.Select(item => item.Href))
                .IsEquivalentTo(["/index.html", "/about.html"]);

            await Assert.That(items.Single(item => item.Href == "/about.html").Kind)
                .IsEqualTo(ContentKind.Page);
        }
    }

    /// <summary>
    ///     Verifies that a root-level file which is not a page stays out of the navigation, which the shared
    ///     item type would otherwise mark for it on depth alone.
    /// </summary>
    [Test]
    public async Task Scan_Test_RootLevelMiscFile_IsNotInTheNavigation()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteBytes("logo.png", [0x89, 0x50, 0x4E, 0x47]);

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        await Assert.That(items.Single(item => item.InNavigation).Href).IsEqualTo("/index.html");
    }

    /// <summary>
    ///     Verifies that a file symbolic link is skipped, including one pointing at Markdown, so that a copy
    ///     cannot publish the bytes of a target outside the content directory.
    /// </summary>
    /// <remarks>
    ///     Mocked, with no disk involved, because <c>MockFileSystem</c> does model a file link and
    ///     reports its target. <see cref="Scan_Test_DirectorySymlink_IsNotFollowed"/> is the case with no
    ///     mocked equivalent, since traversal through a link is what the mock does not resolve.
    /// </remarks>
    [Test]
    public async Task Scan_Test_FileSymlink_IsNotFollowed()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteOutside("secret.md", "# Secret")
            .LinkFile("leak.md", "secret.md");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        await Assert.That(items.Select(item => item.Href)).IsEquivalentTo(["/index.html"]);
    }

    /// <summary>
    ///     Verifies that the path of the base URL is prefixed to every link however deep the page sits, and
    ///     that a trailing slash on it does not double up against the slash the link already starts with.
    /// </summary>
    [Test]
    [Arguments("https://example.com/gelyn/docs")]
    [Arguments("https://example.com/gelyn/docs/")]
    public async Task Scan_Test_BaseUrlPath_IsPrefixedToEveryHref(string baseUrl)
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().WithBaseUrl(baseUrl);

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);
        ContentItem deep = items.Single(item => item.OutputPath.EndsWith("deep.html", StringComparison.Ordinal));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(items[0].Href).IsEqualTo("/gelyn/docs/index.html");
            await Assert.That(deep.Href).IsEqualTo("/gelyn/docs/blog/2026/q3/deep.html");
        }
    }

    /// <summary>
    ///     Verifies that a base URL addressing the root of a domain leaves every link exactly as it would be
    ///     without one, so that configuring one for the canonical reference alone costs nothing.
    /// </summary>
    [Test]
    [Arguments("https://example.com")]
    [Arguments("https://example.com/")]
    public async Task Scan_Test_BaseUrlAtDomainRoot_LeavesHrefsUnprefixed(string baseUrl)
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create().WithBaseUrl(baseUrl);

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        await Assert.That(items[0].Href).IsEqualTo("/index.html");
    }

    /// <summary>
    ///     Verifies that every directory and file name is percent-encoded once in the href, after the already
    ///     encoded path of the base URL, so that a '#' cannot start a fragment and a '%' cannot start an escape,
    ///     while the output path keeps the names as they are on disk.
    /// </summary>
    [Test]
    public async Task Scan_Test_ReservedCharactersInNames_ArePercentEncodedInTheHref()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md")
            .Write("c# tips/a b%20.md")
            .WriteFile("c# tips/x#1.css")
            .WithBaseUrl("https://example.com/my site/");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);
        ContentItem page = items.Single(item => item.Kind is ContentKind.Page && item.OutputPath != "index.html");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(page.Href).IsEqualTo("/my%20site/c%23%20tips/a%20b%2520.html");
            await Assert.That(page.OutputPath).IsEqualTo(Path.Combine("c# tips", "a b%20.html"));
            await Assert.That(page.Stylesheets).Contains("/my%20site/c%23%20tips/x%231.css");
        }
    }

    /// <summary>
    ///     Verifies that a page links the stylesheet of every directory above it as well as its own, ordered
    ///     outermost first so that the deepest one wins the cascade, and that the one at the root reaches
    ///     every page because the root is every page's ancestor and not a special case.
    /// </summary>
    /// <remarks>
    ///     The page count is pinned first, so that the cascades named below account for the whole tree rather
    ///     than for the pages this test happens to list.
    /// </remarks>
    [Test]
    public async Task Scan_Test_Stylesheets_CascadeOutermostFirst()
    {
        // Arrange
        var fixture = ContentFixture.CreateStyled();

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(items.Count(item => item.Kind is ContentKind.Page)).IsEqualTo(5);

            await Assert.That(Stylesheets(items, "/index.html")).IsEqualTo("/styles.css");
            await Assert.That(Stylesheets(items, "/about.html")).IsEqualTo("/styles.css");
            await Assert.That(Stylesheets(items, "/blog/index.html")).IsEqualTo("/styles.css,/blog/blog.css");
            await Assert.That(Stylesheets(items, "/blog/hello.html")).IsEqualTo("/styles.css,/blog/blog.css");

            await Assert.That(Stylesheets(items, "/blog/2026/index.html"))
                .IsEqualTo("/styles.css,/blog/blog.css,/blog/2026/year.css");
        }
    }

    /// <summary>
    ///     Verifies that a stylesheet is located as a copy in its own right, carrying no cascade of its own,
    ///     so that the file the links point at is published beside the pages that link it.
    /// </summary>
    [Test]
    public async Task Scan_Test_Stylesheet_IsLocatedAsACopy()
    {
        // Arrange
        var fixture = ContentFixture.CreateStyled();

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);
        ContentItem stylesheet = items.Single(item => item.Href == "/styles.css");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(stylesheet.Kind).IsEqualTo(ContentKind.Stylesheet);
            await Assert.That(stylesheet.OutputPath).IsEqualTo("styles.css");
            await Assert.That(stylesheet.Stylesheets).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that two sections styling themselves independently never see each other's stylesheet,
    ///     while both still inherit the one above them.
    /// </summary>
    /// <remarks>
    ///     Distinct from the sibling page above: this is the case that would break if the accumulator were
    ///     mutated in place instead of rebuilt per directory, because the first branch walked would leak
    ///     into every branch walked after it.
    /// </remarks>
    [Test]
    public async Task Scan_Test_SiblingDirectories_DoNotShareAStylesheet()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteFile("root.css", "body{margin:0}")
            .Write("index.md", "Home")
            .WriteFile("blog/styles1.css", "article{max-width:70ch}")
            .Write("blog/index.md", "Blog")
            .WriteFile("foo/styles2.css", "h1{color:teal}")
            .Write("foo/index.md", "Foo");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Stylesheets(items, "/index.html")).IsEqualTo("/root.css");
            await Assert.That(Stylesheets(items, "/blog/index.html")).IsEqualTo("/root.css,/blog/styles1.css");
            await Assert.That(Stylesheets(items, "/foo/index.html")).IsEqualTo("/root.css,/foo/styles2.css");
        }
    }

    /// <summary>
    ///     Verifies that an extension is recognized whatever its case, so that a file is handled by what it
    ///     is and never by how its name happens to be typed.
    /// </summary>
    /// <remarks>
    ///     Reachable on every platform, not only a case-insensitive one: the extension is read back as it was
    ///     written, so a file arriving from elsewhere carries whatever case it was created with.
    /// </remarks>
    [Test]
    public async Task Scan_Test_ExtensionCase_DoesNotChangeTheClassification()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .Write("About.MD", "About")
            .WriteFile("Styles.CSS", "body{margin:0}")
            .WriteFile("App.JS", "globalThis.app = 1");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(items.Single(item => item.Href == "/about.html").Kind)
                .IsEqualTo(ContentKind.Page);

            await Assert.That(items.Single(item => item.Href == "/Styles.CSS").Kind)
                .IsEqualTo(ContentKind.Stylesheet);

            await Assert.That(items.Single(item => item.Href == "/App.JS").Kind)
                .IsEqualTo(ContentKind.Script);

            await Assert.That(Stylesheets(items, "/index.html")).IsEqualTo("/Styles.CSS");
            await Assert.That(Scripts(items, "/index.html")).IsEqualTo("/App.JS");
        }
    }

    /// <summary>
    ///     Verifies that the path of the base URL reaches a stylesheet link as well as a page link, so that
    ///     the two cannot disagree about where the site is served from.
    /// </summary>
    [Test]
    public async Task Scan_Test_BaseUrlPath_IsPrefixedToEveryStylesheet()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateStyled().WithBaseUrl("https://example.com/gelyn");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        await Assert.That(Stylesheets(items, "/gelyn/blog/2026/index.html"))
            .IsEqualTo("/gelyn/styles.css,/gelyn/blog/blog.css,/gelyn/blog/2026/year.css");
    }

    /// <summary>
    ///     Verifies that a page links the script of every directory above it as well as its own, ordered
    ///     outermost first, which is the order a deferred script runs in.
    /// </summary>
    [Test]
    public async Task Scan_Test_Scripts_CascadeOutermostFirst()
    {
        // Arrange
        var fixture = ContentFixture.CreateScripted();

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Scripts(items, "/index.html")).IsEqualTo("/app.js");
            await Assert.That(Scripts(items, "/about.html")).IsEqualTo("/app.js");
            await Assert.That(Scripts(items, "/blog/index.html")).IsEqualTo("/app.js,/blog/blog.js");
            await Assert.That(Scripts(items, "/blog/hello.html")).IsEqualTo("/app.js,/blog/blog.js");

            await Assert.That(Scripts(items, "/blog/2026/index.html"))
                .IsEqualTo("/app.js,/blog/blog.js,/blog/2026/year.js");
        }
    }

    /// <summary>
    ///     Verifies that two sections scripting themselves independently never see each other's script, while
    ///     both still inherit the one above them.
    /// </summary>
    [Test]
    public async Task Scan_Test_SiblingDirectories_DoNotShareAScript()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteFile("app.js", "globalThis.app = 1")
            .Write("index.md", "Home")
            .WriteFile("blog/one.js", "globalThis.one = 1")
            .Write("blog/index.md", "Blog")
            .WriteFile("foo/two.js", "globalThis.two = 1")
            .Write("foo/index.md", "Foo");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Scripts(items, "/index.html")).IsEqualTo("/app.js");
            await Assert.That(Scripts(items, "/blog/index.html")).IsEqualTo("/app.js,/blog/one.js");
            await Assert.That(Scripts(items, "/foo/index.html")).IsEqualTo("/app.js,/foo/two.js");
        }
    }

    /// <summary>
    ///     Verifies that a script is located as a copy in its own right, carrying no cascade of its own, so
    ///     that the file the tags point at is published beside the pages that load it.
    /// </summary>
    [Test]
    public async Task Scan_Test_Script_IsLocatedAsACopy()
    {
        // Arrange
        var fixture = ContentFixture.CreateScripted();

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);
        ContentItem script = items.Single(item => item.Href == "/app.js");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(script.Kind).IsEqualTo(ContentKind.Script);
            await Assert.That(script.OutputPath).IsEqualTo("app.js");
            await Assert.That(script.Scripts).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that the two cascades stay apart, so that a stylesheet is never linked as a script and a
    ///     script is never linked as a stylesheet.
    /// </summary>
    /// <remarks>
    ///     The case the pair carried by one value exists to rule out: two lists of the same element type, in
    ///     one walk, which separate parameters would accept in either order.
    /// </remarks>
    [Test]
    public async Task Scan_Test_StylesheetsAndScripts_CascadeIndependently()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteFile("app.js", "globalThis.app = 1")
            .WriteFile("styles.css", "body{margin:0}")
            .Write("index.md", "Home")
            .WriteFile("blog/blog.css", "article{max-width:70ch}")
            .Write("blog/index.md", "Blog");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Stylesheets(items, "/blog/index.html")).IsEqualTo("/styles.css,/blog/blog.css");
            await Assert.That(Scripts(items, "/blog/index.html")).IsEqualTo("/app.js");
        }
    }

    /// <summary>
    ///     Verifies that the path of the base URL reaches a script tag as well as a page link, so that the two
    ///     cannot disagree about where the site is served from.
    /// </summary>
    [Test]
    public async Task Scan_Test_BaseUrlPath_IsPrefixedToEveryScript()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateScripted().WithBaseUrl("https://example.com/gelyn");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        await Assert.That(Scripts(items, "/gelyn/blog/2026/index.html"))
            .IsEqualTo("/gelyn/app.js,/gelyn/blog/blog.js,/gelyn/blog/2026/year.js");
    }

    /// <summary>
    ///     Verifies that an icon applies to the pages below it until a nearer one replaces it, which is where
    ///     it parts from a stylesheet: a page carries one icon and not the whole chain of them.
    /// </summary>
    [Test]
    public async Task Scan_Test_Favicon_IsOverriddenByANearerOne()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteBytes("favicon.ico", [0x00, 0x00, 0x01, 0x00])
            .Write("index.md", "Home")
            .Write("about.md", "About")
            .WriteBytes("blog/favicon.ico", [0x00, 0x00, 0x01, 0x00])
            .Write("blog/index.md", "Blog")
            .Write("blog/hello.md", "Hello")
            .Write("blog/2026/index.md", "2026");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Favicon(items, "/index.html")).IsEqualTo("/favicon.ico");
            await Assert.That(Favicon(items, "/about.html")).IsEqualTo("/favicon.ico");
            await Assert.That(Favicon(items, "/blog/index.html")).IsEqualTo("/blog/favicon.ico");
            await Assert.That(Favicon(items, "/blog/hello.html")).IsEqualTo("/blog/favicon.ico");
            await Assert.That(Favicon(items, "/blog/2026/index.html")).IsEqualTo("/blog/favicon.ico");
        }
    }

    /// <summary>
    ///     Verifies that two sections carrying their own icon never see each other's, while a section
    ///     carrying none falls back to the icon above it.
    /// </summary>
    [Test]
    public async Task Scan_Test_SiblingDirectories_DoNotShareAFavicon()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteBytes("favicon.ico", [0x00, 0x00, 0x01, 0x00])
            .Write("index.md", "Home")
            .WriteBytes("blog/blog.ico", [0x00, 0x00, 0x01, 0x00])
            .Write("blog/index.md", "Blog")
            .WriteBytes("foo/foo.ico", [0x00, 0x00, 0x01, 0x00])
            .Write("foo/index.md", "Foo")
            .Write("bar/index.md", "Bar");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Favicon(items, "/blog/index.html")).IsEqualTo("/blog/blog.ico");
            await Assert.That(Favicon(items, "/foo/index.html")).IsEqualTo("/foo/foo.ico");
            await Assert.That(Favicon(items, "/bar/index.html")).IsEqualTo("/favicon.ico");
        }
    }

    /// <summary>
    ///     Verifies that an icon is located as a copy in its own right, so that the file the link points at is
    ///     published beside the pages that link it.
    /// </summary>
    [Test]
    public async Task Scan_Test_Favicon_IsLocatedAsACopy()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteBytes("favicon.ico", [0x00, 0x00, 0x01, 0x00])
            .Write("index.md", "Home");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);
        ContentItem icon = items.Single(item => item.Href == "/favicon.ico");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(icon.Kind).IsEqualTo(ContentKind.Favicon);
            await Assert.That(icon.OutputPath).IsEqualTo("favicon.ico");
            await Assert.That(icon.Favicon).IsNull();
        }
    }

    /// <summary>
    ///     Verifies that a site declaring no icon resolves none, and does not name a file it never published.
    /// </summary>
    [Test]
    public async Task Scan_Test_AbsentFavicon_ResolvesToNothing()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty().Write("index.md", "Home");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        await Assert.That(Favicon(items, "/index.html")).IsNull();
    }

    /// <summary>
    ///     Verifies that the path of the base URL reaches the icon link as well as a page link, which is the
    ///     case the browser convention cannot cover on its own.
    /// </summary>
    [Test]
    public async Task Scan_Test_BaseUrlPath_IsPrefixedToTheFavicon()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteBytes("favicon.ico", [0x00, 0x00, 0x01, 0x00])
            .Write("index.md", "Home")
            .WithBaseUrl("https://example.com/gelyn");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        await Assert.That(Favicon(items, "/gelyn/index.html")).IsEqualTo("/gelyn/favicon.ico");
    }

    #endregion // Scan Tests

    #region Theme Tests

    /// <summary>
    ///     Verifies that every page links the stylesheet and the script of the configured theme ahead of the
    ///     files placed in the tree, so that a placed file overrides the theme.
    /// </summary>
    [Test]
    public async Task Scan_Test_Theme_IsLinkedAheadOfThePlacedFiles()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateStyled()
            .WriteFile("blog/blog.js", "globalThis.blog = 1")
            .WithTheme("modern");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(items.Count(item => item.Kind is ContentKind.Page)).IsEqualTo(5);

            await Assert.That(Stylesheets(items, "/index.html")).IsEqualTo("/modern.css,/styles.css");
            await Assert.That(Stylesheets(items, "/about.html")).IsEqualTo("/modern.css,/styles.css");
            await Assert.That(Stylesheets(items, "/blog/index.html"))
                .IsEqualTo("/modern.css,/styles.css,/blog/blog.css");

            await Assert.That(Stylesheets(items, "/blog/hello.html"))
                .IsEqualTo("/modern.css,/styles.css,/blog/blog.css");

            await Assert.That(Stylesheets(items, "/blog/2026/index.html"))
                .IsEqualTo("/modern.css,/styles.css,/blog/blog.css,/blog/2026/year.css");

            await Assert.That(Scripts(items, "/index.html")).IsEqualTo("/modern.js");
            await Assert.That(Scripts(items, "/blog/hello.html")).IsEqualTo("/modern.js,/blog/blog.js");
        }
    }

    /// <summary>
    ///     Verifies that the path of the base URL reaches the files of the theme as well as a page link, however
    ///     deep the page that links them sits.
    /// </summary>
    [Test]
    public async Task Scan_Test_BaseUrlPath_IsPrefixedToTheTheme()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create()
            .WithBaseUrl("https://example.com/gelyn")
            .WithTheme("modern");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Stylesheets(items, "/gelyn/blog/2026/q3/deep.html")).IsEqualTo("/gelyn/modern.css");
            await Assert.That(Scripts(items, "/gelyn/blog/2026/q3/deep.html")).IsEqualTo("/gelyn/modern.js");
        }
    }

    /// <summary>
    ///     Verifies that a file at the root of the content directory sharing its name with a file of the theme
    ///     is linked once and in the theme's place, ahead of a placed file whose name sorts before it.
    /// </summary>
    [Test]
    public async Task Scan_Test_RootFileReplacingTheTheme_IsLinkedOnceInItsPlace()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .WriteFile("custom.css", "body{margin:0}")
            .WriteFile("modern.css", "body{color:teal}")
            .WriteFile("modern.js", "globalThis.preview = 1")
            .Write("index.md", "Home")
            .Write("blog/index.md", "Blog")
            .WithTheme("modern");

        // Act
        IReadOnlyList<ContentItem> items = Scan(fixture);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Stylesheets(items, "/index.html")).IsEqualTo("/modern.css,/custom.css");
            await Assert.That(Stylesheets(items, "/blog/index.html")).IsEqualTo("/modern.css,/custom.css");
            await Assert.That(Scripts(items, "/index.html")).IsEqualTo("/modern.js");
        }
    }

    #endregion // Theme Tests

    #region Render Tests

    /// <summary>
    ///     Verifies that Markdown nested below a section is rendered however deep it sits, and that the
    ///     output path uses the native separator while the URL uses forward slashes.
    /// </summary>
    [Test]
    public async Task Render_Test_NestedContent_IsRendered()
    {
        // Arrange
        var fixture = ContentFixture.Create();
        using var bodies = new PageBodies();

        // Act
        IReadOnlyList<ContentPage> pages = Render(fixture, bodies);
        ContentPage deep = pages.Single(page => page.Title == "Deep");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(deep.Href).IsEqualTo("/blog/2026/q3/deep.html");
            await Assert.That(deep.OutputPath).IsEqualTo(Path.Combine("blog", "2026", "q3", "deep.html"));
        }
    }

    /// <summary>
    ///     Verifies that a page declaring no title falls back to its file name, or to the folder name when it
    ///     is a section index.
    /// </summary>
    /// <remarks>
    ///     The landing page is the case with no folder to fall back to, so it resolves to the file name like
    ///     any other root-level page, and never to the name of the content directory.
    /// </remarks>
    [Test]
    public async Task Render_Test_MissingFrontMatterTitle_FallsBackToTheName()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md")
            .Write("colophon.md")
            .Write("blog/index.md");
        using var bodies = new PageBodies();

        // Act
        IReadOnlyList<ContentPage> pages = Render(fixture, bodies);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pages.Single(page => page.Href == "/index.html").Title).IsEqualTo("index");
            await Assert.That(pages.Single(page => page.Href == "/colophon.html").Title).IsEqualTo("colophon");
            await Assert.That(pages.Single(page => page.Href == "/blog/index.html").Title).IsEqualTo("blog");
        }
    }

    /// <summary>
    ///     Verifies that the feed opt-in reaches the page that declares it and no other, so that membership is
    ///     neither inherited by a page below the declaration nor shared with a page beside it.
    /// </summary>
    [Test]
    public async Task Render_Test_FeedOptIn_ReachesTheDeclaringPageAlone()
    {
        // Arrange
        var fixture = ContentFixture.CreateSyndicated();
        using var bodies = new PageBodies();

        // Act
        IReadOnlyList<ContentPage> pages = Render(fixture, bodies);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(InFeed(pages, "/blog/index.html")).IsTrue();
            await Assert.That(InFeed(pages, "/index.html")).IsFalse();
            await Assert.That(InFeed(pages, "/blog/hello.html")).IsFalse();
            await Assert.That(InFeed(pages, "/blog/2026/index.html")).IsFalse();
        }
    }

    /// <summary>
    ///     Verifies that declared categories reach the page that declares them and no other, so that they are
    ///     neither inherited by a page below the declaration nor shared with a page beside it.
    /// </summary>
    [Test]
    public async Task Render_Test_DeclaredCategories_ReachTheDeclaringPageAlone()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.Create()
            .WriteFile("blog/index.md", Declaring("categories: [dotnet, linux]"));
        using var bodies = new PageBodies();

        // Act
        IReadOnlyList<ContentPage> pages = Render(fixture, bodies);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(CategoriesOf(pages, "/blog/index.html")).IsEqualTo("dotnet,linux");
            await Assert.That(CategoriesOf(pages, "/index.html")).IsEmpty();
            await Assert.That(CategoriesOf(pages, "/blog/hello.html")).IsEmpty();
            await Assert.That(CategoriesOf(pages, "/blog/2026/index.html")).IsEmpty();
        }
    }

    /// <summary>
    ///     Verifies that a declared stylesheet follows the ones placement gives the page, resolved against the
    ///     page's own directory, and that it reaches the declaring page alone.
    /// </summary>
    [Test]
    public async Task Render_Test_DeclaredStylesheet_FollowsThePlacedOnes()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateStyled()
            .WriteFile("assets/chart.css", "svg{width:100%}")
            .WriteFile("blog/hello.md", Declaring("stylesheets: [../assets/chart.css]"));
        using var bodies = new PageBodies();

        // Act
        IReadOnlyList<ContentPage> pages = Render(fixture, bodies);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Stylesheets(pages, "/blog/hello.html")).IsEqualTo("/styles.css,/blog/blog.css,/assets/chart.css");
            await Assert.That(Stylesheets(pages, "/blog/index.html")).IsEqualTo("/styles.css,/blog/blog.css");
        }
    }

    /// <summary>
    ///     Verifies that declared scripts follow the ones placement gives the page, in the order declared,
    ///     which is the order they run in.
    /// </summary>
    [Test]
    public async Task Render_Test_DeclaredScripts_FollowThePlacedOnesInOrder()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateScripted()
            .WriteFile("assets/lib.js", "globalThis.lib = 1")
            .WriteFile("assets/chart.js", "globalThis.chart = lib")
            .WriteFile("about.md", Declaring("scripts: [assets/lib.js, assets/chart.js]"));
        using var bodies = new PageBodies();

        // Act
        IReadOnlyList<ContentPage> pages = Render(fixture, bodies);

        // Assert
        await Assert.That(Scripts(pages, "/about.html")).IsEqualTo("/app.js,/assets/lib.js,/assets/chart.js");
    }

    /// <summary>
    ///     Verifies that declaring a stylesheet placement already gives the page links it once, at the
    ///     position placement gave it.
    /// </summary>
    [Test]
    public async Task Render_Test_DeclaredStylesheetAlreadyPlaced_IsLinkedOnce()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateStyled()
            .WriteFile("blog/hello.md", Declaring("stylesheets: [../styles.css]"));
        using var bodies = new PageBodies();

        // Act
        IReadOnlyList<ContentPage> pages = Render(fixture, bodies);

        // Assert
        await Assert.That(Stylesheets(pages, "/blog/hello.html")).IsEqualTo("/styles.css,/blog/blog.css");
    }

    /// <summary>
    ///     Verifies that a declaration naming no stylesheet the scan located stops the build: a missing file,
    ///     a script declared as a stylesheet, a rooted path and an empty entry.
    /// </summary>
    [Test]
    [Arguments("stylesheets: [assets/missing.css]")]
    [Arguments("stylesheets: [assets/chart.js]")]
    [Arguments("stylesheets: [/assets/chart.css]")]
    [Arguments("stylesheets: ['']")]
    public async Task Render_Test_UnresolvedDeclaration_Throws(string line)
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteFile("assets/chart.css", "svg{width:100%}")
            .WriteFile("assets/chart.js", "globalThis.chart = 1")
            .WriteFile("about.md", Declaring(line));
        using var bodies = new PageBodies();

        // Act and Assert
        await Assert.That(() => Render(fixture, bodies)).Throws<BuildException>();
    }

    /// <summary>
    ///     Verifies that an excluded stylesheet cannot be declared, the exclusion leaving it unpublished and
    ///     the link pointing at nothing.
    /// </summary>
    [Test]
    public async Task Render_Test_ExcludedStylesheet_CannotBeDeclared()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteFile("assets/draft.css", "body{outline:1px solid red}")
            .WriteFile("about.md", Declaring("stylesheets: [assets/draft.css]"))
            .WithExcludePatterns("draft.css");
        using var bodies = new PageBodies();

        // Act and Assert
        await Assert.That(() => Render(fixture, bodies)).Throws<BuildException>();
    }

    /// <summary>
    ///     Verifies that pages come back in the order the scan located them, although they are rendered
    ///     several at a time.
    /// </summary>
    [Test]
    public async Task Render_Test_ManyPages_KeepTheScanOrder()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty().Write("index.md", "Home");

        for (int index = 0; index < 200; index++)
            fixture.Write($"page{index:D3}.md", $"Page {index}");

        IReadOnlyList<ContentItem> items = Scan(fixture);
        using var bodies = new PageBodies();

        // Act
        IReadOnlyList<ContentPage> pages = fixture.Pipeline.Render(items, bodies, keepMarkdown: false, CancellationToken.None);

        // Assert
        await Assert.That(string.Join(',', pages.Select(static page => page.Href)))
            .IsEqualTo(string.Join(',', items.Select(static item => item.Href)));
    }

    /// <summary>
    ///     Verifies that when several pages carry malformed front matter, the failure of the first one in
    ///     scan order surfaces, which is the page a sequential render would have stopped at. Only a malformed
    ///     block stops the render, since a value that no member accepts is skipped and reported.
    /// </summary>
    [Test]
    [Repeat(5)]
    public async Task Render_Test_SeveralMalformedPages_SurfaceTheFirstInOrder()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty().Write("index.md", "Home");

        for (int index = 0; index < 100; index++)
            fixture.Write($"page{index:D3}.md", $"Page {index}");

        fixture
            .WriteFile("page010.md", "---\ntitle: [Ten\n---")
            .WriteFile("page050.md", "---\ntitle: \"Fifty\n---")
            .WriteFile("page090.md", "---\ntitle: {Ninety\n---");

        IReadOnlyList<ContentItem> items = Scan(fixture);
        ContentItem first = items.Single(static item => item.Href == "/page010.html");
        using var bodies = new PageBodies();

        var expected = await Assert.That(() => fixture.Pipeline.Render([first], bodies, keepMarkdown: false, CancellationToken.None))
            .Throws<BuildException>();

        // Act and Assert
        await Assert.That(() => fixture.Pipeline.Render(items, bodies, keepMarkdown: false, CancellationToken.None))
            .Throws<BuildException>()
            .WithMessage(expected!.Message);
    }

    /// <summary>
    ///     Verifies that malformed front matter stops the render with a message that names the file and the line
    ///     at fault, and that the parser's own exception stays reachable as the cause.
    /// </summary>
    [Test]
    public async Task Render_Test_MalformedFrontMatter_NamesTheFileAndTheLine()
    {
        // Arrange
        ContentFixture fixture = ContentFixture.CreateEmpty()
            .Write("index.md", "Home")
            .WriteFile("about.md", "---\ntitle: About\ntitle: Again\n---\n\nAbout");

        IReadOnlyList<ContentItem> items = Scan(fixture);
        ContentItem page = items.Single(static item => item.Href == "/about.html");
        using var bodies = new PageBodies();

        // Act
        BuildException? exception = await Assert.That(() => fixture.Pipeline.Render(items, bodies, keepMarkdown: false, CancellationToken.None)).Throws<BuildException>();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(exception?.Message).IsEqualTo($"The front matter of '{page.SourcePath}' is malformed on line 3, because 'title' is declared twice.");
            await Assert.That(exception?.InnerException).IsTypeOf<FrontMatterException>();
        }
    }

    /// <summary>
    ///     Verifies that a canceled token surfaces as a cancellation.
    /// </summary>
    [Test]
    public async Task Render_Test_CanceledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        var fixture = ContentFixture.Create();
        IReadOnlyList<ContentItem> items = Scan(fixture);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        using var bodies = new PageBodies();

        // Act and Assert
        await Assert.That(() => fixture.Pipeline.Render(items, bodies, keepMarkdown: false, cancellation.Token))
            .Throws<OperationCanceledException>();
    }

    #endregion // Render Tests

    #region Helpers

    private static bool InFeed(IReadOnlyList<ContentPage> pages, string href) =>
        pages.Single(page => page.Href == href).InFeed;

    private static IReadOnlyList<ContentItem> Scan(ContentFixture fixture) =>
        fixture.Pipeline.Scan(fixture.Options);

    // Joined instead of compared as a sequence, because IsEquivalentTo disregards the order under test.
    private static string Stylesheets(IReadOnlyList<ContentItem> items, string href) =>
        string.Join(',', items.Single(item => item.Href == href).Stylesheets);

    private static string Scripts(IReadOnlyList<ContentItem> items, string href) =>
        string.Join(',', items.Single(item => item.Href == href).Scripts);

    private static string? Favicon(IReadOnlyList<ContentItem> items, string href) =>
        items.Single(item => item.Href == href).Favicon;

    private static string Stylesheets(IReadOnlyList<ContentPage> pages, string href) =>
        string.Join(',', pages.Single(page => page.Href == href).Stylesheets);

    private static string Scripts(IReadOnlyList<ContentPage> pages, string href) =>
        string.Join(',', pages.Single(page => page.Href == href).Scripts);

    private static string CategoriesOf(IReadOnlyList<ContentPage> pages, string href) =>
        string.Join(',', pages.Single(page => page.Href == href).Categories);

    private static string Declaring(string line) =>
        string.Join(Environment.NewLine, "---", line, "---");

    private static IReadOnlyList<ContentPage> Render(ContentFixture fixture, PageBodies bodies) =>
        fixture.Pipeline.Render(Scan(fixture), bodies, keepMarkdown: false, CancellationToken.None);

    #endregion
}
