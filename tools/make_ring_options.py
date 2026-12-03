"""Mock-up sheet of alternative Friendship Ring designs (16x16 each), pink + blue.

    python tools/make_ring_options.py   ->  tools/FriendshipRing_options_8x.png

Preview only; nothing here touches the mod's assets.
"""
import struct
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SIZE = 16

# Band materials: L light, M mid, K dark, H highlight, O outline
MATERIALS = {
    "pearl":  {"O": (74, 52, 82), "L": (246, 240, 238), "M": (205, 190, 204), "K": (165, 145, 168), "H": (255, 255, 255)},
    "gold":   {"O": (82, 50, 30), "L": (255, 222, 120), "M": (230, 168, 60), "K": (176, 108, 34), "H": (255, 250, 210)},
    "silver": {"O": (44, 48, 66), "L": (232, 236, 244), "M": (170, 178, 196), "K": (120, 128, 150), "H": (255, 255, 255)},
    "ancient": {"O": (18, 30, 34), "L": (96, 138, 134), "M": (64, 100, 102), "K": (42, 68, 74), "H": (170, 230, 210)},
    "rose":   {"O": (80, 40, 44), "L": (255, 206, 190), "M": (226, 150, 136), "K": (178, 102, 96), "H": (255, 244, 238)},
}
GEMS = {
    "pink": {"gl1": (255, 112, 166, 110), "gl2": (255, 112, 166, 45), "gl": (104, 46, 78), "G": (255, 112, 166), "g": (200, 58, 116), "L2": (255, 196, 222), "M2": (240, 140, 186)},
    "blue": {"gl1": (110, 190, 255, 110), "gl2": (110, 190, 255, 45), "gl": (40, 72, 120), "G": (110, 190, 255), "g": (48, 110, 196), "L2": (196, 228, 255), "M2": (128, 184, 250)},
}

HEART6 = ["XX..XX", "XXXXXX", "XXXXXX", ".XXXX.", "..XX.."]
HEART5 = ["XX.XX", "XXXXX", ".XXX.", "..X.."]


def new():
    return [[None] * SIZE for _ in range(SIZE)]


def ellipse_band(cx, cy, ro, rio, ri, rii, light="L", mid="M"):
    px = {}
    for y in range(SIZE):
        for x in range(SIZE):
            dx, dy = x - cx, y - cy
            if (dx / ro) ** 2 + (dy / rio) ** 2 <= 1 and (dx / ri) ** 2 + (dy / rii) ** 2 > 1:
                px[(x, y)] = mid if (dy < -1.0 or dy > rii - 0.2) else light
    return px


def heart_px(shape, ox, oy, G="G", g="g", sparkle=True):
    px = {}
    for j, row in enumerate(shape):
        for i, ch in enumerate(row):
            if ch == "X":
                px[(ox + i, oy + j)] = g if (j >= len(shape) - 2 or i == len(row) - 1) else G
    if sparkle:
        px[(ox + 1, oy + 1)] = "H"
    return px


def stamp(grid, layer, outline_against=None):
    """Draw a layer with a 1px outline. Outline pixels go on empty cells, or on cells
    of other layers (so overlapping parts read as in front)."""
    body = set(layer) if outline_against is None else outline_against
    for (x, y) in layer:
        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (x + a, y + b)
            if n not in body and n not in layer and 0 <= n[0] < SIZE and 0 <= n[1] < SIZE:
                grid[n[1]][n[0]] = "O"
    for (x, y), k in layer.items():
        grid[y][x] = k


def shine(grid, pts):
    for x, y in pts:
        if grid[y][x] not in (None, "O"):
            grid[y][x] = "H"


def standard_band():
    return ellipse_band(7.5, 9.5, 6.6, 4.3, 4.9, 2.6)


# ---- designs: each returns (grid, material) ----------------------------------------

def d_heart_on_top(material):
    def f():
        g = new()
        stamp(g, standard_band())
        shine(g, [(1, 9), (1, 10), (2, 11)])
        stamp(g, heart_px(HEART6, 5, 2))
        return g
    return f, material


