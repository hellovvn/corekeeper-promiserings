"""Generates the Friendship Ring icon (16x16) plus an 8x preview.

Pure standard library, so it runs anywhere:  python tools/make_ring_sprite.py
Tweak the palette or the heart shapes below and re-run.
"""
import struct
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
# Retired: the mod now uses pink + blue icons from make_ring_options.py (design 21).
# This original single-ring design only writes into tools/ for reference.
OUT = ROOT / "tools" / "FriendshipRing_original.png"
PREVIEW = ROOT / "tools" / "FriendshipRing_preview_8x.png"

SIZE = 16
PAL = {
    "O": (74, 52, 82, 255),     # outline (soft dark plum, reads better than black)
    "W": (246, 240, 238, 255),  # pearl
    "S": (205, 190, 204, 255),  # pearl shade
    "D": (165, 145, 168, 255),  # pearl deep shade (inside of band)
    "H": (255, 255, 255, 255),  # highlight
    "P": (255, 112, 166, 255),  # pink gem
    "p": (200, 58, 116, 255),   # pink gem shade
    "B": (110, 190, 255, 255),  # blue gem
    "b": (48, 110, 196, 255),   # blue gem shade
}

grid = [[None] * SIZE for _ in range(SIZE)]

# --- Band: an ellipse ring seen at a slight tilt ------------------------------
cx, cy = 7.5, 10.2
for y in range(SIZE):
    for x in range(SIZE):
        dx, dy = x - cx, y - cy
        outer = (dx / 6.9) ** 2 + (dy / 4.6) ** 2
        inner = (dx / 5.0) ** 2 + (dy / 2.9) ** 2
        if outer <= 1.0 and inner > 1.0:
            if dy < -1.5:
                grid[y][x] = "S"      # far side of the band (back, a bit shaded)
            elif dy > 2.6:
                grid[y][x] = "S"      # bottom curve
            else:
                grid[y][x] = "W"
# highlight along the upper-left of the front of the band
for (x, y) in [(1, 10), (1, 11), (2, 12), (3, 13)]:
    if grid[y][x]:
        grid[y][x] = "H"

# --- Two heart gems sitting on top of the band ---------------------------------
HEART = [
    "XX.XX",
    "XXXXX",
    ".XXX.",
    "..X..",
]

def stamp_heart(ox, oy, fill, shade):
    for j, row in enumerate(HEART):
        for i, ch in enumerate(row):
            if ch == "X":
                grid[oy + j][ox + i] = shade if (j >= 2 or i == 4) else fill
    grid[oy][ox] = "H"  # tiny sparkle on each gem

stamp_heart(2, 3, "P", "p")   # pink heart on the left
stamp_heart(9, 3, "B", "b")   # blue heart on the right

# --- 1px outline around everything --------------------------------------------
filled = {(x, y) for y in range(SIZE) for x in range(SIZE) if grid[y][x]}
for y in range(SIZE):
    for x in range(SIZE):
        if grid[y][x] is None and any((x + dx, y + dy) in filled
                                      for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
            grid[y][x] = "O"


def write_png(path, pixels, scale=1):
    w, h = SIZE * scale, SIZE * scale
    raw = bytearray()
    for y in range(h):
        raw.append(0)
        for x in range(w):
            key = pixels[y // scale][x // scale]
            raw.extend(PAL[key] if key else (0, 0, 0, 0))
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(png)


write_png(OUT, grid)
write_png(PREVIEW, grid, scale=8)
for row in grid:
    print("".join(c or "." for c in row))
print(f"wrote {OUT}\nwrote {PREVIEW}")
