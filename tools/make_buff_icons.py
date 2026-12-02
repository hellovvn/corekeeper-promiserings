"""Kindred Spirits buff icon designs (16x16, and 14x14 from round 3 on).

    python tools/make_buff_icons.py            ->  tools/KindredSpirits_options_8x.png
                                                   tools/KindredSpirits_options2_8x.png (two-heart variants)
    python tools/make_buff_icons.py --install  ->  Assets/PromiseRings/Art/KindredSpirits.png (the chosen one)

Each design is shown large (8x) and at a near in-game size (3x) on a buff-slot
background.
"""
import struct
import sys
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SIZE = 16

PAL = {
    "O": (74, 32, 58),      # outline
    "P": (255, 112, 166),   # pink
    "p": (200, 58, 116),    # pink shade
    "Q": (255, 196, 222),   # pink light
    "B": (110, 190, 255),   # blue
    "b": (48, 110, 196),    # blue shade
    "C": (196, 228, 255),   # blue light
    "W": (255, 255, 255),   # white
    "L": (246, 240, 238),   # band light
    "M": (205, 190, 204),   # band mid
    "U": (228, 204, 252),   # purple light
    "V": (184, 128, 232),   # purple
    "v": (124, 76, 178),    # purple shade
}

HEART11 = [
    ".XXX...XXX.",
    "XXXXX.XXXXX",
    "XXXXXXXXXXX",
    "XXXXXXXXXXX",
    "XXXXXXXXXXX",
    ".XXXXXXXXX.",
    "..XXXXXXX..",
    "...XXXXX...",
    "....XXX....",
    ".....X.....",
]
HEART9 = [
    ".XX...XX.",
    "XXXX.XXXX",
    "XXXXXXXXX",
    "XXXXXXXXX",
    ".XXXXXXX.",
    "..XXXXX..",
    "...XXX...",
    "....X....",
]
HEART7 = [
    ".XX.XX.",
    "XXXXXXX",
    "XXXXXXX",
    ".XXXXX.",
    "..XXX..",
    "...X...",
]
PLUS5 = ["..X..", "..X..", "XXXXX", "..X..", "..X.."]
PLUS3 = [".X.", "XXX", ".X."]
PINK = ("Q", "P", "p")
BLUE = ("C", "B", "b")


