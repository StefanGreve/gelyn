using System;

namespace Gelyn.Benchmarks.Fixtures;

/// <summary>
///     Provides the front matter blocks of the <c>fm-bench</c> micro-benchmark in <c>..\gelyn-bench</c>.
/// </summary>
internal static class FrontMatterBlocks
{
    private const string N100 = "---\ntitle: Post 0-2\ndate: 2026-01-03\ndescription: Page Post 0-2\n---\n";

    private static readonly string Wiki = """
        ---
        title: Article 0-1
        date: 2024-01-04
        description: Sign offer thank middle describe game player mind once.
        enableMathRendering: true
        enableDiagramRendering: true
        enableSyntaxHighlighting: true
        enableFeed: true
        ---

        """.ReplaceLineEndings("\n");

    private static readonly string Lists = """
        ---
        title: Charts
        date: 2026-09-13
        revised: 2026-10-08
        stylesheets:
          - assets/chart.css
          - ../shared/print.css
        scripts: [assets/chart.js]
        ---

        """.ReplaceLineEndings("\n");

    /// <summary>
    ///     Selects a block by its name.
    /// </summary>
    /// <param name="name">
    ///     <c>n100</c>, <c>wiki</c> or <c>lists</c>, after the corpus each block was taken from.
    /// </param>
    /// <returns>
    ///     The block with its delimiters and LF line endings.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     No block has the given name.
    /// </exception>
    internal static string SelectBlock(string name)
    {
        return name switch
        {
            "n100" => N100,
            "wiki" => Wiki,
            "lists" => Lists,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No front matter block has this name."),
        };
    }
}
