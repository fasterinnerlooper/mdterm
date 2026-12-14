# mdterm

[![Build](https://github.com/fasterinnerlooper/mdterm/actions/workflows/build.yml/badge.svg)](https://github.com/fasterinnerlooper/mdterm/actions/workflows/build.yml)
[![Build and Release](https://github.com/fasterinnerlooper/mdterm/actions/workflows/release.yml/badge.svg)](https://github.com/fasterinnerlooper/mdterm/actions/workflows/release.yml)
[![Winget](https://img.shields.io/badge/winget-fasterinnerlooper.mdterm-2b579a?logo=windows-terminal&logoColor=white)](https://github.com/microsoft/winget-pkgs/tree/master/manifests/f/fasterinnerlooper/mdterm)
[![Chocolatey](https://img.shields.io/badge/chocolatey-mdterm-80b5e3?logo=chocolatey&logoColor=white)](https://community.chocolatey.org/packages/mdterm)
[![Scoop](https://img.shields.io/badge/scoop-mdterm-00b1e7)](https://github.com/fasterinnerlooper/scoop-bucket)
[![AUR](https://img.shields.io/badge/AUR-mdterm-1793d1?logo=arch-linux&logoColor=white)](https://aur.archlinux.org/packages/mdterm)
[![NuGet](https://img.shields.io/badge/nuget-mdterm-004880?logo=nuget&logoColor=white)](https://www.nuget.org/packages/mdterm)

Render Markdown files as styled terminal output.

**Scope:** mdterm writes a rendered stream and exits. It is a renderer, not a viewer: anything that needs a keypress (scrolling, search, link following, TOC navigation, live reload) belongs to your pager, and mdterm will not grow its own.

## Highlights

- Parses Markdown with Markdig and AngleSharp.
- Renders headings, paragraphs, links, code blocks, tables, and lists.
- Renders HTML embedded in Markdown: `<table>`, `<details>`, headings, lists and line breaks come out formatted, not as raw tags.
- Renders `$...$` and `$$...$$` math as Unicode text (`$\alpha^2 \leq \beta_i$` → `α² ≤ βᵢ`): Greek letters, common operators, `\frac`, `\sqrt`, `\mathbb` and the super/subscripts Unicode has glyphs for. Anything else is shown as its LaTeX source, in grey.
- Generates a table of contents from document headings.
- Uses a pager when available so long output is easier to browse.
- Ships release artifacts for Windows, Linux, and macOS.

## Screenshots

### `mdterm sample.md`

![mdterm rendering overview](docs/images/render-overview.png)

![mdterm rendering features](docs/images/render-features.png)

### HTML tables

The same section of [delta's README](https://github.com/dandavison/delta/blob/318b10b63febfcf87d0c6b55eb1b530371e7899f/README.md?plain=1#L152-L197), which lays out its captions with HTML tables, in mdterm and in [glow](https://github.com/charmbracelet/glow):

![Three bordered HTML tables in mdterm, above glow 3.1.0 showing the same captions run together without tables](docs/images/html-comparison.png)

### `mdterm --help`

![mdterm help output](docs/images/help.png)

## Installation

### Download a release

Download a prebuilt archive from the [latest release](https://github.com/fasterinnerlooper/mdterm/releases/latest). Archives exist for `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `linux-musl-x64`, `linux-musl-arm64`, `osx-x64` and `osx-arm64`. The `linux-musl-*` builds are for Alpine and other musl distributions and need `apk add libstdc++ libgcc`.

### Package manager commands

These are the package manager targets reflected by the repository's release automation and latest successful release workflow:

```bash
winget install fasterinnerlooper.mdterm
choco install mdterm
scoop bucket add fasterinnerlooper https://github.com/fasterinnerlooper/scoop-bucket
scoop install mdterm
brew install fasterinnerlooper/tap/mdterm
paru -S mdterm
# or
yay -S mdterm
```

### .NET global tool

With the [.NET 9 runtime](https://dotnet.microsoft.com/download/dotnet/9.0) or later installed, on any OS:

```bash
dotnet tool install -g mdterm
dotnet tool update -g mdterm
```

This installs the framework-dependent build (about 1 MB) instead of the self-contained binary.

## Usage

```bash
mdterm document.md
mdterm --mode ascii document.md
mdterm --list-styles
mdterm --help
git show main:README.md | mdterm
gh pr view --json body -q .body | mdterm -
```

Pass the path to a Markdown file and mdterm will render it directly in your terminal. Use `--help` to see the available CLI options in your installed build.

To render Markdown from a pipeline, pass `-` as the file, or omit the file while stdin is piped in. Run on a terminal with no file, mdterm prints usage instead of waiting for input. With no file and empty stdin, mdterm reports an error. Piped input is decoded like a file (UTF-8 unless a byte order mark says otherwise), is treated as untrusted exactly like a file, and resolves relative image paths against the current directory. Paging still works: the pager reads its keys from the terminal, not from the pipe. Windows PowerShell 5.1 encodes text piped to programs as ASCII, so non-ASCII characters arrive as `?`; run `$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new()` first, or use PowerShell 7, which needs nothing.

Images that sit on their own line are drawn in the terminal. Terminals with a graphics protocol get the real picture with nothing to install: kitty and Ghostty (Kitty graphics), iTerm2 and WezTerm (iTerm2 inline images), and Windows Terminal 1.22+ (Sixel). Elsewhere, including inside tmux or screen, images are drawn with Unicode blocks when [chafa](https://hpjansson.org/chafa/) is on your `PATH` (`winget install hpjansson.Chafa`, `brew install chafa`, `pacman -S chafa`). Set `MDTERM_IMAGE_PROTOCOL` to `kitty`, `iterm`, `sixel` or `chafa` to override detection. Output that goes through a pager always uses chafa, since pagers can't show terminal graphics. Only local files are rendered; remote images, and images mixed into text, stay as `[image: alt]` placeholders. `--images auto` (the default) renders only when writing to a terminal, `--images on` also renders into redirected output, and `--images off` disables it. If the installed chafa can't handle the options mdterm uses, mdterm says so once, after the output, and shows placeholders.

```` ```mermaid ```` blocks are drawn as text diagrams when [merman-cli](https://github.com/Latias94/merman) is on your `PATH` ([prebuilt releases](https://github.com/Latias94/merman/releases), or `cargo install merman-cli`). A diagram too wide for the terminal is drawn in a compact layout and, for a left-to-right flowchart, top-down; if it still doesn't fit, or merman can't render it, the source is shown. `--diagrams auto|on|off` works like `--images`. If the installed merman-cli can't handle the options mdterm uses, mdterm says so once, after the output, and shows the source.

`--diagrams graphics` (**experimental**) draws them as pictures instead: merman-cli renders a PNG and chafa draws it, so both must be on your `PATH`. It works only where the terminal is known to show sixel or kitty graphics: Windows Terminal 1.22+, WezTerm, foot, mlterm, kitty, Ghostty. Anywhere else, inside tmux or screen, or when either tool is missing or can't handle the options mdterm uses, diagrams are drawn as text. Set `MDTERM_GRAPHICS=sixels`, `kitty` or `symbols` to choose the format yourself; symbols work in any terminal but are unreadable at typical widths. Sixel and kitty output can't pass through `less`, so a document drawn with them skips the pager.

| `--diagrams on` | `--diagrams graphics` (sixel, Windows Terminal) |
|---|---|
| ![mermaid flowchart drawn as text](docs/images/diagram-text.png) | ![mermaid flowchart drawn as a sixel picture](docs/images/diagram-sixel.png) |

Tried `--diagrams graphics`? [Tell us how it went](https://github.com/fasterinnerlooper/mdterm/issues/new?template=diagram-graphics.yml), good or bad: which terminal, whether the picture appeared, and how readable it was.

Output longer than one screen goes through a pager (`less -R`). Windows has no default pager; the terminal's scrollback serves instead. Set `MDTERM_PAGER` or `PAGER` to choose one, or pass `--no-pager` to write straight to stdout. A pager path containing spaces, such as Git for Windows' `C:\Program Files\Git\usr\bin\less.exe`, works with or without quotes. Paging is skipped automatically when output is redirected; to pipe into a pager yourself, add `--images on --diagrams on`, since `auto` turns both off for redirected output (`mdterm --images on --diagrams on doc.md | less -R`). A bare pager name is looked up on `PATH` only, never in the current directory, so a repository can't plant its own `less`.

Markdown files are treated as untrusted: control characters (including escape sequences, raw or as `&#27;` entities) are replaced with U+FFFD before rendering, and only `http`, `https` and `mailto` links become terminal hyperlinks.

## Contributing

If you want to build, test, or contribute to mdterm, see [CONTRIBUTING.md](CONTRIBUTING.md).

## Privacy

mdterm is a local CLI tool. It reads a Markdown file from disk and renders it in your terminal. The application code in this repository does not include telemetry, analytics, or outbound network calls for document rendering. It will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

## Security

If you discover a vulnerability, use the private reporting process described in [SECURITY.md](SECURITY.md).

## License

This project is licensed under the [MIT License](LICENSE). Bundled third-party components and their licenses are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
