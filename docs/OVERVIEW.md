# mdterm — Project Overview

Internal reference for maintainers: what mdterm does, how it is built, and how releases ship. User-facing docs live in [README.md](../README.md); dev setup lives in [CONTRIBUTING.md](../CONTRIBUTING.md).

_Last reviewed: 2026-12-01 against `main` @ `8d1815b` (release-please flow, latest release `v1.3.6`)._

Branching, commit conventions and the release procedure are in [CONTRIBUTING.md](../CONTRIBUTING.md); this file covers the mechanics behind them.

---

## 1. What it does

`mdterm` is a single-binary .NET 9 CLI that renders a Markdown file as styled terminal output:

- Prints a numbered **table of contents** (`1`, `1.1`, `1.2.1`, …) built from the document's headings.
- Renders H1–H3 as **FIGlet ASCII-art** (blue), H4–H6 as styled text.
- Renders paragraphs (with bold/italic/links), fenced code blocks (bordered panel), tables (rounded grid), and ordered/unordered lists.
- Pipes the whole output through a **pager** (`MDTERM_PAGER`/`PAGER`, else `less -R`; on Windows only when one is configured, since `more.com` mangles UTF-8), falling back to stdout.

No network I/O, no config files, no telemetry.

**Permanently out of scope: interactivity.** mdterm renders a stream and exits; it never reads keys. Scrolling, search, link following, TOC jumping, history and live reload belong to the pager mdterm hands off to, never to mdterm itself, and it will neither bundle nor build a pager. That is the line between a renderer and a viewer such as frogmouth. Consequence for output formats: one a pager can't carry (sixel, kitty or iTerm graphics) bypasses the pager for that run rather than pulling paging into mdterm.

### CLI surface

| Flag | Effect |
|---|---|
| `<file>` | First non-`-` argument; the Markdown file to render |
| `--help`, `-h` | Help text (also shown when no file is given) |
| `--version`, `-v` | Assembly version |
| `--list-styles` | Lists render styles (only `ascii`) |
| `--mode <style>` / `--mode=<style>` | Parsed into `CliOptions.Mode`, but **not consumed** — `Program` always uses the ASCII renderer |

Parsing is hand-rolled ([Cli/CommandLineParser.cs](../Cli/CommandLineParser.cs)); unknown flags are silently ignored. A missing file prints a red error but exits with code 0.

---

## 2. How it works

### Pipeline

```
file.md ──► Markdig (Markdown → HTML) ──► AngleSharp (HTML → DOM) ──► sanitise ──► TOC pass ──► node renderers ──► captured string ──► pager
```

1. **Parse** — [Parsing/HtmlMarkdownParser.cs](../Parsing/HtmlMarkdownParser.cs)
   - Markdig pipeline: `UseAdvancedExtensions()` + `UseEmojiAndSmiley()` → HTML string.
   - AngleSharp loads the HTML into an `IDocument` (a browser-style DOM). `Configuration.Default` has no loader or scripting, so raw HTML fetches and runs nothing.
   - `ControlCharacterSanitizer` replaces C0/C1 controls (except `
`, `	`) in every text node and attribute with U+FFFD. It runs on the DOM, not the source, so entity-decoded ESCs are caught too.
   - Markdig's depth-limit `ArgumentException` is rethrown as `MarkdownParseException`; `Program` reports it and exits 1.
   - TOC pass walks `h1..h6`, maintains per-level counters, writes the dotted number into each heading's `id`, and returns `TocEntry` list.
   - Result: `ParsedDocument { Document, TableOfContents }` ([Models/ParsedDocument.cs](../Models/ParsedDocument.cs)).
2. **Render** — [Rendering/Ascii/AsciiDocumentRenderer.cs](../Rendering/Ascii/AsciiDocumentRenderer.cs)
   - Iterates `body` children. For each node, picks the first `INodeRenderer` (sorted by `Priority` desc) whose `CanRender` matches; if none match, recurses into children.
   - All output goes through **Spectre.Console** (`AnsiConsole`) markup.
