---
title: Recipes
date: 2026-12-13
revised: 2026-12-25
description: Step-by-step answers to common tasks, such as serving KaTeX and Mermaid from your own site.
navigationOrder: 6
enableSyntaxHighlighting: true
---

# Recipes

[TOC]

Most recipes solve one task with the mechanisms that [Page shell](shell.md) describes. These matter here:

- **Placement.** A `.css` or `.js` file in the content tree is linked from every page in its directory and below,
  outermost directory first and in [ordinal name order](content.md#navigation) within a directory.
- **Declaration.** The `stylesheets` and `scripts` front matter keys link a file on one page, after the placed
  ones and in the order you list them.

Every script, placed or declared, is written as `<script defer src="...">`, so it runs once the document is
parsed. Paths below assume a page at the root of the content directory. Gelyn resolves a declared path against
the directory of the page, so for a page in `blog/` you write `../assets/katex/katex.min.css`.

## Serve KaTeX from your own site

`enableMathRendering` loads KaTeX from jsDelivr. To make no third-party request, serve the files yourself:

1. Leave `enableMathRendering` unset.
2. Get the `katex` package from npm or from a KaTeX release archive. Its version replaces `KaTeXVersion`, which
   applies only to the CDN tags.
3. Copy these files into `content/assets/katex/`, keeping `fonts/` beside the stylesheet that loads from it.
   `auto-render.min.js` sits under `dist/contrib/` in the package, and `fonts/`, `katex.min.css` and
   `katex.min.js` under `dist/`:

   ```text
   content/
       assets/
           katex/
               fonts/
               katex.min.css
               katex.min.js
               auto-render.min.js
               render-math.js
   ```

4. Write `render-math.js` yourself. It holds the one line that the `onload` attribute of the CDN tag runs
   otherwise:

   ```js
   renderMathInElement(document.body);
   ```

5. Declare the files on each page that carries math, the library first:

   ```markdown
   ---
   stylesheets: [assets/katex/katex.min.css]
   scripts: [assets/katex/katex.min.js, assets/katex/auto-render.min.js, assets/katex/render-math.js]
   ---
   ```

Gelyn copies `assets/` to the output like any other directory. It holds no page, so placement links none of
these files, and a page without math loads nothing.

## Serve Mermaid from your own site

`enableDiagramRendering` loads Mermaid from jsDelivr. To make no third-party request, serve it yourself:

1. Leave `enableDiagramRendering` unset.
2. Copy `dist/mermaid.min.js` of the `mermaid` package to `content/assets/mermaid.min.js`.
3. Declare it on each page that carries a diagram:

   ```markdown
   ---
   scripts: [assets/mermaid.min.js]
   ---
   ```

That file is a plain script, which draws every diagram on `load` by itself. It holds every diagram type in one
download of about 5 MB, where the module that `enableDiagramRendering` writes fetches only the ones a page uses.

A theme's script runs before every declared one, so the `modern` theme does not see a self-hosted Mermaid and
draws its diagrams light. To follow the dark preference, use the script of the next recipe and declare it after
Mermaid.

## Serve fonts from your own site

Gelyn ships no font file. A stylesheet that names a font reaches only the readers who have it installed, and
every other reader sees the next font in its `font-family` list. To show a font to every reader, serve its files
from your site.

The steps below use the `classic` theme as the example. It names Latin Modern, the font of a LaTeX document, for
text and Latin Modern Mono for code, and falls back to the browser's serif and monospace fonts. For another font,
or a stylesheet of your own, swap in its files and the names that your `font-family` lists:

1. Download five files of the [`lm`](https://ctan.org/pkg/lm) package, which CTAN keeps under
   `fonts/opentype/public/lm/`: `lmroman10-regular.otf`, `lmroman10-italic.otf`, `lmroman10-bold.otf`,
   `lmroman10-bolditalic.otf` and `lmmono10-regular.otf`.
2. Convert each one to WOFF2 with [fontTools](https://github.com/fonttools/fonttools), which shrinks the five
   from 512 KB to 231 KB. [uv](https://docs.astral.sh/uv/) runs it without installing it:

   ```sh
   for font in *.otf; do uvx --with brotli fonttools ttLib.woff2 compress "$font"; done
   ```

   Browsers load the `.otf` files as well, with `format("opentype")` in place of `format("woff2")` below.
3. Copy the `.woff2` files into `content/fonts/`, beside the
   [license](https://www.gust.org.pl/projects/e-foundry/licenses/GUST-FONT-LICENSE.txt) and a notice of your
   changes:

   ```text
   content/
       fonts/
           GUST-FONT-LICENSE.txt
           NOTICE.txt
           lmmono10-regular.woff2
           lmroman10-bold.woff2
           lmroman10-bolditalic.woff2
           lmroman10-italic.woff2
           lmroman10-regular.woff2
       fonts.css
   ```

4. Save `fonts.css` at the root of the content directory, so that placement links it from every page:

   ```css
   @font-face {
       font-family: "Latin Modern Roman";
       src: local("LMRoman10-Regular"), url("fonts/lmroman10-regular.woff2") format("woff2");
   }

   @font-face {
       font-family: "Latin Modern Roman";
       font-style: italic;
       src: local("LMRoman10-Italic"), url("fonts/lmroman10-italic.woff2") format("woff2");
   }

   @font-face {
       font-family: "Latin Modern Roman";
       font-weight: bold;
       src: local("LMRoman10-Bold"), url("fonts/lmroman10-bold.woff2") format("woff2");
   }

   @font-face {
       font-family: "Latin Modern Roman";
       font-style: italic;
       font-weight: bold;
       src: local("LMRoman10-BoldItalic"), url("fonts/lmroman10-bolditalic.woff2") format("woff2");
   }

   @font-face {
       font-family: "Latin Modern Mono";
       src: local("LMMono10-Regular"), url("fonts/lmmono10-regular.woff2") format("woff2");
   }
   ```

Each rule declares a name that `classic` lists first, so the theme uses the files without a change. `local()` uses
a copy the reader has installed and skips the download. A browser downloads only the styles a page uses, so a
page without code never fetches `lmmono10-regular.woff2`.

The `lm` package is under the GUST Font License, which builds on the LaTeX Project Public License. That license
counts distributing part of a package as a modification, and asks for a notice of the changes and a way to obtain
the complete package. `NOTICE.txt` holds both: name the five files you kept, their conversion to WOFF2, and the
link to the package. Keep both files as `.txt`, because a `.md` file in the content tree becomes a page.

For Greek and Cyrillic, use [CM Unicode](https://ctan.org/pkg/cm-unicode), which is under the SIL Open Font
License. Its files are `cmunrm.otf`, `cmunti.otf`, `cmunbx.otf`, `cmunbi.otf` and `cmuntt.otf` under
`fonts/otf/`, declared as `CMU Serif` and `CMU Typewriter Text`, and take 695 KB as WOFF2. `classic` names them
after Latin Modern, so they work the same way.

## Follow the dark preference in Mermaid

With `enableDiagramRendering`, the `modern` theme does this for you. With `classic` or a stylesheet of your own,
Mermaid draws every diagram in its light theme. Save this script as `content/mermaid-theme.js`, so that
placement links it from every page:

```js
(() => {
    const mermaid = window.mermaid;

    if (mermaid == null) {
        return;
    }

    const dark = matchMedia("(prefers-color-scheme: dark)");
    const apply = () => mermaid.initialize({ startOnLoad: true, theme: dark.matches ? "dark" : "default" });
    const sources = new Map();

    for (const diagram of document.querySelectorAll("pre.mermaid")) {
        sources.set(diagram, diagram.textContent);
    }

    apply();

    dark.addEventListener("change", async () => {
        for (const [diagram, source] of sources) {
            diagram.textContent = source;
            diagram.removeAttribute("data-processed");
        }

        apply();
        await mermaid.run();
    });
})();
```

The script returns at once on a page that loads no Mermaid. On a page that does, it runs after the module that
`enableDiagramRendering` writes and before the `load` event, on which Mermaid draws, so its theme applies to the
first drawing. A drawing replaces each `<pre>` with SVG and discards its source, so the script copies every
source first and restores it when the preference changes, such as when macOS switches its appearance at dusk
under a tab left open.

With a self-hosted Mermaid, a placed script runs too early to see it. Save the script as
`content/assets/mermaid-theme.js` instead, and declare it after Mermaid:

```markdown
---
scripts: [assets/mermaid.min.js, assets/mermaid-theme.js]
---
```

## Color highlighted code

With `enableSyntaxHighlighting`, every token carries both of Shiki's palettes as custom properties and no color
of its own. The `modern` theme applies them. With `classic` or a stylesheet of your own, the blocks stay the
color of your text until a rule applies them. Add these rules to a placed stylesheet, such as
`content/styles.css`:

```css
:root {
    color-scheme: light dark;
}

.shiki {
    background-color: light-dark(var(--shiki-light-bg), var(--shiki-dark-bg));
}

.shiki,
.shiki span {
    color: light-dark(var(--shiki-light), var(--shiki-dark));
}
```

`light-dark()` picks the first value under a light `color-scheme` and the second under a dark one, so drop the
`:root` rule if your stylesheet already sets a scheme. If blocks stay uncolored under `modern`, check that the
page declares `enableSyntaxHighlighting` and that the info string names a language Shiki bundles, as
[Syntax highlighting](markdown.md#syntax-highlighting) describes.

## Add icons to footer links

Footer links carry no icons and no classes. Select each link by its address in a placed stylesheet, such as
`content/styles.css`, and draw the icon with `::before`:

```css
body > footer a[href^="https://github.com/"]::before {
    content: url("github.svg");
}

body > footer a[href$="/feed.xml"]::before {
    content: url("feed.svg");
}
```

`url()` resolves against the stylesheet, so `github.svg` sits beside `styles.css` in `content/`. The `Feed`,
`Sitemap` and `llms.txt` entries carry the path of your `BaseUrl`, so match them by the end of their address
with `$=`.

## Load scripts in dependency order

Several scripts in one directory load in ordinal name order, which has nothing to do with dependency order. With
`katex.min.js` and `auto-render.min.js` in `content/`, `auto-render.min.js` loads first and runs before the
library it needs. Fix the order in one of these ways:

- Name the files so the order agrees with the dependency, such as `1-katex.min.js` and `2-auto-render.min.js`.
- Put the library one directory up, where placement reaches it first.
- Move both into a directory without pages, and declare them in the order they need to run, as
  [Serve KaTeX from your own site](#serve-katex-from-your-own-site) does.

## Minify stylesheets and scripts in GitHub Actions

Gelyn publishes your stylesheets and scripts as you wrote them, and the files of a theme as they ship. To serve
them minified, minify the output directory in the workflow that deploys it, after the build and before the upload.
The Pages workflows of [this site](https://github.com/StefanGreve/gelyn/blob/master/.github/workflows/gelyn-build.yml)
and of the [profile site](https://github.com/StefanGreve/profile/blob/master/.github/workflows/docs.yml) do it with
esbuild:

```yaml
- name: Build the Site
  run: gelyn build

- name: Minify the Stylesheets and Scripts
  run: |
    npx --yes esbuild@0.28.2 \
      --minify \
      --allow-overwrite \
      --outbase=_site \
      --outdir=_site \
      $(find _site -type f \( -name '*.css' -o -name '*.js' \))
```

`--outbase` and `--outdir` at the output directory write each file back to the path it was read from, and
`--allow-overwrite` lets esbuild replace it. Use your `OutputDirectory` in place of `_site`, and keep the version
pinned, so that a new release of esbuild can't change what you publish without notice. GitHub's hosted runners
come with Node.js, so `npx` needs no setup step. The step runs in the workflow alone, which leaves the files in
your content directory readable, and `gelyn serve` serves them as they are.

If you use Claude Code, `/gelyn:github-actions` writes a complete Pages workflow that runs this step.
