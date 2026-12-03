"""Mock-up sheet of crafting-bench designs for the Promise Rings (32x32 each = 2x2 tiles).

    python tools/make_bench_options.py   ->  tools/RingBench_options_8x.png
                                              tools/RingBench_keepsake_options_8x.png (variations of 6)

Preview only; nothing here touches the mod's assets. Each bench is drawn on a 16px
floor grid so you can see how big it would be in game (one floor square = one tile).

Style follows the game's own workbenches: seen almost straight from above, so the
tabletop fills most of the sprite inside a framed rim, with a thin front strip and
stubby legs. Colours are bright flat blocks; outlines are the darkest shade of the
material (dark brown on wood), never black. Tools lie flat on the top.
"""
import struct
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
W = H = 32

WOOD = {"O": (58, 34, 26), "D": (96, 58, 36), "K": (138, 86, 48), "M": (176, 116, 62), "L": (206, 148, 82), "H": (232, 184, 110)}
DARKWOOD = {"O": (40, 22, 22), "D": (68, 38, 34), "K": (98, 56, 44), "M": (128, 76, 56), "L": (156, 98, 68), "H": (186, 126, 88)}
STONE = {"O": (40, 38, 52), "D": (74, 72, 92), "K": (104, 104, 126), "M": (140, 142, 164), "L": (176, 180, 200), "H": (210, 214, 230)}
ANCIENT = {"O": (18, 34, 42), "D": (32, 62, 72), "K": (46, 94, 102), "M": (66, 130, 134), "L": (100, 172, 166), "H": (158, 226, 208)}
IRON = {"O": (30, 32, 44), "D": (52, 56, 74), "K": (74, 80, 104), "M": (102, 110, 138), "L": (140, 150, 180), "H": (186, 196, 222)}
METAL = {"H": (214, 224, 240), "L": (170, 184, 212), "M": (120, 134, 170)}
GOLD = {"H": (255, 240, 160), "L": (255, 210, 84), "M": (232, 156, 40), "K": (166, 96, 30)}
PINK = {"H": (255, 214, 234), "L": (255, 170, 208), "G": (255, 100, 168), "g": (200, 48, 118)}
BLUE = {"H": (214, 236, 255), "L": (170, 214, 255), "G": (92, 174, 255), "g": (42, 98, 200)}
VELVET = {"L": (206, 66, 92), "M": (168, 40, 66), "K": (122, 24, 48)}
LEAF = {"L": (132, 210, 90), "M": (74, 160, 64), "K": (40, 104, 52)}
BERRY = {"L": (255, 110, 120), "G": (226, 40, 70), "g": (140, 20, 44)}
CANDLE = {"wax": (250, 238, 214), "waxd": (214, 194, 168), "flame": (255, 206, 80), "core": (255, 250, 220)}


