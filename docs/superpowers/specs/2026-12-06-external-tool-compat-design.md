# External tool compatibility check (chafa, merman-cli)

## Intent

mdterm uses chafa (images) and merman-cli (mermaid diagrams), both optional and installed by the user.
When an installed build can't take our flags or gives us unexpected output, the user should be told
once, clearly, with what to do about it. Today chafa gets a version-only gate with no install hint, and
merman-cli gets nothing: every diagram silently falls back to source.

## Goals

- Detect an installed but unusable tool on first use, from its actual behaviour with our flags.
- Warn once per tool per run on stderr: what is installed, that it didn't work, how to get a working one.
- Keep documents that never use a tool free of any extra process launch.

## Non-goals

- Installing or upgrading tools for the user.
- A `--check-tools` command (option C, not chosen).
- The `--diagrams graphics` path in PR #92 (merman `--format png` + chafa sixel/kitty). That PR adopts
  the same probe for its own flags once this lands.

## Anti-goals

- Noise for users who never installed the tool: a missing tool stays silent under `auto`, as today.
- A warning per image or per diagram.
- Blocking or slowing a document with no images or diagrams.

## Approaches

- **A. Version gate only.** Extend chafa's `--version` check to merman. Rejected: merman-cli is pre-1.0
  and releases weekly (0.9.4 → 0.12.1 in under a month); a version floor goes stale and can't see a
  flag being renamed.
- **B. Probe plus version (chosen).** Run the tool once on a tiny fixed input with exactly the
  production flags; the probe decides usability, `--version` only enriches the message.
- **C. Either plus `--check-tools`.** Deferred; can reuse B's probe later.

## Design

- `ExternalTool` gains a probe helper: run the tool with the renderer's real argument list on a fixed
  input; usable when the exit code is 0 and the output passes a renderer-specific check.
  - chafa: a built-in 1×1 PNG on stdin with the `--format=symbols … -c … -s 4x2 -` flags; output non-empty.
  - merman-cli: `graph TD; A-->B` on stdin with the text-render flags at a fixed width; output contains
    both `A` and `B`.
- Each renderer runs its probe lazily (`Lazy<bool>`, as chafa does now) on its first image/diagram.
  The probe replaces chafa's `MinimumVersion` gate: 1.8.0 fails the probe on `--polite`, and the
  pre-1.12.4 Windows stdin bug fails it on stdin, so both are still caught.
- On probe failure: run `--version` (best effort, regex `\d+\.\d+\.\d+`), write one line to stderr,
  and fall back exactly as for a missing tool (placeholders / source). This warning prints under
  `auto` too: the tool is installed, so the user meant to use it.
- Message shape:
  `mdterm: merman-cli 0.9.4 (C:\…\merman-cli.exe) can't draw diagrams with the options mdterm uses;
  showing diagram source. Install a newer release: cargo install merman-cli, or https://github.com/Latias94/merman/releases`
  chafa's hint lists `winget install hpjansson.Chafa`, `brew install chafa`, and notes distro packages
  may be old, matching the README.
- Unknown version prints `(unknown version)`, as now.
- Warnings (and the existing "not found on PATH" lines) are collected during rendering and written to
  stderr after the output and the pager finish; rendering is buffered for the pager, so a direct write
  would sit behind `less`. (Builder's call, added during planning.)
- Per-call failures after a passing probe stay silent: for merman they are expected (`--ascii-overflow
  error` on wide diagrams, unsupported diagram types), and for chafa a corrupt image already shows its
  placeholder.
- Tests: both renderers take an injectable runner (merman already does via its internal constructor;
  chafa gets the same seam). Cover probe pass, probe fail with version, probe fail with no version,
  warning printed once across many blocks, no probe when the document has none.

## Builder's calls

- Exact probe input bytes and width; the README and help text wording.