def heart(shape, ox, oy, light, mid, dark):
    px, h, w = {}, len(shape), len(shape[0])
    for j, row in enumerate(shape):
        for i, ch in enumerate(row):
            if ch != "X":
                continue
            # shade the lower-right edge, keep a light spot top-left
            edge = j >= h - 3 and (i >= w // 2 or j >= h - 2)
            px[(ox + i, oy + j)] = dark if (edge or (i == w - 1)) else mid
    px[(ox + 1, oy + 1)] = light
    px[(ox + 2, oy + 1)] = light
    px[(ox + 1, oy + 2)] = light
    return px


def shape_px(shape, ox, oy, key):
    return {(ox + i, oy + j): key for j, row in enumerate(shape) for i, ch in enumerate(row) if ch == "X"}


def band(cx, cy, ro, rio, ri, rii, light, mid):
    px = {}
    for y in range(SIZE):
        for x in range(SIZE):
            dx, dy = x - cx, y - cy
            if (dx / ro) ** 2 + (dy / rio) ** 2 <= 1 and (dx / ri) ** 2 + (dy / rii) ** 2 > 1:
                px[(x, y)] = mid if dy > rii - 0.5 or dx > ri - 0.5 else light
    return px


def stamp(grid, layer):
    """Draw a layer with a 1px outline on empty or foreign cells."""
    for (x, y) in layer:
        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (x + a, y + b)
            if n not in layer and 0 <= n[0] < SIZE and 0 <= n[1] < SIZE:
                grid[n[1]][n[0]] = "O"
    for (x, y), k in layer.items():
        grid[y][x] = k


def overlay(grid, layer):
    """Draw without outline (details on top of a shape)."""
    for (x, y), k in layer.items():
        grid[y][x] = k


def new():
    return [[None] * SIZE for _ in range(SIZE)]


# ---- round 1 -----------------------------------------------------------------------

def d_heart_plus():
    g = new()
    stamp(g, heart(HEART11, 2, 3, *PINK))
    overlay(g, shape_px(PLUS5, 5, 5, "W"))
    return g, "Heart + plus"


def d_two_hearts():
    g = new()
    stamp(g, heart(HEART9, 6, 6, *BLUE))
    stamp(g, heart(HEART9, 1, 2, *PINK))
    return g, "Two hearts"


def d_linked_rings():
    g = new()
    left = band(5.0, 8.0, 4.4, 4.4, 2.5, 2.5, "Q", "P")
    right = band(10.5, 8.0, 4.4, 4.4, 2.5, 2.5, "C", "B")
    stamp(g, left)
    stamp(g, right)
    # the left ring passes over the right one at the top, so they read as linked
    top = {k: v for k, v in left.items() if k[1] <= 6 and k[0] >= 6}
    for (x, y) in top:
        for a in (-1, 1):
            n = (x + a, y)
            if n not in left and n in right:
                g[y][n[0]] = "O"
    overlay(g, top)
    return g, "Linked rings"


def d_mending():
    g = new()
    stamp(g, heart(HEART11, 1, 5, *PINK))
    stamp(g, shape_px(PLUS3, 12, 1, "W"))
    stamp(g, shape_px(PLUS3, 8, 1, "Q"))
    return g, "Mending heart"


def d_half_hearts():
    g = new()
    px = heart(HEART11, 2, 3, *PINK)
    for (x, y), k in list(px.items()):
        if x >= 8:  # right half blue
            px[(x, y)] = {"Q": "C", "P": "B", "p": "b"}[k]
    stamp(g, px)
    overlay(g, shape_px(PLUS5, 5, 5, "W"))
    return g, "Pink + blue heart"


def d_ring_heart():
    g = new()
    stamp(g, band(7.5, 10.0, 6.0, 4.2, 4.2, 2.4, "L", "M"))
    stamp(g, heart(HEART9, 3, 0, *PINK))
    overlay(g, shape_px(PLUS3, 6, 2, "W"))
    return g, "Ring + heart"


DESIGNS = [d_heart_plus, d_two_hearts, d_linked_rings, d_mending, d_half_hearts, d_ring_heart]

# ---- round 2: variations on "two hearts" --------------------------------------------

def r2_blue_front():
    g = new()
    stamp(g, heart(HEART9, 1, 2, *PINK))
    stamp(g, heart(HEART9, 6, 6, *BLUE))
    return g, "Blue in front"


def r2_side_by_side():
    g = new()
    stamp(g, heart(HEART9, 7, 4, *BLUE))
    stamp(g, heart(HEART9, 0, 4, *PINK))
    return g, "Side by side"


def r2_small_sparkle():
    g = new()
    stamp(g, heart(HEART7, 8, 8, *BLUE))
    stamp(g, heart(HEART7, 1, 3, *PINK))
    stamp(g, shape_px(PLUS3, 11, 2, "W"))
    stamp(g, shape_px(PLUS3, 2, 11, "W"))
    return g, "Small + sparkles"


def r2_healing():
    g = new()
    stamp(g, heart(HEART9, 6, 6, *BLUE))
    stamp(g, heart(HEART9, 1, 2, *PINK))
    overlay(g, shape_px(PLUS3, 3, 4, "W"))
    return g, "With healing plus"


def r2_blend():
    g = new()
    a = heart(HEART9, 1, 3, *PINK)
    b = heart(HEART9, 6, 5, *BLUE)
    both = {**a, **b}
    for k in set(a) & set(b):
        both[k] = {"Q": "U", "P": "V", "p": "v", "C": "U", "B": "V", "b": "v"}[b[k]]
    stamp(g, both)
    return g, "Overlap turns purple"


def r2_big_small():
    g = new()
    stamp(g, heart(HEART11, 0, 1, *PINK))
    stamp(g, heart(HEART7, 9, 9, *BLUE))
    return g, "Big + small"


def r2_string():
    g = new()
    stamp(g, heart(HEART7, 0, 2, *PINK))
    stamp(g, heart(HEART7, 9, 8, *BLUE))
    # a thread joining them
    overlay(g, {(6, 7): "p", (7, 8): "p", (7, 9): "p", (8, 10): "p"})
    return g, "Tied by a thread"


def r2_stacked():
    g = new()
    stamp(g, heart(HEART9, 6, 1, *BLUE))
    stamp(g, heart(HEART9, 1, 7, *PINK))
    stamp(g, shape_px(PLUS3, 1, 1, "Q"))
    return g, "Rising + sparkle"


DESIGNS2 = [r2_blue_front, r2_side_by_side, r2_small_sparkle, r2_healing,
            r2_blend, r2_big_small, r2_string, r2_stacked]

# Earlier pick: r2_blue_front (round 2, design 1, 16x16).

# ---- round 3: "Blue in front" redrawn at 14x14, the game's buff icon size --------------

HEART8 = [
    ".XX..XX.",
    "XXXXXXXX",
    "XXXXXXXX",
    ".XXXXXX.",
    "..XXXX..",
    "...XX...",
]


def r3_closer():
    g = new()
    stamp(g, heart(HEART9, 1, 1, *PINK))
    stamp(g, heart(HEART9, 4, 4, *BLUE))
    return g, "Same hearts, closer"


def r3_medium():
    g = new()
    stamp(g, heart(HEART8, 1, 1, *PINK))
    stamp(g, heart(HEART8, 5, 6, *BLUE))
    return g, "Medium hearts"


def r3_small():
    g = new()
    stamp(g, heart(HEART7, 1, 1, *PINK))
    stamp(g, heart(HEART7, 6, 7, *BLUE))
    return g, "Small hearts, more space"


DESIGNS3 = [r3_closer, r3_medium, r3_small]
SIZE3 = 14

CHOSEN = r3_small  # the user's pick (round 3, design 3, 14x14)

# ---- output ------------------------------------------------------------------------

DIGITS = {
    "1": [".X.", "XX.", ".X.", ".X.", "XXX"],
    "2": ["XX.", "..X", ".X.", "X..", "XXX"],
    "3": ["XX.", "..X", ".X.", "..X", "XX."],
    "4": ["X.X", "X.X", "XXX", "..X", "..X"],
    "5": ["XXX", "X..", "XX.", "..X", "XX."],
    "6": [".XX", "X..", "XX.", "X.X", ".X."],
    "7": ["XXX", "..X", ".X.", ".X.", ".X."],
    "8": [".X.", "X.X", ".X.", "X.X", ".X."],
}
BG = (32, 28, 38)
SLOT = (52, 46, 60)
SLOT_EDGE = (96, 170, 96)  # positive-buff green rim (approximation)
TEXT = (230, 220, 230)
PNG_SIG = bytes([0x89]) + b"PNG\r\n" + bytes([0x1A]) + b"\n"


def write_png(path, rows, w, h, rgba=False):
    raw = b"".join(b"\0" + bytes(c for px in row for c in px) for row in rows)

    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)

    data = PNG_SIG + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6 if rgba else 2, 0, 0, 0))
    data += chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    Path(path).write_bytes(data)


