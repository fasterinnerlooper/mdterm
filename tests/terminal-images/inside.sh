#!/bin/sh
# Runs inside the terminal under test: record what it reports, then draw the fixture.
# $1 = fixture path, $2 = file prefix for this run's records.
fixture=$1 out=$2
# CSI 16 t: the terminal's cell size in pixels, to measure the screenshot by.
stty -echo -icanon min 0 time 10
printf '\033[16t'
reply=$(dd bs=64 count=1 2>/dev/null)
stty sane
printf '%s' "$reply" | tr -d '\033' > "$out.cell"
{ echo "TERM=$TERM"; echo "TERM_PROGRAM=$TERM_PROGRAM"; echo "KITTY_WINDOW_ID=$KITTY_WINDOW_ID";
  echo "MDTERM_IMAGE_PROTOCOL=$MDTERM_IMAGE_PROTOCOL"; echo "size=$(stty size)";
  # What mdterm sizes pictures from: TIOCGWINSZ rows, cols, x pixels, y pixels (stdin: stdout is the file here).
  echo "winsize=$(python3 -c 'import fcntl,struct,termios; print(*struct.unpack("4H", fcntl.ioctl(0, termios.TIOCGWINSZ, bytes(8))))')"; } > "$out.env"
clear
/mdterm/mdterm --no-pager "$fixture"
echo $? > "$out.exit"
exec sleep 600
