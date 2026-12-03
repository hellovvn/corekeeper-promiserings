"""Mock-ups of 3/4-perspective Promise Ring designs (16x16 each), pink + blue.

    python tools/make_ring_perspective.py             mock-up pages and sheets
    python tools/make_ring_perspective.py --install   the mod's real ring sprites

Writes preview sheets to tools/ (PromiseRing_perspective*_8x.png,
PromiseRing_stones*_8x.png) and a labelled gallery, tools/PromiseRing_gallery.html.

The band is a short tube (outer radius, inner radius, height) seen from above at an angle,
rendered in 3D and then squashed to a 16x16 pixel palette, so the band shows its top,
its outer side and the dark inside wall, like a ring on a table. Preview only; nothing
here touches the mod's assets.
"""
import base64
import html
import math
import struct
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SIZE = 16
SS = 6  # sub-samples per pixel side

# Band materials: H highlight, L light, M mid, K dark, D inside wall, O outline
MATERIALS = {
    "pearl":  {"O": (40, 30, 52), "H": (255, 255, 255), "L": (238, 234, 244), "M": (196, 188, 212),
               "K": (140, 130, 160), "D": (78, 68, 92)},
    "gold":   {"O": (66, 38, 24), "H": (255, 250, 210), "L": (255, 222, 120), "M": (230, 168, 60),
               "K": (176, 108, 34), "D": (110, 62, 26)},
    "silver": {"O": (34, 36, 52), "H": (255, 255, 255), "L": (226, 232, 242), "M": (170, 178, 196),
               "K": (118, 126, 148), "D": (66, 70, 90)},
    "rose":   {"O": (70, 34, 40), "H": (255, 244, 238), "L": (255, 206, 190), "M": (226, 150, 136),
               "K": (178, 102, 96), "D": (110, 58, 62)},
}
MATERIALS.update({
    "copper":   {"O": (60, 30, 20), "H": (255, 220, 190), "L": (240, 160, 110), "M": (200, 110, 70),
                 "K": (150, 72, 44), "D": (90, 40, 26)},
    "black":    {"O": (10, 10, 16), "H": (170, 176, 196), "L": (110, 114, 132), "M": (74, 78, 96),
                 "K": (50, 52, 66), "D": (30, 30, 40)},
    "lavender": {"O": (52, 36, 80), "H": (250, 240, 255), "L": (214, 196, 246), "M": (172, 148, 220),
                 "K": (128, 104, 180), "D": (78, 60, 116)},
    "mint":     {"O": (24, 60, 50), "H": (236, 255, 246), "L": (178, 236, 212), "M": (130, 206, 178),
                 "K": (88, 160, 136), "D": (44, 96, 82)},
})
MATERIALS.update({   # band batch 2
    "white gold": {"O": (50, 46, 40), "H": (255, 255, 250), "L": (246, 240, 222), "M": (214, 204, 178),
                   "K": (168, 156, 128), "D": (96, 88, 70)},
    "bronze":     {"O": (56, 34, 14), "H": (250, 214, 160), "L": (214, 156, 92), "M": (176, 118, 60),
                   "K": (128, 82, 38), "D": (78, 48, 22)},
    "ruby":       {"O": (60, 10, 22), "H": (255, 190, 200), "L": (230, 90, 110), "M": (190, 50, 74),
                   "K": (138, 28, 52), "D": (80, 16, 30)},
    "coral":      {"O": (80, 36, 30), "H": (255, 236, 224), "L": (255, 178, 150), "M": (238, 134, 110),
                   "K": (190, 92, 78), "D": (110, 52, 44)},
    "sky":        {"O": (24, 46, 80), "H": (240, 250, 255), "L": (176, 220, 250), "M": (124, 182, 232),
                   "K": (82, 136, 192), "D": (44, 76, 116)},
    "candy":      {"O": (80, 30, 56), "H": (255, 240, 248), "L": (255, 190, 220), "M": (240, 140, 186),
                   "K": (196, 94, 144), "D": (112, 50, 84)},
    "lemon":      {"O": (78, 64, 20), "H": (255, 255, 230), "L": (255, 240, 150), "M": (240, 208, 90),
                   "K": (196, 160, 50), "D": (110, 88, 28)},
    "navy":       {"O": (8, 10, 30), "H": (150, 170, 230), "L": (70, 90, 160), "M": (48, 62, 122),
                   "K": (32, 42, 90), "D": (18, 22, 52)},
    "wood":       {"O": (40, 24, 14), "H": (230, 190, 140), "L": (190, 140, 90), "M": (150, 104, 62),
                   "K": (110, 72, 40), "D": (64, 40, 22)},
})

# Stone colours. G body, g shade, Gh glint, Gs deep shade, gl* aura, Tw twinkle,
# Lf/lf leaf greens, Fc gold centre, Ht* hole tints (see-through / solid)
GEMS = {
    "pink": {"G": (240, 84, 140), "g": (196, 48, 104), "Gh": (255, 170, 204), "Gs": (150, 30, 80),
             "gl1": (255, 112, 166, 110), "gl2": (255, 112, 166, 45), "Tw": (255, 220, 236),
             "Lf": (120, 210, 90), "lf": (60, 140, 60), "Fc": (255, 214, 90),
             "Ht1": (255, 112, 166, 110), "Ht2": (255, 112, 166, 170), "Hts": (150, 62, 104)},
    "blue": {"G": (80, 160, 248), "g": (44, 102, 200), "Gh": (176, 220, 255), "Gs": (30, 64, 150),
             "gl1": (110, 190, 255, 110), "gl2": (110, 190, 255, 45), "Tw": (220, 240, 255),
             "Lf": (120, 210, 90), "lf": (60, 140, 60), "Fc": (255, 214, 90),
             "Ht1": (110, 190, 255, 110), "Ht2": (110, 190, 255, 170), "Hts": (62, 108, 168)},
}



def pastel(G, g, Gh, Gs):
    """A full stone palette from four shades of one pastel colour."""
    return {"G": G, "g": g, "Gh": Gh, "Gs": Gs, "Tw": Gh,
            "gl1": (*G, 110), "gl2": (*G, 45), "Ht1": (*G, 110), "Ht2": (*G, 170), "Hts": Gs,
            "Lf": (120, 210, 90), "lf": (60, 140, 60), "Fc": (255, 214, 90)}


