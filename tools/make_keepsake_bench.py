"""Keepsake Bench (design 6F) at the game's real size: 1 tile, like the game's own benches.

    python tools/make_keepsake_bench.py             ->  tools/KeepsakeBench_preview_8x.png
    python tools/make_keepsake_bench.py --install   ->  also writes the mod's sprites into Assets/PromiseRings/Art

Placed benches can be rotated, so the game wants four views (the SDK example workbench has
_down / _up / _side / _side2 sprites, 16 px wide). Plus a 16x16 inventory icon.
--install writes KeepsakeBench_down/_up (16x18), _side/_side2 (16x20) for the placed bench
(CoreLib's SpriteAssetSkin swaps them in) and KeepsakeBench.png (16x16 inventory icon).
The setup script (PromiseRingsSetupBuild.cs) wires them up.
"""
import struct
import sys
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent

WOOD = {"O": (40, 22, 22), "D": (68, 38, 34), "K": (98, 56, 44), "M": (128, 76, 56), "L": (156, 98, 68), "H": (186, 126, 88)}
GOLD = {"H": (255, 240, 160), "L": (255, 210, 84), "M": (232, 156, 40), "K": (166, 96, 30)}
VEL = {"L": (206, 66, 92), "M": (168, 40, 66), "K": (122, 24, 48)}
PINK = (255, 100, 168)
BLUE = (92, 174, 255)


