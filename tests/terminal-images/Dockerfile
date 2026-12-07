# Real terminal emulators, run headless, for checking mdterm's native image output.
# X11 terminals draw into Xvfb; foot (Wayland-only) draws into a headless sway.
FROM archlinux@sha256:2c5ac1ad1892a11f26b77c0de62d15556ab4b11e97c166db9706f13e35ab77a7
# Packages from one day's Arch snapshot, so a rebuild gets the same terminal versions.
ARG ARCH_SNAPSHOT=2026/12/06
RUN echo "Server = https://archive.archlinux.org/repos/${ARCH_SNAPSHOT}/\$repo/os/\$arch" > /etc/pacman.d/mirrorlist \
 && pacman -Syyu --noconfirm --needed \
      xorg-server-xvfb xorg-xwininfo xdotool imagemagick \
      xterm kitty wezterm ghostty foot sway grim \
      ttf-dejavu mesa libsixel python python-pillow libcap \
 && pacman -Scc --noconfirm \
 # sway ships with cap_sys_nice, which an unprivileged container refuses to exec.
 && setcap -r /usr/bin/sway
