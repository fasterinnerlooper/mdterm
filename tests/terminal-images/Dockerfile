# Real terminal emulators, run headless, for checking mdterm's native image output.
# X11 terminals draw into Xvfb; foot (Wayland-only) draws into a headless sway.
FROM archlinux@sha256:2c5ac1ad1892a11f26b77c0de62d15556ab4b11e97c166db9706f13e35ab77a7
# Packages from one day's Arch snapshot, so a rebuild gets the same terminal versions.
ARG ARCH_SNAPSHOT=2026/12/06
# archive.archlinux.org throttles: a transfer can drop below pacman's 1 byte/s limit and abort the
# whole transaction. No speed limit, two downloads at a time, and a few retries (files already
# downloaded stay in the cache, so each attempt resumes where the last one stopped).
RUN echo "Server = https://archive.archlinux.org/repos/${ARCH_SNAPSHOT}/\$repo/os/\$arch" > /etc/pacman.d/mirrorlist \
 && sed -i -e 's/^#\?ParallelDownloads.*/ParallelDownloads = 2/' -e '/^\[options\]/a DisableDownloadTimeout' /etc/pacman.conf \
 && for attempt in 1 2 3 4 5; do \
      pacman -Syyu --noconfirm --needed \
        xorg-server-xvfb xorg-xwininfo xdotool imagemagick \
        xterm kitty wezterm ghostty foot sway grim \
        ttf-dejavu mesa libsixel python python-pillow libcap && break; \
      [ "$attempt" = 5 ] && exit 1; \
      echo "pacman attempt $attempt failed; retrying" >&2; sleep $((attempt * 20)); \
    done \
 && pacman -Scc --noconfirm \
 # sway ships with cap_sys_nice, which an unprivileged container refuses to exec.
 && setcap -r /usr/bin/sway
