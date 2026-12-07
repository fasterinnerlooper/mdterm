# Terminal image checks

Draws mdterm's Kitty, iTerm2 and Sixel output in real terminals with no screen attached, then checks
the screenshots. CI runs it in `.github/workflows/terminal-images.yml`.

| Case | Terminal | Protocol |
|---|---|---|
| `kitty` | kitty | Kitty (detected) |
| `ghostty` | Ghostty | Kitty (detected) |
| `wezterm-iterm` | WezTerm | iTerm2 (detected) |
| `wezterm-kitty` | WezTerm, `enable_kitty_graphics` | Kitty (forced) |
| `wezterm-sixel` | WezTerm | Sixel (forced) |
| `xterm-sixel` | xterm `-ti vt340` | Sixel (forced) |
| `foot-sixel` | foot in headless sway | Sixel (forced) |

Before the terminals, `decode.py` runs each protocol's bytes (captured from a pty) through reference
decoders: Kitty chunks and pixels, iTerm2 file bytes, Sixel through libsixel's `sixel2png`.

`check.py` finds each solid-colour picture in the screenshot and fails when it isn't drawn, starts off
column 2, spills out of the cell block mdterm reserved, has text inside that block, has no caption on
the row right under it, or when anything is drawn past column 50 (escape junk). The screenshot is
measured in the cell size from the terminal's own `CSI 16 t` reply; the expected block uses the cell
mdterm sized for, from the same `TIOCGWINSZ` pixel counts mdterm reads.

## Run it locally

```powershell
dotnet publish MdTerm.csproj -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o bin/mdterm-linux
```

```powershell
docker build -t mdterm-termimg tests/terminal-images
```

```powershell
docker run --rm --shm-size=512m -v "${PWD}/tests/terminal-images:/harness:ro" -v "${PWD}/bin/mdterm-linux:/mdterm:ro" -v "${PWD}/bin/terminal-images:/out" mdterm-termimg bash /harness/run.sh
```

Name cases after `run.sh` to run only those (`bytes` runs only the decoders). `-e FONT_SIZE=14`
changes the font (default 11 pt, which gives cells of about 9x18 px). Each case leaves
`<case>-<fixture>.png`, an `.annotated.png` (red: the reserved block; yellow: what was drawn), the
terminal's `.env` and `.cell` reply, and a `.json` summary in `bin/terminal-images` (gitignored).

Not covered: Windows Terminal and iTerm2 itself, which don't run on Linux.