def d_inlaid_heart():
    """Heart set into the front of the band, nothing sticking up."""
    def f():
        g = new()
        stamp(g, ellipse_band(7.5, 7.5, 7.2, 5.6, 5.0, 3.2))
        shine(g, [(1, 6), (1, 7), (2, 9)])
        stamp(g, heart_px(HEART5, 5, 10))
        return g
    return f, "pearl"


def d_heart_band():
    """The band itself is heart-shaped, in the gem colour."""
    def inside(x, y, s):
        X = (x - 7.5) / s
        Y = -(y - 8.0) / s
        return (X * X + Y * Y - 1) ** 3 - X * X * Y ** 3 <= 0
    def f():
        g = new()
        px = {}
        for y in range(SIZE):
            for x in range(SIZE):
                if inside(x, y, 5.8) and not inside(x, y, 3.3):
                    px[(x, y)] = "M2" if y > 9 else "L2"
        stamp(g, px)
        shine(g, [(3, 3), (2, 4), (2, 5)])
        return g
    return f, "pearl"


def d_linked():
    """Two linked rings: pink and blue together in one icon (same icon for both)."""
    def f():
        g = new()
        left = ellipse_band(5.0, 7.5, 4.6, 4.6, 2.9, 2.9, "L2p", "M2p")
        right = ellipse_band(10.0, 7.5, 4.6, 4.6, 2.9, 2.9, "L2b", "M2b")
        stamp(g, right)
        stamp(g, left)
        # weave: right ring passes over the left one on the lower crossing
        front = {p: k for p, k in right.items() if p[1] > 7.5 and p in left}
        stamp(g, front, outline_against=set(right))
        shine(g, [(1, 6), (1, 7)])
        return g
    return f, "pearl"


def d_two_hearts():
    """Gold band with a pink AND a blue heart: one shared item."""
    def f():
        g = new()
        stamp(g, standard_band())
        shine(g, [(1, 9), (1, 10), (2, 11)])
        stamp(g, heart_px(HEART5, 2, 3, "Pp", "pp"))
        stamp(g, heart_px(HEART5, 9, 3, "Bb", "bb"))
        return g
    return f, "gold"


def d_three_stone():
    """Heart in the middle, a small round gem on each shoulder."""
    def f():
        g = new()
        stamp(g, standard_band())
        shine(g, [(1, 9), (1, 10), (2, 11)])
        stamp(g, {(2, 6): "G", (3, 6): "g", (2, 7): "g", (3, 7): "g"})
        stamp(g, {(12, 6): "G", (13, 6): "g", (12, 7): "g", (13, 7): "g"})
        stamp(g, heart_px(HEART6, 5, 2))
        return g
    return f, "silver"


def d_minimal():
    """Thin gold band, tiny heart: delicate."""
    def f():
        g = new()
        stamp(g, ellipse_band(7.5, 9.5, 6.4, 4.1, 5.3, 3.0))
        shine(g, [(1, 9), (1, 10)])
        stamp(g, heart_px(["X..X", "XXXX", ".XX."], 6, 4, sparkle=False))
        return g
    return f, "gold"


def d_front_on():
    """Ring seen straight on (round), big heart gem on top: classic 'ring' icon."""
    def f():
        g = new()
        stamp(g, ellipse_band(7.5, 9.5, 5.6, 5.6, 3.5, 3.5))
        shine(g, [(2, 8), (2, 9), (3, 11)])
        stamp(g, heart_px(HEART6, 5, 1))
        return g
    return f, "gold"


def d_half_heart():
    """Each ring holds HALF a heart; put the pink and blue rings together to complete it."""
    def f_for(side):
        def f():
            g = new()
            stamp(g, standard_band())
            shine(g, [(1, 9), (1, 10), (2, 11)])
            h = heart_px(HEART6, 5, 2, sparkle=False)
            for (x, y) in list(h):
                mine = x <= 7 if side == "left" else x >= 8
                h[(x, y)] = ("G" if y < 5 else "g") if mine else "S"
            if side == "left":
                h[(6, 3)] = "H"
            else:
                h[(9, 3)] = "H"
            stamp(g, h)
            return g
        return f
    return f_for


