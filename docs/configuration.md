---
title: Configuration
date: 2026-10-15
revised: 2026-12-14
description: Every setting gelyn.json accepts, its default, and the order the sources are read in.
enableSyntaxHighlighting: true
---

# Configuration

[TOC]

This page lists every setting Gelyn accepts, its default, and the four layers a value can arrive from, each
overriding the one before it. Gelyn runs without configuration, so you only need a file to change a default,
and no setting is required. To change one, create a `gelyn.json` beside `content/` in the directory you run
`gelyn` from:

```json
{
  "$schema": "https://stefangreve.github.io/gelyn/schema.json",
  "Title": "My Blog",
  "Language": "en",
  "Author": "Stefan Greve",
  "Description": "Notes on software engineering.",
  "BaseUrl": "https://example.com/blog",
  "Theme": "modern",
  "KaTeXVersion": "0.19.0",
  "MermaidVersion": "12.1.0",
  "ShikiVersion": "4.6.0",
  "ContentDirectory": "content",
  "OutputDirectory": "_site",
  "ExcludePatterns": ["*.html", "*.tmp", "drafts"]
}
```

Reference [the schema](https://stefangreve.github.io/gelyn/schema.json) to get completion and validation in
any editor that understands JSON Schema. It also rejects a misspelled key, which configuration binding would
otherwise ignore in silence.

## Settings

| Setting            | Default   | Description                                                                                             |
| ------------------ | --------- | ------------------------------------------------------------------------------------------------------- |
| `Title`            | `Gelyn`   | Names your site. The header links it to the landing page, and every browser tab names it.               |
| `Language`         | `en`      | Sets the `lang` attribute of every document, as a BCP 47 tag such as `en` or `de-DE`.                   |
| `Author`           | unset     | Fills the `author` meta tag and names the author of the feed. While unset, Gelyn omits the tag.         |
| `Description`      | unset     | Fills the `description` meta tag of a page whose front matter declares none, and the feed's subtitle.   |
| `BaseUrl`          | unset     | Sets the absolute URL your site is served from. See [Base URL](#base-url).                              |
| `EnableFeed`       | `false`   | Publishes a feed of the pages that ask to be in one. See [Feed](#feed).                                 |
| `EnableSitemap`    | `false`   | Publishes a sitemap of every page the build renders. See [Sitemap](#sitemap).                           |
| `EnableLlmsTxt`    | `false`   | Publishes llms.txt, an index of every page for agents. See [llms.txt](#llmstxt).                        |
| `FooterLinks`      | `[]`      | Lists links in the footer of every page. See [Footer links](#footer-links).                             |
| `Theme`            | unset     | Styles every page with a theme that ships with Gelyn. See [Themes](#themes).                            |
| `KaTeXVersion`     | `0.19.0`  | Pins the KaTeX release a page loads when its front matter enables math rendering.                       |
| `MermaidVersion`   | `12.1.0`  | Pins the Mermaid release a page loads when its front matter enables diagram rendering.                  |
| `ShikiVersion`     | `4.6.0`   | Pins the Shiki release a page loads when its front matter enables syntax highlighting.                  |
| `Giscus`           | unset     | Names the GitHub Discussions backend of the comment threads. See [Comments](#comments).                 |
| `ContentDirectory` | `content` | Points at the directory Gelyn builds from, Markdown and copies alike.                                   |
| `OutputDirectory`  | `_site`   | Points at the directory Gelyn writes the site to. A build deletes every other file there.               |
| `ExcludePatterns`  | `[]`      | Lists the names Gelyn skips while walking your content tree. See [Exclude patterns](#exclude-patterns). |
| `Port`             | `9624`    | Sets the loopback port `gelyn serve` listens on, from 1 to 65535. See [Port](#port).                    |

> [!WARNING]
> A build deletes every file in `OutputDirectory` that it didn't write, so point it at a directory that holds
> nothing else. Only an entry whose name starts with a dot and a symbolic link are left alone. See
> [Rebuilds](content.md#rebuilds).

Gelyn resolves both directories against the content root, which is the directory you run `gelyn` from unless
the `DOTNET_CONTENTROOT` environment variable points somewhere else. A relative `DOTNET_CONTENTROOT` resolves
against the directory you run `gelyn` from. No command declares a `--contentRoot` flag, so passing one fails as an
unrecognized argument.

`OutputDirectory` and `ContentDirectory` can't contain each other. An output directory inside your content
directory becomes content in the next build, and a content directory inside your output directory disappears
when you run `gelyn clean`. A sibling is fine, including one whose name merely begins the same way, such as
`content-old`. Gelyn therefore rejects `--output content/dist`, `--output .`, and `--content .` before the
command starts, with exit code 2.

`OutputDirectory` also can't be the content root or a directory above it, and can't hold your configuration
file, even when `ContentDirectory` lies elsewhere. A build deletes every file in the output directory that it
didn't write, and `gelyn clean` deletes the directory itself, so such a setting would take `gelyn.json`, your
sources and your repository with it. Gelyn rejects `--content ../notes --output .` with exit code 2 for that
reason.

A page title is separate from the name of your site. It comes from the page's own front matter, falling back to
the file name without its extension, or to the folder name for a section index. Gelyn never uses `Title` as a
page title, but the browser tab joins the two: `About - My Blog` for a page titled `About`, and `My Blog` alone
for the landing page.

A page can also override `Description` in its front matter:

```markdown
---
title: About
date: 2026-09-14
description: Who I am and what I write about
---
```

Gelyn writes the page's `revised` date to the `revised` meta tag, falling back to its `date`, and omits the
tag when the front matter declares neither.

## Base URL

`BaseUrl` is the absolute URL your finished site is served from. Gelyn prefixes its path to every generated
link, so a site served from below the root of a domain keeps working, and uses its origin to give every page a
canonical address:

```sh
gelyn build --base-url https://example.com/blog
```

```html
<link rel="canonical" href="https://example.com/blog/about.html">
<a href="/blog/about.html">About</a>
```

Gelyn keeps the origin and the non-empty segments of the path. A trailing or doubled slash, a query and a
fragment make no difference. A URL that addresses the root of a domain contributes no prefix at all, so
`https://example.com` leaves every link exactly as it would be with no `BaseUrl` configured. Gelyn
accepts only absolute `http` and `https` URLs, and rejects anything else before the build starts. While
`BaseUrl` is unset, Gelyn writes no canonical reference at all, because a relative one would carry no meaning.
`gelyn serve` serves the site under the same path, so its links work in the preview too. See
[serve](cli.md#serve).

## Feed

`EnableFeed` publishes an [Atom 1.0](https://www.rfc-editor.org/rfc/rfc4287.html) document at `feed.xml` in the
root of your output directory, and points every page at it so a reader finds it:

```html
<link rel="alternate" type="application/atom+xml" href="https://example.com/feed.xml" title="Gelyn">
```

A file named `feed.xml` at the root of your content directory, in any letter case, stops the build while the
setting is on, because both would publish the same path. Turn the setting off to publish a feed of your own.

Two switches have to be on, and a page is in the feed only if it says so:

| Requirement        | Why                                                                                  |
| ------------------ | ------------------------------------------------------------------------------------ |
| `EnableFeed: true` | The feature is off by default.                                                       |
| `BaseUrl`          | Every entry needs an absolute URL, and only `BaseUrl` supplies the origin.           |
| `enableFeed: true` | In the front matter of each page you want syndicated. Nothing is syndicated for you. |
| `date`             | Atom dates every entry, so a draft is never one. See [Dates](content.md#dates).      |

Nothing above fails a build. Gelyn writes no feed and warns once if `BaseUrl` is unset or no page qualifies,
and names any page that asks for the feed without declaring a `date`.

The opt-in is per page and is inherited by nothing, so a section index is in the feed only if it declares
`enableFeed` itself. There is no setting that syndicates a directory: Gelyn has no concept of a post, so the
page is what decides.

An entry is identified by its URL, which is also the cost of that choice. Renaming a published file changes
its identity, and a reader shows the renamed page as new rather than as the one it already has. Choose file
names you can live with before you publish, the same way you would choose a permalink.

What an entry carries is fixed: the title, the page's `date` as `published`, its `revised` as `updated`, a
link to the page, and the page's own `description` as the summary. A page declaring no `description` carries
no summary, and your site's `Description` does not stand in for it, so write one per syndicated page. The feed
carries no article bodies, so a reader follows the link to read the page.

## Sitemap

`EnableSitemap` publishes a [Sitemap 0.9](https://www.sitemaps.org/protocol.html) document at `sitemap.xml` in the
root of your output directory, which is the inventory a search engine reads to learn what your site holds:

```xml
<?xml version="1.0" encoding="utf-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
  <url>
    <loc>https://example.com/index.html</loc>
    <lastmod>2026-01-01</lastmod>
  </url>
  <url>
    <loc>https://example.com/about.html</loc>
  </url>
</urlset>
```

Two switches have to be on, and no page has to opt in:

| Requirement           | Why                                                                        |
| --------------------- | -------------------------------------------------------------------------- |
| `EnableSitemap: true` | The feature is off by default.                                             |
| `BaseUrl`             | Every location is an absolute URL, and only `BaseUrl` supplies the origin. |

Neither fails a build. Gelyn writes no sitemap and warns once if `BaseUrl` is unset.

A file named `sitemap.xml` at the root of your content directory, in any letter case, stops the build while the
setting is on, because both would publish the same path. Turn the setting off to publish a sitemap of your own.

The protocol allows one sitemap at most 50,000 locations and 50 MB uncompressed. Gelyn writes a single
`sitemap.xml` regardless, and warns when it goes past either limit, since a crawler may then reject it. Gelyn
doesn't split a sitemap into an index yet.

Every page is listed, including one that declares no `date`. Such a page is a draft only in the sense that no table
of documents links it, and a crawler reaches it through your navigation anyway, so leaving it out of the inventory
would hide it from nothing. No front matter key keeps a single page out. Name the file in `ExcludePatterns` to keep
it out of the build entirely.

Each `<loc>` is the address the page already carries as its `<link rel="canonical">`, which is the agreement that
matters. A sitemap disagreeing with the canonical tag is the standard way to report one page as two.

`<lastmod>` is the page's `revised` date, falling back to its `date`, and is omitted for a page declaring neither.

> [!IMPORTANT]
> A stale `revised` date is worse than none at all. Gelyn can't verify one, since `revised` is front matter you
> write, and [Google](https://developers.google.com/search/docs/crawling-indexing/sitemaps/build-sitemap) uses
> the value only "if it's consistently and verifiably (for example by comparing to the last modification of
> the page) accurate". A date you don't keep current therefore costs you the signal instead of adding one, so
> leave `revised` off a page you don't intend to maintain.

Gelyn doesn't generate a `robots.txt`, and copies yours like any other file beside your Markdown, so point crawlers
at the sitemap yourself with the line the protocol specifies:

```text
Sitemap: https://example.com/sitemap.xml
```

## llms.txt

`EnableLlmsTxt` publishes an [llms.txt](https://llmstxt.org/) document at `llms.txt` in the root of your output
directory, and a Markdown version beside every page. The document is the index an agent reads to find its way
around your site, and each entry links the Markdown version of a page:

```markdown
# Gelyn

> A static site generator that turns a folder of Markdown into a website.

Base URL: https://example.com/

## Pages

- [Getting started](index.md)
- [Configuration](configuration.md): Every setting gelyn.json accepts, and its default.

## Blog

- [Blog](blog/index.md)
- [Hello](blog/hello.md): A first post.
```

The heading is your `Title`, and the quote is your `Description`, which Gelyn leaves out while it is unset.

Every page is listed in the order the build finds it, except the not-found page, which has no address of its own.
As in the [sitemap](#sitemap), a page without a `date` is listed too, and `ExcludePatterns` keeps a file out of the
build entirely. The pages at the root of your content directory form the `Pages` section. Each top-level directory
forms a section of its own, headed by the title of its `index.md`, or by its name when it has none. A deeper
directory stays in the section of its top-level directory.

Each entry carries the page's `description` as its note. Gelyn leaves the note out while the page declares none,
or when it repeats the site's `Description`, which the quote carries already.

Every link is relative to `llms.txt`, so the document needs no `BaseUrl`. While `BaseUrl` is set, the
`Base URL:` line names the address the links resolve against, which keeps them usable in a copy read away from
your site.

A file named `llms.txt` at the root of your content directory, in any letter case, stops the build while the
setting is on, because both would publish the same path. Turn the setting off to publish an `llms.txt` of your own.

The Markdown version of `blog/hello.md` is published at `blog/hello.md`, beside `blog/hello.html`. It holds your
Markdown as you wrote it, without the front matter and without a `[TOC]` or `[TOD]` paragraph, since both are
computed when the page is built. Every line ends on a line feed. A link such as `[About](about.md)` reaches the
Markdown version of that page, so an agent can follow your links from one version to the next. The not-found page
has no address of its own, so it gets no version.

Every other page announces its version in its head, so an agent that lands on the HTML finds the Markdown without
guessing:

```html
<link rel="alternate" type="text/markdown" href="/blog/hello.md">
```

> [!WARNING]
> GitHub Pages builds a site published from a branch with Jekyll, which renders every Markdown file without front
> matter into an HTML page at the address of the page Gelyn wrote. Add an empty `.nojekyll` file to the root of
> your output directory, which a build leaves in place. A site deployed by a GitHub Actions workflow skips Jekyll
> and is not affected.

## Footer links

`FooterLinks` lists links in the footer of every page, in the order you declare them. Each entry names a `Label`,
which is the text the link reads as, and a `Url`, which is the address it points at:

```json
"FooterLinks": [
  { "Label": "GitHub", "Url": "https://github.com/octocat" },
  { "Label": "Mastodon", "Url": "https://mastodon.social/@octocat" },
  { "Label": "CC BY-SA 4.0", "Url": "https://creativecommons.org/licenses/by-sa/4.0/" }
]
```

Gelyn appends a `Feed` entry, a `Sitemap` entry and an `llms.txt` entry after yours, in that order. Each appears
only when the build publishes that document, so no link leads to a missing file. [Feed](#feed),
[Sitemap](#sitemap) and [llms.txt](#llmstxt) state when that is. With every document published, the footer reads:

```html
<footer>
<ul>
<li><a href="https://github.com/octocat">GitHub</a></li>
<li><a href="https://mastodon.social/@octocat">Mastodon</a></li>
<li><a href="https://creativecommons.org/licenses/by-sa/4.0/">CC BY-SA 4.0</a></li>
<li><a href="/feed.xml">Feed</a></li>
<li><a href="/sitemap.xml">Sitemap</a></li>
<li><a href="/llms.txt">llms.txt</a></li>
</ul>
<span>Built with Gelyn v0.1.0 - last revised <time datetime="2026-10-25">Oct 25, 2026</time></span>
</footer>
```

Every `Url` must be an absolute `http` or `https` URL, and every `Label` must hold text. Gelyn rejects anything
else before the build starts and names the entry by its index, such as `FooterLinks[1].Url`. The same rule keeps a
`javascript:` URL off every page you publish. A relative URL is rejected too, so give a page of your own site its
full address.

The generated entries are labeled in English, like the rest of the footer, whatever `Language` says.

The markup carries no icons and no classes. Icons are your stylesheet's job, which can select a link by its
address and draw one with `::before`:

```css
body > footer a[href^="https://github.com/"]::before {
  content: url("github.svg");
}
```

## Themes

`Theme` styles every page with one of the themes that ship with Gelyn:

- `classic` is light and short enough to read end to end. It gives every Markdown extension a plain treatment,
  which makes it a starting point for a stylesheet of your own. Its script links the heading of every page below
  the content root back to the index above it.
- `modern` follows the reader's light or dark preference and is ready to use unchanged. It covers the common
  elements, while a citation, a definition list, a figure, the rule above the footnotes, a lettered or roman
  list, and a task list keep the browser's defaults. Its script builds the menu that narrow screens show in
  place of the navigation and matches Mermaid diagrams to the appearance of the page. Its stylesheet does the
  same for the code Shiki highlights.

```json
"Theme": "modern"
```

The build writes the theme's stylesheet and script to the root of the output directory, such as `modern.css`
and `modern.js`, and every page links them ahead of your own files. Your stylesheets therefore override the
theme, which is the usual way to adjust it. Removing `Theme` or naming another theme deletes the files of the
previous theme in the next build.

A file at the root of your content directory with the name of a theme file replaces that file. Gelyn copies your
`modern.css` in place of the bundled one, links it once in the theme's place, and warns on every build:

```text
20:15:42.118 warn: Gelyn.Services.SiteBuilder[1013] Skipped modern.css of theme modern, because /site/content/modern.css replaces it
```

Such a copy is how you preview an edit to a theme under `gelyn serve`, and the warning reminds you to delete it
afterwards. A copy under another name replaces nothing. The `styles.css` and `theme.js` the bootstrap skill
writes are such copies, so with `Theme` set to the theme they came from, every page loads that theme twice until
you delete them. For `modern`, that also builds its menu twice.

Gelyn rejects a theme it doesn't bundle before the build starts, with exit code 2, and lists the ones it does:

```text
error: Theme must name a bundled theme: classic, modern.
```

A theme styles every page alike. A page that needs more, such as a not-found page, links a stylesheet of its own
through its front matter, as [Declared by a page](shell.md#declared-by-a-page) describes.

## Comments

`Giscus` names the GitHub Discussions backend that comment threads live in. A page opts in with
`enableComments` in its front matter, which [Page shell](shell.md#comments) covers. While `Giscus` is unset, no page
renders a thread, whatever its front matter says.

```json
"Giscus": {
  "Repo": "octocat/blog",
  "RepoId": "R_kgDOxxxxxxx",
  "Category": "Comments",
  "CategoryId": "DIC_kwDOxxxxxxxxxxxx"
}
```

The repository has to be public, with Discussions enabled and the [giscus app](https://github.com/apps/giscus)
installed on it. Enter it on the configuration page at [giscus.app](https://giscus.app) and pick a category,
and the page shows the matching `data-repo`, `data-repo-id`, `data-category`, and `data-category-id`. Copy those
four values into the members of the same name. Gelyn sets every other attribute itself.

Every member must hold text, and `Repo` must read as `owner/name`. Gelyn rejects anything else before the build
starts and names the member at fault, such as `Giscus.Repo`.

## Exclude patterns

Gelyn copies every file beside your Markdown to the output directory, so name anything the build shouldn't
publish in `ExcludePatterns`. Nothing is excluded by default. This is the set to start a project from:

```json
"ExcludePatterns": [
  ".git", "node_modules", "bin", "obj", ".DS_Store",
  "Thumbs.db", "*~", "*.swp", "*.orig", "*.html"
]
```

> [!IMPORTANT]
> `*.html` is the entry that matters most. HTML isn't an authoring format here, and an `about.html` beside
> `about.md` claims the path of the page generated from the Markdown, so the build stops and names both files.
> Keep the pattern unless you know your content tree holds no HTML.

Name your configuration file too if it sits inside the content directory. Gelyn reads `gelyn.json` before the
scan and has no further knowledge of it, so a config file among your Markdown is copied like any other file.
This repository does exactly that: `example/gelyn.json` configures the tree it sits in, and so carries
`gelyn.json` as a further pattern.

Symbolic links are the one exception. Gelyn always skips them, for both files and directories, and no setting
re-enables them. A link lets the walk leave your content directory, one that resolves to an ancestor makes the
walk unbounded, and a copy would publish the bytes of the target rather than the link.

Add to your patterns with the flag:

```sh
gelyn build --exclude '*.xcf,drafts'
```

Gelyn matches each pattern against the name of a single file or directory, not against its path, with `*` and
`?` as the only wildcards. `**` isn't supported. Matching ignores case, so `.ds_store` is skipped on every
platform. Gelyn doesn't descend into a directory that matches, so excluding `drafts` skips everything below it.

> [!NOTE]
> `--exclude` is the one flag that **adds** to the configured value instead of replacing it, so both the
> file's patterns and the flag's apply. It's also the only flag that takes several values in one token,
> which is why you separate them with commas.

## Port

`Port` is the loopback port [`gelyn serve`](cli.md#serve) listens on, and no other command reads it. The
default of `9624` binds without privileges and stays clear of the range the operating system draws outbound
ports from. Gelyn rejects a port outside 1 to 65535 before the command starts, with exit code 2.

```sh
gelyn serve --port 8080
```

The server reads `Port` once, when it starts. Changing it in `gelyn.json` while `serve` runs rebuilds the site
as any other change does, but the server keeps listening where it started until you restart it.

> [!NOTE]
> An environment variable sets `Port` only as `GELYN_PORT`. A plain `PORT`, which hosting platforms and dev
> containers often define, doesn't reach Gelyn. `--port` still wins over the variable.

## Where settings come from

Gelyn reads your settings from these layers, each overriding the one before it:

1. The built-in defaults in [Settings](#settings).
2. `gelyn.json` in the content root, or the file you pass to `--config`.
3. An environment variable named like the setting with the prefix `GELYN_`, such as `GELYN_TITLE`.
4. A command line flag.

```sh
GELYN_TITLE="My Blog" gelyn build            # environment variable
gelyn build --config config/production.json  # a different file
gelyn build --title "My Blog"                # flag, which wins over both of the others
```

Gelyn matches the name of a variable without regard to case and ignores every variable without the prefix, so
names that your desktop or your host sets for its own use, such as `LANGUAGE` or `PORT`, can't change your
site. A setting inside another one joins the two names with a double underscore, as in `GELYN_GISCUS__REPO`.

A path you pass to `--config` must exist, unlike `gelyn.json`, which stays optional because the defaults are
usable on their own. A relative path resolves against the content root and may lead out of it, as
`../shared.json` does. These settings have a flag:

| Setting            | Flag                       |
| ------------------ | -------------------------- |
| `Title`            | `--title <name>`           |
| `BaseUrl`          | `--base-url <url>`         |
| `EnableFeed`       | `--feed <true\|false>`     |
| `EnableSitemap`    | `--sitemap <true\|false>`  |
| `EnableLlmsTxt`    | `--llms-txt <true\|false>` |
| `Theme`            | `--theme <name>`           |
| `ContentDirectory` | `--content <directory>`    |
| `OutputDirectory`  | `--output <directory>`     |
| `ExcludePatterns`  | `--exclude <patterns>`     |
| `Port`             | `--port <number>`          |

`--port` exists on `gelyn serve` alone, since no other command serves the site. `gelyn clean` takes `--content`
and `--output` alone, since it builds nothing. See [clean](cli.md#clean). `--feed`, `--sitemap` and
`--llms-txt` take `true` or `false` and have no bare form, so `--sitemap false` turns off a sitemap that
`gelyn.json` enables.

`Language`, `Author`, `Description`, `FooterLinks`, `KaTeXVersion`, `MermaidVersion`, `ShikiVersion`, and
`Giscus` have none, so set them in the file or in the environment.

`ExcludePatterns` and `FooterLinks` hold collections, which makes layer 3 awkward for them. An environment
variable named exactly like the setting can't carry a list, so each pattern needs its own
`GELYN_EXCLUDEPATTERNS__0`, `GELYN_EXCLUDEPATTERNS__1`, and so on, and each footer link one variable per member,
such as `GELYN_FOOTERLINKS__0__LABEL` and `GELYN_FOOTERLINKS__0__URL`. Such a variable replaces the entry at its
position in `gelyn.json` and leaves the others in place, so `GELYN_EXCLUDEPATTERNS__0` changes the first
pattern of the file without removing the rest. The file is the practical route for both, and `--exclude` for the
patterns.

`Giscus` is an object, so it takes one variable per member in the same way, such as `GELYN_GISCUS__REPO` and
`GELYN_GISCUS__REPOID`.
