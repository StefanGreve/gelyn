<div align="center">

<p>
<a name="gelyn"></a>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/gelyn-white.svg">
  <img src="assets/gelyn-black.svg" alt="Gelyn" height="96">
</picture>
</p>

*A simple, cross-platform, and high-performance static site generator (SSG) for Markdown.*

[![Build][build-badge]][build-workflow]
[![CodeQL][codeql-badge]][codeql-workflow]
[![Documentation][docs-badge]][docs-site]
[![Release][release-badge]][release-workflow]
[![NuGet][nuget-badge]][nuget-package]
[![Downloads][downloads-badge]][nuget-package]
[![.NET][dotnet-badge]][dotnet-download]
[![Platform][platform-badge]][known-rids]
[![License][license-badge]][license]
</div>

Gelyn is a deliberately opinionated SSG that cares about semantically correct HTML output. The HTML
skeleton is fixed by design, with no plugin system or template engine. Pages can be customized through CSS
and JavaScript, which are the only supported personalization routes. This tool is primarily built for
people who care more about content creation than about an abundance of customization options. If you need
more control over the generated output and don't shy away from meddling with web development, I can
recommend using [11ty][11ty] instead.

> [!WARNING]
> This project is a work in progress. Parts of it can still change without notice, so use it with that in mind.

## Installation

```sh
dotnet tool install -g gelyn --prerelease
```

Building from source, and linking a local publish onto your `PATH` instead, are covered in
[Development][docs-dev].

## GitHub Actions

The setup action installs the release binary for the runner's platform and adds it to the `PATH`, so a workflow
builds the site without installing .NET:

```yaml
steps:
  - name: Check out Repository
    uses: actions/checkout@v7

  - name: Set up Gelyn
    uses: StefanGreve/gelyn@v0.1.0-preview.2

  - name: Build the Site
    run: gelyn build
```

The tag names the release that the action installs. A full commit SHA works as well if that commit carries a
release tag, and the `version` input overrides the release in both cases. The action runs on Linux, macOS and
Windows runners, each on X64 and ARM64, and reports the installed version in its `version` output.

## Features

Besides converting Markdown to HTML, Gelyn ships with the following features out of the box:

- [Markdown extensions][docs-markdown] beyond CommonMark, such as alert blocks, footnotes, figures, task lists,
  and `[TOC]` / `[TOD]` markers for a table of contents or a table of documents
- [LaTeX math][docs-math] through KaTeX, [Mermaid diagrams][docs-diagrams], and
  [syntax highlighting][docs-highlighting] through Shiki, each enabled per page with one front matter key
- [Atom (RSS) feed][docs-feed], [sitemap][docs-sitemap] and [llms.txt][docs-llms] generation
- [Bundled themes][docs-themes] and optional [giscus comments][docs-comments]
- [`gelyn serve`][docs-serve], a local preview server that rebuilds on every change

The documentation is published at [stefangreve.github.io/gelyn][docs-site], which Gelyn generates from the
`docs/` directory of this repository.

## Showcase

Sites that Gelyn builds today:

- [`gelyn`][docs-site] - *The documentation of this static site generator*
- [`midorianki`][midorianki-site] - *A CLI that converts Midori CSV files into Anki decks*
- [`profile`][profile-site] - *A PowerShell profile with the PowerTools module and the PowerPrompt tool*

## Claude Code plugin

If you use [Claude Code][claude-code], a plugin sets the blog up for you rather than leaving you with an
empty directory. Register the [marketplace], then install it:

```sh
/plugin marketplace add stefangreve/claude-plugins
/plugin install gelyn@stefangreve-plugins
```

Ask Claude to set up a blog, or invoke the skill directly:

```sh
/gelyn:bootstrap
```

To deploy the blog to GitHub Pages, ask Claude for a workflow, or invoke the second skill:

```sh
/gelyn:github-actions
```

## Code signing policy

Gelyn has applied for free code signing provided by [SignPath.io][signpath-io], certificate by
[SignPath Foundation][signpath-org]. Current releases are not signed yet.

