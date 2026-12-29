---
title: CLI
date: 2026-10-18
revised: 2026-12-24
description: The build, serve and clean commands, shell tab completion, diagnostics, and the exit codes a run reports.
navigationOrder: 4
enableSyntaxHighlighting: true
---

# CLI

[TOC]

This page covers how to run Gelyn, from its commands to the exit code a run reports.

## Commands

`gelyn build` generates your site, `gelyn serve` previews it while you edit, and `gelyn clean` removes the
output directory. The flags that set a configuration value are listed under
[Where settings come from](configuration.md#where-settings-come-from).

### build

`gelyn build` writes your site to the output directory and reconciles that directory with your sources, as
[Rebuilds](content.md#rebuilds) describes. It reports one line per file on standard output, followed by the
total. A rebuild of the example site after a stray `stale.txt` appeared in its output reports this, with the
pages below `blog/` left out:

```text
created index.html
created about.html
created feed.xml
created sitemap.xml
created llms.txt
created index.md
created about.md
created classic.css
created classic.js
copied robots.txt
removed stale.txt
Processed 41 file(s) in 162.15 ms.
```

`created` marks a file the build wrote: first the pages, then the documents Gelyn generates, such as the feed,
the sitemap, `llms.txt`, the Markdown versions and the files of the theme. `copied` marks a file copied unchanged
from your content directory, and `removed` an output the build no longer publishes. A build writes every file
again, so a file that already existed is reported as `created` too. The total counts every line above it.

| Option    | Default | Description                                                                            |
| --------- | ------- | -------------------------------------------------------------------------------------- |
| `--clean` | off     | Removes the output directory before building, dot-prefixed entries and links included. |

A plain build keeps entries whose name starts with a dot and symbolic links, and `--clean` is how you clear those
in one step. It removes the output directory as [clean](#clean) does, then builds:

```sh
gelyn build --clean
```

### serve

`gelyn serve` builds the site, serves it over HTTP on loopback, and builds it again whenever a source file or
`gelyn.json` changes. It runs until you interrupt it:

```sh
gelyn serve                  # http://127.0.0.1:9624
gelyn serve --port 8080      # another port
gelyn serve --launch-browser # open the address in your default browser
gelyn serve --refresh 2      # reload the page in the browser every two seconds
```

| Option             | Default | Description                                         |
| ------------------ | ------- | --------------------------------------------------- |
| `--port`           | `9624`  | Overrides `Port`, the loopback port to serve on.    |
| `--launch-browser` | off     | Opens the served address in the default browser.    |
| `--refresh`        | off     | Reloads an HTML page every so many seconds, from 1. |

Both `http://127.0.0.1:<port>` and `http://localhost:<port>` are served, so either spelling reaches the same
site. Every `build` option applies unchanged, because serving implies building. `Ctrl+C` stops the server and
exits with code `0`: interrupting it is how the command is meant to end.

A [`BaseUrl`](configuration.md#base-url) with a path moves the site under that path, as it is published: with
`https://example.com/blog`, the site starts at `http://127.0.0.1:9624/blog/`. The root redirects there, and
every other path outside it gets the not-found page.

#### Rebuild loop

After the first build, `gelyn serve` reports each rebuild on one line:

```text
Processed 8 file(s) in 3.52 ms.
Serving HTTP on 127.0.0.1 port 9624 (http://127.0.0.1:9624/) ...
rebuilt 8 file(s) in 4.19 ms after content/about.md changed.
```

A rebuild reports that one line however many files it wrote, where [`gelyn build`](#build) reports one line per
file. When several entries change inside the same window, the line counts them instead of naming them, as
`rebuilt 8 file(s) in 5.10 ms after 3 entries changed.`

A rebuild does not reload your browser. `--refresh` asks the browser to reload itself on a timer instead, so
that each pass picks up whatever the last rebuild wrote:

```sh
gelyn serve --refresh 2
```

The interval is sent as a `Refresh` header on HTML responses alone, so a stylesheet, a script or an image is
never fetched on a timer of its own. The response body is untouched, which keeps the page you preview
byte-identical to the one in `_site`, and without the option nothing carries the header at all. A page served
from `404.html` carries it as well, which is what you want while writing the page that is missing: create the
file, and the next pass lands on it. Each pass is a request like any other, so the request log grows a line per
interval.

A change starts a 150 ms window, and everything reported inside it is rebuilt once. The window opens with that
first change, and a later change does not restart it. That has two consequences. A burst is one rebuild, so
saving ten times in a second collapses into a single pass, as does an editor saving through a temporary file and
a rename. A steady stream of saves, on the other hand, is rebuilt about once per window, not once you stop
typing, because the rebuild is never postponed for as long as the editing lasts.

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
server stay bound to the directories and the path the command started against. Change `ContentDirectory`,
`OutputDirectory` or the path of `BaseUrl`, and Gelyn warns instead of rebuilding against them:

```text
warning: ContentDirectory changed. Restart gelyn serve to pick that up.
```

#### Request log

Each answered request is written to standard output in [Common Log Format][clf], the shape
`python3 -m http.server` prints, under the line that announces the address:

```text
Serving HTTP on 127.0.0.1 port 9624 (http://127.0.0.1:9624/) ...
127.0.0.1 - - [18/Oct/2026:18:35:26 +0200] "GET / HTTP/1.1" 200 1385
```

The two `-` fields are the identity and the authenticated user, neither of which a preview server has.

### clean

`gelyn clean` removes the output directory and everything in it. A directory that doesn't exist leaves nothing to
remove, which still exits with code `0`:

```sh
gelyn clean                 # the configured OutputDirectory, _site by default
gelyn clean --output public # another directory
```

| Option      | Description                                                                         |
| ----------- | ----------------------------------------------------------------------------------- |
| `--output`  | Overrides `OutputDirectory`, the directory to remove.                               |
| `--content` | Overrides `ContentDirectory`, which the output directory is checked against first. |

These are the only `build` options `clean` takes, because it builds nothing. Pass the same `--content` and
`--output` you build with: `clean` refuses every output directory a build refuses, such as one that is or holds
the content directory, so it never removes your sources. To clean and build in one step, run
[`gelyn build --clean`](#build).

## Tab completion

Gelyn is built on `System.CommandLine`, so shell completions work through `dotnet-suggest`. Follow
[How to enable tab completion][tab-completion] to set up your shell once. A global install needs nothing
more: `dotnet-suggest` finds every tool in `~/.dotnet/tools` by itself, so completion works in a new shell as
soon as `dotnet tool install --global Gelyn --prerelease` finishes.

An executable anywhere else, such as one installed with `--tool-path` or published from source, has to be
registered once by its path:

```sh
dotnet-suggest register --command-path /path/to/gelyn
```

## Diagnostics

Gelyn writes results to standard output and diagnostics to standard error, so you can separate the two. At the
default verbosity, standard error stays empty unless the build warns or fails. Under `serve` the result takes a
second shape, the [request log](#request-log) being standard output as well, so `gelyn serve 2>/dev/null` keeps
the log and drops the diagnostics beside it. Raise `--verbosity` to `debug`, and every phase of the build reports
how long it took:

```sh
gelyn build --verbosity debug                             # phase timings alongside the result
gelyn build --verbosity debug 2>/dev/null                # result only
gelyn build --verbosity debug > pages.txt 2> timings.txt # each stream to its own file
gelyn serve --verbosity debug                            # the request log, plus what each rebuild did
```

A build of the example site reports its phases like this:

```text
02:10:11.991 dbug: Gelyn.Cli.Session[1006] Started in 11.06 ms
02:10:12.014 dbug: Gelyn.Services.SiteBuilder[1000] Scanned 18 source file(s) in 0.71 ms
02:10:12.014 dbug: Gelyn.Services.SiteBuilder[1001] Rendered 17 page(s) in 1.95 ms
02:10:12.014 dbug: Gelyn.Services.SiteBuilder[1004] Removed 0 file(s) in 0.98 ms
02:10:12.014 dbug: Gelyn.Services.SiteBuilder[1002] Composed 17 page(s) in 0.22 ms
02:10:12.014 dbug: Gelyn.Services.SiteBuilder[1003] Wrote 22 output file(s) in 16.24 ms
02:10:12.014 dbug: Gelyn.Services.SiteBuilder[1011] Allocated 2.1 MB, paused 0.00 ms for 0/0/0 collection(s)
02:10:12.014 dbug: Gelyn.Services.SiteBuilder[1005] Processed 22 file(s) in 20.10 ms
```

More output files are written than source files scanned, because the feed, the sitemap, and the stylesheet and
script of the theme have no source of their own, and the total adds what was removed to what was written.

Scanning, rendering and removing are measured on their own. Composing and writing are not, because Gelyn
composes and writes pages on several threads at once, and a page is being written while others are still
being composed. The two phases therefore share the time of that pass in proportion to the thread time each
took, which keeps the phases adding up to the total that the last line reports.

The line before the total says what the build allocated on the managed heap, how long the garbage collector
paused it, and how many collections of generation 0, 1 and 2 ran meanwhile. A collection of a higher
generation collects the lower ones too, so the three counts never increase from left to right. The pause is
the figure to watch: as long as it stays a small fraction of the rendering time, allocation is not what the
build waits on.

`--verbosity` accepts any `LogLevel` name: `trace`, `debug`, `information`, `warning`, `error`, `critical`, or
`none`. It defaults to `warning`, which hides the timings and keeps the warnings, such as a sitemap skipped
because no `BaseUrl` is set or a front matter key Gelyn doesn't know.

`--quiet` writes nothing to standard output. `build` composes no report, `clean` reports no removal, `serve`
announces no address and logs no request, and `--info` prints no report. Standard error still follows
`--verbosity`, so warnings and errors appear as before. `--quiet --verbosity none` leaves only the exit code and
the error that stops a failed run:

```sh
gelyn build --quiet                 # warnings and errors only
gelyn build --quiet --verbosity none # nothing but the exit code, unless the build fails
```

Gelyn colors its output on a terminal that renders escape sequences. There, `NO_COLOR` with any non-empty value
or `TERM=dumb` switches the colors off. A file or a pipe receives plain text. `FORCE_COLOR` with any non-empty
value switches the colors on for both streams, a file or a pipe included. It outranks the other two variables, as
it does in the .NET console, so a run with both `FORCE_COLOR` and `NO_COLOR` set prints colors:

```sh
FORCE_COLOR=1 gelyn build | less -R  # colors survive the pipe
NO_COLOR=1 gelyn build               # plain text on a terminal
FORCE_COLOR=1 NO_COLOR=1 gelyn build # colors, because FORCE_COLOR wins
```

`gelyn --info` prints build, platform and configuration information to paste into a bug report. It runs even
when the configuration file is missing, doesn't parse or can't be opened. Paths below your home directory start
with `~`, so the report doesn't put your user name into a public issue.

The `AppSettings` line names the configuration file the run reads: the `--config` path when you give one, and
the `gelyn.json` of the [content root](configuration.md#directories) otherwise. When that file can't be read, the
line says why, which is the reason the run would stop with exit code `2`. It reads `(undefined)` when you give
no `--config` and no `gelyn.json` exists, which is the case Gelyn builds with its defaults:

```sh
gelyn --info                        # AppSettings: ~/site/gelyn.json
gelyn --info --config other.json    # AppSettings: ~/site/other.json
gelyn --info --config missing.json  # AppSettings: ~/site/missing.json (not found)
gelyn --info                        # AppSettings: ~/site/gelyn.json (not readable: ...), when it doesn't parse
gelyn --info                        # AppSettings: (undefined), run where no gelyn.json is
```

## Exit codes

| Code | Meaning                                                    |
| ---- | ---------------------------------------------------------- |
| `0`  | The command succeeded.                                     |
| `1`  | The command failed.                                        |
| `2`  | Gelyn rejected the configuration before the build started. |

Code `1` also covers a command line that Gelyn can't parse, because that's what `System.CommandLine` returns
for one, so you can't tell an unrecognized option from a failed build. Code `2` means a setting is unusable,
such as a `BaseUrl` that isn't an absolute `http` or `https` URL, a `--config` path that doesn't exist, or a
content directory without an `index.md`. Every command also returns `2` for a configuration file that doesn't
parse, and `1` for one it can't open. `--help`, `--version` and `--info` return `0` even when the configuration
file is missing, doesn't parse or can't be opened.

`serve` returns `0` when you interrupt it, `2` when it rejects the configuration as `build` would, and `1`
when the port is already taken, when the platform carries no usable `HttpListener`, or when the first build
fails. A rebuild that fails later keeps the server up and changes no exit code, and so does a request the
server can't answer, which gets a `500` and a report on standard error instead.

<!-- References -->

[clf]: https://en.wikipedia.org/wiki/Common_Log_Format
[tab-completion]: https://learn.microsoft.com/en-us/dotnet/standard/commandline/how-to-enable-tab-completion