class Sprite:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.g = [[None] * w for _ in range(h)]

    def p(self, x, y, c):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.g[y][x] = c

    def rect(self, x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.p(x, y, c)

    def outline(self, col):
        add = []
        for y in range(self.h):
            for x in range(self.w):
                if self.g[y][x] is None:
                    for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        if 0 <= x + a < self.w and 0 <= y + b < self.h and self.g[y + b][x + a] not in (None, col):
                            add.append((x, y))
                            break
        for x, y in add:
            self.g[y][x] = col

    def mirrored(self):
        m = Sprite(self.w, self.h)
        m.g = [row[::-1] for row in self.g]
        return m


def ring(s, cx, cy, gem, gem_below=False):
    """Tiny ring lying flat: a 3x3 gold diamond with the stone on one side."""
    s.p(cx - 1, cy, GOLD["L"]); s.p(cx + 1, cy, GOLD["M"])
    if gem_below:
        s.p(cx, cy - 1, GOLD["L"]); s.p(cx, cy + 1, gem)
    else:
        s.p(cx, cy - 1, gem); s.p(cx, cy + 1, GOLD["M"])


def top_surface(s, x0, y0, x1, y1, vertical=False):
    """Tabletop with gold corners, gold trim lines and the red cushion."""
    s.rect(x0, y0, x1, y1, WOOD["M"])
    s.rect(x0, y0, x1, y0, WOOD["H"])
    s.rect(x0, y1, x1, y1, WOOD["K"])
    for x, y in ((x0, y0), (x1, y0), (x0, y1 - 1), (x1, y1 - 1)):
        s.p(x, y, GOLD["L"])
    if vertical:
        s.rect(x0 + 1, y0 + 1, x0 + 1, y1 - 2, GOLD["M"])
        s.rect(x1 - 1, y0 + 1, x1 - 1, y1 - 2, GOLD["M"])
    else:
        s.rect(x0 + 1, y0 + 1, x1 - 1, y0 + 1, GOLD["M"])
        s.rect(x0 + 1, y1 - 1, x1 - 1, y1 - 1, GOLD["M"])
    cx0, cy0, cx1, cy1 = (x0 + 2, y0 + 1, x1 - 2, y1 - 2) if not vertical else (x0 + 2, y0 + 1, x1 - 2, y1 - 2)
    if not vertical:
        cy0 += 1
    s.rect(cx0, cy0, cx1, cy1, VEL["K"])
    s.rect(cx0 + 1, cy0 + 1, cx1 - 1, cy1 - 1, VEL["M"])
    s.rect(cx0 + 1, cy0 + 1, cx1 - 1, cy0 + 1, VEL["L"])
    return cx0, cy0, cx1, cy1


def down(legs=2, strip=True):
    """Front view (the default placement)."""
    h = 1 + 11 + 2 + (1 if strip else 0) + legs + 1
    s = Sprite(16, h)
    cx0, cy0, cx1, cy1 = top_surface(s, 1, 1, 14, 11)
    ring(s, 5, 6, PINK); ring(s, 10, 6, BLUE)                   # side by side, centred
    y = 12
    s.rect(1, y, 14, y + 1, WOOD["K"])                         # front strip with drawers
    s.rect(1, y, 14, y, WOOD["M"])
    s.rect(2, y + 1, 6, y + 1, WOOD["D"]); s.rect(9, y + 1, 13, y + 1, WOOD["D"])
    s.p(4, y + 1, GOLD["L"]); s.p(11, y + 1, GOLD["L"])
    y += 2
    if strip:
        s.rect(1, y, 14, y, GOLD["K"])
        y += 1
    for lx in (1, 12):
        s.rect(lx, y, lx + 2, y + legs - 1, WOOD["D"])
        s.rect(lx, y, lx, y + legs - 1, WOOD["K"])
    s.outline(WOOD["O"])
    return s


def up():
    """Back view: same top turned around, plain back panel, no drawers."""
    s = Sprite(16, 18)
    cx0, cy0, cx1, cy1 = top_surface(s, 1, 1, 14, 11)
    ring(s, 10, 6, PINK, gem_below=True); ring(s, 5, 6, BLUE, gem_below=True)
    s.rect(1, 12, 14, 13, WOOD["K"])
    s.rect(1, 12, 14, 12, WOOD["M"])
    s.rect(1, 14, 14, 14, GOLD["K"])
    for lx in (1, 12):
        s.rect(lx, 15, lx + 2, 16, WOOD["D"])
        s.rect(lx, 15, lx, 16, WOOD["K"])
    s.outline(WOOD["O"])
    return s


def side():
    """Turned 90 degrees: the long side runs up the screen, drawers face left."""
    s = Sprite(16, 20)
    cx0, cy0, cx1, cy1 = top_surface(s, 3, 1, 12, 14, vertical=True)
    for cy, gem in ((5, PINK), (9, BLUE)):                    # rings one above the other, centred
        s.p(7, cy - 1, GOLD["L"]); s.p(6, cy, gem); s.p(8, cy, GOLD["M"]); s.p(7, cy + 1, GOLD["M"])
    s.rect(3, 15, 12, 16, WOOD["K"])                           # short end of the bench
    s.rect(3, 15, 12, 15, WOOD["M"])
    s.rect(3, 17, 12, 17, GOLD["K"])
    for y in (4, 10):                                          # drawer handles on the left edge
        s.p(2, y, GOLD["L"])
    for lx in (3, 10):
        s.rect(lx, 18, lx + 2, 18, WOOD["D"])
        s.p(lx, 18, WOOD["K"])
    s.outline(WOOD["O"])
    return s


def icon():
    """16x16 inventory icon: the front view, a little squashed (shorter legs, no gold strip)."""
    return down(legs=1, strip=False)


def to_rgba(s):
    return [[(*c, 255) if c else (0, 0, 0, 0) for c in row] for row in s.g]


def write_png(path, rows):
    h, w = len(rows), len(rows[0])
    raw = bytearray()
    for row in rows:
        raw.append(0)
        for p in row:
            raw.extend(p)
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")
    path.write_bytes(png)


def blend(bg, c, a):
    return tuple(round(c[i] * a + bg[i] * (1 - a)) for i in range(3))


def preview(path, scale=8):
    """Four placed views on a 3x2-tile floor each, then the icon in an inventory slot."""
    BG = (34, 30, 40)
    FLOOR = ((86, 70, 62), (78, 63, 56))
    views = [down(), up(), side(), side().mirrored()]
    cell_w, cell_h, pad = 16 * 2, 16 * 2, 4
    W = pad + len(views) * (cell_w + pad) + 24 + pad
    H = pad + cell_h + pad
    img = [[BG] * W for _ in range(H)]
    for n, v in enumerate(views):
        ox = pad + n * (cell_w + pad)
        for y in range(cell_h):
            for x in range(cell_w):
                img[pad + y][ox + x] = FLOOR[((x // 16) + (y // 16)) % 2]
        # bench sits on the bottom-left floor tile, sprite bottom on the tile's bottom edge
        bx, by = ox + 8, pad + cell_h - 4 - v.h
        for x in range(v.w):                                   # contact shadow
            for y in (v.h - 1, v.h):
                if 0 < x < v.w - 1:
                    img[by + y][bx + x] = blend(img[by + y][bx + x], (0, 0, 0), 0.35)
        for y in range(v.h):
            for x in range(v.w):
                if v.g[y][x]:
                    img[by + y][bx + x] = v.g[y][x]
    # inventory slot with the icon
    sx, sy = pad + len(views) * (cell_w + pad), pad + 6
    for y in range(20):
        for x in range(20):
            edge = x in (0, 19) or y in (0, 19)
            img[sy + y][sx + x] = (92, 78, 66) if edge else (58, 48, 44)
    ic = icon()
    for y in range(ic.h):
        for x in range(ic.w):
            if ic.g[y][x]:
                img[sy + 2 + y][sx + 2 + x] = ic.g[y][x]
    big = [[(*img[y // scale][x // scale], 255) for x in range(W * scale)] for y in range(H * scale)]
    write_png(path, big)
    print("wrote", path)


preview(ROOT / "tools" / "KeepsakeBench_preview_8x.png")
if "--install" in sys.argv:
    art = ROOT / "Assets" / "PromiseRings" / "Art"
    for name, s in (("KeepsakeBench_down", down()), ("KeepsakeBench_up", up()), ("KeepsakeBench_side", side()),
                    ("KeepsakeBench_side2", side().mirrored()), ("KeepsakeBench", icon())):
        write_png(art / f"{name}.png", to_rgba(s))
        print("wrote", art / f"{name}.png")
