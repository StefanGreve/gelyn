namespace Gelyn.Model;

/// <summary>
///     A discovered content file, rendered and ready to be laid out.
/// </summary>
/// <remarks>
///     A <see cref="ContentItem"/> becomes a page once its Markdown has been read. The source path, the output
///     path and the URL are copied across unchanged, while the front matter and the body are added by the
///     render.
/// </remarks>
internal sealed record ContentPage
{
    /// <summary>
    ///     The absolute path of the file the page was rendered from, which is what a diagnostic names.
    /// </summary>
    public required string SourcePath { get; init; }

    /// <summary>
    ///     The path of the generated file, relative to the output root, using the native directory separator.
    /// </summary>
    /// <seealso cref="Options.SiteOptions.OutputDirectory"/>
    public required string OutputPath { get; init; }

    /// <summary>
    ///     The root-relative URL the page is linked by, including the path of the configured base URL.
    /// </summary>
    /// <seealso cref="Options.SiteOptions.BaseUrl"/>
    public required string Href { get; init; }

    /// <summary>
    ///     The page title, falling back to the file name without its extension, or to the folder name for a
    ///     section index, when the front matter omits it.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    ///     The description declared in the front matter, or <see langword="null"/> to fall back to the
    ///     description configured for the site.
    /// </summary>
    /// <seealso cref="Options.SiteOptions.Description"/>
    public required string? Description { get; init; }

    /// <summary>
    ///     The language declared in the front matter as a BCP 47 tag, or <see langword="null"/> to fall back to
    ///     the language configured for the site.
    /// </summary>
    /// <seealso cref="Options.SiteOptions.Language"/>
    public string? Language { get; init; }

    /// <summary>
    ///     The categories declared in the front matter, in the order declared, without empty entries and
    ///     repeats. The value applies to the page alone and is inherited by nothing.
    /// </summary>
    public IReadOnlyList<string> Categories { get; init; } = [];

    /// <summary>
    ///     The publication date declared in the front matter, or <see langword="null"/> when it declares none.
    ///     A page declaring none is a draft, so this is what admits the page to a listing.
    /// </summary>
    public required DateOnly? Date { get; init; }

    /// <summary>
    ///     The date the page was last revised, which is the revision date declared in the front matter and
    ///     <see cref="Date"/> when it declares none. <see langword="null"/> only when the page declares
    ///     neither, so a page carrying a publication date always carries this one too.
    /// </summary>
    public required DateOnly? Revised { get; init; }

    /// <summary>
    ///     Indicates whether the page loads a math renderer, as declared in its front matter. The value applies
    ///     to the page alone and is inherited by nothing.
    /// </summary>
    public required bool EnableMathRendering { get; init; }

    /// <summary>
    ///     Indicates whether the page loads a diagram renderer, as declared in its front matter. The value
    ///     applies to the page alone and is inherited by nothing.
    /// </summary>
    public required bool EnableDiagramRendering { get; init; }

    /// <summary>
    ///     Indicates whether the page loads a syntax highlighter, as declared in its front matter. The value
    ///     applies to the page alone and is inherited by nothing.
    /// </summary>
    public required bool EnableSyntaxHighlighting { get; init; }

    /// <summary>
    ///     Indicates whether the page renders a comment thread, as declared in its front matter. The value
    ///     applies to the page alone and is inherited by nothing.
    /// </summary>
    public required bool EnableComments { get; init; }

    /// <summary>
    ///     The rendered HTML body as UTF-8, excluding the document shell.
    /// </summary>
    /// <remarks>
    ///     A build frees the body once its page is composed, after which a read throws
    ///     <see cref="ObjectDisposedException"/>.
    /// </remarks>
    public required ReadOnlyMemory<byte> Body { get; init; }

    /// <summary>
    ///     The Markdown version published beside the page as UTF-8, which is empty while the build publishes
    ///     none.
    /// </summary>
    /// <remarks>
    ///     A build frees the version once it is written, after which a read throws
    ///     <see cref="ObjectDisposedException"/>.
    /// </remarks>
    public required ReadOnlyMemory<byte> MarkdownBody { get; init; }

    /// <summary>
    ///     Indicates whether the site navigation links the page. The landing page, root-level pages and the
    ///     index of each top-level folder are linked. No other page is, and neither is the not-found page.
    /// </summary>
    public required bool InNavigation { get; init; }

    /// <summary>
    ///     The position of the page among the entries of the site navigation, as declared in its front matter, or
    ///     0 when it declares none. Lower values come first, and entries of equal value keep the order of the
    ///     scan. The landing page comes first whatever it declares.
    /// </summary>
    public int NavigationOrder { get; init; }

    /// <summary>
    ///     Indicates whether the page is the one the host serves in place of any address that has no page of
    ///     its own. Such a page is neither listed nor indexed, because it has no address of its own to list.
    /// </summary>
    public required bool IsNotFoundPage { get; init; }

    /// <summary>
    ///     Indicates whether the feed publishes the page, as declared in its front matter. A page that declares
    ///     nothing stays out, so membership is never inherited from a directory above it.
    /// </summary>
    public required bool InFeed { get; init; }

    /// <summary>
    ///     The root-relative URLs of the stylesheets that apply to the page, outermost first, so that a
    ///     stylesheet deeper in the tree overrides one above it. The ones the front matter declares follow
    ///     last, in the order declared.
    /// </summary>
    public required IReadOnlyList<string> Stylesheets { get; init; }

    /// <summary>
    ///     The root-relative URLs of the scripts that apply to the page, outermost first, which is the order
    ///     they run in. The ones the front matter declares follow last, in the order declared.
    /// </summary>
    public required IReadOnlyList<string> Scripts { get; init; }

    /// <summary>
    ///     The root-relative URL of the icon that applies to the page, which is the one declared nearest at or
    ///     above it, or <see langword="null"/> when no icon applies.
    /// </summary>
    public required string? Favicon { get; init; }

    /// <summary>
    ///     The keys the front matter declares that no member reads, in the order declared. Each is reported
    ///     as a warning, because the setting it was meant to be takes no effect.
    /// </summary>
    public required IReadOnlyList<UnknownKey> UnknownKeys { get; init; }

    /// <summary>
    ///     The values the front matter declares that the member meant for them rejects, in the order declared.
    ///     Each is reported as a warning, because the setting keeps its default.
    /// </summary>
    public required IReadOnlyList<InvalidValue> InvalidValues { get; init; }

    /// <summary>
    ///     The one-based line of the source file that holds its first byte sequence that is not valid UTF-8, or
    ///     <see langword="null"/> when there is none. It is reported as a warning, because the page shows
    ///     U+FFFD in place of every such sequence.
    /// </summary>
    public int? InvalidUtf8Line { get; init; }
}