3. **Page** — `Program.WriteWithPager` ([Program.cs](../Program.cs))
   - Swaps `Console.Out` for a `StringWriter`, runs TOC + body rendering, restores stdout, then spawns the pager with redirected stdin and writes the buffer to it. Any exception spawning the pager → plain `Console.Write`.
   - `Cli/PagerResolver` turns the pager name into an absolute path by searching fully-qualified `PATH` entries only (`.com`/`.exe` on Windows; exec bit required on Unix). Never hand `Process.Start` a bare name: .NET on Unix and `CreateProcess` on Windows both search the current directory first.

### Renderer registry

Strategy pattern (think `IEnumerable<IHandler>` resolved by predicate). Registered manually in `Program.Main`; there is no DI container.

| Renderer | Priority | Matches | Output |
|---|---|---|---|
| `HeadingRenderer` | 100 | `H1`–`H6` | H1: `standard` FIGlet + double rule; H2: `small` FIGlet; H3: `mini` FIGlet; H4: bold + underline rule; H5: bold, indented; H6: dim, indented |
| `ParagraphRenderer` | 90 | `P` | Inline walk: text, `<a>` → Spectre `[link]`, `STRONG/B` → bold, `EM/I` → italic (via `IInlineRenderer`s); other inline elements flattened to text |
| `CodeBlockRenderer` | 85 | `PRE` | Rounded `Panel` with "Code" header; no syntax highlighting |
| `ListRenderer` | 80 | `UL`, `OL`, `DL` | One line per `li` with `*` or `n.`; `dt` bold with each `dd` indented under it |
| `TableRenderer` | 75 | `TABLE` | Spectre `Table`; headers from `thead th`, rows from `tbody tr td` |
| `TextRenderer` | 10 | text nodes | Trimmed plain text |

Inline renderers ([Rendering/Ascii/IInlineRenderer.cs](../Rendering/Ascii/IInlineRenderer.cs)) return markup strings and take a `renderChild` callback for recursion; only `StrongRenderer` and `EmphasisRenderer` exist.

### Embedded assets

`Fonts/*.flf` (FIGlet `standard`, `small`, `mini`) are `EmbeddedResource`s, loaded via `GetManifestResourceStream("MdTerm.Fonts.<name>.flf")`.

### Dependencies

| Package | Version | Role |
|---|---|---|
| Markdig | 1.6.0 | Markdown → HTML |
| AngleSharp | 1.11.0 | HTML DOM + selectors |
| Spectre.Console | 0.57.2 | ANSI markup, FIGlet, tables, panels |

Restore uses a lock file (`packages.lock.json`, `RestorePackagesWithLockFile=true`) and `nuget.config` pins the source to nuget.org only. SDK pinned via `global.json` to `9.0.312` (`rollForward: latestMinor`).

### Known gaps / behaviours worth knowing