class Canvas:
    def __init__(self):
        self.g = [[None] * W for _ in range(H)]
        self.glow = {}      # (x, y) -> rgba, drawn on empty cells only

    def p(self, x, y, c):
        if 0 <= x < W and 0 <= y < H:
            self.g[y][x] = c

    def get(self, x, y):
        return self.g[y][x] if 0 <= x < W and 0 <= y < H else None

    def rect(self, x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.p(x, y, c)

    def ellipse(self, cx, cy, rx, ry, c):
        for y in range(H):
            for x in range(W):
                if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1:
                    self.p(x, y, c)

    def shape(self, rows, ox, oy, cmap):
        for j, row in enumerate(rows):
            for i, ch in enumerate(row):
                if ch in cmap:
                    self.p(ox + i, oy + j, cmap[ch])

    def outline(self, col):
        add = [(x, y) for y in range(H) for x in range(W) if self.g[y][x] is None and any(
            self.get(x + a, y + b) not in (None, col) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
        for x, y in add:
            self.g[y][x] = col

    def add_glow(self, pts, colour, radius=3, strength=110):
        for y in range(H):
            for x in range(W):
                if self.g[y][x] is not None:
                    continue
                d = min(((x - a) ** 2 + (y - b) ** 2) ** 0.5 for a, b in pts)
                if d <= radius:
                    a = max(0, min(255, round(strength * (1 - (d - 1) / radius))))
                    if a > self.glow.get((x, y), (0, 0, 0, 0))[3]:
                        self.glow[(x, y)] = (*colour, a)


def heart_mask(w, h):
    pts = set()
    for j in range(h):
        for i in range(w):
            x = (i + 0.5 - w / 2) / (w / 2) * 1.18
            y = 1.22 - (j + 0.5) / h * 2.3
            if (x * x + y * y - 1) ** 3 - x * x * y ** 3 <= 0:
                pts.add((i, j))
    return pts


def twin_heart(c, ox, oy, w, h):
    """Heart that is pink on the left and blue on the right, flat colours like the game."""
    pts = {(ox + i, oy + j) for i, j in heart_mask(w, h)}
    for x, y in pts:
        s = PINK if x < ox + w / 2 else BLUE
        if (x - 1, y) not in pts or (x, y - 1) not in pts:
            col = s["L"]
        elif (x + 1, y) not in pts or (x, y + 1) not in pts:
            col = s["g"]
        else:
            col = s["G"]
        c.p(x, y, col)
    c.p(ox + 2, oy + 2, PINK["H"])
    return pts


SMALL_HEART = ["X.X", "XXX", ".X."]


def ck_table(c, pal, x0=1, x1=30, top=3, front=22, legs=26, bottom=29, planks="v", brackets=METAL):
    """A game-style bench body: framed tabletop, thin front strip, stubby corner legs."""
    c.rect(x0, top, x1, front - 1, pal["M"])                  # rim
    c.rect(x0, top, x1, top, pal["H"])
    c.rect(x0 + 2, top + 2, x1 - 2, front - 3, pal["K"])      # inner frame line
    c.rect(x0 + 3, top + 3, x1 - 3, front - 4, pal["L"])      # tabletop
    if planks == "v":
        for x in range(x0 + 7, x1 - 3, 5):
            c.rect(x, top + 3, x, front - 4, pal["M"])
    elif planks == "h":
        for y in range(top + 6, front - 4, 4):
            c.rect(x0 + 3, y, x1 - 3, y, pal["M"])
    c.rect(x0, front - 1, x1, front - 1, pal["K"])
    c.rect(x0, front, x1, legs - 1, pal["K"])                 # front strip
    c.rect(x0, front, x1, front, pal["M"])
    c.rect(x0, legs - 1, x1, legs - 1, pal["D"])
    for lx in (x0 + 1, x1 - 3):                               # legs
        c.rect(lx, legs, lx + 2, bottom, pal["D"])
        c.rect(lx, legs, lx, bottom, pal["K"])
    if brackets:
        for bx, by in ((x0, top), (x1 - 1, top), (x0, front - 2), (x1 - 1, front - 2)):
            c.rect(bx, by, bx + 1, by + 1, brackets["L"])
            c.p(bx, by, brackets["H"])


# ---- designs --------------------------------------------------------------------------

def d_workbench():
    """1. Promise Workbench: wooden jeweller's bench, gem trays, ring mandrel, half-set heart."""
    c = Canvas()
    ck_table(c, WOOD)
    for x0, s in ((5, PINK), (22, BLUE)):                     # gem trays
        c.rect(x0, 6, x0 + 4, 10, METAL["M"])
        c.rect(x0 + 1, 7, x0 + 3, 9, METAL["L"])
        c.shape([".G.", "GLG", ".g."], x0 + 1, 7, {"G": s["G"], "L": s["H"], "g": s["g"]})
    twin_heart(c, 12, 6, 8, 7)                                # the heart being set
    c.shape(["MLLLLHH", "KMMLL..", ".KK...."], 6, 14, {"H": GOLD["H"], "L": GOLD["L"], "M": GOLD["M"], "K": GOLD["K"]})
    c.shape(["H....", ".L...", "..L.L", "...M."], 20, 13, {"H": METAL["H"], "L": METAL["L"], "M": METAL["M"]})  # tweezers
    c.rect(13, 22, 18, 23, WOOD["D"])                         # drawer
    c.rect(15, 22, 16, 22, GOLD["L"])
    c.outline(WOOD["O"])
    return c


def d_altar():
    """2. Twin-heart altar: stone slab with a glowing pink/blue heart inlay and four candles."""
    c = Canvas()
    c.rect(1, 4, 30, 23, STONE["M"])
    c.rect(1, 4, 30, 4, STONE["H"])
    c.rect(3, 6, 28, 21, STONE["K"])
    c.rect(4, 7, 27, 20, STONE["L"])
    for k, y in enumerate(range(10, 20, 3)):                  # flagstone joints
        c.rect(4, y, 27, y, STONE["M"])
        for x in range(6 + (k % 2) * 3, 27, 6):
            c.rect(x, y - 2, x, y - 1, STONE["M"])
    c.rect(1, 24, 30, 28, STONE["K"])                         # plinth front
    c.rect(1, 24, 30, 24, STONE["M"])
    c.rect(1, 28, 30, 28, STONE["D"])
    for x in range(5, 28, 6):
        c.rect(x, 25, x, 27, STONE["D"])
    hole = {(10 + i, 7 + j) for i, j in heart_mask(12, 11)}
    for x, y in hole:                                         # carved rim around the inlay
        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if (x + a, y + b) not in hole:
                c.p(x + a, y + b, STONE["D"])
    heart = twin_heart(c, 10, 7, 12, 11)
    candles = ((2, 3), (28, 3), (2, 20), (28, 20))
    for x, y in candles:
        c.rect(x, y, x + 1, y + 2, CANDLE["wax"])
        c.rect(x + 1, y, x + 1, y + 2, CANDLE["waxd"])
        c.p(x, y - 1, CANDLE["flame"]); c.p(x, y - 2, CANDLE["core"])
    c.outline(STONE["O"])
    c.add_glow([(x, y - 1) for x, y in candles], CANDLE["flame"], 2, 90)
    c.add_glow(list(heart), (255, 150, 210), 3, 70)
    return c


def d_gem_cutter():
    """3. Gem-cutting table: iron bench with a grinding wheel and cut pink/blue gems."""
    c = Canvas()
    ck_table(c, IRON, planks="h", brackets=False)
    for x, y in ((2, 4), (28, 4), (2, 19), (28, 19)):         # rivets
        c.p(x, y, IRON["H"])
    c.rect(4, 6, 13, 18, IRON["D"])                           # wheel housing
    c.rect(5, 7, 12, 17, IRON["K"])
    c.rect(7, 7, 10, 17, STONE["L"])                          # wheel seen from above
    c.rect(7, 7, 7, 17, STONE["H"])
    c.rect(10, 7, 10, 17, STONE["M"])
    c.rect(5, 12, 12, 12, GOLD["M"])                          # axle
    c.p(9, 9, (255, 236, 160)); c.p(11, 10, (255, 200, 80))  # sparks
    c.rect(16, 7, 27, 16, VELVET["M"])                        # cloth
    c.rect(16, 7, 27, 7, VELVET["L"])
    for ox, s in ((17, PINK), (22, BLUE)):
        c.shape([".LG.", "LGGg", ".Gg.", "..g."], ox, 9, {"L": s["H"], "G": s["G"], "g": s["g"]})
    c.shape(["LGg"], 18, 14, {"L": PINK["H"], "G": PINK["G"], "g": PINK["g"]})
    c.shape(["LGg"], 23, 14, {"L": BLUE["H"], "G": BLUE["G"], "g": BLUE["g"]})
    c.outline(IRON["O"])
    return c


def d_berry_press():
    """4. Heart-berry press: wooden bench with a bowl of berry juice and a basket of berries."""
    c = Canvas()
    ck_table(c, WOOD, planks="h")
    c.ellipse(9.5, 11.5, 6, 5, STONE["M"])                    # stone bowl, top-down
    c.ellipse(9.5, 11.5, 5, 4, STONE["L"])
    c.ellipse(9.5, 12, 4, 3, BERRY["g"])
    c.ellipse(9.0, 11.5, 3, 2, BERRY["G"])
    c.p(8, 11, BERRY["L"])
    c.rect(18, 6, 27, 15, WOOD["D"])                          # basket
    c.rect(19, 7, 26, 14, LEAF["K"])
    for x, y in ((19, 7), (23, 7), (21, 10), (19, 11), (24, 11)):
        c.shape(SMALL_HEART, x, y, {"X": BERRY["G"]})
        c.p(x, y, BERRY["L"])
        c.p(x + 1, y + 2, BERRY["g"])
    for x in range(18, 28, 2):
        c.p(x, 15, WOOD["M"])
    c.shape(["..X", ".X.", "X.."], 15, 15, {"X": METAL["L"]})  # little spoon
    c.p(17, 15, METAL["H"])
    c.shape(SMALL_HEART, 13, 22, {"X": PINK["G"]})
    c.shape(SMALL_HEART, 16, 22, {"X": BLUE["G"]})
    c.outline(WOOD["O"])
    return c


def d_ancient():
    """5. Ancient socket: ancient-stone pedestal, glowing grooves, Ancient Gemstone in the middle."""
    c = Canvas()
    c.rect(1, 4, 30, 23, ANCIENT["M"])
    c.rect(1, 4, 30, 4, ANCIENT["H"])
    c.rect(3, 6, 28, 21, ANCIENT["K"])
    c.rect(4, 7, 27, 20, ANCIENT["L"])
    grooves = []
    for x in range(5, 12):                                    # grooves lead to the centre
        grooves += [(x, 13), (31 - x, 13)]
    for y in range(8, 11):
        grooves += [(15, y), (16, y)]
    for x, y in grooves:
        c.p(x, y, PINK["G"] if x < 16 and y == 13 else BLUE["G"] if y == 13 else ANCIENT["H"])
    c.rect(12, 11, 19, 16, ANCIENT["D"])                      # socket
    c.rect(13, 12, 18, 15, ANCIENT["K"])
    gem = {(15, 11): "H", (16, 11): "L", (14, 12): "H", (15, 12): "H", (16, 12): "L", (17, 12): "M",
           (14, 13): "L", (15, 13): "L", (16, 13): "M", (17, 13): "K", (15, 14): "M", (16, 14): "K", (15, 15): "K", (16, 15): "K"}
    gem_pal = {"H": (230, 255, 246), "L": (150, 240, 220), "M": (70, 196, 186), "K": (30, 128, 140)}
    for (x, y), k in gem.items():
        c.p(x, y, gem_pal[k])
    for x0, s in ((5, PINK), (23, BLUE)):                     # side sockets
        c.rect(x0, 16, x0 + 3, 19, ANCIENT["D"])
        c.rect(x0 + 1, 17, x0 + 2, 18, s["G"])
        c.p(x0 + 1, 17, s["H"])
    c.rect(1, 24, 30, 28, ANCIENT["K"])
    c.rect(1, 24, 30, 24, ANCIENT["M"])
    c.rect(1, 28, 30, 28, ANCIENT["D"])
    for x in range(4, 28, 4):
        c.p(x, 26, ANCIENT["H"] if x % 8 else ANCIENT["D"])
    c.outline(ANCIENT["O"])
    c.add_glow(list(gem), ANCIENT["H"], 2, 60)
    return c


def d_keepsake():
    """6. Keepsake bench: dark wood with a velvet ring cushion, two ring slots and drawers."""
    c = Canvas()
    ck_table(c, DARKWOOD, planks=None)
    c.rect(6, 6, 25, 17, VELVET["K"])                         # cushion
    c.rect(7, 7, 24, 16, VELVET["M"])
    c.rect(7, 7, 24, 7, VELVET["L"])
    for y in (10, 14):
        c.rect(9, y, 22, y, VELVET["K"])
    for ox, oy, s in ((10, 8, PINK), (17, 12, BLUE)):         # rings lying in the slots
        c.shape([".SG.", "S..s", ".ss."], ox, oy, {"S": GOLD["L"], "s": GOLD["M"], "G": s["G"]})
        c.p(ox + 1, oy, GOLD["H"])
    for x0 in (4, 18):                                        # drawers
        c.rect(x0, 22, x0 + 9, 24, DARKWOOD["D"])
        c.rect(x0 + 4, 23, x0 + 5, 23, GOLD["L"])
    c.shape(["X.X", "XXX", ".X."], 15, 18, {"X": GOLD["L"]})  # heart lock on the rim
    c.outline(DARKWOOD["O"])
    return c



# ---- variations of the keepsake bench (design 6) --------------------------------------

BIRCH = {"O": (70, 46, 34), "D": (122, 88, 62), "K": (168, 128, 90), "M": (206, 170, 124), "L": (230, 204, 160), "H": (246, 228, 192)}
NAVY = {"L": (74, 96, 176), "M": (48, 66, 140), "K": (30, 40, 96)}
PLUM = {"L": (150, 76, 170), "M": (112, 50, 136), "K": (74, 30, 96)}
PINKVEL = {"L": (240, 120, 176), "M": (206, 78, 140), "K": (150, 44, 100)}
BLUEVEL = {"L": (100, 160, 236), "M": (64, 118, 206), "K": (38, 76, 150)}
SATIN = {"L": (255, 242, 236), "M": (234, 214, 214)}
FLOWER = {"P": (255, 150, 200), "p": (220, 90, 150), "Y": (255, 220, 110)}


def ring_flat(c, ox, oy, s):
    c.shape([".SG.", "S..s", ".ss."], ox, oy, {"S": GOLD["L"], "s": GOLD["M"], "G": s["G"]})
    c.p(ox + 1, oy, GOLD["H"])


def keepsake_front(c, wood, lock=GOLD, lock_x=15, heart=True):
    for x0 in (4, 18):                                        # drawers
        c.rect(x0, 22, x0 + 9, 24, wood["D"])
        c.rect(x0 + 4, 23, x0 + 5, 23, lock["L"])
    if heart:
        c.shape(["X.X", "XXX", ".X."], lock_x, 18, {"X": lock["L"]})  # heart lock on the rim


def cushion(c, vel, x0=6, y0=6, x1=25, y1=17, slots=(10, 14)):
    c.rect(x0, y0, x1, y1, vel["K"])
    c.rect(x0 + 1, y0 + 1, x1 - 1, y1 - 1, vel["M"])
    c.rect(x0 + 1, y0 + 1, x1 - 1, y0 + 1, vel["L"])
    for y in slots:
        c.rect(x0 + 3, y, x1 - 3, y, vel["K"])


def k_light():
    """B. Light birch wood with a navy velvet cushion."""
    c = Canvas()
    ck_table(c, BIRCH, planks=None, brackets=GOLD)
    cushion(c, NAVY)
    ring_flat(c, 10, 8, PINK); ring_flat(c, 17, 12, BLUE)
    keepsake_front(c, BIRCH)
    c.outline(BIRCH["O"])
    return c


def k_split():
    """C. Two cushions side by side, a pink one and a blue one, one ring each."""
    c = Canvas()
    ck_table(c, DARKWOOD, planks=None)
    cushion(c, PINKVEL, 5, 6, 14, 17, slots=(11,))
    cushion(c, BLUEVEL, 17, 6, 26, 17, slots=(11,))
    ring_flat(c, 8, 9, PINK); ring_flat(c, 20, 9, BLUE)
    keepsake_front(c, DARKWOOD)
    c.outline(DARKWOOD["O"])
    return c


def k_heart_pad():
    """D. A heart-shaped velvet pad with both rings resting on it."""
    c = Canvas()
    ck_table(c, DARKWOOD, planks=None)
    pad = {(8 + i, 5 + j) for i, j in heart_mask(16, 13)}
    for x, y in pad:
        edge = any((x + a, y + b) not in pad for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)))
        c.p(x, y, VELVET["K"] if edge else VELVET["L"] if (x - 1, y - 1) not in pad else VELVET["M"])
    ring_flat(c, 11, 8, PINK); ring_flat(c, 17, 8, BLUE)
    keepsake_front(c, DARKWOOD)
    c.outline(DARKWOOD["O"])
    return c


def k_open_box():
    """E. The top opens like a jewellery box: satin-lined lid at the back."""
    c = Canvas()
    c.rect(3, 0, 28, 4, DARKWOOD["M"])                        # lid standing open behind
    c.rect(3, 0, 28, 0, DARKWOOD["H"])
    c.rect(5, 1, 26, 4, SATIN["L"])
    c.rect(5, 3, 26, 3, SATIN["M"])
    ck_table(c, DARKWOOD, top=5, planks=None)
    cushion(c, VELVET, 6, 8, 25, 17, slots=(11, 15))
    ring_flat(c, 10, 9, PINK); ring_flat(c, 17, 13, BLUE)
    for x in (8, 22):
        c.rect(x, 5, x + 1, 5, GOLD["M"])                     # hinges
    keepsake_front(c, DARKWOOD)
    c.outline(DARKWOOD["O"])
    return c


def k_royal():
    """F. Fancier: gold trim and corners, red velvet (chosen)."""
    c = Canvas()
    ck_table(c, DARKWOOD, planks=None, brackets=GOLD)
    c.rect(4, 4, 27, 4, GOLD["M"])
    c.rect(4, 19, 27, 19, GOLD["M"])
    cushion(c, VELVET)
    c.rect(6, 6, 25, 6, GOLD["L"])
    ring_flat(c, 11, 9, PINK); ring_flat(c, 17, 13, BLUE)
    keepsake_front(c, DARKWOOD, heart=False)
    c.rect(1, 25, 30, 25, GOLD["K"])
    c.outline(DARKWOOD["O"])
    return c


def k_flowers():
    """G. Smaller cushion, with a little flower vase and a candle beside it."""
    c = Canvas()
    ck_table(c, DARKWOOD, planks=None)
    cushion(c, VELVET, 10, 6, 25, 17, slots=(10, 14))
    ring_flat(c, 13, 8, PINK); ring_flat(c, 19, 12, BLUE)
    c.rect(4, 11, 7, 15, STONE["L"])                          # vase
    c.rect(4, 15, 7, 15, STONE["M"])
    c.rect(5, 11, 6, 11, STONE["D"])
    for x, y, k in ((4, 7, "P"), (6, 6, "P"), (7, 8, "p"), (5, 9, "Y")):
        c.shape([".X.", "XYX", ".X."], x - 1, y - 1, {"X": FLOWER[k] if k != "Y" else FLOWER["p"], "Y": FLOWER["Y"]})
    c.rect(5, 10, 5, 10, LEAF["M"]); c.rect(6, 9, 6, 10, LEAF["M"])
    c.rect(5, 17, 6, 19, CANDLE["wax"]); c.rect(6, 17, 6, 19, CANDLE["waxd"])
    c.p(5, 16, CANDLE["flame"]); c.p(5, 15, CANDLE["core"])
    keepsake_front(c, DARKWOOD)
    c.outline(DARKWOOD["O"])
    c.add_glow([(5, 16)], CANDLE["flame"], 2, 80)
    return c


def k_original():
    """A. Current keepsake bench."""
    return d_keepsake()


KEEPSAKES = [k_original, k_light, k_split, k_heart_pad, k_open_box, k_royal, k_flowers]

DESIGNS = [d_workbench, d_altar, d_gem_cutter, d_berry_press, d_ancient, d_keepsake]

DIGITS = {
    1: [".X.", "XX.", ".X.", ".X.", "XXX"], 2: ["XX.", "..X", ".X.", "X..", "XXX"],
    3: ["XX.", "..X", ".X.", "..X", "XX."], 4: ["X.X", "X.X", "XXX", "..X", "..X"],
    5: ["XXX", "X..", "XX.", "..X", "XX."], 6: [".XX", "X..", "XX.", "X.X", ".X."],
    "A": [".X.", "X.X", "XXX", "X.X", "X.X"], "B": ["XX.", "X.X", "XX.", "X.X", "XX."],
    "C": [".XX", "X..", "X..", "X..", ".XX"], "D": ["XX.", "X.X", "X.X", "X.X", "XX."],
    "E": ["XXX", "X..", "XX.", "X..", "XXX"], "F": ["XXX", "X..", "XX.", "X..", "X.."],
    "G": [".XX", "X..", "X.X", "X.X", ".XX"],
}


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


def render(filename, designs, labels, cols=3, scale=8, pad=6):
    BG = (34, 30, 40)
    FLOOR = ((86, 70, 62), (78, 63, 56))
    cw, ch = W + pad * 2, H + pad * 2
    rows_n = (len(designs) + cols - 1) // cols
    sw, sh = cols * cw, rows_n * ch
    small = [[BG] * sw for _ in range(sh)]
    for n, fn in enumerate(designs):
        c = fn()
        ox, oy = (n % cols) * cw + pad, (n // cols) * ch + pad
        for y in range(-2, H + 2):                              # 16px floor tiles
            for x in range(-2, W + 2):
                small[oy + y][ox + x] = FLOOR[((x // 16) + (y // 16)) % 2]
        for y in range(H + 1):                                  # contact shadow
            for x in range(W):
                if ((x - 15.5) / 15) ** 2 + ((y - 29.5) / 2.2) ** 2 <= 1:
                    small[oy + y][ox + x] = blend(small[oy + y][ox + x], (0, 0, 0), 0.35)
        for (x, y), g in c.glow.items():
            small[oy + y][ox + x] = blend(small[oy + y][ox + x], g[:3], g[3] / 255)
        for y in range(H):
            for x in range(W):
                if c.g[y][x] is not None:
                    small[oy + y][ox + x] = c.g[y][x]
        for k, glyph in enumerate(labels[n]):                    # label, top-left
            for j, row in enumerate(DIGITS[glyph]):
                for i, chh in enumerate(row):
                    if chh == "X":
                        small[oy - pad + 1 + j][ox - pad + 1 + k * 4 + i] = (230, 220, 235)
        print("".join(map(str, labels[n])), fn.__doc__.strip().split("\n")[0])
    big = [[(*small[y // scale][x // scale], 255) for x in range(sw * scale)] for y in range(sh * scale)]
    out = ROOT / "tools" / filename
    write_png(out, big)
    print("wrote", out)


render("RingBench_options_8x.png", DESIGNS, [[n] for n in range(1, 7)])
render("RingBench_keepsake_options_8x.png", KEEPSAKES, [[6, k] for k in "ABCDEFG"], cols=4)
render("RingBench_chosen_12x.png", [k_royal], [[6, "F"]], cols=1, scale=12)
