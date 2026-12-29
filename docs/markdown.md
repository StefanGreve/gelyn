---
title: Markdown
date: 2026-10-19
revised: 2026-12-13
description: The Markdown extensions Gelyn renders, and the per-page keys that load KaTeX, Mermaid and Shiki.
navigationOrder: 2
enableSyntaxHighlighting: true
---

# Markdown

[TOC]

This page lists the Markdown syntax Gelyn renders and the front matter keys that load a renderer for math,
diagrams and code. [Recipes](recipes.md) shows how to serve those renderers from your own site and how to style
their output.

## Extensions

Gelyn renders your Markdown with [Markdig][markdig]: CommonMark plus the following
[extensions][markdig-extensions], which are fixed rather than configurable per site.

| Extension           | Syntax                   | Output                                                    |
| ------------------- | ------------------------ | --------------------------------------------------------- |
| Alert blocks        | `> [!NOTE]`              | A GitHub style callout, icon included                     |
| Abbreviations       | `*[HTML]: HyperText ...` | `<abbr title="...">` around every mention on the page     |
| Auto identifiers    | `## A Heading`           | `id="a-heading"`, GitHub style                            |
| Table of contents   | `[TOC]`                  | `<nav class="toc">`, a numbered list of the headings      |
| Citations           | `""quoted""`             | `<cite>`                                                  |
| Definition lists    | `Term`, then `:   Text`  | `<dl>`, `<dt>`, `<dd>`                                    |
| Strikethrough       | `~~text~~`               | `<del>`                                                   |
| Figures             | `^^^` fences             | `<figure>`, with a `<figcaption>` per fence that is named |
| Footnotes           | `[^1]`                   | A reference, and a back-linked note at the end            |
| Mathematics         | `$x$`, `$$x$$`           | `<span class="math">`, `<div class="math">`               |
| Pipe tables         | `a \| b`                 | `<table>`, under GFM rules                                |
| List extras         | `a.`, `i.`               | `<ol type="a">`, `<ol type="i">`                          |
| Task lists          | `- [x] done`             | A disabled checkbox                                       |
| Diagrams            | `` ```mermaid ``         | `<pre class="mermaid">`                                   |
| Auto links          | `www.example.com`        | A link, with `https` for a `www` host                     |
| Relative file links | `[About](about.md)`      | `href="about.html"`, a fragment kept                      |
| YAML front matter   | `---`                    | Read as front matter, and left out of the body            |

Some of these need more care than the table suggests. Indent a definition far enough that its text starts at the
fourth column, so `:   Text` makes a definition list and `: Text` makes a paragraph. Strikethrough is the only
emphasis extra switched on, so `==mark==`, `^super^`, and `~sub~` render as the literal characters.

A link to another Markdown file names the page Gelyn renders from it, so link your sources as they sit beside
each other. A relative link needs no base path, because the browser resolves it against the page it is on. A
root-relative link such as `[About](/about.md)` gets no path of `BaseUrl`: with `https://example.com/blog` it
leads to `/about.html` and not to `/blog/about.html`, so write the relative form instead.

Give your pages lowercase names. Gelyn publishes `About.md` as `about.html`, but a link to `About.md` keeps its case
and leads to `About.html`, which a host that respects case, such as GitHub Pages, does not find. Windows and macOS
ignore case, so the link works there, `gelyn serve` included.