PASTELS = {
    "pink":   pastel((248, 160, 196), (222, 118, 164), (255, 214, 232), (176, 80, 128)),
    "blue":   pastel((150, 196, 250), (106, 152, 226), (210, 232, 255), (70, 104, 180)),
    "green":  pastel((160, 224, 168), (110, 186, 128), (214, 246, 216), (64, 140, 90)),
    "yellow": pastel((252, 228, 140), (230, 190, 90), (255, 246, 204), (180, 130, 50)),
    "purple": pastel((200, 170, 245), (156, 122, 214), (232, 216, 255), (110, 80, 170)),
    "teal":   pastel((140, 224, 214), (90, 184, 178), (204, 246, 240), (50, 136, 134)),
}
GEMS.update({"pastel " + k: v for k, v in PASTELS.items()})

# Strong colours; pink and blue are the mod's current ones
BRIGHTS = {
    "pink":   pastel((240, 84, 140), (196, 48, 104), (255, 170, 204), (150, 30, 80)),
    "blue":   pastel((80, 160, 248), (44, 102, 200), (176, 220, 255), (30, 64, 150)),
    "green":  pastel((70, 200, 100), (36, 150, 70), (170, 240, 170), (20, 100, 50)),
    "yellow": pastel((250, 200, 40), (214, 150, 20), (255, 236, 150), (150, 96, 10)),
    "purple": pastel((160, 90, 230), (116, 56, 190), (214, 176, 255), (76, 30, 140)),
    "teal":   pastel((30, 190, 180), (16, 140, 140), (150, 236, 226), (10, 96, 100)),
    "red":    pastel((228, 40, 52), (176, 20, 36), (255, 150, 150), (118, 10, 26)),
}
GEMS.update({"bright " + k: v for k, v in BRIGHTS.items()})

LIGHT = (-0.55, 0.75, 0.45)
_n = math.sqrt(sum(c * c for c in LIGHT))
LIGHT = tuple(c / _n for c in LIGHT)


