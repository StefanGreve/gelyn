---
title: Page shell
date: 2026-10-19
revised: 2026-12-13
description: The document around every page, and the stylesheets, scripts, icons and comments Gelyn links into it.
navigationOrder: 5
enableSyntaxHighlighting: true
---

# Page shell

[TOC]

Every page Gelyn writes is the same document around your rendered Markdown. This page covers that document and
what you can add to it: stylesheets and scripts by placement or by front matter, an icon, and a comment thread.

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
> Ordinal name order has nothing to do with dependency order, so a script can run before the library it needs.
> [Load scripts in dependency order](recipes.md#load-scripts-in-dependency-order) shows the ways around it.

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
> keys described under [Markdown](markdown.md#mathematics). A page that renders [comments](#comments) also
> reaches giscus.app.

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
that configures no `Giscus` renders nothing, and the [not-found page](content.md#not-found-page) never renders a thread,
whatever its front matter says: the host serves it at whichever address missed, and giscus would key a thread
to each one.

Gelyn writes no `integrity` attribute, because the URL of the script carries no version. giscus.app serves
whatever is current, so there is no fixed file to hash.

<!-- References -->

[giscus]: https://giscus.app