def d_red_string():
    """Red string of fate: pearl ring with heart, a red string tied round the band in a bow."""
    def f():
        g = new()
        stamp(g, standard_band())
        shine(g, [(1, 9), (1, 10)])
        stamp(g, heart_px(HEART6, 5, 2))
        bow = {}
        for j, row in enumerate(["RR.RR", "RrrrR", ".rRr.", "R...R"]):
            for i, ch in enumerate(row):
                if ch != ".":
                    bow[(i, 10 + j)] = ch
        stamp(g, bow)
        return g
    return f, "pearl"


def half_heart(side, ox, oy):
    h = heart_px(HEART6, ox, oy, sparkle=False)
    for (x, y) in list(h):
        mine = x <= ox + 2 if side == "left" else x >= ox + 3
        h[(x, y)] = ("G" if y < oy + 3 else "g") if mine else "S"
    h[(ox + 1, oy + 1) if side == "left" else (ox + 4, oy + 1)] = "H"
    return h


def d_front_half():
    """Options 11 + 12: round gold ring, half a heart each."""
    def f_for(side):
        def f():
            g = new()
            stamp(g, ellipse_band(7.5, 9.5, 5.6, 5.6, 3.5, 3.5))
            shine(g, [(2, 8), (2, 9), (3, 11)])
            stamp(g, half_heart(side, 5, 1))
            return g
        return f
    return (f_for("left"), f_for("right")), "gold"


def d_sparkle():
    """Pearl ring + heart with little twinkles: looks magical / rare."""
    def f():
        g = new()
        stamp(g, standard_band())
        shine(g, [(1, 9), (1, 10), (2, 11)])
        stamp(g, heart_px(HEART6, 5, 2))
        for x, y in [(2, 1), (1, 2), (2, 2), (3, 2), (2, 3), (13, 4), (14, 1)]:
            g[y][x] = "Tw"
        g[2][2] = "H"
        return g
    return f, "pearl"


def d_winged():
    """Silver ring, heart with tiny angel wings."""
    def f():
        g = new()
        stamp(g, standard_band())
        shine(g, [(1, 9), (1, 10), (2, 11)])
        wl = {(2, 2): "L", (3, 2): "L", (1, 3): "L", (2, 3): "L", (3, 3): "M", (2, 4): "M", (3, 4): "M", (4, 3): "M"}
        wr = {(15 - x, y): k for (x, y), k in wl.items()}
        stamp(g, wl)
        stamp(g, wr)
        stamp(g, heart_px(HEART6, 5, 2))
        return g
    return f, "silver"


def d_two_tone():
    """Band half in the friend's colour, half pearl."""
    def f():
        g = new()
        band = standard_band()
        band = {p: (k + "2" if p[0] <= 7 and k in ("L", "M") else k) for p, k in band.items()}
        stamp(g, band)
        shine(g, [(1, 9), (1, 10), (2, 11)])
        stamp(g, heart_px(HEART6, 5, 2))
        return g
    return f, "pearl"


def d_ring_box():
    """Ring presented in an open gift box."""
    def f():
        g = new()
        lid = {(x, y): ("V" if y > 2 else "v") for x in range(2, 14) for y in range(2, 8)}
        stamp(g, lid)
        stamp(g, ellipse_band(7.5, 8.2, 3.7, 2.6, 2.1, 1.1))
        stamp(g, heart_px(["X..X", "XXXX", ".XX."], 6, 3, sparkle=False))
        box = {(x, y): ("Bx" if y < 12 else "bx") for x in range(1, 15) for y in range(10, 15)}
        for x in range(1, 15):
            box[(x, 10)] = "Rb"     # velvet edge
        stamp(g, box)
        return g
    return f, "gold"