The release binaries and packages are built from this repository by [`release.yml`][release-workflow],
which will also sign them once the application is approved. The team roles are:

- Committers: [contributors][contributors] whose pull requests were merged
- Reviewers: collaborators with write access, who review and merge pull requests
- Approvers: the repository owner, [StefanGreve][maintainer], who approves each signing request

Gelyn will not transfer any information to other networked systems unless specifically requested by the
user or the person installing or operating it. The generated pages load scripts from [jsDelivr][jsdelivr-privacy]
for math, diagrams and syntax highlighting, and from [giscus][giscus-privacy] for comments, only when a page or
the configuration enables these features.

<!-- References -->

[build-badge]: https://github.com/StefanGreve/gelyn/actions/workflows/dotnet-build.yml/badge.svg
[build-workflow]: https://github.com/StefanGreve/gelyn/actions/workflows/dotnet-build.yml
[codeql-badge]: https://github.com/StefanGreve/gelyn/actions/workflows/codeql.yml/badge.svg
[codeql-workflow]: https://github.com/StefanGreve/gelyn/actions/workflows/codeql.yml
[docs-badge]: https://github.com/StefanGreve/gelyn/actions/workflows/gelyn-build.yml/badge.svg
[release-badge]: https://github.com/StefanGreve/gelyn/actions/workflows/release.yml/badge.svg?event=push
[release-workflow]: https://github.com/StefanGreve/gelyn/actions/workflows/release.yml
[nuget-badge]: https://img.shields.io/nuget/v/Gelyn
[nuget-package]: https://www.nuget.org/packages/Gelyn
[downloads-badge]: https://img.shields.io/nuget/dt/Gelyn
[docs-dev]: https://stefangreve.github.io/gelyn/dev.html
[docs-markdown]: https://stefangreve.github.io/gelyn/markdown.html#extensions
[docs-math]: https://stefangreve.github.io/gelyn/markdown.html#mathematics
[docs-diagrams]: https://stefangreve.github.io/gelyn/markdown.html#diagrams
[docs-highlighting]: https://stefangreve.github.io/gelyn/markdown.html#syntax-highlighting
[docs-feed]: https://stefangreve.github.io/gelyn/configuration.html#feed
[docs-sitemap]: https://stefangreve.github.io/gelyn/configuration.html#sitemap
[docs-llms]: https://stefangreve.github.io/gelyn/configuration.html#llmstxt
[docs-themes]: https://stefangreve.github.io/gelyn/configuration.html#themes
[docs-comments]: https://stefangreve.github.io/gelyn/shell.html#comments
[docs-serve]: https://stefangreve.github.io/gelyn/cli.html#serve
[docs-site]: https://stefangreve.github.io/gelyn/
[midorianki-site]: https://stefangreve.github.io/midorianki/usage.html
[profile-site]: https://stefangreve.github.io/profile/
[dotnet-badge]: https://img.shields.io/badge/.NET-11.0-512BD4
[dotnet-download]: https://dotnet.microsoft.com/en-us/download/dotnet/11.0
[license-badge]: https://img.shields.io/github/license/StefanGreve/gelyn?color=green
[platform-badge]: https://img.shields.io/badge/platform-macOS%20%7C%20Linux%20%7C%20Windows-lightgrey
[license]: LICENSE.md
[11ty]: https://www.11ty.dev
[claude-code]: https://claude.com/claude-code
[marketplace]: https://github.com/StefanGreve/claude-plugins
[known-rids]: https://learn.microsoft.com/en-us/dotnet/core/rid-catalog?source=recommendations#known-rids
[signpath-io]: https://about.signpath.io
[signpath-org]: https://signpath.org
[maintainer]: https://github.com/StefanGreve
[contributors]: https://github.com/StefanGreve/gelyn/graphs/contributors
[jsdelivr-privacy]: https://www.jsdelivr.com/terms/privacy-policy-jsdelivr-net
[giscus-privacy]: https://github.com/giscus/giscus/blob/main/PRIVACY-POLICY.md
