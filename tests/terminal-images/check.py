"""Checks one screenshot of mdterm's output in a real terminal.

Usage: check.py <record prefix> <fixture name>
Reads <prefix>.png (the screenshot), <prefix>.cell (the terminal's CSI 16 t reply) and <prefix>.env,
prints one line per picture and writes <prefix>.json plus <prefix>.annotated.png, which outlines the
cell block mdterm reserved for each picture (red) and what was drawn (yellow).
"""
import json
import math
import re
import sys

from PIL import Image, ImageDraw

COLS, ROWS = 100, 30
BG = (0x20, 0x20, 0x20)
INDENT = 2
# Fixture text is short: anything drawn right of this column is escape junk or a base64 spill.
# The last columns are left out: some terminals (Ghostty) draw a scrollbar over them.
TEXT_LIMIT_COLS = 50
EDGE_COLS = 2

# mdterm's own sizing (ImageGeometry.Fit, TerminalCellSize, NativeImageRenderer: 24 rows, or the terminal height less 5).
DEFAULT_CELL, SIXEL_FALLBACK_CELL = (10, 20), (8, 16)
PICTURES = {
    "magenta": ((200, 100), lambda r, g, b: r > 180 and g < 90 and b > 180),
    "cyan": ((300, 120), lambda r, g, b: r < 90 and g > 180 and b > 180),
    "green": ((60, 1000), lambda r, g, b: r < 90 and g > 180 and b < 90),
}
ON_SCREEN = {"short": ["magenta", "cyan"], "scroll": ["cyan"], "tall": ["green"]}


def mdterm_cell(env):
    """The cell mdterm sizes for: TIOCGWINSZ pixels over cells, else its fallbacks (no WT here)."""
    rows, cols, xp, yp = (int(v) for v in (env.get("winsize") or "0 0 0 0").split())
    if rows and cols and xp // cols and yp // rows:
        return xp // cols, yp // rows
    return SIXEL_FALLBACK_CELL if env.get("MDTERM_IMAGE_PROTOCOL") == "sixel" else DEFAULT_CELL