def d_charm():
    """Heart charm dangling below the band."""
    def f():
        g = new()
        stamp(g, ellipse_band(7.5, 6.0, 6.6, 4.0, 4.9, 2.3))
        shine(g, [(1, 5), (1, 6), (2, 7)])
        stamp(g, {(7, 11): "M", (8, 11): "M"})
        stamp(g, heart_px(["XX..XX", "XXXXXX", ".XXXX.", "..XX.."], 5, 11))
        g[11][7] = g[11][8] = "M"
        return g
    return f, "pearl"


def d_inverted():
    """Band in the friend's colour, heart in pearl white."""
    def f():
        g = new()
        band = {p: k + "2" if k in ("L", "M") else k for p, k in standard_band().items()}
        stamp(g, band)
        shine(g, [(1, 9), (1, 10), (2, 11)])
        stamp(g, heart_px(HEART6, 5, 2, "L", "M"))
        return g
    return f, "pearl"

def glow(g, radius=2):
    filled = {(x, y) for y in range(SIZE) for x in range(SIZE) if g[y][x]}
    # empty cells reachable from the edge = outside the ring (so the hole stays clear)
    outside, todo = set(), [(x, y) for x in range(SIZE) for y in (0, SIZE - 1)] + [(x, y) for y in range(SIZE) for x in (0, SIZE - 1)]
    while todo:
        c = todo.pop()
        if c in outside or c in filled or not (0 <= c[0] < SIZE and 0 <= c[1] < SIZE):
            continue
        outside.add(c)
        todo += [(c[0] + 1, c[1]), (c[0] - 1, c[1]), (c[0], c[1] + 1), (c[0], c[1] - 1)]
    for y in range(SIZE):
        for x in range(SIZE):
            if g[y][x] is None:
                d = min((abs(x - a) + abs(y - b) for a, b in filled), default=99)
                # Soft see-through fade, outside the ring only. Only used for the
                # inventory/hotbar icon; the held sprite has no aura (see --install).
                if d <= radius and (x, y) in outside:
                    g[y][x] = "gl1" if d == 1 else "gl2"


def d_glow(with_aura=True):
    """Pearl ring + heart wrapped in a soft glow of the friend's colour."""
    def f():
        g = new()
        stamp(g, ellipse_band(7.5, 9.5, 5.8, 3.8, 4.2, 2.2))
        shine(g, [(2, 9), (2, 10)])
        stamp(g, heart_px(HEART6, 5, 3))
        if with_aura:
            glow(g)
        return g
    return f, "pearl"


def d_prongs():
    """Gold ring, heart held by four claw prongs like a real engagement ring."""
    def f():
        g = new()
        stamp(g, standard_band())
        shine(g, [(1, 9), (1, 10), (2, 11)])
        stamp(g, heart_px(HEART6, 5, 2))
        for x, y in [(4, 3), (11, 3), (5, 6), (10, 6)]:
            g[y][x] = "L"
        return g
    return f, "gold"


def d_heart_band_gold():
    """Heart-shaped gold band with a small gem in the top dip."""
    def inside(x, y, s):
        X, Y = (x - 7.5) / s, -(y - 8.0) / s
        return (X * X + Y * Y - 1) ** 3 - X * X * Y ** 3 <= 0
    def f():
        g = new()
        px = {(x, y): ("M" if y > 9 else "L") for y in range(SIZE) for x in range(SIZE)
              if inside(x, y, 5.8) and not inside(x, y, 3.3)}
        stamp(g, px)
        shine(g, [(3, 3), (2, 4), (2, 5)])
        stamp(g, {(7, 2): "G", (8, 2): "G", (7, 3): "g", (8, 3): "g"})
        return g
    return f, "gold"


