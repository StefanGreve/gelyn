---
title: Content
date: 2026-10-19
revised: 2026-12-25
description: The content tree, front matter, dates, titles, navigation, tables of documents, categories, and rebuilds.
navigationOrder: 1
enableSyntaxHighlighting: true
---

# Content

[TOC]

Your content tree is your site: the name and the position of each file decide what it becomes, so you write no
templates and maintain no manifest. This page covers how Gelyn reads the tree and the front matter of each page.
[Markdown](markdown.md) covers what it renders inside a page, and [Page shell](shell.md) the document around it.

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

Gelyn reads a page as UTF-8 unless a byte order mark names UTF-16 or UTF-32. Bytes that aren't valid UTF-8, as in
a file saved as Windows-1252, don't stop the build. The page shows U+FFFD in their place, and Gelyn warns once per
file, at the line of the first:

```text
20:15:42.118 warn: Gelyn.Services.SiteBuilder[1016] Replaced bytes that are not valid UTF-8 with U+FFFD, the first on line 5 of /site/content/about.md
```

Position is the only thing that decides where a file lands. No front matter key overrides the output path, and
nothing flattens or re-nests a directory.

Every published path has to be unique without regard to case, because a host may serve from a file system that
ignores it. Two entries that claim one path, such as `about.md` beside `about.html` or the directories `Blog` and
`blog`, stop the build with exit code 1:

```text
error: '/site/content/about.html' and '/site/content/about.md' both publish 'about.html'.
```

The same holds for a root file named like a document Gelyn generates: `feed.xml` while `EnableFeed` is on,
`sitemap.xml` while `EnableSitemap` is on, or `llms.txt` while `EnableLlmsTxt` is on. Turn the setting off to
publish a file of your own under that name.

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
navigationOrder: 1
stylesheets: [assets/about.css]
scripts: [assets/about.js]
---
```

| Key                        | Description                                                                                 |
| -------------------------- | ------------------------------------------------------------------------------------------- |
| `title`                    | Titles the document and labels its navigation entry. See [Page titles](#page-titles).       |
| `date`                     | Publishes the page and dates it in a table of documents. See [Dates](#dates).               |
| `revised`                  | Dates the footer and the `revised` meta tag. See [Dates](#dates).                           |
| `description`              | Fills the `description` meta tag, in place of the one configured for your site.             |
| `language`                 | Sets the `lang` attribute of this page alone, in place of the `Language` of your site.      |
| `categories`               | Shows this page's categories in a table of documents. See [Categories](#categories).        |
| `enableMathRendering`      | Loads KaTeX on this page alone. See [Mathematics](markdown.md#mathematics).                 |
| `enableDiagramRendering`   | Loads Mermaid on this page alone. See [Diagrams](markdown.md#diagrams).                     |
| `enableSyntaxHighlighting` | Loads Shiki on this page alone. See [Syntax highlighting](markdown.md#syntax-highlighting). |
| `enableComments`           | Renders a comment thread on this page alone. See [Comments](shell.md#comments).             |
| `enableFeed`               | Publishes this page in the site feed. See [Feed](configuration.md#feed).                    |
| `navigationOrder`          | Moves this page's entry in the navigation. See [Navigation](#navigation).                   |
| `stylesheets`              | Links more stylesheets on this page alone. See [Stylesheets](shell.md#declared-by-a-page).  |
| `scripts`                  | Loads more scripts on this page alone. See [Scripts](shell.md#scripts).                     |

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
absent. That covers a `date` or a `revised` that isn't written as `YYYY-MM-DD`, a `language` that isn't a BCP 47
tag, a key such as `enableFeed` set to anything but `true` or `false`, and a single value where `stylesheets`,
`scripts` or `categories` expects a list:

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
where it is: moving `date` forward reorders the page in every listing as though it were new. A page declaring
neither carries no `revised` meta tag.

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

`navigationOrder` takes a whole number and sorts the entries by it first, lower values first. A page that
declares none counts as 0, and entries of equal order keep the order above, so a site that declares no order is
linked exactly as before. This puts `usage.md` ahead of every other entry, a section included:

```markdown
---
title: Usage
navigationOrder: -1
---
```

The key moves an entry and never adds one, so a page the banner leaves out ignores it. The landing page comes
first whatever it declares, because its entry carries the site title. A `navigationOrder` in the root
`index.md` is ignored with a warning:

```text
20:15:42.118 warn: Gelyn.Services.SiteBuilder[1015] Ignored the value of navigationOrder on line 3 of /site/content/index.md, because the landing page always comes first in the navigation
```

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
shipped themes style the distinction, and a theme that ignores the attribute renders a plain table. The title
cell of a page that declares [categories](#categories) carries one more hook, `data-categories`.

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
> lists the headings inside one, as described under [Markdown](markdown.md#extensions).

## Categories

List the categories of a page under `categories`, in brackets or below the key:

```markdown
---
title: Hello
date: 2026-03-01
categories: [dotnet, linux]
---
```

```markdown
---
categories:
  - dotnet
  - Visual Studio
---
```

Gelyn keeps each category as you wrote it and in the order you wrote it. Categories are compared exactly, so
`DotNet` and `dotnet` are two categories, and a repeated one is dropped without a warning. An empty entry, such
as `~` or `""`, produces a warning that names its line, and Gelyn keeps the other entries:

```text
20:15:42.118 warn: Gelyn.Services.SiteBuilder[1015] Ignored the value of categories on line 4 of /site/content/blog/hello.md, because an empty entry is not a category
```

A single value such as `categories: dotnet` is no list, so Gelyn warns and ignores the key, as it does for
`stylesheets`. It never splits the value at spaces or commas, because `Visual Studio` is one category. Categories
belong to the page that declares them, so a section index passes none to the pages below it.

The [table of documents](#table-of-documents) that lists the page carries its categories on the title cell,
joined by a comma and a space:

```html
<td data-categories="dotnet, linux"><a href="/blog/hello.html">Hello</a></td>
```

The title cell of a page that declares none is a plain `<td>`. The `modern` theme shows the categories as a
second line under the title, and `classic` shows them in parentheses after it. A stylesheet of your own shows
them with `content: attr(data-categories)` on `::after`, and a theme without such a rule shows no categories.
The value is display text and no list of tokens, so a selector such as `[data-categories~="linux"]` misses a
category that holds a space.

When the page is in the [feed](configuration.md#feed), its entry carries one `<category term="...">` per
category, in the order declared, which a feed reader can show or filter by.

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

Style the page with a stylesheet [declared in its front matter](shell.md#declared-by-a-page), so that no other page
loads it. The documentation you are reading does that: its `404.md` declares `stylesheets: [assets/modern404.css]`.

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

<!-- References -->

[aria-current]: https://developer.mozilla.org/en-US/docs/Web/Accessibility/ARIA/Attributes/aria-current
[github-pages-404]: https://docs.github.com/en/pages/getting-started-with-github-pages/creating-a-custom-404-page-for-your-github-pages-site
[cloudflare-404]: https://developers.cloudflare.com/pages/configuration/serving-pages/