Open PRs address most of these: [#68](https://github.com/fasterinnerlooper/mdterm/pull/68) (renderers, CLI, tests) and [#69](https://github.com/fasterinnerlooper/mdterm/pull/69) (binary name).

- `--mode` is parsed but ignored; `Program` always builds the ASCII renderer. (#68)
- **Nested lists**: `ListRenderer` uses `QuerySelectorAll("li")` and `TextContent`, so nested items print twice and lose indentation. (#68)
- Blockquotes, `<hr>`, images and inline `code` have no renderer; they fall through to plain text. (#68)
- A table without `<thead>` gets no columns and Spectre throws on `AddRow`. Markdig pipe tables always emit one, so this needs raw HTML or other table syntaxes. (#68)
- The pager runs even when stdout is redirected. A missing file prints to stdout and exits 0. (#68)
- No test project: CI's `dotnet test` passes without running anything. (#68)
- The published binary is named `MdTerm` (from the assembly name), not `mdterm`. (#69)
- A RID-specific local `dotnet publish` rewrites `packages.lock.json` (adds ILLink and a RID section). Don't commit that diff unless switching to locked-mode restore.

### Repository layout

| Path | Contents |
|---|---|
| `Program.cs` | Entry point, renderer wiring, pager, TOC output |
| `Cli/` | Arg parsing, help/version/styles output |
| `Models/` | `CliOptions`, `ParsedDocument`/`TocEntry`, `RenderMode` |
| `Parsing/` | `IMarkdownParser` + Markdig/AngleSharp implementation |
| `Rendering/` | `IDocumentRenderer`, `INodeRenderer`; `Ascii/` holds all concrete renderers |
| `Fonts/` | Embedded FIGlet fonts |
| `packaging/` | Package-manager templates (see §3) |
| `docs/images/` | README screenshots |
| `sample.md`, `test.md` | Manual test inputs |
| `mdterm.json` (root) | Orphaned v1.1.1 Scoop manifest, unused (removed in #69) |
| `release-please-config.json`, `.release-please-manifest.json` | release-please config and current version |

---

## 3. Build, release and deployment

All in GitHub Actions. Merging to `main` does **not** release; merging the release-please **Release PR** does.

### Flow

```
PR (title must be Conventional Commits — pr-title.yml)
   │ squash-merge
   ▼
main ──► build.yml: build + test on 8 RIDs
     └─► release.yml / release-please job
            │  no releasable commits since last tag → nothing
            │  releasable commits → open/update Release PR "chore(main): release X.Y.Z"
            │                       (bumps MdTerm.csproj <Version>, CHANGELOG.md, manifest)
            ▼
        Release PR merged → release-please tags vX.Y.Z + creates GitHub Release
            ▼
        resolve → build (8 RIDs) → upload-assets → winget | scoop | chocolatey | snap | aur | homebrew
        resolve → nuget (dotnet pack, independent of the build)
```

### Workflows

| File | Trigger | Does |
|---|---|---|
| `build.yml` | push / PR to `main` | `dotnet build MdTerm.csproj -c Release -r <rid>` and `dotnet test` on `win-x64` (windows-latest), `linux-x64` (ubuntu-latest), `osx-x64` (macos-15), `osx-arm64` (macos-latest), `win-arm64` (windows-11-arm), `linux-arm64` (ubuntu-24.04-arm). Job `build-musl` runs the same build and test for `linux-musl-x64` (ubuntu-latest) and `linux-musl-arm64` (ubuntu-24.04-arm) via `docker run` in `mcr.microsoft.com/dotnet/sdk:9.0-alpine`, with Alpine's chafa. CI only. |
| `pr-title.yml` | `pull_request_target` | Lints the PR title against Conventional Commits; the squash commit title is what release-please parses. Never checks out PR code. |
| `release.yml` | push to `main`; `workflow_dispatch` with `tag` (and optional `nuget_only`) | release-please, then the build/publish chain below. Dispatch rebuilds and republishes an **existing** tag; `nuget_only` skips `build` and so every channel but NuGet. |
| `scoop.yml` | `release: published` | Second Scoop publisher, added directly to `main`; broken and removed in #71 (see §4). |

Versioning comes from `release-please-config.json`:
- `feat` → minor.
- `fix`, `perf`, `deps`, `revert` → patch.
- `!` or `BREAKING CHANGE:` → major.
- `docs`, `refactor`, `test`, `build`, `ci`, `style`, `chore` are hidden and never release on their own.

Tags are `vX.Y.Z` without a component. `Release-As: X.Y.Z` in a commit footer forces a version.

### `release.yml` jobs

Workflow-level `permissions: {}`; each job grants only what it needs. Concurrency group `release`, no cancellation.

1. **`release-please`** (push only; `contents: write`, `pull-requests: write`): runs `googleapis/release-please-action` v5. Outputs `release_created` and `tag_name`.
2. **`resolve`**: takes the tag from the dispatch input or from release-please, requires the `vX.Y.Z` form, confirms the GitHub Release exists, and outputs `tag` and `version`. It uses `always()` / `!cancelled()` so the chain still runs when release-please is skipped on dispatch.
3. **`build`** (8-RID matrix, checks out the tag; `win-arm64` and `linux-arm64` on native arm runners, `linux-musl-*` cross-published from glibc Linux of the same arch): `dotnet publish -c Release -r <rid> --self-contained -p:PublishSingleFile=true -p:Version=<version>`, then (win-x64 only, when `SIGNPATH_API_TOKEN` is set) uploads `mdterm.exe` as `mdterm-win-x64-unsigned`, submits it to SignPath with the `version` parameter, waits up to 1 h for manual approval, checks the Authenticode signature and swaps the signed exe in. Then a CycloneDX 5.4.0 SBOM (`sbom-bom.xml`), uploaded as artifact `mdterm-<rid>`. SignPath's artifact configuration lives in its UI; `packaging/signpath/artifact-configuration.xml` is the reference copy.
4. **`upload-assets`** (`contents: write`):
   - Restores the exec bit, because upload-artifact drops file modes.
   - Packs `mdterm-{win-x64,win-arm64}.zip` and `mdterm-{linux-x64,linux-arm64,linux-musl-x64,linux-musl-arm64,osx-x64,osx-arm64}.tar.gz`, with files at the archive root.
   - Runs `gh release upload --clobber`.
   - Computes the source-tarball SHA-256 and runs `packaging/update-packaging.sh <version> dist rendered <source-sha>`.
   - Uploads `rendered/` as artifact `packaging`.
5. **One job per channel** (`permissions: {}`, no `continue-on-error`). Each one skips itself when its secret is absent, so a failure shows red without blocking the others:

| Channel | Mechanism | Secret | Notes |
|---|---|---|---|
| Winget | `vedantmgoyal9/winget-releaser`, id `fasterinnerlooper.mdterm`, `.zip` installer, explicit `release-tag` | `WINGET_TOKEN` | Only updates an existing package; first version must be submitted to `microsoft/winget-pkgs` by hand |
| Scoop | Clone `fasterinnerlooper/scoop-bucket`, copy `bucket/mdterm.json`, push | `SCOOP_BUCKET_TOKEN` (#71 → `SCOOP_DEPLOY_KEY`) | Token fails auth; #71 switches to the bucket deploy key |
| Chocolatey | `choco pack` + `choco push` on `windows-latest` | `CHOCOLATEY_API_KEY` | Install script downloads the release zip and verifies SHA-256 |
| Snap Store | `snapcore/action-build` + `action-publish`, `stable`; one leg each on `ubuntu-latest` (amd64) and `ubuntu-24.04-arm` (arm64) | `SNAPCRAFT_STORE_CREDENTIALS` | Secret unset → skipped |
| AUR | `KSXGitHub/github-actions-deploy-aur` (regenerates `.SRCINFO`) | `AUR_SSH_PRIVATE_KEY` | Source package: builds the tagged source tarball with `dotnet-sdk-9.0`, framework-dependent on `dotnet-runtime-9.0` (`x86_64`, `aarch64`) |
| NuGet (.NET tool) | `dotnet pack` + `dotnet nuget push --skip-duplicate`, needs only `resolve`; key from trusted publishing (`NuGet/login`, OIDC, environment `production`) | Variable `NUGET_USER` (unset → skipped) | Framework-dependent global tool `mdterm` (`PackAsTool` in `MdTerm.csproj`); version is `<Version>`, which release-please bumps |
| Homebrew | Clone `fasterinnerlooper/homebrew-tap`, copy `Formula/mdterm.rb`, push | `HOMEBREW_TAP_DEPLOY_KEY` | Source formula; builds with `dotnet@9` at install time. Skipped until the tap repo and its deploy key exist |

### Packaging templates

`packaging/**` files are templates and must only ever contain placeholders. `update-packaging.sh` renders into a separate output dir (preserving relative paths) and fails if any `PLACEHOLDER` survives.

| Placeholder | Value |
|---|---|
| `VERSION_PLACEHOLDER` | version without `v` |
| `SHA256_WIN_PLACEHOLDER` | `mdterm-win-x64.zip` |
| `SHA256_WIN_ARM64_PLACEHOLDER` | `mdterm-win-arm64.zip` |
| `SHA256_LINUX_PLACEHOLDER` | `mdterm-linux-x64.tar.gz` |
| `SHA256_LINUX_ARM64_PLACEHOLDER` | `mdterm-linux-arm64.tar.gz` |
| `SHA256_X64_PLACEHOLDER` | `mdterm-osx-x64.tar.gz` |
| `SHA256_ARM64_PLACEHOLDER` | `mdterm-osx-arm64.tar.gz` |
| `SHA256_PLACEHOLDER` | source tarball `archive/refs/tags/vX.Y.Z.tar.gz` (Homebrew) |

### Dependabot

Weekly on Tuesdays, grouped, with at most 5 PRs per ecosystem:
- NuGet uses the prefix `deps:`, which is releasable and shows in the changelog.
- GitHub Actions uses `ci:`, which is hidden and never releases.

### Secrets

Used by workflows: `SIGNPATH_API_TOKEN` (plus variables `SIGNPATH_ORGANIZATION_ID`, optional `SIGNPATH_PROJECT_SLUG` / `SIGNPATH_SIGNING_POLICY_SLUG`, defaulting to `mdterm` / `release-signing`), `WINGET_TOKEN`, `SCOOP_BUCKET_TOKEN`, `CHOCOLATEY_API_KEY`, `AUR_SSH_PRIVATE_KEY`, `SNAPCRAFT_STORE_CREDENTIALS` (unset), `SCOOP_DEPLOY_KEY` (`scoop.yml`), `HOMEBREW_TAP_DEPLOY_KEY` (not yet created). Variable `NUGET_USER`: nuget.org profile that owns the trusted-publishing policy (workflow `release.yml`, environment `production`; no NuGet secret). Defined but unreferenced: `HOMEBREW_TAP_TOKEN` (superseded by the deploy key), `RELEASE_TOKEN`.

### Repo settings release-please depends on

- Actions may create and approve PRs.
- Squash-merge only, with the PR title as the commit message.
- The Release PR is opened with `GITHUB_TOKEN`, so CI doesn't run on it. Don't make `Build` or `PR Title` required checks unless release-please moves to a GitHub App token.

---

## 4. Open deployment issues

Verified 2026-12-01.

1. **`scoop.yml` duplicates the Scoop job and never runs.**
   - It triggers on `release: published`, but release-please creates releases with `GITHUB_TOKEN`, and events from `GITHUB_TOKEN` don't start other workflows.
   - If it did run, it would download `mdterm-windows-x64.zip`, which doesn't exist. The asset is `mdterm-win-x64.zip`.
   - It also uses an unpinned `actions/checkout@v5`, unlike every other workflow.
   - The `release.yml` Scoop job's `SCOOP_BUCKET_TOKEN` fails authentication, and the Scoop template's `architecture.64bit.url` uses `v$version`. Scoop doesn't expand `$version` outside `autoupdate`, so installs would fail.
   - **Fixed by [#71](https://github.com/fasterinnerlooper/mdterm/pull/71):** it moves the Scoop job to `SCOOP_DEPLOY_KEY`, deletes `scoop.yml`, and fixes the template URL.
2. **Package managers are behind.** `v1.3.4`–`v1.3.6` were cut by the old auto-tag flow, whose publish job failed, so no channel received them. The first release-please release (`1.3.7`, Release PR #66) is the first end-to-end run of the new pipeline.
3. **Winget package doesn't exist yet.** The first submission to `microsoft/winget-pkgs` is manual.
4. **The Release PR changelog lists #64 twice.** #64 was merge-committed rather than squashed, so release-please counted both the branch commit and the merge. Edit the Release PR body if you want it clean; it won't recur under squash-only.
5. Homebrew publishing is wired up but skipped until `fasterinnerlooper/homebrew-tap` and `HOMEBREW_TAP_DEPLOY_KEY` exist, and Snap still has no credentials.