def d_ancient():
    """Ancient-stone band (ties in with the Ancient Gemstone recipe) with a glowing heart."""
    def f():
        g = new()
        stamp(g, standard_band())
        for x, y in [(1, 9), (1, 10), (14, 10), (6, 13), (9, 13)]:
            if g[y][x] not in (None, "O"):
                g[y][x] = "H"          # carved rune marks
        stamp(g, heart_px(HEART6, 5, 2))
        for x, y in [(4, 1), (11, 1), (3, 3), (12, 3), (7, 0), (8, 0)]:
            if g[y][x] is None:
                g[y][x] = "gl"
        return g
    return f, "ancient"


def d_berry():
    """Heart Berry ring (ties in with the recipe): heart with a little green leaf sprig."""
    def f():
        g = new()
        stamp(g, standard_band())
        shine(g, [(1, 9), (1, 10), (2, 11)])
        stamp(g, heart_px(HEART6, 5, 3))
        stamp(g, {(9, 2): "Lf", (10, 1): "Lf", (11, 1): "lf", (10, 2): "lf"})
        return g
    return f, "pearl"


def d_side_view():
    """Ring turned sideways (tall and narrow), heart on top."""
    def f():
        g = new()
        stamp(g, ellipse_band(7.5, 9.6, 3.6, 5.6, 1.8, 3.8))
        shine(g, [(4, 8), (4, 9), (4, 10)])
        stamp(g, heart_px(HEART6, 5, 0))
        return g
    return f, "silver"


def d_double_band():
    """Two thin stacked bands, one pink one blue, with a pearl heart: one shared item."""
    def f():
        g = new()
        stamp(g, ellipse_band(7.5, 8.6, 6.6, 3.8, 5.2, 2.6, "L2b", "M2b"))
        stamp(g, ellipse_band(7.5, 10.6, 6.6, 3.8, 5.2, 2.6, "L2p", "M2p"))
        shine(g, [(1, 10), (1, 11)])
        stamp(g, heart_px(HEART6, 5, 1, "L", "M"))
        return g
    return f, "pearl"

DESIGNS2 = [
    ("8 two hearts, gold (one shared item)", *d_two_hearts()),
    ("9 three-stone, silver", *d_three_stone()),
    ("10 minimal thin gold", *d_minimal()),
    ("11 front-on classic, gold", *d_front_on()),
    ("13 red string bow", *d_red_string()),
]

DESIGNS = [
    ("1 pearl + heart (current)", *d_heart_on_top("pearl")),
    ("2 gold + heart", *d_heart_on_top("gold")),
    ("3 silver + heart", *d_heart_on_top("silver")),
    ("4 rose gold + heart", *d_heart_on_top("rose")),
    ("5 inlaid heart", *d_inlaid_heart()),
    ("6 heart-shaped band", *d_heart_band()),
    ("7 linked rings", *d_linked()),
]

LINKED_COLORS = {
    "L2p": (255, 196, 222), "M2p": (240, 140, 186),
    "L2b": (196, 228, 255), "M2b": (128, 184, 250),
    "Pp": (255, 112, 166), "pp": (200, 58, 116), "Bb": (110, 190, 255), "bb": (48, 110, 196),
    "S": (120, 108, 130),
    "Lf": (120, 210, 90), "lf": (60, 140, 60),
    "Tw": (255, 240, 170), "V": (120, 30, 60), "v": (90, 20, 44),
    "Bx": (200, 60, 90), "bx": (150, 40, 66), "Rb": (230, 110, 140), "R": (226, 52, 72), "r": (150, 24, 44),
}


def colour(grid, material, gem):
    pal = {**MATERIALS[material], **GEMS[gem], **LINKED_COLORS}
    if material == "pearl":
        pass
    out = []
    for row in grid:
        out.append([(pal[k] if len(pal[k]) == 4 else (*pal[k], 255)) if k else (0, 0, 0, 0) for k in row])
    return out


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