def fit(width, height, max_cols, max_rows, cell):
    cell_w, cell_h = cell
    scale = min(1.0, max_cols * cell_w / width, max_rows * cell_h / height)
    pw, ph = max(1, round(width * scale)), max(1, round(height * scale))
    return min(max_cols, -(-pw // cell_w)), min(max_rows, -(-ph // cell_h)), pw, ph


def main(prefix, fixture):
    env = dict(l.rstrip("\n").split("=", 1) for l in open(prefix + ".env") if "=" in l)
    sized_for = mdterm_cell(env)
    img = Image.open(prefix + ".png").convert("RGB")
    px = img.load()
    w, h = img.size

    # The terminal is the area painted in its background colour; outside it is the black root window.
    xs, ys = [], []
    for y in range(0, h, 2):
        for x in range(0, w, 2):
            if px[x, y] == BG:
                xs.append(x)
                ys.append(y)
    if not xs:
        return fail(prefix, "terminal background not found in the screenshot")
    ox, oy = min(xs), min(ys)

    m = re.search(r"\[6;(\d+);(\d+)t", open(prefix + ".cell").read())
    if m:
        ch, cw = int(m.group(1)), int(m.group(2))
        cell_source = "CSI 16 t"
    else:
        cw, ch = (max(xs) - ox + 1) / COLS, (max(ys) - oy + 1) / ROWS
        cell_source = "estimated from window size"

    def kind(x, y):
        r, g, b = px[x, y]
        for name, (_, match) in PICTURES.items():
            if match(r, g, b):
                return name
        return "text" if max(abs(r - BG[0]), abs(g - BG[1]), abs(b - BG[2])) > 40 else None

    text_rows = [False] * ROWS
    junk = []
    found = {}
    for y in range(oy, min(h, oy + int(ROWS * ch))):
        row = int((y - oy) // ch)
        for x in range(ox, min(w, ox + int(COLS * cw))):
            k = kind(x, y)
            if k == "text":
                col = (x - ox) / cw
                if col < TEXT_LIMIT_COLS:
                    text_rows[row] = True
                elif col < COLS - EDGE_COLS:
                    junk.append(row)
            elif k:
                b = found.setdefault(k, [x, y, x, y, 0])
                b[0], b[1] = min(b[0], x), min(b[1], y)
                b[2], b[3] = max(b[2], x), max(b[3], y)
                b[4] += 1

    draw = ImageDraw.Draw(img)
    results = []
    ok = True
    for name in ON_SCREEN[fixture]:
        (sw, sh), _ = PICTURES[name]
        cols, rows, pw, ph = fit(sw, sh, COLS - INDENT, max(min(24, ROWS - 1), ROWS - 5), sized_for)
        r = {"picture": name, "reserved_cells": [cols, rows], "pixels_sent": [pw, ph]}
        b = found.get(name)
        if not b or b[4] < 50:
            r["problems"] = ["picture not drawn"]
            results.append(r)
            ok = False
            continue
        dw, dh = b[2] - b[0] + 1, b[3] - b[1] + 1
        top_row = int((b[1] - oy + 1) // ch)
        left_col = (b[0] - ox) / cw
        r.update(drawn_px=[dw, dh], drawn_cells=[round(dw / cw, 2), round(dh / ch, 2)],
                 top_row=top_row, left_col=round(left_col, 2),
                 aspect_drawn=round(dw / dh, 3), aspect_source=round(sw / sh, 3))
        problems = []
        if abs(left_col - INDENT) > 0.5:
            problems.append(f"starts at column {left_col:.1f}, not {INDENT}")
        if dh > rows * ch + 1:
            problems.append(f"{dh}px tall overflows its {rows}-row block ({rows * ch}px)")
        if dw > cols * cw + 1:
            problems.append(f"{dw}px wide overflows its {cols}-column block ({cols * cw}px)")
        # Cell counts round up, so a picture stretched to its block may be up to a cell wider or taller.
        if not (dw - cw) / (dh + ch) <= sw / sh <= (dw + cw) / max(1, dh - ch):
            problems.append(f"aspect {dw / dh:.2f}, source {sw / sh:.2f}")
        inside = [i for i in range(top_row, min(ROWS, top_row + rows)) if text_rows[i]]
        if inside:
            problems.append(f"text inside the reserved block on rows {inside}")
        caption = top_row + rows
        if caption < ROWS and not text_rows[caption]:
            below = next((i for i in range(top_row, ROWS) if text_rows[i]), None)
            problems.append(f"no caption on row {caption} (next text on row {below})")
        r["problems"] = problems
        ok &= not problems
        results.append(r)
        bx, by = ox + INDENT * cw, oy + top_row * ch
        draw.rectangle([bx - 1, by - 1, bx + cols * cw, by + rows * ch], outline=(255, 0, 0))
        draw.rectangle([b[0] - 2, b[1] - 2, b[2] + 2, b[3] + 2], outline=(255, 255, 0))

    if junk:
        ok = False
        results.append({"picture": None, "problems": [f"text past column {TEXT_LIMIT_COLS} on rows {sorted(set(junk))}"]})
    img.save(prefix + ".annotated.png")

    summary = {"cell_px": [cw, ch], "cell_source": cell_source, "mdterm_cell": list(sized_for), "env": env,
               "text_rows": [i for i, t in enumerate(text_rows) if t], "pictures": results, "ok": ok}
    json.dump(summary, open(prefix + ".json", "w"), indent=2)

    label = prefix.rsplit("/", 1)[-1]
    for r in results:
        what = r["picture"] or "screen"
        detail = "; ".join(r["problems"]) or (
            f"{r['drawn_px'][0]}x{r['drawn_px'][1]}px in {r['reserved_cells'][0]}x{r['reserved_cells'][1]} cells")
        print(f"{'FAIL' if r['problems'] else 'ok  '} {label} {what}: {detail}  [cell {cw}x{ch}]")
    return 0 if ok else 1


def fail(prefix, message):
    print(f"FAIL {prefix.rsplit('/', 1)[-1]}: {message}")
    return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1], sys.argv[2]))
