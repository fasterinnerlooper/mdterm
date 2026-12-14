#!/bin/bash
# Draws each fixture in each terminal, screenshots it and checks the pixels.
# Runs inside the mdterm-termimg container: /mdterm holds a linux-x64 mdterm, /out gets the evidence.
# Usage: run.sh [case-name ...]   (default: every case)
set -u
here=$(cd "$(dirname "$0")" && pwd)
out=/out
work=/tmp/work
mkdir -p "$out" "$work"
cp "$here"/fixtures/*.md "$work"/

# Solid colours that survive Sixel's fixed palette exactly, so the checker can find each picture.
magick -size 200x100 xc:'#ff00ff' "$work/magenta.png"   # 20x5 cells at 10x20: PNG path
magick -size 300x120 xc:'#00ffff' "$work/cyan.gif"      # 30x6 cells: decoded (RGBA) path
magick -size 60x1000 xc:'#00ff00' "$work/green.png"     # taller than the screen
magick -seed 1 -size 400x300 plasma: "$work/noise.png"   # big enough to need several Kitty chunks

COLS=100 ROWS=30
failed=0

# Byte level first: each protocol's output, captured from a pty, through reference decoders.
for p in kitty iterm sixel; do
  script -qfec "stty cols $COLS rows $ROWS; MDTERM_IMAGE_PROTOCOL=$p /mdterm/mdterm --no-pager $work/bytes.md"     --log-out "$out/bytes-$p.typescript" >/dev/null
  python3 "$here/decode.py" "$out/bytes-$p.typescript" $p || failed=1
done
[ "${1:-}" = bytes ] && exit $failed

FONT='DejaVu Sans Mono' SIZE=${FONT_SIZE:-11} BG='#202020' FG='#d0d0d0'
export XDG_RUNTIME_DIR=/tmp/xdg LIBGL_ALWAYS_SOFTWARE=1 NO_AT_BRIDGE=1
mkdir -p -m 700 "$XDG_RUNTIME_DIR"

Xvfb :99 -screen 0 1400x1000x24 -br -nolisten tcp >/dev/null 2>&1 &
export DISPLAY=:99
sleep 1

cat > "$work/wezterm.lua" <<EOF
local wezterm = require 'wezterm'
return {
  front_end = 'Software', initial_cols = $COLS, initial_rows = $ROWS,
  font = wezterm.font('$FONT'), font_size = $SIZE,
  enable_kitty_graphics = os.getenv('WEZ_KITTY') == '1',
  enable_tab_bar = false, window_decorations = 'NONE', check_for_updates = false,
  window_padding = { left = 0, right = 0, top = 0, bottom = 0 },
  colors = { background = '$BG', foreground = '$FG' },
}
EOF

# Each launcher starts a terminal running inside.sh; $1 fixture, $2 record prefix.
inner() { echo "$here/inside.sh $work/$1 $2"; }
launch_xterm() {
  xterm -ti vt340 -geometry ${COLS}x${ROWS}+0+0 -fa "$FONT" -fs $SIZE -bg "$BG" -fg "$FG" \
    -xrm 'XTerm*numColorRegisters: 256' -xrm 'XTerm*maxGraphicSize: 2000x2000' \
    -e sh -c "$(inner "$1" "$2")" 2>>"$work/term.log" &
}
launch_kitty() {
  kitty --config NONE -o linux_display_server=x11 -o font_family="$FONT" -o font_size=$SIZE \
    -o initial_window_width=${COLS}c -o initial_window_height=${ROWS}c -o remember_window_size=no \
    -o window_padding_width=0 -o background="$BG" -o foreground="$FG" \
    sh -c "$(inner "$1" "$2")" 2>>"$work/term.log" &
}
launch_wezterm() {
  wezterm --config-file "$work/wezterm.lua" start --always-new-process -- sh -c "$(inner "$1" "$2")" 2>>"$work/term.log" &
}
launch_ghostty() {
  ghostty --config-default-files=false --gtk-single-instance=false --window-decoration=false \
    --window-width=$COLS --window-height=$ROWS --window-padding-x=0 --window-padding-y=0 \
    --font-family="$FONT" --font-size=$SIZE --background="$BG" --foreground="$FG" \
    -e sh -c "$(inner "$1" "$2")" 2>>"$work/term.log" &
}
launch_foot() {
  # foot speaks Wayland only: give it a headless sway of its own.
  cat > "$work/sway.cfg" <<EOF
output HEADLESS-1 resolution 1400x1000 bg #000000 solid_color
default_border none
for_window [app_id="foot"] floating enable, move position 0 0
exec foot --window-size-chars=${COLS}x${ROWS} --font="$FONT:size=$SIZE" -o colors-dark.background=${BG#\#} -o colors-dark.foreground=${FG#\#} -o pad=0x0 sh -c "$(inner "$1" "$2")"
EOF
  WLR_BACKENDS=headless WLR_RENDERER=pixman WLR_LIBINPUT_NO_DEVICES=1 WAYLAND_DISPLAY= \
    sway -c "$work/sway.cfg" >"$work/sway.log" 2>&1 &
}

# name | launcher | protocol override (empty = mdterm's own detection) | extra env
CASES=(
  "kitty|kitty||"
  "ghostty|ghostty||"
  "wezterm-iterm|wezterm||"
  "wezterm-kitty|wezterm|kitty|WEZ_KITTY=1"
  "wezterm-sixel|wezterm|sixel|"
  "xterm-sixel|xterm|sixel|"
  "foot-sixel|foot|sixel|"
)
FIXTURES=(short scroll tall)
screenshot() { # $1 launcher, $2 png
  if [ "$1" = foot ]; then
    WAYLAND_DISPLAY=$(ls "$XDG_RUNTIME_DIR" | grep -m1 '^wayland-[0-9]*$') grim "$2"
  else
    import -window root "$2"
  fi
}

for c in "${CASES[@]}"; do
  IFS='|' read -r name launcher proto extra <<<"$c"
  [ $# -gt 0 ] && [[ " $* " != *" $name "* ]] && continue
  for f in "${FIXTURES[@]}"; do
    rec="$out/$name-$f"
    rm -f "$rec".*
    (
      export MDTERM_IMAGE_PROTOCOL=$proto
      [ -n "$extra" ] && export "$extra"
      [ -z "$proto" ] && unset MDTERM_IMAGE_PROTOCOL
      "launch_$launcher" "$f.md" "$rec"
    )
    # Wait for mdterm to finish inside the terminal, then let it paint.
    for _ in $(seq 1 60); do [ -f "$rec.exit" ] && break; sleep 0.5; done
    sleep 2
    screenshot "$launcher" "$rec.png"
    pkill -f "inside.sh" ; pkill -x "$launcher" ; pkill -x sway ; pkill -f wezterm-gui ; sleep 1
    if [ ! -f "$rec.exit" ]; then
      echo "FAIL $name-$f: mdterm never finished (terminal did not start?)"; failed=1; continue
    fi
    python3 "$here/check.py" "$rec" "$f" || failed=1
  done
done
exit $failed