`[TOC]` alone on a line becomes a table of contents for the page it stands in: a `<nav class="toc"
role="doc-toc">` holding an `<ol>` of every heading from `##` down, nested by level, each entry linking to the
`id` its heading carries. The `#` heading names the page and is left out, so a page whose sections are all `#`
headings gets no table, and the marker renders nothing at all. As with the
[`[TOD]` marker](content.md#table-of-documents), only a marker standing as its own paragraph counts, so `[TOC]`
inside a sentence or a code span is published as written:

```markdown
# Guide

[TOC]

## Install
```

The modern theme numbers a nested entry after its parent, as `2.1`, while the classic theme keeps the browser's
own numbering, which starts again at `1` on every level.

Raw HTML passes through, blocks and inline alike, and Gelyn still renders Markdown inside a block element as
long as a blank line separates the two.

> [!NOTE]
> Mathematics and diagrams emit markup for a client-side renderer, so both reach the browser as literal text
> until one loads. Each has a front matter key that loads one for you, [KaTeX][katex] under
> [Mathematics](#mathematics) and [Mermaid][mermaid] under [Diagrams](#diagrams).

Fenced code blocks carry their info string as a `language-*` class on the `<code>` element. Nothing tokenizes
the code at build time. Style the block as a whole, or declare a key that loads a highlighter, under
[Syntax highlighting](#syntax-highlighting).

## Mathematics

Markdown that carries math renders to markup a browser shows as literal text, so a page with math needs a
renderer. Declare one key to get [KaTeX][katex]:

```markdown
---
title: Euler
enableMathRendering: true
---

Everyone loves $\pi$. Have a look at this beautiful equation:

$$
e^{i\pi} + 1 = 0
$$
```

Gelyn writes three tags into the head of that page, which are the ones KaTeX's own
[browser documentation][katex-browser] prescribes:

```html
<link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/katex@0.19.0/dist/katex.min.css">
<script defer src="https://cdn.jsdelivr.net/npm/katex@0.19.0/dist/katex.min.js"></script>
<script defer src="https://cdn.jsdelivr.net/npm/katex@0.19.0/dist/contrib/auto-render.min.js" onload="renderMathInElement(document.body);"></script>
```

The last one scans the document once it has loaded and typesets everything between the delimiters, which are
already the delimiters Markdig emits. You configure nothing else.

`KaTeXVersion` in `gelyn.json` sets the version in all three URLs, so you can move to a newer KaTeX without
waiting for a release of Gelyn. It defaults to `0.19.0`.

Unlike a stylesheet or a script, this key doesn't cascade. Declare it on each page that carries math, and a
page that doesn't carries no KaTeX and makes no request for it. Nothing inherits it from the section index
above it.

Gelyn writes no `integrity` attribute, because a Subresource Integrity hash pins one exact file and the version
is yours to change. The same holds for Mermaid and Shiki below. To make no third-party request, see
[Serve KaTeX from your own site](recipes.md#serve-katex-from-your-own-site).

## Diagrams

A fenced `mermaid` block renders to `<pre class="mermaid">`, which is the element [Mermaid][mermaid] looks for
and nothing else acts on. Declare one key to get the renderer:

````markdown
---
title: Pipeline
enableDiagramRendering: true
---

```mermaid
flowchart LR
    A --> B
    A --> C
```
````

Gelyn writes one module script into the head of that page, which is the form Mermaid's own
[documentation][mermaid-docs] prescribes:

```html
<script type="module">
import mermaid from "https://cdn.jsdelivr.net/npm/mermaid@12.1.0/dist/mermaid.esm.min.mjs";
window.mermaid = mermaid;
mermaid.initialize({ startOnLoad: true });
</script>
```

`startOnLoad` is what finds every `<pre class="mermaid">` on the page and replaces it with SVG, so you
configure nothing else. A module script defers on its own, which is why this one carries no `defer`.

`window.mermaid` is there because an import binds the instance inside the module alone, which would leave a
script of yours no way to reach it. Every script [the cascade](shell.md#scripts) writes runs after this module and
before the `load` event, on which Mermaid draws, so a later `mermaid.initialize` still settles how the first
diagram is drawn. Gelyn leaves Mermaid's [site-wide `theme`][mermaid-theming] alone, because a theme is the
stylesheet's business. [Follow the dark preference in Mermaid](recipes.md#follow-the-dark-preference-in-mermaid)
shows how to set it.

`MermaidVersion` in `gelyn.json` sets the version in that URL. It defaults to `12.1.0`.

The key doesn't cascade, so declare it on each page that carries a diagram. To make no third-party request, see
[Serve Mermaid from your own site](recipes.md#serve-mermaid-from-your-own-site).

## Syntax highlighting

A fenced block renders to `<pre><code class="language-sh">`, with the info string as the class, and nothing
colors it. Declare one key to get [Shiki][shiki]:

````markdown
---
title: Build
enableSyntaxHighlighting: true
---

```sh
gelyn build --base-url https://example.com
```
````

Gelyn writes one module script into the head of that page:

```html
<script type="module">
const codes = [...document.querySelectorAll("pre > code[class*='language-']")];
if (codes.length > 0) {
    const source = `
    import { bundledLanguages, createHighlighter, createJavaScriptRegexEngine } from "https://cdn.jsdelivr.net/npm/shiki@4.6.0/+esm";
    onmessage = async ({ data: blocks }) => {
        const known = blocks.filter(block => block.lang in bundledLanguages);
        if (known.length > 0) {
            const themes = { light: "github-light", dark: "github-dark" };
            const highlighter = await createHighlighter({ themes: Object.values(themes), langs: [...new Set(known.map(block => block.lang))], engine: createJavaScriptRegexEngine() });
            for (const block of known) {
                const transformers = [{ code(node) { this.addClassToHast(node, block.className); } }];
                postMessage({ index: block.index, html: highlighter.codeToHtml(block.text, { lang: block.lang, themes, defaultColor: false, transformers }) });
            }
        }
        close();
    };`;
    const worker = new Worker(URL.createObjectURL(new Blob([source], { type: "text/javascript" })), { type: "module" });
    worker.onmessage = ({ data }) => { codes[data.index].parentElement.outerHTML = data.html; };
    worker.postMessage(codes.map((code, index) => ({ index, lang: [...code.classList].find(name => name.startsWith("language-")).slice("language-".length), text: code.textContent.replace(/\n$/, ""), className: code.className })));
}
</script>
```

The script hands every fenced block to a worker, which imports Shiki and keeps the blocks whose language Shiki
bundles, aliases included, so `sh`, `js` and `md` all qualify. A block naming a language Shiki lacks is left as
Markdig wrote it, and so is a `text` block, which needs no color. One highlighter is created for the languages
the page uses, and each grammar is fetched once, on demand. The engine is Shiki's JavaScript one, so no
WebAssembly is downloaded.

The worker keeps Shiki off the page's main thread. Compiling a grammar takes tens of milliseconds per language,
and the page couldn't respond to input during that time. Each block is replaced as soon as its HTML comes back,
so a script of yours can't count on finding the blocks highlighted when it runs.

Each block comes back as `<pre class="shiki ..." tabindex="0">`, with a `<span class="line">` per line, the
original `language-*` class kept on the `<code>` element, and a `style` attribute per token. Shiki colors
nothing itself, because the script passes `defaultColor: false`: every token carries both palettes as
`--shiki-light` and `--shiki-dark`, and the `<pre>` carries `--shiki-light-bg` and `--shiki-dark-bg`. A theme
is the stylesheet's business, as it is for Mermaid, so the blocks stay the color of your text until a rule picks
one. The `modern` theme carries that rule, and [Color highlighted code](recipes.md#color-highlighted-code) shows
it for any other stylesheet. The two palettes are GitHub's, which is the pair GitHub itself renders Markdown
with. The `tabindex` makes a block that scrolls sideways reachable from the keyboard, at the cost of a tab stop
per highlighted block.

`ShikiVersion` in `gelyn.json` sets the version in that URL. It defaults to `4.6.0`.

The URL ends in `+esm` where the other two end in `/dist`, because Shiki's own entry imports packages by bare
name, which no browser resolves, and jsDelivr's bundled build rewrites them. The key doesn't cascade, so
declare it on each page that carries code. Serving Shiki from your own site isn't an option: it ships as ES
modules alone, and [Scripts](shell.md#scripts) emits a plain `<script src>`, which can't load one.

<!-- References -->

[markdig]: https://github.com/xoofx/markdig
[markdig-extensions]: https://xoofx.github.io/markdig/docs/extensions/
[katex]: https://katex.org
[katex-browser]: https://katex.org/docs/browser
[mermaid]: https://mermaid.js.org
[mermaid-docs]: https://mermaid.js.org/intro/getting-started.html
[mermaid-theming]: https://mermaid.js.org/config/theming.html#site-wide-theme
[shiki]: https://shiki.style
