using System;
using System.Text;

namespace Gelyn.Benchmarks.Fixtures;

/// <summary>
///     Provides the Markdown pages of the renderer benchmark, after the corpora of <c>..\gelyn-bench</c>.
/// </summary>
internal static class MarkdownPages
{
    private const int LongPageLines = 2000;

    private const string PostBody = "\n## Heading\n\n- one\n- two\n- three\n\n> A quote of modest length.\n\n```csharp\nConsole.WriteLine(\"hi\");\n```\n";

    private const string ProseBeforeNote = """The parser reads every block in one pass and keeps the *intermediate tree* small. A second pass resolves **link targets** and drops ~~stale anchors~~ before the `layout_engine` writes the page. The cost grows with $x_{2} = 42$ and with the [section index](../index.md), which ""the build report"" lists, see www.example.com/notes. Each page cites its source[^""";

    private const string ProseAfterNote = "] and runs through the API.";

    private const string PlainProse = "The renderer turns each block into its element and each inline into its span, and the layout wraps the result in the page template.";

    private const string Quote = "> A quote that carries *emphasis*, `code` and a [link](../index.md).";

    private const string Rule = "---";

    private static readonly string Table = """
        | Name | Count | Size | Share |
        |---|---:|:---:|---:|
        | alpha | 1024 | 37 | 512 |
        | beta gamma | 2048 | 74 | 256 |
        | delta | 4096 | 148 | 128 |
        | epsilon zeta | 8192 | 296 | 64 |
        | eta | 16384 | 592 | 32 |
        | theta iota | 32768 | 1184 | 16 |
        | kappa | 65536 | 2368 | 8 |
        | lambda mu | 131072 | 4736 | 4 |
        """.ReplaceLineEndings("\n");

    private static readonly string CodeBlock = """
        ```csharp
        public static Widget GetWidget(int count) => new Widget(count * 42);
        public static Widget GetWidget(int count) => new Widget(count * 42);
        public static Widget GetWidget(int count) => new Widget(count * 42);
        ```
        """.ReplaceLineEndings("\n");

    private static readonly string Diagram = """
        ```mermaid
        graph LR
            N0[source] -->|read| N1[tokens]
            N1[tokens] -->|parse| N2[tree]
            N2[tree] -->|render| N3[html]
            N3[html] -->|compose| N4[page]
            N4[page] -->|write| N5[file]
        ```
        """.ReplaceLineEndings("\n");

    private static readonly string Formula = """
        $$
        \int_0^{3} x^{2} \, dx = \frac{3^{3}}{3}
        $$
        """.ReplaceLineEndings("\n");

    private static readonly string BulletList = """
        - reads the source once
        - builds the tree of blocks
          - keeps the source spans
        - renders the body
        - writes the page
        """.ReplaceLineEndings("\n");

    private static readonly string NumberedList = """
        1. scan the content directory
        2. render every page
        3. compose the layout
        4. write the output
        """.ReplaceLineEndings("\n");

    private static readonly string TaskList = """
        - [x] parse the front matter
        - [ ] resolve the links
        - [x] write the feed
        - [ ] write the sitemap
        """.ReplaceLineEndings("\n");

    private static readonly string LetteredList = """
        a. first step of the pass
        a. second step of the pass
        a. third step of the pass
        """.ReplaceLineEndings("\n");

    private static readonly string DefinitionList = """
        Parser pass
        :   Reads the source once and builds the tree of blocks.

        Layout pass
        :   Places the rendered body into the page template.
        """.ReplaceLineEndings("\n");

    private static readonly string Alert = """
        > [!NOTE]
        > The build keeps every page body in native memory until the page is written.
        > The next build starts with an empty owner.
        """.ReplaceLineEndings("\n");

    // The heading words of gen_corpora.py, line 164.
    private static readonly string[] HeadingWords =
    [
        "Overview",
        "Design",
        "Usage",
        "Limits",
        "History",
        "Notes",
        "Examples",
        "Pitfalls",
        "Tuning",
        "Migration",
        "Internals",
        "Testing",
        "Deployment",
        "Security",
        "Recovery",
        "Glossary",
    ];

    private static readonly string[] Subjects =
    [
        "cache",
        "parser",
        "layout",
        "index",
        "stream",
        "buffer",
        "token",
        "schema",
    ];

    private static readonly string[] Blocks =
    [
        Table,
        CodeBlock,
        Diagram,
        Formula,
        BulletList,
        NumberedList,
        TaskList,
        LetteredList,
        DefinitionList,
        Alert,
        Quote,
        Rule,
    ];

    /// <summary>
    ///     Selects a page by its name.
    /// </summary>
    /// <param name="name">
    ///     <c>post</c> for a page of the <c>n100</c> corpus, or <c>long</c> for a page of about 2,000 lines with the
    ///     block kinds of the <c>wiki</c> corpus.
    /// </param>
    /// <returns>
    ///     The page with its front matter and LF line endings.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     No page has the given name.
    /// </exception>
    internal static string SelectPage(string name)
    {
        return name switch
        {
            "post" => FrontMatterBlocks.SelectBlock("n100") + PostBody,
            "long" => ComposeLongPage(),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No page has this name."),
        };
    }

    private static string ComposeLongPage()
    {
        var builder = new StringBuilder();

        builder
            .Append(FrontMatterBlocks.SelectBlock("wiki"))
            .Append("\n# Article 0-1\n\n[TOC]\n\n")
            .Append(PlainProse)
            .Append("\n\n");

        int sections = 0;

        while (builder.CountLines() < LongPageLines)
            builder.AppendSection(++sections);

        return builder.AppendNotes(sections).ToString();
    }

    private static StringBuilder AppendSection(this StringBuilder builder, int section)
    {
        string heading = HeadingWords[section % HeadingWords.Length];
        string subject = Subjects[section % Subjects.Length];

        builder.Append($"## {heading} of {subject} {section}\n\n{ProseBeforeNote}{section}{ProseAfterNote}\n\n{PlainProse}\n\n");

        if (section % 4 == 0)
            builder.Append($"### {HeadingWords[(section + 7) % HeadingWords.Length]} {Subjects[(section + 3) % Subjects.Length]}\n\n{PlainProse}\n\n");

        return builder
            .Append(Blocks[(2 * section) % Blocks.Length])
            .Append("\n\n")
            .Append(Blocks[((2 * section) + 1) % Blocks.Length])
            .Append("\n\n");
    }

    private static StringBuilder AppendNotes(this StringBuilder builder, int sections)
    {
        for (int section = 1; section <= sections; section++)
            builder.Append($"[^{section}]: Note {section} on the source of this section.\n");

        return builder.Append("*[API]: application programming interface\n");
    }

    private static int CountLines(this StringBuilder builder)
    {
        int lines = 0;

        foreach (ReadOnlyMemory<char> chunk in builder.GetChunks())
            lines += chunk.Span.Count('\n');

        return lines;
    }
}