def render(designs, filename):
    SCALE, PAD = 8, 2
    BG, TILE = (34, 30, 40, 255), (58, 52, 66, 255)
    cell = SIZE + PAD * 2
    W, H = (2 * cell + PAD) * SCALE, (len(designs) * cell + PAD) * SCALE
    sheet = [[BG] * W for _ in range(H)]
    for r, (name, fns, material) in enumerate(designs):
        for c, gem in enumerate(("pink", "blue")):
            fn = fns[c] if isinstance(fns, tuple) else fns
            px = colour(fn(), material, gem)
            ox, oy = (PAD + c * cell) * SCALE, (PAD + r * cell) * SCALE
            for y in range((SIZE + PAD) * SCALE):
                for x in range((SIZE + PAD) * SCALE):
                    sheet[oy - PAD * SCALE // 2 + y][ox - PAD * SCALE // 2 + x] = TILE
            for y in range(SIZE * SCALE):
                for x in range(SIZE * SCALE):
                    p = px[y // SCALE][x // SCALE]
                    if p[3]:
                        a = p[3] / 255   # blend see-through pixels over the tile, like the game does
                        bg = sheet[oy + y][ox + x]
                        sheet[oy + y][ox + x] = tuple(round(p[i] * a + bg[i] * (1 - a)) for i in range(3)) + (255,)
        print(name)
    out = ROOT / "tools" / filename
    write_png(out, sheet)
    print("wrote", out)


half = d_half_heart()
DESIGNS2.insert(4, ("12 half hearts (pair completes a heart)", (half("left"), half("right")), "pearl"))
render(DESIGNS, "FriendshipRing_options_8x.png")
render(DESIGNS2, "FriendshipRing_options2_8x.png")
DESIGNS3 = [
    ("14 front-on gold + half hearts", *d_front_half()),
    ("15 sparkles", *d_sparkle()),
    ("16 winged heart, silver", *d_winged()),
    ("17 two-tone band", *d_two_tone()),
    ("18 ring in a gift box", *d_ring_box()),
    ("19 heart charm", *d_charm()),
    ("20 coloured band, pearl heart", *d_inverted()),
]
render(DESIGNS3, "FriendshipRing_options3_8x.png")
DESIGNS4 = [
    ("21 soft glow", *d_glow()),
    ("22 claw prongs, gold", *d_prongs()),
    ("23 heart-shaped gold band + gem", *d_heart_band_gold()),
    ("24 ancient stone (recipe tie-in)", *d_ancient()),
    ("25 heart berry sprig (recipe tie-in)", *d_berry()),
    ("26 side view, silver", *d_side_view()),
    ("27 double band (one shared item)", *d_double_band()),
]
render(DESIGNS4, "FriendshipRing_options4_8x.png")

# ---- Old export of design 21 (the first pink + blue icons) ------------------------------
# Superseded: the mod's sprites now come from tools/make_ring_perspective.py --install.
# Kept for reference behind --install-design-21 so it can't overwrite the new art by accident.
#   FriendshipRing<Colour>.png      = inventory/hotbar icon, with the soft aura
#   FriendshipRing<Colour>Held.png  = held-in-hand / dropped sprite, no aura
#                                     (the in-hand glow is a real light on the prefab)
import sys
if "--install" in sys.argv:
    print("The ring sprites now come from: python tools/make_ring_perspective.py --install")
if "--install-design-21" in sys.argv:
    art = ROOT / "Assets" / "PromiseRings" / "Art"
    for gem, name in (("pink", "Pink"), ("blue", "Blue")):
        for aura, suffix in ((True, ""), (False, "Held")):
            fn, material = d_glow(with_aura=aura)
            out = art / f"FriendshipRing{name}{suffix}.png"
            write_png(out, colour(fn(), material, gem))
            print("installed", out)
    # README preview: the two real inventory icons side by side, 8x, on transparent
    fn, material = d_glow(with_aura=True)
    pair = [a + [(0, 0, 0, 0)] * 2 + b for a, b in zip(colour(fn(), material, "pink"), colour(fn(), material, "blue"))]
    big = [[pair[y // 8][x // 8] for x in range(len(pair[0]) * 8)] for y in range(len(pair) * 8)]
    write_png(ROOT / "tools" / "PromiseRings_icons_8x.png", big)
    print("wrote tools/PromiseRings_icons_8x.png")