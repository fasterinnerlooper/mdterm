# mdterm

[![Build](https://github.com/fasterinnerlooper/mdterm/actions/workflows/build.yml/badge.svg)](https://github.com/fasterinnerlooper/mdterm/actions/workflows/build.yml)
[![Build and Release](https://github.com/fasterinnerlooper/mdterm/actions/workflows/release.yml/badge.svg)](https://github.com/fasterinnerlooper/mdterm/actions/workflows/release.yml)
[![Winget](https://img.shields.io/badge/winget-fasterinnerlooper.mdterm-2b579a?logo=windows-terminal&logoColor=white)](https://github.com/microsoft/winget-pkgs/tree/master/manifests/f/fasterinnerlooper/mdterm)
[![Chocolatey](https://img.shields.io/badge/chocolatey-mdterm-80b5e3?logo=chocolatey&logoColor=white)](https://community.chocolatey.org/packages/mdterm)
[![Scoop](https://img.shields.io/badge/scoop-mdterm-00b1e7)](https://github.com/fasterinnerlooper/scoop-bucket)
[![AUR](https://img.shields.io/badge/AUR-mdterm-1793d1?logo=arch-linux&logoColor=white)](https://aur.archlinux.org/packages/mdterm)

Render Markdown files as styled terminal output.

## Highlights

- Parses Markdown with Markdig and AngleSharp.
- Renders headings, paragraphs, links, code blocks, tables, and lists.
- Generates a table of contents from document headings.
- Uses a pager when available so long output is easier to browse.
- Ships release artifacts for Windows, Linux, and macOS.

## Screenshots

### `mdterm sample.md`

![mdterm rendering overview](docs/images/render-overview.png)

![mdterm rendering features](docs/images/render-features.png)

### `mdterm --help`

![mdterm help output](docs/images/help.png)

## Installation

### Download a release

Download a prebuilt archive from the [latest release](https://github.com/fasterinnerlooper/mdterm/releases/latest). Windows builds are signed; see the [code signing policy](#code-signing-policy).

### Package manager commands

These are the package manager targets reflected by the repository's release automation and latest successful release workflow:

```bash
winget install fasterinnerlooper.mdterm
choco install mdterm
scoop bucket add fasterinnerlooper https://github.com/fasterinnerlooper/scoop-bucket
scoop install mdterm
paru -S mdterm
# or
yay -S mdterm
```

## Usage

```bash
mdterm document.md
mdterm --mode ascii document.md
mdterm --list-styles
mdterm --help
```

Pass the path to a Markdown file and mdterm will render it directly in your terminal. Use `--help` to see the available CLI options in your installed build.

Images that sit on their own line are drawn in the terminal when [chafa](https://hpjansson.org/chafa/) is on your `PATH` (`winget install hpjansson.Chafa`, `brew install chafa`, `pacman -S chafa`). Only local files are rendered; remote images, and images mixed into text, stay as `[image: alt]` placeholders. `--images auto` (the default) renders only when writing to a terminal, `--images on` also renders into redirected output, and `--images off` disables it.

```` ```mermaid ```` blocks are drawn as text diagrams when [merman-cli](https://github.com/Latias94/merman) is on your `PATH` ([prebuilt releases](https://github.com/Latias94/merman/releases), or `cargo install merman-cli`). A diagram too wide for the terminal is drawn in a compact layout and, for a left-to-right flowchart, top-down; if it still doesn't fit, or merman can't render it, the source is shown. `--diagrams auto|on|off` works like `--images`.

`--diagrams graphics` (**experimental**) draws them as pictures instead: merman-cli renders a PNG and chafa draws it, so both must be on your `PATH`. It works only where the terminal is known to show sixel or kitty graphics: Windows Terminal 1.22+, WezTerm, foot, mlterm, kitty, Ghostty. Anywhere else, inside tmux or screen, or when either tool is missing, diagrams are drawn as text. Set `MDTERM_GRAPHICS=sixels`, `kitty` or `symbols` to choose the format yourself; symbols work in any terminal but are unreadable at typical widths. Sixel and kitty output can't pass through `less`, so a document drawn with them skips the pager.

| `--diagrams on` | `--diagrams graphics` (sixel, Windows Terminal) |
|---|---|
| ![mermaid flowchart drawn as text](docs/images/diagram-text.png) | ![mermaid flowchart drawn as a sixel picture](docs/images/diagram-sixel.png) |

Tried `--diagrams graphics`? [Tell us how it went](https://github.com/fasterinnerlooper/mdterm/issues/new?template=diagram-graphics.yml), good or bad: which terminal, whether the picture appeared, and how readable it was.

Output longer than one screen goes through a pager (`less -R`, or `more` on Windows). Set `MDTERM_PAGER` or `PAGER` to choose another, or pass `--no-pager` to write straight to stdout. Paging is skipped automatically when output is redirected. A bare pager name is looked up on `PATH` only, never in the current directory, so a repository can't plant its own `less` or `more`.

Markdown files are treated as untrusted: control characters (including escape sequences, raw or as `&#27;` entities) are replaced with U+FFFD before rendering, and only `http`, `https` and `mailto` links become terminal hyperlinks.

## Contributing

If you want to build, test, or contribute to mdterm, see [CONTRIBUTING.md](CONTRIBUTING.md).

## Privacy

mdterm is a local CLI tool. It reads a Markdown file from disk and renders it in your terminal. The application code in this repository does not include telemetry, analytics, or outbound network calls for document rendering.

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org)

The Windows executable (`mdterm.exe`) in each release is built from this repository by the [release workflow](.github/workflows/release.yml) on GitHub-hosted runners and signed through SignPath. Every signing request is approved by hand.

- Committers and reviewers: [fasterinnerlooper](https://github.com/fasterinnerlooper)
- Approvers: [fasterinnerlooper](https://github.com/fasterinnerlooper)

Changes from contributors outside this list are reviewed before they are merged.

Privacy: this program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. See also [Privacy](#privacy).

## Security

If you discover a vulnerability, use the private reporting process described in [SECURITY.md](SECURITY.md).

## License

This project is licensed under the [MIT License](LICENSE). Bundled third-party components and their licenses are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
