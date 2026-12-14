using Gelyn.Core.Internals;
using Gelyn.Core.Internals.Primitives;
using Gelyn.Model;
using Gelyn.Model.Options;

namespace Gelyn.Core;

/// <summary>
///     The index of the site for agents, as an llms.txt document.
/// </summary>
/// <seealso href="https://llmstxt.org/">The /llms.txt file</seealso>
internal static class LlmsTxt
{
    /// <summary>
    ///     The name the document is published under, relative to the output root.
    /// </summary>
    /// <remarks>
    ///     A document covers the pages under its path, so the output root is the one location from which it can
    ///     list every page.
    /// </remarks>
    internal const string FileName = "llms.txt";

    private const string RootSection = "Pages";
    private const string IndexFileName = "index.html";

    /// <summary>
    ///     Renders the document.
    /// </summary>
    /// <param name="options">
    ///     The site configuration, which supplies the title, the summary and the base URL.
    /// </param>
    /// <param name="pages">
    ///     Every page the site publishes, in scan order, which is the order the document lists them in. The
    ///     not-found page is left out, because it has no address of its own to list.
    /// </param>
    /// <returns>
    ///     The UTF-8 bytes of the document.
    /// </returns>
    public static byte[] Render(SiteOptions options, IReadOnlyList<ContentPage> pages)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(pages);

        using var writer = new StringWriter(Tool.Culture) { NewLine = Tool.LineEnding };

        writer.Write("# ");
        writer.WriteLine(options.Title);

        if (!string.IsNullOrWhiteSpace(options.Description))
        {
            writer.WriteLine();
            writer.WriteQuote(options.Description);
        }

        if (options.BaseUrl is Uri baseUrl)
        {
            writer.WriteLine();
            writer.Write("Base URL: ");
            writer.WriteLine(UrlUtils.AsDirectory(baseUrl).AbsoluteUri);
        }

        string prefix = $"{UrlUtils.ResolveBasePath(options.BaseUrl)}/";

        foreach ((string directory, List<ContentPage> listed) in CollectSections(pages))
        {
            writer.WriteLine();
            writer.Write("## ");
            writer.WriteLine(ResolveHeading(directory, listed));
            writer.WriteLine();

            foreach (ContentPage page in listed)
                writer.WriteEntry(page, prefix, options.Description);
        }

        return Tool.Encoding.GetBytes(writer.ToString());
    }

    #region Helpers

    // Keyed by the top-level directory, empty for the root, in the order each was first met. The scan lists a
    // directory's pages together, so a section holds the pages of its directory in scan order.
    private static List<(string Directory, List<ContentPage> Pages)> CollectSections(IReadOnlyList<ContentPage> pages)
    {
        List<(string Directory, List<ContentPage> Pages)> sections = [];
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (ContentPage page in pages)
        {
            if (page.IsNotFoundPage) continue;

            int separator = page.OutputPath.IndexOf(Path.DirectorySeparatorChar);
            string directory = separator < 0 ? string.Empty : page.OutputPath[..separator];

            if (!positions.TryGetValue(directory, out int position))
            {
                position = sections.Count;
                positions.Add(directory, position);
                sections.Add((directory, []));
            }

            sections[position].Pages.Add(page);
        }

        return sections;
    }

    // A directory's index stands for it, as it does in the navigation, so its title heads the section.
    private static string ResolveHeading(string directory, List<ContentPage> listed)
    {
        if (directory.Length == 0) return RootSection;

        string index = $"{directory}{Path.DirectorySeparatorChar}{IndexFileName}";

        return listed.Find(page => page.OutputPath.Equals(index, StringComparison.Ordinal))?.Title ?? directory;
    }

    // A JSON string can hold a line break, and every line of a blockquote opens on its marker.
    private static void WriteQuote(this TextWriter writer, string description)
    {
        foreach (ReadOnlySpan<char> line in description.AsSpan().Trim().EnumerateLines())
        {
            writer.Write('>');

            if (!line.IsWhiteSpace())
            {
                writer.Write(' ');
                writer.Write(line.TrimEnd());
            }

            writer.WriteLine();
        }
    }

    private static void WriteEntry(this TextWriter writer, ContentPage page, string prefix, string? siteDescription)
    {
        writer.Write("- [");
        writer.WriteLinkText(page.Title);
        writer.Write("](");

        // The Markdown version, which sits beside the page under the extension it was written in.
        writer.Write(page.Href.AsSpan(prefix.Length, page.Href.Length - prefix.Length - FileExtensions.Html.Length));
        writer.Write(FileExtensions.Markdown);
        writer.Write(')');

        // A note repeating the summary tells an agent nothing the blockquote has not. A line break would end the
        // list item, so the note is folded onto one line.
        if (!string.IsNullOrWhiteSpace(page.Description) && !page.Description.Equals(siteDescription, StringComparison.Ordinal))
        {
            writer.Write(": ");
            writer.Write(page.Description.Trim().ReplaceLineEndings(" "));
        }

        writer.WriteLine();
    }

    private static void WriteLinkText(this TextWriter writer, string title)
    {
        foreach (char character in title)
        {
            if (character is '\\' or '[' or ']') writer.Write('\\');

            writer.Write(character);
        }
    }

    #endregion
}