def render(designs, name):
    big, small = 8, 3
    cell_w = SIZE * big + 40
    pad = 20
    slot = SIZE * small + 8
    w = pad + len(designs) * cell_w
    h = pad + 5 * 4 + 10 + SIZE * big + 16 + slot + pad
    img = [[BG] * w for _ in range(h)]

    def rect(x0, y0, rw, rh, c):
        for y in range(y0, y0 + rh):
            for x in range(x0, x0 + rw):
                img[y][x] = c

    def draw(grid, x0, y0, s):
        for y in range(SIZE):
            for x in range(SIZE):
                k = grid[y][x]
                if k:
                    rect(x0 + x * s, y0 + y * s, s, s, PAL[k])

    for n, fn in enumerate(designs):
        grid, _ = fn()
        x0 = pad + n * cell_w
        for j, row in enumerate(DIGITS[str(n + 1)]):
            for i, ch in enumerate(row):
                if ch == "X":
                    rect(x0 + i * 4, pad + j * 4, 4, 4, TEXT)
        y0 = pad + 30
        rect(x0, y0, SIZE * big, SIZE * big, SLOT)
        draw(grid, x0, y0, big)
        # near in-game size, on a buff slot
        sy = y0 + SIZE * big + 16
        rect(x0, sy, slot, slot, SLOT_EDGE)
        rect(x0 + 2, sy + 2, slot - 4, slot - 4, SLOT)
        draw(grid, x0 + 4, sy + 4, small)

    out = ROOT / "tools" / name
    write_png(out, img, w, h)
    print("wrote", out)
    for n, fn in enumerate(designs):
        print(n + 1, fn()[1])


def install():
    global SIZE
    SIZE = SIZE3
    grid, _ = CHOSEN()
    rows = [[(*PAL[k], 255) if k else (0, 0, 0, 0) for k in row] for row in grid]
    out = ROOT / "Assets" / "PromiseRings" / "Art" / "KindredSpirits.png"
    write_png(out, rows, SIZE, SIZE, rgba=True)
    print("wrote", out)


if __name__ == "__main__":
    if "--install" in sys.argv:
        install()
    else:
        render(DESIGNS, "KindredSpirits_options_8x.png")
        render(DESIGNS2, "KindredSpirits_options2_8x.png")
        SIZE = SIZE3
        render(DESIGNS3, "KindredSpirits_options3_8x.png")
