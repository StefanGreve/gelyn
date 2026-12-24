---
name: github-actions
description: Add a GitHub Actions workflow that builds a gelyn site with the setup action, minifies its
  stylesheets and scripts, and deploys it to GitHub Pages.
when_to_use: When asked to deploy, publish or host a gelyn site on GitHub Pages, or to add a GitHub Actions
  workflow for one.
model: haiku
effort: medium
---

# Deploy a gelyn site to GitHub Pages

Stop if the repository holds no `gelyn.json`, and suggest `/gelyn:bootstrap`. Stop if
`.github/workflows/pages.yml` exists, and say so, unless the user asked to overwrite it.

## 1. Read the site

- **Where the build runs.** Gelyn resolves `ContentDirectory` and `OutputDirectory` against the directory it
  runs from, not against `gelyn.json`. Read both from `gelyn.json`, `content` and `_site` when unset. The build
  runs from the directory in which `ContentDirectory` exists: in most sites the one holding `gelyn.json`, and the
  repository root for a `gelyn.json` that names its paths from there, such as `docs/gelyn.json` with
  `"ContentDirectory": "docs"`.
- **The branch.** `git symbolic-ref --short refs/remotes/origin/HEAD` prints `origin/<branch>` for the default
  branch. Fall back to `git branch --show-current`.
- **The release.** `gh release list --repo StefanGreve/gelyn --limit 1 --json tagName --jq '.[0].tagName'`
  prints the newest tag, preview releases included. Without `gh`, take the highest `v` tag that
  `git ls-remote --tags https://github.com/StefanGreve/gelyn` lists.

## 2. Ask

One `AskUserQuestion` call: the branch to deploy from, with the default branch first, and whether to minify the
stylesheets and scripts, with yes first. Minifying runs in the workflow alone, so the files in the content
directory stay readable.

## 3. Write the workflow

Copy `templates/pages.yml` to `.github/workflows/pages.yml` and replace each placeholder. Leave every
`${{ ... }}` expression as it is, because GitHub evaluates those.

| Placeholder     | Replace with                                                                            |
| --------------- | --------------------------------------------------------------------------------------- |
| `{{BRANCH}}`    | The branch from step 2                                                                  |
| `{{GELYN_REF}}` | The release tag from step 1, such as `v0.1.0-preview.2`                                 |
| `{{SITE}}`      | The directory the build runs from, relative to the repository root, `.` for the root    |
| `{{CONFIG}}`    | Nothing when `gelyn.json` sits in `{{SITE}}`, else ` --config <its path from {{SITE}}>` |
| `{{OUTPUT}}`    | `OutputDirectory`, relative to `{{SITE}}`                                               |

Remove the step `Minify the Stylesheets and Scripts` if the user declined it. The step is the recipe "Minify
stylesheets and scripts in GitHub Actions" of `recipes.md`, so keep its pinned esbuild version.

The build passes `--base-url` with the address that `actions/configure-pages` reports, such as
`https://octocat.github.io/my-repo` for a project site, so every link works under the path of the repository.
The flag overrides `BaseUrl` in `gelyn.json`, which is right for a site that GitHub Pages alone serves.

## 4. Tell the user what is left

- In the repository's **Settings > Pages**, under **Build and deployment**, set **Source** to **GitHub Actions**.
  The deploy job fails until then, and the token of the workflow can't change the setting itself.
- Commit and push the workflow. A push to the branch deploys the site, and `workflow_dispatch` runs the
  workflow by hand from the Actions tab.
- The `deploy` job names the address of the site as the URL of the `github-pages` environment.
- A site deployed by a workflow needs no `.nojekyll`, which only a site published from a branch does.

## Reference

- [`recipes.md`](https://raw.githubusercontent.com/StefanGreve/gelyn/master/docs/recipes.md) - the minify step
- [`configuration.md`](https://raw.githubusercontent.com/StefanGreve/gelyn/master/docs/configuration.md) -
  `ContentDirectory`, `OutputDirectory` and `BaseUrl`, and where gelyn reads its settings from
- [`README.md`](https://raw.githubusercontent.com/StefanGreve/gelyn/master/README.md) - the setup action and
  its `version` input