def band(cx, cy, R, r, h, elev_deg):
    """Render a flat-lying ring band (axis pointing up) seen from `elev_deg` above the table.
    Returns {(x, y): tone}."""
    e = math.radians(elev_deg)
    ce, se = math.cos(e), math.sin(e)
    # screen: sx = x, sy = -y*cos(e) + z*sin(e); depth toward camera = z*cos(e) + y*sin(e)
    buf = {}

    def put(x, y, z, face, nx, ny, nz):
        sx = cx + x
        sy = cy - (y - h / 2) * ce + z * se
        key = (int(math.floor(sx * SS)), int(math.floor(sy * SS)))
        d = z * ce + y * se
        if key not in buf or d > buf[key][0]:
            lam = max(0.0, nx * LIGHT[0] + ny * LIGHT[1] + nz * LIGHT[2])
            buf[key] = (d, face, lam)

    steps = 720
    for i in range(steps):
        a = 2 * math.pi * i / steps
        ca, sa = math.cos(a), math.sin(a)
        for j in range(24):
            t = h * j / 23
            put(R * ca, t, R * sa, "out", ca, 0, sa)
            put(r * ca, t, r * sa, "in", -ca, 0, -sa)
        for j in range(24):
            rr = r + (R - r) * j / 23
            put(rr * ca, h, rr * sa, "top", 0, 1, 0)

    # down-sample: each pixel takes the most common face among its sub-samples
    cells = {}
    for (kx, ky), (d, face, lam) in buf.items():
        cells.setdefault((kx // SS, ky // SS), []).append((face, lam))
    px = {}
    for (x, y), samples in cells.items():
        if not (0 <= x < SIZE and 0 <= y < SIZE) or len(samples) < SS * SS * 0.45:
            continue
        faces = {}
        for f, lam in samples:
            faces.setdefault(f, []).append(lam)
        face = max(faces, key=lambda f: len(faces[f]))
        lam = sum(faces[face]) / len(faces[face])
        if face == "in":
            tone = "D" if lam < 0.55 else "K"
        elif face == "top":
            tone = "H" if lam > 0.9 else "L"
        else:
            tone = "M" if lam > 0.42 else "K"
        px[(x, y)] = tone
    return px


# ---- stone shapes -------------------------------------------------------------------------
# X = stone colour. Extra kinds: o dark stone (eyes, keyhole), c gold, w/s pearl light/shade,
# l/k leaf greens. Even widths centre on the ring as-is; odd widths shift the ring half a pixel.

SOFT_SHADE = set()   # shapes shaded on their lower-right rim only (thin points stay bright)

HEART7 = [".XX.XX.", "XXXXXXX", "XXXXXXX", ".XXXXX.", "..XXX..", "...X..."]
HEART8 = [".XX..XX.", "XXXXXXXX", "XXXXXXXX", ".XXXXXX.", "..XXXX..", "...XX..."]
HEART5 = ["XX.XX", "XXXXX", ".XXX.", "..X.."]
HEARTS = [HEART7, HEART8, HEART5]

ROUND = ["..XXXX..", ".XXXXXX.", "XXXXXXXX", "XXXXXXXX", ".XXXXXX.", "..XXXX.."]
OVAL = [".XXXX.", "XXXXXX", "XXXXXX", "XXXXXX", "XXXXXX", ".XXXX."]
CUSHION = [".XXXXXX.", "XXXXXXXX", "XXXXXXXX", "XXXXXXXX", "XXXXXXXX", ".XXXXXX."]
EMERALD = ["XXXXXX", "XXXXXX", "XXXXXX", "XXXXXX", "XXXXXX"]
DIAMOND = ["...XX...", "..XXXX..", ".XXXXXX.", "XXXXXXXX", ".XXXXXX.", "..XXXX..", "...XX..."]
BRILLIANT = [".XXXXXX.", "XXXXXXXX", "XXXXXXXX", ".XXXXXX.", "..XXXX..", "...XX..."]
PEAR = ["...XX...", "..XXXX..", ".XXXXXX.", "XXXXXXXX", "XXXXXXXX", ".XXXXXX.", "..XXXX.."]
CRYSTAL = ["..XX..", ".XXXX.", ".XXXX.", "XXXXXX", "XXXXXX", ".XXXX.", "..XX.."]
STAR = ["...XX...", "...XX...", "XXXXXXXX", ".XXXXXX.", "..XXXX..", ".XXXXXX.", ".XX..XX."]

SPARKLE = ["...XX...", "...XX...", "..XXXX..", "XXXXXXXX", "..XXXX..", "...XX...", "...XX..."]
MOON = ["..XXXX..", ".XXXX...", "XXXX....", "XXXX....", "XXXX....", ".XXXX...", "..XXXX.."]
MOON6 = ["..XXXX", ".XXXX.", "XXXX..", "XXXX..", "XXXX..", ".XXXX.", "..XXXX"]
MOON_CENTRED = [".." + r for r in MOON6]   # its weight sits on the curved side
MOON_KEPT = ["." + r + "." for r in MOON6]  # MOON_CENTRED moved 1px back to the left
FLOWER = [".XX..XX.", "XXXXXXXX", ".XXccXX.", ".XXccXX.", "XXXXXXXX", ".XX..XX."]
BOW = ["XX....XX", "XXX..XXX", "XXXXXXXX", ".XXXXXX.", "XXX..XXX", "XX....XX"]
TRILLION = ["XXXXXXXX", ".XXXXXX.", ".XXXXXX.", "..XXXX..", "..XXXX..", "...XX..."]
HEXAGON = ["...XX...", ".XXXXXX.", "XXXXXXXX", "XXXXXXXX", "XXXXXXXX", ".XXXXXX.", "...XX..."]
CAT = ["X......X", "XX....XX", "XXXXXXXX", "XXoXXoXX", "XXXXXXXX", ".XXXXXX."]
CROWN = ["X..XX..X", "XX.XX.XX", "XXXXXXXX", "XXXXXXXX", "XXXXXXXX"]
MUSHROOM = ["..XXXX..", ".XXwXXX.", "XwXXXXwX", "XXXXXXXX", "..wwws..", "..wwws.."]
PAW = [".XX..XX.", ".XX..XX.", "........", "..XXXX..", ".XXXXXX.", ".XXXXXX.", "..X..X.."]

STAR_A = ["...X...", "..XXX..", "XXXXXXX", ".XXXXX.", ".XXXXX.", "XX...XX"]
STAR_B = ["...X...", "...X...", "XXXXXXX", ".XXXXX.", "..XXX..", ".XX.XX.", "XX...XX"]
STAR_C = ["...XX...", "..XXXX..", "XXXXXXXX", ".XXXXXX.", "..XXXX..", ".XXXXXX.", ".XX..XX."]
STAR_D = ["...X...", "..XXX..", "XXXXXXX", "XXXXXXX", ".XXXXX.", ".XX.XX.", ".X...X."]
CHERRIES = ["....kl..", "...k.k..", "..k...k.", "XXX..XXX", "XXX..XXX", "XXX..XXX"]
PADLOCK = [".wwww.", "ww..ww", "XXXXXX", "XXooXX", "XXooXX", "XXXXXX"]
TULIP = ["X.XX.X", "XXXXXX", "XXXXXX", ".XXXX.", "..kk..", ".lkkl."]
NOTE = ["...XX.", "...XXX", "...X.X", "...X..", ".XXX..", "XXXX..", ".XX..."]
STRAWBERRY = [".llll.", "XXXXXX", "XwXXwX", "XXXXXX", ".XwXX.", "..XX.."]
INFINITY = [".XX..XX.", "XXXXXXXX", "XX.XX.XX", "XXXXXXXX", ".XX..XX."]

# The kept star, a touch smaller: A = top point 1px shorter, B = 2px narrower
STAR_SMALL_A = ["...XX...", "XXXXXXXX", ".XXXXXX.", "..XXXX..", ".XXXXXX.", ".XX..XX."]
STAR_SMALL_B = ["..XX..", "..XX..", "XXXXXX", ".XXXX.", ".XXXX.", ".X..X."]
# Star redo 2: bigger, and shaded only on the rim so the points don't go dark
STAR_E = ["....X....", "...XXX...", "XXXXXXXXX", ".XXXXXXX.", "..XXXXX..", "..XXXXX..", ".XXX.XXX.", ".X.....X."]
STAR_F = ["...XX...", "..XXXX..", "XXXXXXXX", "XXXXXXXX", ".XXXXXX.", ".XXXXXX.", "XXX..XXX"]
STAR_G = ["...X...", "..XXX..", "XXXXXXX", ".XXXXX.", "..XXX..", ".XX.XX.", ".X...X."]
STAR_H = ["....X....", "....X....", "...XXX...", "XXXXXXXXX", ".XXXXXXX.", "..XXXXX..", "..XX.XX..", ".XX...XX."]
# More shapes
NOTES = ["..XXXXXX", "..XXXXXX", "..X....X", "..X....X", ".XX...XX", "XXX..XXX", "XX...XX."]
KEY = [".XXXX.", "XX..XX", "XX..XX", ".XXXX.", "..XX..", "..XXX.", "..XX.."]
SAKURA = ["...X...", ".XXXXX.", "XXXcXXX", ".XXXXX.", ".XX.XX."]
CLOUD = ["..XX.XX.", ".XXXXXXX", "XXXXXXXX", ".XXXXXX."]
BOLT = ["..XXXX", ".XXXX.", "XXXX..", "XXXXXX", "..XXX.", ".XXX..", ".XX..."]
SOFT_SHADE.update(tuple(x) for x in (STAR_E, STAR_F, STAR_G, STAR_H, NOTES, KEY, BOLT))

# Star redo 3: gem-cut stars (light/dark facets) and a star sapphire
STAR_CUT9 = ["....X....", "...XXX...", "...XXX...", "XXXXXXXXX", ".XXXXXXX.", "..XXXXX..",
             "..XXXXX..", ".XXX.XXX.", ".XX...XX."]
STAR_CUT7 = ["...X...", "..XXX..", "XXXXXXX", ".XXXXX.", "..XXX..", ".XX.XX.", ".X...X."]
STAR_SAPPHIRE = ["..XXXX..", ".XhXXhX.", "XXXhhXXX", "XhhhhhhX", "XXXhhXXX", ".XhXXhX.", "..XXXX.."]
# Batch 4
WINGED_HEART = ["h..XX.XX..h", "hh.XXXXX.hh", "hhh.XXX.hhh", ".hh..X..hh."]
MOON_STAR = ["..XXX...", ".XXX....", "XXX...c.", "XXX..ccc", "XXX...c.", ".XXX....", "..XXX..."]
HEART_LOCK = ["..cccc..", ".cc..cc.", ".XX..XX.", "XXXXXXXX", "XXXooXXX", ".XXooXX.", "..XXXX..", "...XX..."]
ROSE = [".XXXX.", "XXooXX", "XoXXoX", ".XXXX.", "ll.k..", "...kll"]
BUNNY = [".XX..XX.", ".XX..XX.", ".XX..XX.", "XXXXXXXX", "XXoXXoXX", "XXXXXXXX", ".XXXXXX."]
LOLLIPOP = [".XXXX.", "XwwwXX", "XwXXwX", "XXwwXX", ".XXXX.", "..w...", "..w..."]
LETTER = ["XXXXXXXX", "wXXXXXXw", "XwwXXwwX", "XXXwwXXX", "XXXXXXXX"]


def heart(shape, ox, oy):
    """Gem heart lit from the top-left: highlight, body, shaded lower-right rim."""
    w, hgt = len(shape[0]), len(shape)
    px = {}
    for j, row in enumerate(shape):
        for i, ch in enumerate(row):
            if ch != "X":
                continue
            right_edge = i + 1 >= w or row[i + 1] != "X"
            lower_edge = j + 1 >= hgt or shape[j + 1][i] != "X"
            px[(ox + i, oy + j)] = "g" if (right_edge or lower_edge or j >= hgt - 2) else "G"
    # shine on the left lobe
    px[(ox + 1, oy)] = "Gh" if (ox + 1, oy) in px else px.get((ox + 1, oy))
    px[(ox + 1, oy + 1)] = "Gh"
    if w >= 7:
        px[(ox + 2, oy + 1)] = "G"
        px[(ox + 1, oy + 2)] = "Gh"
    return {k: v for k, v in px.items() if v}


def gem(shape, ox, oy):
    """Any other stone shape, lit from the top-left: a 2-3 pixel glint in the top-left,
    body colour, and the lower-right rim in shadow."""
    hgt = len(shape)
    dark_rows = 0 if tuple(shape) in SOFT_SHADE else 2
    cells = {(i, j) for j, row in enumerate(shape) for i, ch in enumerate(row) if ch != "."}
    px = {}
    for (i, j) in cells:
        right_edge = (i + 1, j) not in cells
        lower_edge = (i, j + 1) not in cells
        px[(ox + i, oy + j)] = "g" if (right_edge or lower_edge or j >= hgt - dark_rows) else "G"
    # glint: the top-left-most cells one step in from the rim
    inner = [(i, j) for (i, j) in cells if all(n in cells for n in
             ((i - 1, j), (i, j - 1), (i + 1, j), (i, j + 1)))]
    if inner:
        best = min(i + j for i, j in inner)
        for (i, j) in inner:
            if i + j <= best + 1 and j <= hgt // 2 and shape[j][i] == "X":
                px[(ox + i, oy + j)] = "Gh"
    extra = {"o": "Gs", "c": "Fc", "w": "L", "s": "M", "l": "Lf", "k": "lf", "h": "Gh"}
    for j, row in enumerate(shape):
        for i, ch in enumerate(row):
            if ch in extra:
                px[(ox + i, oy + j)] = extra[ch]
    return px


def facet_star(shape, ox, oy):
    """Five-point star cut like a gem: every arm has a light half and a dark half, the
    halves facing the top-left light are brightest."""
    cells = [(i, j) for j, row in enumerate(shape) for i, ch in enumerate(row) if ch == "X"]
    w = max(len(r) for r in shape)
    cxs, cys = (w - 1) / 2, len(shape) * 0.55
    arms = [-90, -18, 54, 126, 198]
    px = {}
    for (i, j) in cells:
        if abs(i - cxs) < 0.6 and abs(j - cys) < 0.6:
            px[(ox + i, oy + j)] = "G"
            continue
        th = math.degrees(math.atan2(j - cys, i - cxs))
        a = min(arms, key=lambda a: abs((th - a + 180) % 360 - 180))
        side = 1 if ((th - a + 180) % 360 - 180) > 0 else -1
        normal = math.radians(a + 90 * side)
        dot = math.cos(normal - math.radians(225))
        px[(ox + i, oy + j)] = "Gh" if dot > 0.55 else "G" if dot > -0.35 else "g"
    return px


FACET = []


def rock(shape, ox, oy):
    if shape in HEARTS:
        return heart(shape, ox, oy)
    if shape in FACET:
        return facet_star(shape, ox, oy)
    return gem(shape, ox, oy)


def stamp(grid, layer):
    """Draw a layer with a 1px outline on the cells around it."""
    for (x, y) in layer:
        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (x + a, y + b)
            if n not in layer and 0 <= n[0] < SIZE and 0 <= n[1] < SIZE:
                grid[n[1]][n[0]] = "O"
    for (x, y), k in layer.items():
        if 0 <= x < SIZE and 0 <= y < SIZE:
            grid[y][x] = k


def outline_band(grid, px):
    """Outline the band on every side, including the rim of the hole."""
    for (x, y) in px:
        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (x + a, y + b)
            if n not in px and 0 <= n[0] < SIZE and 0 <= n[1] < SIZE:
                grid[n[1]][n[0]] = "O"
    for (x, y), k in px.items():
        grid[y][x] = k


def glow(g, radius=2):
    filled = {(x, y) for y in range(SIZE) for x in range(SIZE) if g[y][x]}
    outside, todo = set(), [(x, y) for x in range(SIZE) for y in (0, SIZE - 1)] + \
        [(x, y) for y in range(SIZE) for x in (0, SIZE - 1)]
    while todo:
        c = todo.pop()
        if c in outside or c in filled or not (0 <= c[0] < SIZE and 0 <= c[1] < SIZE):
            continue
        outside.add(c)
        todo += [(c[0] + 1, c[1]), (c[0] - 1, c[1]), (c[0], c[1] + 1), (c[0], c[1] - 1)]
    for y in range(SIZE):
        for x in range(SIZE):
            if g[y][x] is None and (x, y) in outside:
                d = min((abs(x - a) + abs(y - b) for a, b in filled), default=99)
                if d <= radius:
                    g[y][x] = "gl1" if d == 1 else "gl2"


def new():
    return [[None] * SIZE for _ in range(SIZE)]


def design(R, r, h, elev, cy, heart_shape=HEART7, heart_y=1, setting=False,
           sparkles=False, aura=False, cx=7.5, fill_hole=False,
           sparkle_at=((1, 2), (2, 1), (2, 2), (3, 2), (2, 3), (14, 1), (13, 4))):
    def f():
        g = new()
        outline_band(g, band(cx, cy, R, r, h, elev))
        hw = max(len(row) for row in heart_shape)
        hx = int(round(cx - hw / 2 + 0.01))
        if setting:   # little metal cup holding the stone on the band (off by default)
            stamp(g, {(hx + hw // 2 - 1, heart_y + len(heart_shape)): "M",
                      (hx + hw // 2, heart_y + len(heart_shape)): "K",
                      (hx + hw // 2 + 1, heart_y + len(heart_shape)): "K"})
        stamp(g, rock(heart_shape, hx, heart_y))
        if fill_hole:
            # the ring's hole = cells the band alone boxes in. Dark fill: only the empty
            # specks there. Tint fill: the whole hole, except the outline hugging the stone.
            bpx = band(cx, cy, R, r, h, elev)
            hpx = rock(heart_shape, hx, heart_y)
            seen, todo = set(), [(x, y) for x in range(SIZE) for y in (0, SIZE - 1)] + \
                [(x, y) for y in range(SIZE) for x in (0, SIZE - 1)]
            while todo:
                c = todo.pop()
                if c in seen or not (0 <= c[0] < SIZE and 0 <= c[1] < SIZE) or c in bpx:
                    continue
                seen.add(c)
                todo += [(c[0] + 1, c[1]), (c[0] - 1, c[1]), (c[0], c[1] + 1), (c[0], c[1] - 1)]
            hugs = {(x + a, y + b) for (x, y) in hpx for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))}
            for y in range(SIZE):
                for x in range(SIZE):
                    if (x, y) in seen or (x, y) in bpx or (x, y) in hpx:
                        continue
                    if fill_hole is True:
                        if g[y][x] is None:
                            g[y][x] = "O"
                    elif (x, y) not in hugs:
                        g[y][x] = fill_hole
        if sparkles:
            for x, y in sparkle_at:
                if g[y][x] is None:
                    g[y][x] = "Tw"
        if aura:
            glow(g)
        return g
    return f


def colour(grid, material, gem_name):
    pal = {**MATERIALS[material], **GEMS[gem_name]}
    return [[(pal[k] if len(pal[k]) == 4 else (*pal[k], 255)) if k else (0, 0, 0, 0) for k in row]
            for row in grid]


def png_bytes(rows):
    h, w = len(rows), len(rows[0])
    raw = bytearray()
    for row in rows:
        raw.append(0)
        for p in row:
            raw.extend(p)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b""))


def write_png(path, rows):
    path.write_bytes(png_bytes(rows))


def render(designs, filename, cols=2):
    """Rows of designs, pink + blue at 8x, plus a 1x and 2x copy (game size) on the right."""
    SCALE, PAD = 8, 2
    BG, TILE = (26, 24, 34, 255), (44, 40, 54, 255)
    cell = SIZE + PAD * 2
    small_w = SIZE * 3 + PAD * 3       # 1x pink, 2x pink
    W = (cols * cell + PAD) * SCALE + small_w
    H = (len(designs) * cell + PAD) * SCALE
    sheet = [[BG] * W for _ in range(H)]

    def blit(px, ox, oy, scale):
        for y in range(SIZE * scale):
            for x in range(SIZE * scale):
                p = px[y // scale][x // scale]
                if p[3]:
                    a = p[3] / 255
                    bg = sheet[oy + y][ox + x]
                    sheet[oy + y][ox + x] = tuple(round(p[i] * a + bg[i] * (1 - a)) for i in range(3)) + (255,)

    for r, (name, fn, material) in enumerate(designs):
        grid = fn()
        for c, gem_name in enumerate(("pink", "blue")):
            px = colour(grid, material, gem_name)
            ox, oy = (PAD + c * cell) * SCALE, (PAD + r * cell) * SCALE
            for y in range((SIZE + PAD) * SCALE):
                for x in range((SIZE + PAD) * SCALE):
                    sheet[oy - PAD * SCALE // 2 + y][ox - PAD * SCALE // 2 + x] = TILE
            blit(px, ox, oy, SCALE)
        sx = (cols * cell + PAD) * SCALE
        oy = (PAD + r * cell) * SCALE
        pink = colour(grid, material, "pink")
        blit(pink, sx, oy, 1)
        blit(pink, sx + SIZE + PAD, oy, 2)
    out = ROOT / "tools" / filename
    write_png(out, sheet)
    print("wrote", out)


def gallery(sections, filename, title, gems=("pink", "blue")):
    """One HTML page: labelled sections, each design in every colour of `gems`, at 8x and at
    game size."""
    parts = []
    for heading, note, designs in sections:
        cards = []
        for name, fn, material in designs:
            grid = fn()
            imgs = [(g, "data:image/png;base64," + base64.b64encode(png_bytes(colour(grid, material, g))).decode())
                    for g in gems]
            big = "".join(f'<div class="swatch"><img src="{src}" alt=""><span>{html.escape(g.split(" ")[-1])}</span></div>'
                          for g, src in imgs)
            small = "".join(f'<img src="{src}" alt="">' for g, src in imgs)
            cards.append(f"""<figure><div class="big">{big}</div>
<div class="small">{small}<span>game size</span></div>
<figcaption>{html.escape(name)}</figcaption></figure>""")
        note_html = f"<p>{html.escape(note)}</p>" if note else ""
        parts.append(f'<section><h2>{html.escape(heading)}</h2>{note_html}<div class="grid">{"".join(cards)}</div></section>')
    page = f"""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><title>{html.escape(title)}</title>
<style>
body {{ background: #1a1822; color: #e8e4f0; font: 15px/1.5 system-ui, sans-serif; margin: 32px; }}
h1 {{ font-size: 22px; margin: 0 0 4px; }} h2 {{ font-size: 17px; margin: 32px 0 2px; }}
p {{ color: #a9a3b8; margin: 0 0 14px; }}
.grid {{ display: flex; flex-wrap: wrap; gap: 16px; }}
figure {{ margin: 0; background: #2c2836; border-radius: 10px; padding: 12px; }}
img {{ image-rendering: pixelated; display: block; }}
.big {{ display: flex; flex-wrap: wrap; gap: 8px; }} .big img {{ width: 112px; height: 112px; background: #24202e; }}
.swatch span {{ display: block; text-align: center; color: #a9a3b8; font-size: 12px; margin-top: 2px; }}
.small {{ display: flex; gap: 6px; align-items: center; margin-top: 8px; color: #8a8498; font-size: 12px; }}
.small img {{ width: 16px; height: 16px; }}
figcaption {{ margin-top: 6px; font-weight: 600; }}
</style></head><body><h1>{html.escape(title)}</h1>
<p>Silver J2 ring. 16x16 sprites shown at 7x and at real size. Mock-ups only; nothing installed.</p>
{"".join(parts)}</body></html>"""
    out = ROOT / "tools" / filename
    out.write_text(page, encoding="utf-8")
    print("wrote", out)


def band_gallery(bands, shapes, gems, filename, title):
    """One card per band material: the heart in every stone colour, then every kept shape."""
    def img(fn, material, g):
        src = "data:image/png;base64," + base64.b64encode(png_bytes(colour(fn(), material, g))).decode()
        return f'<img src="{src}" alt="">'
    cards = []
    first_shape = shapes[0][1]
    for label, material in bands:
        row1 = "".join(f'<div class="swatch">{img(first_shape, material, g)}<span>{html.escape(g.split(" ")[-1])}</span></div>'
                       for g in gems)
        row2 = "".join(f'<div class="swatch">{img(fn, material, g)}<span>{html.escape(name)}</span></div>'
                       for (name, fn), g in zip(shapes, gems))
        small = "".join(img(fn, material, g) for (name, fn), g in zip(shapes, gems))
        cards.append(f"""<figure><figcaption>{html.escape(label)}</figcaption>
<div class="big">{row1}</div><div class="big">{row2}</div>
<div class="small">{small}<span>game size</span></div></figure>""")
    page = f"""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><title>{html.escape(title)}</title>
<style>
body {{ background: #1a1822; color: #e8e4f0; font: 15px/1.5 system-ui, sans-serif; margin: 32px; }}
h1 {{ font-size: 22px; margin: 0 0 4px; }} p {{ color: #a9a3b8; margin: 0 0 18px; }}
.grid {{ display: flex; flex-wrap: wrap; gap: 16px; }}
figure {{ margin: 0; background: #2c2836; border-radius: 10px; padding: 12px; }}
figcaption {{ font-weight: 600; font-size: 16px; margin-bottom: 8px; }}
img {{ image-rendering: pixelated; display: block; }}
.big {{ display: flex; flex-wrap: wrap; gap: 6px; margin-bottom: 8px; }}
.big img {{ width: 80px; height: 80px; background: #24202e; }}
.swatch span {{ display: block; text-align: center; color: #a9a3b8; font-size: 11px; margin-top: 2px; }}
.small {{ display: flex; gap: 6px; align-items: center; color: #8a8498; font-size: 12px; }}
.small img {{ width: 16px; height: 16px; }}
</style></head><body><h1>{html.escape(title)}</h1>
<p>Each band: top row = heart in every stone colour, bottom row = every kept shape.
16x16 sprites at 5x and at real size. Mock-ups only; nothing installed.</p>
<div class="grid">{"".join(cards)}</div></body></html>"""
    out = ROOT / "tools" / filename
    out.write_text(page, encoding="utf-8")
    print("wrote", out)


# ---- sheets, in the order they were made -----------------------------------------------

DESIGNS = [
    ("P1 pearl, chunky band (closest to the reference)", design(6.9, 4.7, 2.6, 38, 8.6), "pearl"),
    ("P2 pearl, slimmer band", design(6.9, 5.4, 2.2, 38, 8.8), "pearl"),
    ("P3 pearl, lower angle (more side showing)", design(7.0, 5.0, 3.0, 28, 8.4), "pearl"),
    ("P4 pearl, higher angle (more hole showing)", design(6.8, 4.8, 2.2, 52, 8.8), "pearl"),
    ("P5 gold, chunky", design(6.9, 4.7, 2.6, 38, 8.6), "gold"),
    ("P6 silver + sparkles", design(6.9, 4.9, 2.4, 38, 8.7, sparkles=True), "silver"),
    ("P7 pearl + soft aura (like the current icon)", design(6.2, 4.3, 2.3, 38, 9.0, heart_y=2,
                                                          aura=True), "pearl"),
]

# Silver, P2 slimness, heart moved to the front (bottom) of the band
SLIM = (6.9, 5.4, 2.2, 38)
DESIGNS_FRONT = [
    ("F1 heart on the front of the band", design(*SLIM, 6.3, heart_y=9), "silver"),
    ("F2 smaller heart on the front", design(*SLIM, 6.8, heart_shape=HEART5, heart_y=10), "silver"),
    ("F3 heart hanging lower, half below the band", design(*SLIM, 5.6, heart_y=10), "silver"),
    ("F4 F1 + sparkles", design(*SLIM, 6.3, heart_y=9, sparkles=True,
                                sparkle_at=((2, 12), (1, 13), (2, 13), (3, 13), (2, 14), (13, 12), (14, 14))), "silver"),
    ("F5 F1 + soft aura", design(6.2, 4.8, 2.0, 38, 6.6, heart_y=9, aura=True), "silver"),
]

DESIGNS_F3 = [
    ("F3 as before", design(*SLIM, 5.6, heart_y=10), "silver"),
    ("F3a heart 1px higher", design(*SLIM, 5.9, heart_y=9), "silver"),
    ("F3b heart 2px higher", design(*SLIM, 6.4, heart_y=9), "silver"),
]

# F3 with the heart 4-6px higher; the ring moves down to stay centred
DESIGNS_F3_UP = [
    ("F3 +4px", design(*SLIM, 7.6, heart_y=8), "silver"),
    ("F3 +5px", design(*SLIM, 7.6, heart_y=7), "silver"),
    ("F3 +6px", design(*SLIM, 7.6, heart_y=6), "silver"),
]

# F3 +4 with a cleaner join: band shrunk to fit the 16px square with its outline, and
# ring + 8-wide heart both centred on the same line (between columns 7 and 8)
JOIN = dict(heart_shape=HEART8, heart_y=8, cx=8.0)
DESIGNS_F3_JOIN = [
    ("F3+4 as before", design(*SLIM, 7.6, heart_y=8), "silver"),
    ("J1 centred, see-through gaps by the heart", design(6.4, 4.9, 2.2, 38, 7.4, **JOIN), "silver"),
    ("J2 centred, gaps filled dark", design(6.4, 4.9, 2.2, 38, 7.4, fill_hole=True, **JOIN), "silver"),
]

DESIGNS_TINT = [
    ("J2 as before (dark)", design(6.4, 4.9, 2.2, 38, 7.4, fill_hole=True, **JOIN), "silver"),
    ("T1 light see-through tint", design(6.4, 4.9, 2.2, 38, 7.4, fill_hole="Ht1", **JOIN), "silver"),
    ("T2 stronger see-through tint", design(6.4, 4.9, 2.2, 38, 7.4, fill_hole="Ht2", **JOIN), "silver"),
    ("T3 solid tint (how it would look held in hand)", design(6.4, 4.9, 2.2, 38, 7.4, fill_hole="Hts", **JOIN), "silver"),
]


def j2(shape, top):
    """The chosen J2 ring with any stone; `top` = the stone's top pixel row."""
    cx = 8.0 if max(len(r) for r in shape) % 2 == 0 else 7.5
    return design(6.4, 4.9, 2.2, 38, 7.4, heart_shape=shape, heart_y=top, cx=cx, fill_hole=True)


DESIGNS_STONES = [
    ("S1 heart (J2)", j2(HEART8, 8), "silver"),
    ("S2 round", j2(ROUND, 8), "silver"),
    ("S3 oval", j2(OVAL, 8), "silver"),
    ("S4 cushion", j2(CUSHION, 8), "silver"),
    ("S5 emerald cut (square)", j2(EMERALD, 8), "silver"),
]
DESIGNS_STONES2 = [
    ("S6 diamond", j2(DIAMOND, 7), "silver"),
    ("S7 brilliant cut", j2(BRILLIANT, 8), "silver"),
    ("S8 pear / teardrop", j2(PEAR, 7), "silver"),
    ("S9 crystal", j2(CRYSTAL, 7), "silver"),
    ("S10 star", j2(STAR, 8), "silver"),
]
DESIGNS_STONES3 = [
    ("S10 star, 1px lower", j2(STAR, 8), "silver"),
    ("S11 sparkle (4-point star)", j2(SPARKLE, 8), "silver"),
    ("S12 crescent moon", j2(MOON, 8), "silver"),
    ("S13 flower, gold centre", j2(FLOWER, 8), "silver"),
    ("S14 bow", j2(BOW, 8), "silver"),
    ("S15 trillion (triangle)", j2(TRILLION, 8), "silver"),
]
DESIGNS_STONES4 = [
    ("S16 hexagon", j2(HEXAGON, 7), "silver"),
    ("S17 cat face", j2(CAT, 8), "silver"),
    ("S18 crown", j2(CROWN, 8), "silver"),
    ("S19 mushroom", j2(MUSHROOM, 8), "silver"),
    ("S20 paw print", j2(PAW, 7), "silver"),
]
DESIGNS_STONES5 = [
    ("star A, chunky", j2(STAR_A, 8), "silver"),
    ("star B, pointy", j2(STAR_B, 8), "silver"),
    ("star C, wide (S10 redone)", j2(STAR_C, 8), "silver"),
    ("star D, rounder", j2(STAR_D, 8), "silver"),
    ("S12 crescent moon, centred", j2(MOON_CENTRED, 8), "silver"),
    ("S14 bow", j2(BOW, 8), "silver"),
]
DESIGNS_STONES6 = [
    ("S21 cherries (a pair)", j2(CHERRIES, 8), "silver"),
    ("S22 love padlock", j2(PADLOCK, 8), "silver"),
    ("S23 tulip", j2(TULIP, 8), "silver"),
    ("S24 music note", j2(NOTE, 8), "silver"),
    ("S25 strawberry", j2(STRAWBERRY, 8), "silver"),
    ("S26 infinity", j2(INFINITY, 9), "silver"),
]

FACET.extend([STAR_CUT9, STAR_CUT7])


def star_twinkles(top):
    """Gem-cut star plus three little twinkles around it."""
    base = j2(STAR_CUT7, top)

    def f():
        g = base()
        for x, y in [(2, 12), (13, 12), (12, 14), (3, 14)]:
            if g[y][x] is None:
                g[y][x] = "Tw"
        return g
    return f


GALLERY = [
    ("Kept rings, pastel colours", "Star moved up 1px, crescent moon moved left 1px.", [
        ("Heart (J2)", j2(HEART8, 8), "silver"),
        ("Star", j2(STAR, 7), "silver"),
        ("Crescent moon", j2(MOON_KEPT, 8), "silver"),
        ("Bow", j2(BOW, 8), "silver"),
        ("Music note", j2(NOTE, 8), "silver"),
    ]),
]

if __name__ == "__main__":
    render(DESIGNS, "PromiseRing_perspective_8x.png")
    render(DESIGNS_FRONT, "PromiseRing_perspective2_8x.png")
    render(DESIGNS_F3, "PromiseRing_perspective3_8x.png")
    render(DESIGNS_F3_UP, "PromiseRing_perspective4_8x.png")
    render(DESIGNS_F3_JOIN, "PromiseRing_perspective5_8x.png")
    render(DESIGNS_TINT, "PromiseRing_perspective6_8x.png")
    render(DESIGNS_STONES, "PromiseRing_stones_8x.png")
    render(DESIGNS_STONES2, "PromiseRing_stones2_8x.png")
    render(DESIGNS_STONES3, "PromiseRing_stones3_8x.png")
    render(DESIGNS_STONES4, "PromiseRing_stones4_8x.png")
    render(DESIGNS_STONES5, "PromiseRing_stones5_8x.png")
    render(DESIGNS_STONES6, "PromiseRing_stones6_8x.png")
    gallery(GALLERY, "PromiseRing_gallery.html", "Promise Ring designs: kept, in pastels",
            gems=tuple("pastel " + k for k in PASTELS))
    bright = [
        ("Star, a touch smaller", "The kept star next to two slightly smaller versions.", [
            ("Star as it is now", j2(STAR, 7), "silver"),
            ("Star A: top point 1px shorter", j2(STAR_SMALL_A, 8), "silver"),
            ("Star B: 2px narrower", j2(STAR_SMALL_B, 7), "silver"),
        ]),
        ("Kept rings, strong colours", "Pink and blue are the mod's current colours.", GALLERY[0][2]),
    ]
    gallery(bright, "PromiseRing_gallery_bright.html", "Promise Ring designs: kept, in strong colours",
            gems=tuple("bright " + k for k in BRIGHTS))
    band_gallery(
        [("Silver", "silver"), ("Gold", "gold"), ("Rose gold", "rose"), ("Pearl", "pearl"),
         ("Copper", "copper"), ("Black", "black"), ("Lavender", "lavender"), ("Mint", "mint")],
        [(name, fn) for name, fn, _ in GALLERY[0][2]],
        tuple("bright " + k for k in BRIGHTS),
        "PromiseRing_bands.html", "Promise Ring band colours")
    band_gallery(
        [("White gold", "white gold"), ("Bronze", "bronze"), ("Wood", "wood"), ("Ruby red", "ruby"),
         ("Coral", "coral"), ("Candy pink", "candy"), ("Lemon", "lemon"), ("Sky blue", "sky"),
         ("Navy", "navy")],
        [(name, fn) for name, fn, _ in GALLERY[0][2]],
        tuple("bright " + k for k in BRIGHTS),
        "PromiseRing_bands2.html", "Promise Ring band colours, batch 2")


# ---- Export the chosen rings as the mod's real 16x16 sprites ---------------------------
# Every shape in every strong colour, on the silver J2 band. Item names must match
# PromiseRingsMod.RingObjectName and Setup.ItemName: PromiseRing<Shape><Colour>.
#   <Item>.png      = inventory/hotbar icon
#   <Item>Held.png  = held-in-hand / dropped sprite (same picture: no see-through pixels)
RING_SHAPES = [("Heart", HEART8, 8), ("Star", STAR, 7), ("Moon", MOON_KEPT, 8),
               ("Bow", BOW, 8), ("Note", NOTE, 8)]
# The mod's ring colours, named after gemstones (milestone 9, picked from the colour mock-ups).
# Keys are the colour part of the item IDs (PromiseRing<Shape><Colour>); same order as
# PromiseRingsMod.RingColours and the setup script's Colours.
RING_PALETTES = {
    "Ruby":       pastel((210, 20, 60), (160, 10, 44), (255, 120, 140), (100, 4, 28)),
    "FireOpal":   pastel((255, 140, 30), (224, 96, 16), (255, 210, 150), (156, 62, 8)),
    "Citrine":    pastel((255, 186, 30), (220, 136, 12), (255, 228, 140), (150, 84, 6)),
    "RoseQuartz": BRIGHTS["pink"],
    # Iridescent: lavender shade, bluish deep shade
    "Pearl":      pastel((246, 240, 236), (208, 198, 228), (255, 255, 255), (150, 168, 198)),
    "Diamond":    pastel((210, 240, 255), (140, 206, 240), (255, 255, 255), (90, 150, 200)),
    "Emerald":    pastel((20, 180, 100), (10, 134, 72), (130, 236, 170), (6, 90, 48)),
    "Turquoise":  pastel((40, 214, 210), (20, 166, 170), (160, 250, 244), (10, 110, 118)),
    "Sapphire":   pastel((40, 110, 240), (24, 70, 196), (150, 196, 255), (14, 40, 140)),
    "Amethyst":   pastel((136, 60, 210), (96, 34, 168), (196, 150, 255), (60, 16, 120)),
    "Tanzanite":  pastel((176, 162, 248), (138, 124, 218), (224, 216, 255), (90, 78, 172)),
    "Onyx":       pastel((96, 92, 116), (62, 58, 78), (200, 198, 224), (34, 31, 44)),
}
GEMS.update({"ring " + k: v for k, v in RING_PALETTES.items()})
RING_COLOURS = list(RING_PALETTES)


def ring_item_name(shape, colour_name):
    return f"PromiseRing{shape}{colour_name}"


# Unity import settings for the ring sprites (point filter, 16 px per unit, no compression),
# as the first ring sprite had them. guid and spriteID are replaced per file.
SPRITE_META_TEMPLATE = """fileFormatVersion: 2
guid: a0a6311031744dc6b96a98c549fa4af3
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 16
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Server
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: a62d57424911436aad494ac1900e7c4b
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def write_sprite_meta(png_path):
    """Writes the .meta (Unity import settings) for a new sprite, with fresh IDs."""
    import re
    import uuid
    meta = png_path.with_name(png_path.name + ".meta")
    if meta.exists():
        return
    template = SPRITE_META_TEMPLATE
    text = re.sub(r"^guid: \w+", "guid: " + uuid.uuid4().hex, template, count=1, flags=re.M)
    text = re.sub(r"spriteID: \w+", "spriteID: " + uuid.uuid4().hex, text, count=1)
    meta.write_text(text, encoding="utf-8", newline="\n")
    print("wrote", meta)


def install():
    art = ROOT / "Assets" / "PromiseRings" / "Art"
    sprites = {}
    for shape, stone, top in RING_SHAPES:
        grid = j2(stone, top)()
        for colour_name in RING_COLOURS:
            rows = colour(grid, "silver", "ring " + colour_name)
            sprites[(shape, colour_name)] = rows
            item = ring_item_name(shape, colour_name)
            for suffix in ("", "Held"):
                out = art / f"{item}{suffix}.png"
                write_png(out, rows)
                write_sprite_meta(out)
            print("installed", item)
    # README preview: one row per shape, one column per colour, 8x, on transparent
    gap, scale = 2, 8
    blank = (0, 0, 0, 0)
    sheet = []
    for r, (shape, _, _) in enumerate(RING_SHAPES):
        if r:
            sheet += [[blank] * ((SIZE + gap) * len(RING_COLOURS) - gap) for _ in range(gap)]
        for y in range(SIZE):
            row = []
            for c, colour_name in enumerate(RING_COLOURS):
                if c:
                    row += [blank] * gap
                row += sprites[(shape, colour_name)][y]
            sheet.append(row)
    big = [[sheet[y // scale][x // scale] for x in range(len(sheet[0]) * scale)] for y in range(len(sheet) * scale)]
    write_png(ROOT / "tools" / "PromiseRings_icons_8x.png", big)
    print("wrote tools/PromiseRings_icons_8x.png")


if __name__ == "__main__":
    import sys
    if "--install" in sys.argv:
        install()
