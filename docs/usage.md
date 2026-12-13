---
title: Usage
date: 2026-10-19
revised: 2026-12-13
description: The content tree, front matter, and the Markdown extensions Gelyn renders.
enableSyntaxHighlighting: true
---

# Usage

[TOC]

Your content tree is your site: the name and the position of each file decide what it becomes, so you write no
templates and maintain no manifest. One command builds it:

```sh
gelyn build
```

Settings and the layers they come from are documented in [Configuration](configuration.md), and streams, exit
codes, and tab completion in [CLI](cli.md). This page covers what Gelyn does with a content tree once you point it
at one.

## Content tree

```text
content/
    index.md         -> index.html
    about.md         -> about.html
    robots.txt       -> robots.txt
    blog/
        index.md     -> blog/index.html
        hello.md     -> blog/hello.html
        diagram.png  -> blog/diagram.png
```

Gelyn renders your Markdown and publishes it under its name in lowercase, with an `.html` extension. Everything
else it copies byte for byte under the name it already has, which is what lets a `robots.txt`, a `CNAME`, or an
image beside the post that uses it work without a setting. Either way, Gelyn mirrors your directories.

Gelyn recognizes Markdown by the extension `.md`, which it matches without regard to case, and copies a `.markdown`
file like any other. It writes the name of a page in lowercase because the path of a URL is case-sensitive, so
`About.md` is published as `about.html`. A title taken from the file name keeps its case. Two names give a page a
role: `index.md` makes it the index of its directory, and `404.md` at the root makes it the
[not found page](#not-found-page). Both names match in any case, so `blog/Index.md` is the index of `blog/` as well.

Position is the only thing that decides where a file lands. No front matter key overrides the output path, and
nothing flattens or re-nests a directory.

Every published path has to be unique without regard to case, because a host may serve from a file system that
ignores it. Two entries that claim one path, such as `about.md` beside `about.html` or the directories `Blog` and
`blog`, stop the build with exit code 1:

```text
error: '/site/content/about.html' and '/site/content/about.md' both publish 'about.html'.
```

The same holds for a root file named like a document Gelyn generates: `feed.xml` while `EnableFeed` is on, or
`sitemap.xml` while `EnableSitemap` is on. Turn the setting off to publish a file of your own under that name.

> [!IMPORTANT]
> `content/index.md` is required, its name in any letter case, so `Index.md` counts too. Without it, Gelyn stops
> before writing anything, reporting `error: No landing page found at '...'` and exiting with code 2. An `index.md`
> that an exclude pattern matches or that is a symbolic link does not count. Every other file is optional.

## Front matter

Open a Markdown file with a YAML block to declare any of the keys below:

```markdown
---
title: About
date: 2026-09-14
revised: 2026-10-08
description: Who I am and what I write about
enableMathRendering: true
enableDiagramRendering: true
enableSyntaxHighlighting: true
enableComments: true
enableFeed: true
stylesheets: [assets/about.css]
scripts: [assets/about.js]
---
```

| Key                        | Description                                                                           |
| -------------------------- | ------------------------------------------------------------------------------------- |
| `title`                    | Titles the document and labels its navigation entry. See [Page titles](#page-titles). |
| `date`                     | Publishes the page and dates it in a table of documents. See [Dates](#dates).         |
| `revised`                  | Dates the footer and the `revised` meta tag. See [Dates](#dates).                     |
| `description`              | Fills the `description` meta tag, in place of the one configured for your site.       |
| `enableMathRendering`      | Loads KaTeX on this page alone. See [Mathematics](#mathematics).                      |
| `enableDiagramRendering`   | Loads Mermaid on this page alone. See [Diagrams](#diagrams).                          |
| `enableSyntaxHighlighting` | Loads Shiki on this page alone. See [Syntax highlighting](#syntax-highlighting).      |
| `enableComments`           | Renders a comment thread on this page alone. See [Comments](#comments).               |
| `enableFeed`               | Publishes this page in the site feed. Configured in `configuration.md`.               |
| `stylesheets`              | Links more stylesheets on this page alone. See [Stylesheets](#declared-by-a-page).    |
| `scripts`                  | Loads more scripts on this page alone. See [Scripts](#scripts).                       |

One rule is worth knowing, because breaking it produces no warning: open the block on the very first line. With
one blank line above it, Gelyn no longer reads it as front matter. It renders the delimiters and the keys as
content, and the title falls back to the file name.

Gelyn reads a small part of YAML:

- A key starts its line and is followed by a colon and a space.
- Text ends with its line. Quote it when it holds `: ` or ` #`, or when it starts with a character that YAML
  reserves, such as `*`, `&`, `!` or `@`. In double quotes, `\"` is a quote and `\\` a backslash, and no other
  escape exists. In single quotes, `''` is a quote and a backslash stands for itself.
- A list goes in brackets on one line, or below its key with one `- entry` to a line.
- A `#` at the start of a line or after a space opens a comment.

```markdown
---
title: "Part 2: the parser"
stylesheets:
  - assets/chart.css
  - assets/print.css
---
```

A key Gelyn doesn't know, such as a misspelled `titel:`, produces a warning that names the key, its line and
the file. The build carries on and writes the page as though the key were absent. Keys are matched exactly as the
table spells them, so `Title:` is an unknown key too, unlike a setting in `gelyn.json`, whose name Gelyn
matches without regard to case.

A value that its key can't take produces a warning as well, and Gelyn writes the page as though the key were
absent. That covers a `date` or a `revised` that isn't written as `YYYY-MM-DD`, a key such as `enableFeed` set to
anything but `true` or `false`, and a single path where `stylesheets` or `scripts` expects a list:

```text
20:15:42.118 warn: Gelyn.Services.SiteBuilder[1015] Ignored the value of date on line 3 of /site/content/about.md, because 'Sep 14, 2026' is not a date written as yyyy-MM-dd
```

A block that Gelyn can't read does stop the build. Gelyn exits with code 1 and writes nothing, because it renders
every page before it writes the first one. The message names the file, the line and the reason:

```text
error: The front matter of '/site/content/about.md' is malformed on line 3, because 'title' is declared twice.
```

The likely causes are a key from the table declared twice, text that continues on an indented line, a key nested
under another, block text after `|` or `>`, a tab that indents a list entry, and a quote or a bracket left open
on its line. An entry under `stylesheets` or `scripts` that names no file Gelyn publishes stops the build the
same way, with a message that names the entry and the file.

## Dates

A page carries two dates, and they answer different questions. Write both in ISO 8601 form, `YYYY-MM-DD`.

| Key       | Answers                       | Read by                                                  |
| --------- | ----------------------------- | -------------------------------------------------------- |
| `date`    | When did this go out?         | The table of documents, and `published` in the feed.     |
| `revised` | When was this last corrected? | The footer, the `revised` meta tag, `updated` in a feed. |

`revised` is optional and falls back to `date`, so a page you have not corrected since publishing it reads as
last revised on the day it went out. Declare `revised` the day you change a published page, and leave `date`
where it is: moving `date` forward reorders the page in every listing as though it were new.

A `date` is also what publishes a page. A page that declares one is listed in the
[table of documents](#table-of-documents) of the directory holding it, and a page that declares none is a
draft that no table lists. `revised` publishes nothing: a page declaring `revised` and no `date` is still a
draft.

Nothing else about a draft changes. Gelyn renders it, writes it to your output directory, and serves it at its
own URL exactly as it does any other page, so a link pointing at it keeps working. Adding the date is what
makes the page discoverable, and removing the date is how you take a page back out of the listings without
deleting it.

## Page titles

Gelyn titles a page with the first of these that applies:

1. `title` in the front matter.
2. The name of the containing folder, when the file is a section `index.md`.
3. The file name without its extension.

So `blog/index.md` is titled `blog`, and `blog/hello-world.md` is titled `hello-world`. The browser tab follows
the page title with your site's [`Title`](configuration.md#settings), as `hello-world - My Blog`. The landing
page is the exception: its banner entry and its tab show the site's `Title` alone, so its own title appears only
where a feed lists it.

## Navigation

Every page carries the same banner: your site title linking back to the landing page, then one entry per linked
page. Depth alone decides what Gelyn links.

| Page                 | Linked | Reason                                       |
| -------------------- | ------ | -------------------------------------------- |
| `index.md`           | Yes    | The landing page.                            |
| `about.md`           | Yes    | A page at the root of the content directory. |
| `blog/index.md`      | Yes    | A section index, one level down.             |
| `blog/hello.md`      | No     | A page inside a section.                     |
| `blog/2026/index.md` | No     | An index below the first level.              |
| `404.md`             | No     | See [Not found page](#not-found-page).       |

No front matter key opts a page in or out. Link what the banner leaves out yourself, or let a
[table of documents](#table-of-documents) list a whole directory for you.

Entries follow the order Gelyn walks the tree: the landing page first, then the remaining root-level pages,
then one entry per section. Within a directory, Gelyn compares names ordinally, which sorts every uppercase
name ahead of every lowercase one, so `Archive.md` precedes `about.md`.

The entry for the page being rendered carries [`aria-current="page"`][aria-current], which is your hook for
styling it.

## Table of documents

A directory index has no way to list what sits below it, and the banner deliberately leaves the pages inside a
section out. Write `[TOD]` alone on a line and Gelyn replaces it with a table of documents:

```markdown
# Blog

[TOD]
```

A table lists one directory, the way a file browser does. Given this tree, where `blog/index.md` carries the
marker:

```text
content/
    index.md          -> index.html
    blog/
        index.md      -> blog/index.html        carries [TOD]
        hello.md      -> blog/hello.html        listed
        draft.md      -> blog/draft.html        declares no date, so not listed
        2026/
            index.md  -> blog/2026/index.html   listed, as the row standing for 2026/
            retro.md  -> blog/2026/retro.html   a directory down, so listed by 2026/ instead
```

the table holds two rows, newest first: `2026/index.html`, then `hello.html`. These rules decide what any
table holds:

| Rule   | Detail                                                                                               |
| ------ | ---------------------------------------------------------------------------------------------------- |
| Scope  | The marker's own directory, one level deep. A directory below it is one row, standing for its index. |
| Self   | The page carrying the marker is never one of its own entries.                                        |
| Drafts | A page declaring no `date` is left out. See [Dates](#dates).                                         |
| Order  | Newest `date` first, with the title breaking a tie. A `revised` reorders nothing.                    |
| Empty  | A table with no entries renders nothing at all, not an empty table.                                  |

The table is a navigation landmark, and each row carries the date and the title, the title linking to the
page:

```html
<nav aria-label="documents">
<table>
<thead>
<tr><th>Date</th><th>Title</th></tr>
</thead>
<tbody>
<tr data-type="folder">
<td><time datetime="2026-06-01">2026-06-01</time></td>
<td><a href="/blog/2026/index.html">Year 2026</a></td>
</tr>
</tbody>
</table>
</nav>
```

The `nav` wrapper is what a theme selects on, `main > nav > table` reaching a table of documents without
reaching a pipe table you wrote by hand. It is also what lets a reader using a screen reader skip the listing,
and it carries a label because the banner is the other navigation landmark on the same page.

`data-type` is your hook for telling the two kinds of row apart. It reads `folder` for the row standing for a
directory, which is that directory's own `index.md`, and `file` for a page sitting beside the marker. Both
shipped themes style the distinction, and a theme that ignores the attribute renders a plain table.

So a reader reaches a post two levels down by following the folder row to that directory's index, which is
why a `[TOD]` in every index is the usual arrangement: give `blog/index.md` and `blog/2026/index.md` one each
and each lists its own level.

> [!IMPORTANT]
> A section index is the only row standing for its directory, so a section index declaring no `date` takes the
> whole section out of the listing above it. The pages inside are still built and still served, but nothing
> links to them. Date every `index.md` you want reachable.

Gelyn substitutes a marker standing alone as its own paragraph and nothing else, so a `[TOD]` inside a code
span or a fenced block is published as you wrote it, and `[TOD] with trailing text` renders as text.

> [!NOTE]
> `[TOD]` is not `[TOC]`. A table of documents lists the other documents around it, while a table of contents
> lists the headings inside one, as described under [Markdown](#markdown).

## Markdown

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

Two of these need more care than the table suggests. Indent a definition far enough that its text starts at the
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
headings gets no table, and the marker renders nothing at all. As with `[TOD]`, only a marker standing as its own
paragraph counts, so `[TOC]` inside a sentence or a code span is published as written:

```markdown
# Usage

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

## Document shell

Every page is the same document around your own body:

```html
<!DOCTYPE html>
<html lang="en">
<head>
    <!-- charset, viewport, generator, author, description, revised, canonical, title, icon, stylesheets, scripts -->
</head>
<body>
    <header>
        <nav><ul><li><a href="/about.html">About</a></li></ul></nav>
    </header>
    <main>
        <!-- the rendered Markdown -->
    </main>
    <hr />
    <footer>
        <ul><li><a href="https://github.com/octocat">GitHub</a></li></ul>
        <span>Built with Gelyn v0.1.0 - last revised <time datetime="2026-10-10">Oct 10, 2026</time></span>
    </footer>
</body>
</html>
```

Gelyn leaves out a value it doesn't have rather than writing it empty, so a page declaring neither `date` nor
`revised` carries no `revised` tag and no date in its footer, a site with no `BaseUrl` no canonical link, and a
footer with nothing to link no list. The footer's links come from
[`FooterLinks`](configuration.md#footer-links).

The shell declares no classes of its own. Style it through the elements, `aria-current="page"`, and the classes
Markdig emits: `markdown-alert`, `contains-task-list`, `footnotes`, `math`, `mermaid`, and `language-*`.

## Stylesheets

Gelyn copies a `.css` file in your content tree like any other file, and additionally links it from every page
in its directory and in every directory below it. Placement is the whole mechanism, and you declare nothing.

```text
content/
    styles.css
    index.md
    about.md
    blog/
        blog.css
        index.md
        2026/
            year.css
            index.md
    notes/
        notes.md
```

| Page                   | Links                                                  |
| ---------------------- | ------------------------------------------------------ |
| `index.html`           | `/styles.css`                                          |
| `about.html`           | `/styles.css`                                          |
| `blog/index.html`      | `/styles.css`, `/blog/blog.css`                        |
| `blog/2026/index.html` | `/styles.css`, `/blog/blog.css`, `/blog/2026/year.css` |
| `notes/notes.html`     | `/styles.css`                                          |

Gelyn writes the links outermost first, so a rule deeper in the tree overrides the one above it, and the
cascade follows the shape of your content. It never reaches a sibling branch, which is why `blog.css` applies
to nothing under `notes/`.

Gelyn links several stylesheets in one directory in ordinal name order, the same comparison the navigation
uses, and matches the extension without regard to case, so `.CSS` counts.

A tree with no `.css` in it produces a correct but unstyled site, unless [`Theme`](configuration.md#themes) names
one of the themes that ship with Gelyn. Every page links the theme's stylesheet ahead of every placed one, so your
stylesheets override it.

### Declared by a page

Placement reaches every page in a directory, so a large stylesheet that one page needs, such as one for a
chart, would load on all of its siblings. Put it in a directory that holds no page, where placement links it
from nowhere, and declare it in the front matter of the page that needs it:

```text
content/
    styles.css
    index.md
    results.md
    assets/
        chart.css
```

```markdown
---
title: Results
stylesheets: [assets/chart.css]
---
```

`results.html` links `/styles.css` and then `/assets/chart.css`, and no other page links `chart.css`. Gelyn
resolves each path against the directory of the page that declares it, so a page in `blog/` writes
`../assets/chart.css`. The declared links follow the placed ones in the order you declare them, which makes a
declared stylesheet override every placed one. Declaring a file that placement already links changes nothing.

Each path has to name a `.css` file that Gelyn publishes. A missing file, a path outside the content
directory, an excluded file, or a `.js` declared as a stylesheet stops the build with exit code 1:

```text
error: 'assets/chrat.css' under stylesheets in '/site/content/results.md' is not a stylesheet in the content directory.
```

The path is compared in its exact case on every platform, so `Chart.css` doesn't find `chart.css` on Windows
either, just as it wouldn't on the Linux server that publishes your site.

## Scripts

A `.js` file cascades exactly as a stylesheet does. Drop `app.js` at the content root and every page loads it;
drop `blog/charts.js` and every page in `blog/` and below loads both:

```text
content/
    app.js
    index.md
    blog/
        charts.js
        index.md
        2026/
            index.md
```

| Page                   | Loads                           |
| ---------------------- | ------------------------------- |
| `index.html`           | `/app.js`                       |
| `blog/index.html`      | `/app.js`, `/blog/charts.js`    |
| `blog/2026/index.html` | `/app.js`, `/blog/charts.js`    |

Gelyn writes each one as `<script defer src="...">` in the head, outermost first:

```html
<script defer src="/app.js"></script>
<script defer src="/blog/charts.js"></script>
```

Deferred scripts run in document order, so outermost first means a script at the root runs before one further
down can depend on it. `defer` is not optional, because a script you placed rather than requested shouldn't
block the parser.

Everything the stylesheet rule says applies here too: a sibling branch is never reached, several scripts in
one directory load in ordinal name order, the extension is matched without regard to case, and the file is
copied whether any page loads it or not. The script of a [theme](configuration.md#themes) loads ahead of every
placed one, so it runs first.

> [!IMPORTANT]
> Ordinal name order is the one thing to watch, because it has nothing to do with dependency order. Two
> scripts in the same directory load alphabetically, so `auto-render.min.js` loads before `katex.min.js` and
> executes before the library it needs. Name them so the alphabet agrees with the dependency, such as
> `1-katex.min.js` and `2-auto-render.min.js`, or put the library one directory up where the cascade reaches
> it first.

The `scripts` key declares a script for one page, exactly as `stylesheets` declares a stylesheet in
[Declared by a page](#declared-by-a-page). Declared scripts run after the placed ones, in the order you
declare them, so the front matter also settles a dependency order the alphabet gets wrong:

```markdown
---
scripts: [assets/katex.min.js, assets/auto-render.min.js]
---
```

> [!NOTE]
> The cascade reaches no CDN, because placement is its only mechanism. To use a library, put its `.js` in your
> content tree and let the cascade pick it up. That costs a file in your repository and buys a site with no
> third-party requests. KaTeX, Mermaid and Shiki are the libraries Gelyn fetches for you, through the
> keys described next. A page that renders [comments](#comments) also reaches giscus.app.

## Favicon

An `.ico` file in your content tree becomes the icon of the pages around it. It does not accumulate the way a
stylesheet does, because a document carries one icon: the nearest `.ico` at or above a page wins, and the ones
further up are ignored rather than added.

```text
content/
    favicon.ico
    index.md
    blog/
        favicon.ico
        index.md
        2026/
            index.md
    notes/
        notes.md
```

| Page                   | Icon                |
| ---------------------- | ------------------- |
| `index.html`           | `/favicon.ico`      |
| `blog/index.html`      | `/blog/favicon.ico` |
| `blog/2026/index.html` | `/blog/favicon.ico` |
| `notes/notes.html`     | `/favicon.ico`      |

Gelyn writes it into the head as a link:

```html
<link rel="icon" href="/blog/favicon.ico">
```

A browser asks for `/favicon.ico` at the root of the origin without being told to, so the icon at your content
root would be found even with no link at all. Nothing below that root would be, and a site served from a
subdirectory keeps no icon at the root of the origin either, so Gelyn writes the link in every case and
`BaseUrl` prefixes it like any other URL.

Everything the stylesheet rule says about placement applies here too: a sibling branch is never reached, the
extension is matched without regard to case, and the file is copied whether any page links it or not. Where
the two differ is the count: several `.ico` files in one directory resolve to the first in ordinal name order
rather than all of them.

> [!NOTE]
> `.ico` is the only extension Gelyn treats as an icon. A PNG or an SVG icon stays a plain copied file, so
> link it yourself if you need one.

## Not found page

A host answers an address that has no page of its own with a `404.html`. [GitHub Pages][github-pages-404] and
`gelyn serve` use the one at the root of your site and look nowhere else. Write `404.md` at the root of your
content tree, and Gelyn renders that page:

```text
content/
    index.md      -> index.html
    404.md        -> 404.html
```

The host serves this page at whichever address missed, not at one of its own, so Gelyn writes it differently
from every other page:

- The banner doesn't link it, and neither the sitemap, the feed, nor a table of documents lists it, even when
  its front matter declares `enableFeed` and a `date`.
- Its head carries `<meta name="robots" content="noindex">` and no canonical link.
- Its head carries `<base href="/">`, or the path of `BaseUrl` such as `<base href="/blog/">`, so that its
  relative links resolve against your site root. A `[home](index.md)` in `404.md` then reaches your landing
  page from `/a/b/c` as well as from `/c`.

That base applies to every relative link on the page, including one to a heading on the same page and a
footnote, which then lead to the root instead. Keep the page to plain links.

A `404.md` anywhere else, such as `blog/404.md`, is an ordinary page, because neither GitHub Pages nor
`gelyn serve` looks for one there.

> [!WARNING]
> [Cloudflare Pages][cloudflare-404] serves the nearest `404.html` instead: it looks in the directory of the
> address that missed, then in each directory above it. A `blog/404.md` then answers every miss under `/blog/`,
> without the `<base>` element and the `noindex` tag of the root page, so its relative links break at deeper
> addresses. Without a `404.html` at the root, Cloudflare Pages answers every miss with your landing page.

Style the page with a stylesheet [declared in its front matter](#declared-by-a-page), so that no other page
loads it. The documentation you are reading does that: its `404.md` declares `stylesheets: [assets/modern404.css]`.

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

> [!NOTE]
> Gelyn writes no `integrity` attribute, because a Subresource Integrity hash pins one exact file and the
> version is yours to change. If you'd rather your site made no third-party request at all, leave the key
> unset, put `katex.min.css`, `katex.min.js`, and `auto-render.min.js` in your content tree, and let
> [Scripts](#scripts) and [Stylesheets](#stylesheets) load them. Mind the load order that section warns about,
> and remember that vendoring needs one line of your own to call `renderMathInElement`.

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
script of yours no way to reach it. Three facts make that assignment usable. A module script and a
`<script defer>` go on one list and run in document order, so every script [the cascade](#scripts) writes
runs after this one. Mermaid draws on the `load` event, which fires after all of them. A later
`mermaid.initialize` therefore still settles how the first diagram is drawn, including Mermaid's
[site-wide `theme`][mermaid-theming], which Gelyn leaves alone because a theme is the stylesheet's business
and Mermaid resolves no appearance of its own:

```js
const dark = matchMedia("(prefers-color-scheme: dark)");
mermaid.initialize({ startOnLoad: true, theme: dark.matches ? "dark" : "default" });
```

Redrawing one after `load` costs more. A render replaces each `<pre>` with the SVG and marks it
`data-processed="true"`, discarding the diagram source, so following the preference while the page stays open
means copying every source before `load`, restoring it, clearing that attribute, and awaiting
`mermaid.run()`. That is worth the lines on a site whose stylesheet follows the same preference, because
macOS switches appearance at dusk under a tab left open and the diagram would be the one element left
disagreeing.

`MermaidVersion` in `gelyn.json` sets the version in that URL. It defaults to `12.1.0`.

The key doesn't cascade, so declare it on each page that carries a diagram, and Gelyn writes no `integrity`
attribute, because the version is yours to change.

> [!NOTE]
> If you'd rather your site made no third-party request at all, leave the key unset, put
> `dist/mermaid.min.js` of the Mermaid package in your content tree, and let [Scripts](#scripts) load it. That
> file is a plain script, which draws every diagram on `load` by itself. It holds every diagram type in one
> download of about 5 MB, where the module above fetches only the ones a page uses. The theme's script runs
> before it and therefore doesn't see it, so with `modern` a vendored Mermaid ignores the dark preference.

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
is the stylesheet's business, as it is for Mermaid, so the blocks stay the color of your text until a rule of
yours picks one:

```css
.shiki,
.shiki span {
    color: light-dark(var(--shiki-light), var(--shiki-dark));
}
```

That follows the `color-scheme` of your page, which `modern.css` declares as `light dark`. The two palettes are
GitHub's, which is the pair GitHub itself renders Markdown with. The `tabindex` makes a block that scrolls
sideways reachable from the keyboard, at the cost of a tab stop per highlighted block.

`ShikiVersion` in `gelyn.json` sets the version in that URL. It defaults to `4.6.0`.

The URL ends in `+esm` where the other two end in `/dist`, because Shiki's own entry imports packages by bare
name, which no browser resolves, and jsDelivr's bundled build rewrites them. The key doesn't cascade, so
declare it on each page that carries code, and Gelyn writes no `integrity` attribute, because the version is
yours to change. Vendoring Shiki instead isn't an option: it ships as ES modules alone, and
[Scripts](#scripts) emits a plain `<script src>`, which can't load one.

## Comments

A page can carry a comment thread that lives in GitHub Discussions, through [giscus][giscus]. Configure the
backend once, as [`Giscus`](configuration.md#comments) in `gelyn.json`, then declare one key on each page that
should carry a thread:

```markdown
---
title: Hello
enableComments: true
---
```

Gelyn writes one section into that page, after `<main>` and before the footer:

```html
<section class="giscus" aria-label="Comments">
<script src="https://giscus.app/client.js"
        data-repo="octocat/blog"
        data-repo-id="R_kgDOxxxxxxx"
        data-category="Comments"
        data-category-id="DIC_kwDOxxxxxxxxxxxx"
        data-mapping="pathname"
        data-strict="1"
        data-reactions-enabled="1"
        data-emit-metadata="0"
        data-input-position="bottom"
        data-theme="preferred_color_scheme"
        data-loading="lazy"
        crossorigin="anonymous"
        async></script>
</section>
```

The script places an iframe served by giscus.app inside the section, and loads it once a reader scrolls near
it. Each thread is a discussion in your repository, so a reader needs a GitHub account and has to authorize
the giscus app to comment.

giscus finds the thread by the path of the page, such as `blog/hello` for `/blog/hello.html`, and matches it
exactly, so `blog/hello` never lands in the thread of `blog/hello-world`. Rename or move the file and its page
starts a new, empty thread, while the old discussion stays in your repository.

The widget follows the color scheme of the browser, as `modern.css` does. It renders in English whatever
`Language` says, because giscus accepts only its own list of language codes. The `giscus` class marks the
element the client places the iframe in, and is the hook for your stylesheet: `modern.css` sets the section on
the measure of the content.

The key doesn't cascade, so declare it on each page that should carry a thread. A page declaring it on a site
that configures no `Giscus` renders nothing, and the [not-found page](#not-found-page) never renders a thread,
whatever its front matter says: the host serves it at whichever address missed, and giscus would key a thread
to each one.

Gelyn writes no `integrity` attribute, because the URL of the script carries no version. giscus.app serves
whatever is current, so there is no fixed file to hash.

## Rebuilds

A build reconciles your output directory against your sources: it deletes what it no longer publishes, then
writes the pages and copies everything beside them. Rename or delete a source and its output goes with it on the
next build, reported as `removed`, and a directory left empty by those deletions is removed as well. A rename in
case alone, such as `About.md` to `about.md` or `Blog/` to `blog/`, renames the output too, also on Windows and
macOS, whose file systems ignore case by default. Excluding a source through `ExcludePatterns` has the same
effect, because the build removes whatever it no longer publishes.

An entry whose name starts with a dot is left alone, at every level, along with everything below it. That is
what keeps a `_site` deployed as a git worktree from losing its `.git`, and a GitHub Pages site from losing its
`.nojekyll`. A symbolic link is left alone too, and never followed, so a reconcile cannot reach a file outside
your output directory. The cost of both rules is that such an entry is never reconciled either: delete the
source of a dot-prefixed file and its output stays published.

The output directory itself can't be a link. A build would write its pages wherever the link points and then
delete everything there that it didn't write, so Gelyn refuses to build into one and exits with code 1. On
such a directory, `gelyn clean` removes the link and leaves its target alone.

`gelyn clean` removes the output directory outright, and `gelyn build --clean` does the same before it builds.
Either one clears those entries as well.

A rebuild with no source change produces byte-identical pages, because a page's bytes depend on its own sources,
the configuration, the titles and dates of the pages it lists or links, and the tool version alone. That holds
across platforms too: every page, the feed and the sitemap end each line on a line feed, independent of the line
ending your sources or the build host use. Upgrading Gelyn moves the version in both the generator tag and the
footer, so that one rebuild does change every page. Worth knowing if you commit your output directory or deploy
it by diff.

## Preview

`gelyn serve` builds your site, serves it on loopback, and builds it again as you write. Its options, its
request log, and its exit codes are covered in [CLI](cli.md#serve); this section is the rebuild loop itself.

```text
Processed 8 file(s) in 3.52 ms.
Serving HTTP on 127.0.0.1 port 9624 (http://127.0.0.1:9624/) ...
rebuilt 8 file(s) in 4.19 ms after content/about.md changed.
```

A rebuild reports that one line however many files it wrote, where `gelyn build` reports one line per file.
Several entries changing inside the same window are reported by number rather than by name, as
`rebuilt 8 file(s) in 5.10 ms after 3 entries changed.`

A rebuild does not reload your browser. `--refresh` asks the browser to reload itself on a timer instead, so
that each pass picks up whatever the last rebuild wrote:

```sh
gelyn serve --refresh 2
```

The interval is sent as a `Refresh` header on HTML responses alone, so a stylesheet, a script or an image is
left to the page that links it rather than fetched on a schedule of its own. The response body is untouched,
which keeps the page you preview byte-identical to the one in `_site`, and without the option nothing carries
the header at all. A page served from `404.html` carries it as well, which is what you want while writing the
page that is missing: create the file, and the next pass lands on it. Each pass is a request like any other,
so the request log grows a line per interval.

A change starts a 150 ms window, and everything reported inside it is rebuilt once. The window opens with that
first change rather than restarting with each one after it, which has two consequences. A burst is one rebuild,
so saving ten times in a second collapses into a single pass, as does an editor saving through a temporary file
and a rename. A steady stream of saves, on the other hand, is rebuilt about once per window rather than once
you stop typing, because the rebuild is never postponed for as long as the editing lasts.

A rebuild that fails writes one `error:` line per problem and keeps serving what it last built, so the server
stays up and your browser keeps showing whatever the previous rebuild produced. The next change is rebuilt either
way. That covers front matter that Gelyn can't read, a `gelyn.json` that doesn't parse, a value in it the
binder can't convert to the type of its setting, and a value the validator rejects once it can. A rejected
`gelyn.json` leaves the settings of the last successful load in force, so the next change to a page is built
with those until you fix the file:

```text
error: BaseUrl must be an absolute http or https URL, such as 'https://example.com/blog'.
rebuilt 8 file(s) in 4.07 ms after content/about.md changed.
```

A change to `gelyn.json` is reloaded before the rebuild that follows it, so a new `Title` reaches the next page
Gelyn writes. The directory settings and the path of `BaseUrl` are the exception, because the watcher and the
server stay bound to the directories and the path the command started against: change `ContentDirectory`,
`OutputDirectory` or the path of `BaseUrl` and Gelyn says so rather than rebuilding against them.

```text
warning: ContentDirectory changed. Restart gelyn serve to pick that up.
```

<!-- References -->

[markdig]: https://github.com/xoofx/markdig
[markdig-extensions]: https://xoofx.github.io/markdig/docs/extensions/
[katex]: https://katex.org
[katex-browser]: https://katex.org/docs/browser
[mermaid]: https://mermaid.js.org
[mermaid-docs]: https://mermaid.js.org/intro/getting-started.html
[mermaid-theming]: https://mermaid.js.org/config/theming.html#site-wide-theme
[shiki]: https://shiki.style
[giscus]: https://giscus.app
[aria-current]: https://developer.mozilla.org/en-US/docs/Web/Accessibility/ARIA/Attributes/aria-current
[github-pages-404]: https://docs.github.com/en/pages/getting-started-with-github-pages/creating-a-custom-404-page-for-your-github-pages-site
[cloudflare-404]: https://developers.cloudflare.com/pages/configuration/serving-pages/
