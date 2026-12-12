"""Decodes every graphics sequence in a capture of mdterm's output with reference decoders.

Usage: decode.py <capture file> <protocol>
Checks the framing ImageParagraphRenderer writes around each picture (newlines, CSI n A, ESC 7,
sequence, ESC 8, CSI n B, CR), then the payload: Kitty chunks and pixels, iTerm2 size and file
bytes, Sixel through libsixel's sixel2png. Prints one line per picture.
"""
import base64
import re
import subprocess
import sys
import tempfile
import zlib

from PIL import Image

FRAME = re.compile(rb"((?:\r?\n)+)\x1b\[(\d+)A {2}\x1b7(.*?)\x1b8\x1b\[(\d+)B\r", re.S)


def kitty(seq):
    chunks = re.findall(rb"\x1b_G([^;]*);([^\x1b]*)\x1b\\", seq)
    if not chunks or b"".join(re.findall(rb"\x1b_G[^\x1b]*\x1b\\", seq)) != seq:
        return None, ["not a run of Kitty APC chunks"]
    problems = []
    control = dict(kv.split(b"=") for kv in chunks[0][0].split(b","))
    for i, (ctl, data) in enumerate(chunks):
        if len(data) > 4096:
            problems.append(f"chunk {i} carries {len(data)} bytes (max 4096)")
        more = dict(kv.split(b"=") for kv in ctl.split(b",") if kv).get(b"m", b"0")
        if more != (b"0" if i == len(chunks) - 1 else b"1"):
            problems.append(f"chunk {i} has m={more.decode()}")
    payload = base64.b64decode(b"".join(d for _, d in chunks))
    if control.get(b"o") == b"z":
        payload = zlib.decompress(payload)
    if control[b"f"] == b"100":
        with tempfile.NamedTemporaryFile(suffix=".png") as f:
            f.write(payload)
            f.flush()
            size = Image.open(f.name).size
    else:
        size = (int(control[b"s"]), int(control[b"v"]))
        if len(payload) != size[0] * size[1] * 4:
            problems.append(f"{len(payload)} RGBA bytes for {size[0]}x{size[1]}")
    cells = (int(control[b"c"]), int(control[b"r"]))
    return (size, cells), problems


def iterm(seq):
    m = re.fullmatch(rb"\x1b\]1337;File=([^:]*):([A-Za-z0-9+/=]*)\x07", seq, re.S)
    if not m:
        return None, ["not one OSC 1337 File sequence"]
    args = dict(kv.split(b"=") for kv in m.group(1).split(b";"))
    data = base64.b64decode(m.group(2))
    problems = [] if int(args[b"size"]) == len(data) else [f"size={args[b'size'].decode()} but {len(data)} bytes"]
    with tempfile.NamedTemporaryFile() as f:
        f.write(data)
        f.flush()
        size = Image.open(f.name).size
    return (size, (int(args[b"width"]), int(args[b"height"]))), problems


def sixel(seq):
    if not (seq.startswith(b"\x1bP") and seq.endswith(b"\x1b\\")):
        return None, ["not one DCS sequence"]
    with tempfile.NamedTemporaryFile(suffix=".six") as src, tempfile.NamedTemporaryFile(suffix=".png") as dst:
        src.write(seq)
        src.flush()
        run = subprocess.run(["sixel2png", "-i", src.name, "-o", dst.name], capture_output=True, text=True)
        if run.returncode:
            return None, [f"sixel2png failed: {run.stderr.strip()}"]
        size = Image.open(dst.name).size
    declared = re.match(rb'\x1bP[0-9;]*q"1;1;(\d+);(\d+)', seq)
    problems = [] if declared and (int(declared[1]), int(declared[2])) == size else [f"raster attributes disagree with decoded {size}"]
    return (size, None), problems


def main(path, protocol):
    data = open(path, "rb").read()
    decode = {"kitty": kitty, "iterm": iterm, "sixel": sixel}[protocol]
    frames = list(FRAME.finditer(data))
    ok = bool(frames)
    if not frames:
        print(f"FAIL {protocol}: no framed picture in {path}")
    for i, m in enumerate(frames):
        newlines, up, down = m.group(1).count(b"\n"), int(m.group(2)), int(m.group(4))
        # The run of newlines also holds the blank line before the picture's paragraph.
        problems = [] if newlines >= up == down else [f"{newlines} newlines, up {up}, down {down}"]
        try:
            result, more = decode(m.group(3))
        except Exception as e:  # a payload that doesn't decode is the finding, not a crash
            result, more = None, [f"{type(e).__name__}: {e}"]
        problems += more
        if result and result[1] and result[1][1] != up:
            problems.append(f"sequence asks for {result[1][1]} rows, {up} reserved")
        ok &= not problems
        size = f"{result[0][0]}x{result[0][1]}px" if result else "?"
        print(f"{'FAIL' if problems else 'ok  '} {protocol} picture {i}: {size}, {up} rows reserved"
              + (f": {'; '.join(problems)}" if problems else ""))
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1], sys.argv[2]))
