using Gelyn.Core.Internals;
using Gelyn.Core.Internals.Primitives;
using Gelyn.Core.Yaml;
using Gelyn.Exceptions;
using Gelyn.Model;

using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Extensions.AutoLinks;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Extensions.RelativeFileLinks;
using Markdig.Extensions.TableOfContents;
using Markdig.Extensions.Tables;
using Markdig.Syntax;

using YamlFrontMatterBlock = Markdig.Extensions.Yaml.YamlFrontMatterBlock;

namespace Gelyn.Core;

/// <summary>
///     Converts Markdown source into HTML and extracts its front matter.
/// </summary>
/// <seealso href="https://github.com/xoofx/markdig"/>
/// <seealso href="https://xoofx.github.io/markdig/docs/extensions/"/>
internal sealed class MarkdownRenderer
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAlertBlocks()
        .UseAbbreviations()
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub)
        .UseTableOfContents(new TableOfContentsOptions { ListKind = TableOfContentsListKind.Ordered, MinLevel = 2 })
        .UseCitations()
        .UseDefinitionLists()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .UseFigures()
        .UseFootnotes()
        .UseMathematics()
        .UsePipeTables(new PipeTableOptions { UseGfmRules = true })
        .UseListExtras()
        .UseTaskLists()
        .UseDiagrams()
        .UseAutoLinks(new AutoLinkOptions { UseHttpsForWWWLinks = true })
        .UseRelativeFileLinks(CreateRelativeFileLinkOptions())
        .UseYamlFrontMatter()
        .Build();

    /// <summary>
    ///     Renders a Markdown document.
    /// </summary>
    /// <param name="markdown">
    ///     The Markdown source, optionally preceded by a front matter block.
    /// </param>
    /// <param name="bodies">
    ///     The owner the rendered body and the Markdown version are allocated from.
    /// </param>
    /// <param name="keepMarkdown">
    ///     Indicates whether to keep a Markdown version of the document: the source after the front matter,
    ///     without a top-level <c>[TOC]</c> or <c>[TOD]</c> paragraph, ending every line on
    ///     <see cref="Tool.LineEnding"/>.
    /// </param>
    /// <returns>
    ///     The parsed front matter, the keys it declares that no member reads, the values it declares that
    ///     their members reject, the rendered HTML body as UTF-8, and the Markdown version as UTF-8, which is
    ///     empty unless <paramref name="keepMarkdown"/> is <see langword="true"/>.
    /// </returns>
    /// <exception cref="FrontMatterException">
    ///     The front matter block is malformed, or uses YAML that front matter does not support.
    /// </exception>
    /// <exception cref="System.Text.EncoderFallbackException">
    ///     The rendered HTML or the Markdown version holds an unpaired surrogate.
    /// </exception>
    public static RenderedMarkdown Render(string markdown, PageBodies bodies, bool keepMarkdown = false)
    {
        MarkdownDocument document = Markdown.Parse(markdown, Pipeline);

        FrontMatter? frontMatter = null;
        IReadOnlyList<UnknownKey> unknownKeys = [];
        IReadOnlyList<InvalidValue> invalidValues = [];

        // UseYamlFrontMatter marks the block but leaves its contents unread, and the block parser opens
        // only at offset zero, so front matter can never sit anywhere but index 0.
        if (document.Count > 0 && document[0] is YamlFrontMatterBlock block)
        {
            ReadOnlySpan<char> source = markdown.AsSpan(block.Span.Start, block.Span.Length);
            frontMatter = FrontMatterParser.Parse(source, out unknownKeys, out invalidValues);
        }

        // Encoded once, at its exact size, from the pooled writer, so the HTML never becomes a string.
        using var writer = new PooledTextWriter();
        Markdown.ToHtml(document, writer, Pipeline);

        ReadOnlySpan<char> html = writer.WrittenSpan;
        Memory<byte> body = bodies.Allocate(Tool.Encoding.GetByteCount(html));
        Tool.Encoding.GetBytes(html, body.Span);

        return new RenderedMarkdown
        {
            FrontMatter = frontMatter,
            UnknownKeys = unknownKeys,
            InvalidValues = invalidValues,
            Body = body,
            MarkdownBody = keepMarkdown ? CutMarkdown(markdown, document, bodies) : ReadOnlyMemory<byte>.Empty,
        };
    }

    #region Helpers

    // Cut from the source and never re-rendered, because a normalizing renderer would rewrite the author's formatting.
    // A table of contents or documents is computed at layout time, so it has no Markdown to keep.
    private static ReadOnlyMemory<byte> CutMarkdown(string markdown, MarkdownDocument document, PageBodies bodies)
    {
        using var buffer = new PageBuffer();
        int kept = SkipBlankLines(markdown, 0);

        foreach (Block block in document)
        {
            int start;

            if (block is YamlFrontMatterBlock)
                start = 0;
            else if (block is TableOfContentsBlock || IsTableOfDocumentsMarker(markdown, block))
                start = FindLineStart(markdown, block.Span.Start);
            else
                continue;

            if (start > kept) buffer.Append(markdown.AsSpan(kept, start - kept));

            kept = Math.Max(kept, SkipBlankLines(markdown, FindNextLine(markdown, block.Span.End)));
        }

        buffer.Append(markdown.AsSpan(kept));
        buffer.FoldLineEndings();

        ReadOnlySpan<byte> text = buffer.WrittenSpan.TrimEnd(" \t\n"u8);

        if (text.IsEmpty) return ReadOnlyMemory<byte>.Empty;

        Memory<byte> body = bodies.Allocate(text.Length + 1);
        text.CopyTo(body.Span);
        body.Span[^1] = (byte)'\n';

        return body;
    }

    // The same test the layout applies to the rendered HTML, which finds <p>[TOD]</p> alone.
    private static bool IsTableOfDocumentsMarker(string markdown, Block block) =>
        block is ParagraphBlock && markdown.AsSpan(block.Span.Start, block.Span.Length).Trim().SequenceEqual("[TOD]");

    private static int FindLineStart(string markdown, int position) =>
        markdown.AsSpan(0, position).LastIndexOfAny('\r', '\n') + 1;

    // The position after the line break that ends the line holding the given position.
    private static int FindNextLine(string markdown, int position)
    {
        int end = markdown.AsSpan(position).IndexOfAny('\r', '\n');

        if (end < 0) return markdown.Length;

        end += position;

        return markdown[end] == '\r' && end + 1 < markdown.Length && markdown[end + 1] == '\n'
            ? end + 2
            : end + 1;
    }

    private static int SkipBlankLines(string markdown, int position)
    {
        while (position < markdown.Length)
        {
            int next = FindNextLine(markdown, position);

            if (!markdown.AsSpan(position, next - position).IsWhiteSpace()) break;

            position = next;
        }

        return position;
    }

    // Only .md is rendered, so a link to any other file, a .markdown one included, has to keep reaching its copy.
    private static RelativeFileLinkOptions CreateRelativeFileLinkOptions()
    {
        var options = new RelativeFileLinkOptions();

        options.SourceExtensions.Clear();
        options.SourceExtensions.Add(FileExtensions.Markdown);
        options.TargetExtension = FileExtensions.Html;

        return options;
    }

    #endregion
}
