"""Draws a pink and a blue Friendship Ring (16x16 each) plus 8x previews.

    python tools/make_ring_variants.py            # previews only (tools/*.png)
    python tools/make_ring_variants.py --install  # also writes Assets/PromiseRings/Art/

Pure standard library. Tweak PALETTES / the shapes below and re-run.
"""
import struct
import sys
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "Assets" / "PromiseRings" / "Art"
SIZE = 16

# key: O outline, L band light, M band mid, K band dark (back/inside), H highlight,
#      G gem, g gem shade.  The band is the pearl white from the original icon.
BAND = {
    "O": (74, 52, 82, 255),     # outline (soft dark plum)
    "L": (246, 240, 238, 255),  # pearl
    "M": (205, 190, 204, 255),  # pearl shade
    "K": (165, 145, 168, 255),  # pearl deep shade
    "H": (255, 255, 255, 255),  # highlight
}
PALETTES = {
    "Pink": {**BAND, "G": (255, 112, 166, 255), "g": (200, 58, 116, 255)},
    "Blue": {**BAND, "G": (110, 190, 255, 255), "g": (48, 110, 196, 255)},
}

def draw():
    grid = [[None] * SIZE for _ in range(SIZE)]

    # Band: thin ellipse seen at a tilt, big hole in the middle.
    cx, cy = 7.5, 9.5
    for y in range(SIZE):
        for x in range(SIZE):
            dx, dy = x - cx, y - cy
            outer = (dx / 6.6) ** 2 + (dy / 4.3) ** 2
            inner = (dx / 4.9) ** 2 + (dy / 2.6) ** 2
            if outer <= 1.0 and inner > 1.0:
                if dy < -1.0:
                    grid[y][x] = "M"   # back of the band, in shadow
                elif dy > 2.4:
                    grid[y][x] = "M"   # underside
                else:
                    grid[y][x] = "L"   # front, catching light
    for (x, y) in [(1, 9), (1, 10), (2, 11)]:
        if grid[y][x]:
            grid[y][x] = "H"           # shine on the front-left

    # Heart gem set on top of the band.
    heart = [
        "XX..XX",
        "XXXXXX",
        "XXXXXX",
        ".XXXX.",
        "..XX..",
    ]
    ox, oy = 5, 2   # 6 wide at x=5..10: exactly centred on the 16-wide band; point rests on it
    for j, row in enumerate(heart):
        for i, ch in enumerate(row):
            if ch == "X":
                grid[oy + j][ox + i] = "g" if (j >= 3 or i == len(row) - 1) else "G"
    grid[oy + 1][ox + 1] = "H"         # sparkle
    # Outline the gem where it overlaps the band, so it reads as sitting on top.
    gem = {(ox + i, oy + j) for j, row in enumerate(heart) for i, ch in enumerate(row) if ch == "X"}
    for (x, y) in gem:
        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (x + a, y + b)
            if n not in gem and 0 <= n[0] < SIZE and 0 <= n[1] < SIZE and grid[n[1]][n[0]]:
                grid[n[1]][n[0]] = "O"

    # 1px outline around everything.
    filled = {(x, y) for y in range(SIZE) for x in range(SIZE) if grid[y][x]}
    for y in range(SIZE):
        for x in range(SIZE):
            if grid[y][x] is None and any((x + a, y + b) in filled
                                          for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                grid[y][x] = "O"
    return grid


def write_png(path, rows, w, h):
    raw = bytearray()
    for y in range(h):
        raw.append(0)
        for x in range(w):
            raw.extend(rows[y][x])
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(png)


def colorize(grid, pal):
    return [[pal[c] if c else (0, 0, 0, 0) for c in row] for row in grid]


def scale(pixels, s):
    return [[pixels[y // s][x // s] for x in range(len(pixels[0]) * s)] for y in range(len(pixels) * s)]


grid = draw()
install = "--install" in sys.argv
side_by_side = [[] for _ in range(SIZE)]
gap = [(0, 0, 0, 0)] * 2
for name, pal in PALETTES.items():
    px = colorize(grid, pal)
    write_png(ROOT / "tools" / f"FriendshipRing{name}_preview_8x.png", scale(px, 8), SIZE * 8, SIZE * 8)
    if install:
        write_png(ART / f"FriendshipRing{name}.png", px, SIZE, SIZE)
    for y in range(SIZE):
        side_by_side[y] += px[y] + gap
w = len(side_by_side[0])
write_png(ROOT / "tools" / "FriendshipRings_pair_8x.png", scale(side_by_side, 8), w * 8, SIZE * 8)

for row in grid:
    print("".join(c or "." for c in row))
print("installed into Assets" if install else "previews written to tools/")
