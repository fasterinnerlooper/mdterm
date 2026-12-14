# External Tool Compatibility Probe Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Detect an installed but unusable chafa or merman-cli on first use and tell the user once, with how to get a working build.

**Architecture:** A small `ToolCheck` class lazily runs a probe (the renderer's real flags on a tiny fixed input), and on failure reads `--version` and writes one warning. Each renderer owns one `ToolCheck` and consults it before its first real call. `Program` collects all tool warnings and prints them after output and the pager finish, so they aren't hidden behind `less`.

**Tech Stack:** .NET / C#, xUnit, Spectre.Console.

**Spec:** `docs/superpowers/specs/2026-12-06-external-tool-compat-design.md`

## Global Constraints

- A missing tool stays silent under `auto`; the existing "not found on PATH" lines under `on` are unchanged in wording.
- An installed tool that fails its probe warns once per run, under `auto` too.
- No process is launched for a tool unless the document reaches a real render call for it.
- chafa warning, verbatim (one line):
  `mdterm: chafa {version} ({path}) can't render images with the options mdterm uses; showing image placeholders. Install chafa 1.12.4 or later: winget install hpjansson.Chafa, brew install chafa, or https://hpjansson.org/chafa/download/ (distro packages may be older).`
- merman-cli warning, verbatim (one line):
  `mdterm: merman-cli {version} ({path}) can't draw diagrams with the options mdterm uses; showing diagram source. Install a newer release: cargo install merman-cli, or https://github.com/Latias94/merman/releases`
- `{version}` is the parsed `major.minor.patch`, or `(unknown version)`.

## Review Focus

1. Output goes through the pager: the warning is printed before `less` takes the screen and is lost from view. Expect it to appear after the pager exits. Pinned in Task 4.
2. A tool that hangs on the probe: `ExternalTool.Run` times out and returns null, which must count as a failed probe, not a hang or a crash. Pinned by `Chafa_IncompatibleBuild_WarnsOnceAndShowsPlaceholders` and `Merman_IncompatibleBuild_WarnsOnceAndShowsSource`, whose fakes return null as `ExternalTool.Run` does on timeout.
3. A document whose mermaid blocks are all skipped (oversized, empty, other language) or whose images are all remote: no probe, no warning. Pinned in Tasks 2 and 3.
4. A tool reached through a `.cmd`/`.bat` shim or a path with spaces (winget `Links`, scoop shims): the real-tool test must still pass. Pinned by the existing `Chafa_RendersLocalPng_WhenInstalled` on CI plus the manual Try-it in Task 4.
5. A good build after many blocks: the probe runs once per run, not once per block. Pinned in Tasks 1–3.

---

### Task 1: `ToolCheck` and shared version parsing

**Files:**
- Create: `Rendering/ToolCheck.cs`
- Modify: `Rendering/ExternalTool.cs` (add `ParseVersion`)
- Test: `tests/MdTerm.Tests/ToolCheckTests.cs`

**Interfaces:**
- Produces:
  - `internal static Version? ExternalTool.ParseVersion(string? output)`: first `\d+\.\d+\.\d+` in the text (source-generated regex), else null.
  - `internal sealed class ToolCheck(Func<bool> probe, Func<string?> versionOutput, Func<string, string> message, TextWriter? diagnostics)` in namespace `MdTerm.Rendering`, with `public bool Usable { get; }`. On first read of `Usable` it runs `probe` once; if false it calls `versionOutput`, formats the version via `ParseVersion(...)?.ToString() ?? "(unknown version)"`, and writes `message(versionText)` as one line to `diagnostics`. Later reads return the cached result and run nothing.

- [ ] **Step 1: Write the failing tests** in `ToolCheckTests`:
  - `ParseVersion` theory: `"Chafa version 1.18.2\n\nLoaders: PNG"` → `1.18.2`; `"merman-cli 0.12.1"` → `0.12.1`; `"chafa: unknown option"` → null; `null` → null.
  - `ToolCheck_ProbePasses_NoVersionCallNoMessage`: `Usable` true, version func call count 0, writer empty.
  - `ToolCheck_ProbeFails_WritesOneLineWithVersion`: probe false, version `"merman-cli 0.9.4"`, message `v => $"bad {v}"`; `Usable` false; writer text equals `"bad 0.9.4" + Environment.NewLine`.
  - `ToolCheck_ProbeFails_UnknownVersion`: version func returns null; writer equals `"bad (unknown version)" + Environment.NewLine`.
  - `ToolCheck_ProbesOnce`: read `Usable` three times with a failing probe; probe count 1, version count 1, one line written.
  - `ToolCheck_NeverRead_NeverProbes`: construct only; probe count 0.
- [ ] **Step 2: Run** `dotnet test --filter FullyQualifiedName~ToolCheckTests`. Expected: build fails (`ToolCheck` undefined).
- [ ] **Step 3: Implement** `ExternalTool.ParseVersion` and `ToolCheck` per the interfaces (`Lazy<bool>` inside). Make `ExternalTool` `partial` for the generated regex.
- [ ] **Step 4: Run** the same filter. Expected: all pass.
- [ ] **Step 5: Commit** `feat: add ToolCheck for probing optional helper tools`.

### Task 2: chafa uses the probe

**Files:**
- Modify: `Rendering/Images/ChafaImageRenderer.cs`
- Test: `tests/MdTerm.Tests/ImageTests.cs`

**Interfaces:**
- Consumes: `ToolCheck`, `ExternalTool.ParseVersion` (Task 1).
- Produces:
  - `internal ChafaImageRenderer(Func<IEnumerable<string>, byte[]?, string?> run, string toolPath, string baseDirectory, TextWriter? diagnostics)`; `TryCreate(string baseDirectory, TextWriter? diagnostics = null)` keeps its signature and wraps `ExternalTool.Run(path, args, stdin, Timeout)`.
  - `internal static string[] Arguments(int maxColumns, int maxRows, ColorSystem colors)`: the exact list `Render` uses today (`--format=symbols`, `--polite=on`, `--animate=off`, `-c`, `ColorMode(colors)`, `-s`, `{cols}x{rows}`, `-`).
  - `internal static readonly byte[] ProbeImage`: a valid 1×1 PNG, from base64 `iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==`.
- Removes: `MinimumVersion`, `ParseVersion`, `VersionPattern`, `CheckVersion`. Keep "1.12.4" only in the warning text (Global Constraints); move the 1.10.0/1.12.4 rationale into a comment on the probe.

- [ ] **Step 1: Write the failing tests** using a recording fake runner (records each call's args and stdin; answers per test):
  - `Chafa_IncompatibleBuild_WarnsOnceAndShowsPlaceholders`: runner returns null except `["--version"]` → `"Chafa version 1.8.0"`. Render two local images; both return null. `diagnostics` holds exactly one line; it contains `"chafa 1.8.0"`, the tool path, `"showing image placeholders"`, and `"winget install hpjansson.Chafa"`.
  - `Chafa_ProbePasses_RendersWithoutVersionCall`: runner returns `"pic"`; render one image → `"pic"`. First call's stdin equals `ProbeImage` and its args equal `Arguments(4, 2, ColorSystem.TrueColor)`; no call has `--version`; two calls total.
  - `Chafa_NoLocalImage_NeverProbes`: render a remote URL and a missing file; runner call count 0.
  - Delete `Chafa_ParseVersion` (moved to Task 1) and `Chafa_VersionGate_RejectsUbuntu2204Build`.
- [ ] **Step 2: Run** `dotnet test --filter FullyQualifiedName~ImageTests`. Expected: build fails (no internal constructor / `Arguments` / `ProbeImage`).
- [ ] **Step 3: Implement**: `_usable` becomes a `ToolCheck` whose probe is `!string.IsNullOrEmpty(run(Arguments(4, 2, ColorSystem.TrueColor), ProbeImage))`, version is `run(["--version"], null)`, message is the chafa line from Global Constraints. `Render` keeps the check where `!_usable.Value` sits now.
- [ ] **Step 4: Run** `dotnet test --filter FullyQualifiedName~ImageTests`. Expected: all pass; `Chafa_RendersLocalPng_WhenInstalled` passes against the real chafa (1.18.2 here).
- [ ] **Step 5: Commit** `fix: probe chafa with mdterm's own flags instead of a version floor`.

### Task 3: merman-cli uses the probe

**Files:**
- Modify: `Rendering/Diagrams/MermanRenderer.cs`
- Test: `tests/MdTerm.Tests/DiagramTests.cs`

**Interfaces:**
- Consumes: `ToolCheck` (Task 1).
- Produces:
  - `internal MermanRenderer(Func<IEnumerable<string>, byte[]?, string?> run, string toolPath = "merman-cli", TextWriter? diagnostics = null)`. Note `byte[]?`: the version call has no stdin.
  - `public static MermanRenderer? TryCreate(TextWriter? diagnostics = null)`.
  - `internal static string[] Arguments(int maxColumns, bool unicode)`: the exact list `RenderOnce` uses today.
  - `internal const string ProbeSource = "graph TD; A-->B";`. Probe = `run(Arguments(40, unicode: false), utf8(ProbeSource))` whose output contains both `"A"` and `"B"`.

- [ ] **Step 1: Update `FakeMerman`**: args exactly `["--version"]` → return `VersionOutput` (property, default `"merman-cli 0.12.1"`), not recorded. Stdin equal to `ProbeSource` → return `ProbeOutput` (property, default `"A --> B"`), not recorded. Everything else → `respond` as now. Its `Renderer` takes an optional `TextWriter? diagnostics`.
- [ ] **Step 2: Write the failing tests**:
  - `Merman_IncompatibleBuild_WarnsOnceAndShowsSource`: `ProbeOutput = null`, `VersionOutput = "merman-cli 0.9.4"`. Render two `graph LR` blocks; both null. `Args` is empty: no render and no LR→TD retry after a failed probe. One diagnostics line containing `"merman-cli 0.9.4"`, `"showing diagram source"`, `"cargo install merman-cli"`.
  - `Merman_ProbePassesOnce_AcrossBlocks`: count probe hits in the fake (counter property); render three blocks; probe count 1.
  - `Merman_ProbeUsesRenderFlags`: capture probe args; they equal `MermanRenderer.Arguments(40, false)` and contain `"--ascii-overflow"`.
  - Existing `Merman_SkipsWithoutRunning` / `Merman_OversizedSource_SkipsWithoutRunning` additionally assert probe count 0.
- [ ] **Step 3: Run** `dotnet test --filter FullyQualifiedName~DiagramTests`. Expected: build fails.
- [ ] **Step 4: Implement**: the `ToolCheck` is read in `Render` after the existing early-return guards and before `RenderOnce`. Message is the merman line from Global Constraints. `TryCreate` passes `path` as `toolPath`.
- [ ] **Step 5: Run** `dotnet test --filter FullyQualifiedName~DiagramTests`. Expected: all pass, including the pre-existing ones unchanged in intent.
- [ ] **Step 6: Commit** `fix: warn once when the installed merman-cli can't take mdterm's flags`.

### Task 4: Print tool warnings after output, wire it up, document it

**Files:**
- Modify: `Program.cs` (`Main` render block, `CreateImageRenderer`, `CreateDiagramRenderer`)
- Modify: `README.md` (images and diagrams paragraphs)

**Interfaces:**
- Consumes: `ChafaImageRenderer.TryCreate(string, TextWriter?)`, `MermanRenderer.TryCreate(TextWriter?)`.

- [ ] **Step 1: Implement**: `Main` creates `var toolNotes = new StringWriter();` and passes it to both `Create*Renderer` methods, which pass it to `TryCreate` and write their "not found on PATH" lines to it instead of `Console.Error`. After the render/pager `try`/`catch` (a `finally` around it), `Console.Error.Write(toolNotes.ToString())`. This is my call beyond the spec: the probe runs while output is buffered for the pager, so a direct stderr write would sit behind `less`.
- [ ] **Step 2: README**: one sentence after each tool's paragraph: if the installed chafa (or merman-cli) can't handle the options mdterm uses, mdterm says so once after the output and falls back to placeholders (or source).
- [ ] **Step 3: Run** `dotnet test`. Expected: all pass.
- [ ] **Step 4: Manual check** with fake tools that fail the probe. Run in PowerShell from the repo root:
  ```powershell
  $d = New-Item -ItemType Directory -Force "$env:TEMP\mdterm-fake-tools"; Set-Content "$d\chafa.cmd" "@if `"%1`"==`"--version`" (echo Chafa version 1.8.0) else exit /b 1"; Set-Content "$d\merman-cli.cmd" "@if `"%1`"==`"--version`" (echo merman-cli 0.9.4) else exit /b 1"; Copy-Item docs/images/help.png $d; Set-Content "$d\sample.md" "# Probe`n`n![help](help.png)`n`n``````mermaid`ngraph TD; A-->B`n``````"; $env:PATH = "$d;$env:PATH"; dotnet run -- --no-pager --images on --diagrams on "$d\sample.md"
  ```
  Expected: the document renders with `[image: help]` and the mermaid source, then exactly two stderr lines: the chafa warning with `1.8.0` and the merman warning with `0.9.4`. Rerun without `--no-pager` and confirm both lines appear after quitting the pager.
- [ ] **Step 5: Commit** `fix: show helper-tool warnings after the output and pager`.
