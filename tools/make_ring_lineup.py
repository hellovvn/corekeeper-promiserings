"""Mock-up: 30 ring variants (5 shapes x 6 colours) for a paged Keepsake Bench menu.

    python tools/make_ring_lineup.py            ->  tools/RingLineup_30_8x.png
    python tools/make_ring_lineup.py <atlas>    ->  also writes a 1x atlas (6 cols x 5 rows of 16 px)

Reuses the drawing code of tools/make_ring_options.py (without running its own sheets).
Preview only; nothing here touches the mod's assets.
"""
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
src = (ROOT / "tools" / "make_ring_options.py").read_text(encoding="utf-8")
ns = {"__file__": str(ROOT / "tools" / "make_ring_options.py")}
exec(src[: src.index("half = d_half_heart()")], ns)   # helpers + designs only, no sheet output


def gem(G, g, L2, M2, gl):
    return {"gl1": (*G, 110), "gl2": (*G, 45), "gl": gl, "G": G, "g": g, "L2": L2, "M2": M2}


ns["GEMS"].update({
    "red": gem((240, 64, 72), (170, 30, 44), (255, 190, 190), (240, 120, 124), (110, 30, 40)),
    "purple": gem((176, 110, 240), (110, 60, 180), (226, 200, 255), (190, 150, 240), (70, 40, 110)),
    "green": gem((90, 210, 120), (40, 140, 70), (200, 250, 210), (130, 220, 150), (30, 90, 50)),
    "gold": gem((255, 206, 70), (200, 140, 30), (255, 240, 190), (250, 214, 120), (110, 80, 20)),
})
COLOURS = ["pink", "blue", "red", "purple", "green", "gold"]
SHAPES = [
    ("Promise Ring (current)", ns["d_glow"]()),
    ("Heart Band", ns["d_heart_band"]()),
    ("Golden Heart", ns["d_heart_band_gold"]()),
    ("Claw-set", ns["d_prongs"]()),
    ("Charm", ns["d_charm"]()),
]


def icon(shape, colour):
    fn, material = shape[1]
    fn = fn[0] if isinstance(fn, tuple) else fn
    return ns["colour"](fn(), material, colour)


def atlas():
    rows = []
    for shape in SHAPES:
        icons = [icon(shape, c) for c in COLOURS]
        for y in range(16):
            rows.append([p for ic in icons for p in ic[y]])
    return rows


def sheet(scale=8, pad=2):
    BG, TILE = (34, 30, 40, 255), (58, 52, 66, 255)
    cell = 16 + pad * 2
    W, H = len(COLOURS) * cell * scale, len(SHAPES) * cell * scale
    img = [[BG] * W for _ in range(H)]
    for r, shape in enumerate(SHAPES):
        for c, col in enumerate(COLOURS):
            px = icon(shape, col)
            ox, oy = c * cell * scale, r * cell * scale
            for y in range(cell * scale):
                for x in range(cell * scale):
                    img[oy + y][ox + x] = TILE if pad * scale // 2 <= x < (cell - pad // 2) * scale and pad * scale // 2 <= y < (cell - pad // 2) * scale else BG
            for y in range(16 * scale):
                for x in range(16 * scale):
                    p = px[y // scale][x // scale]
                    if p[3]:
                        bg = img[oy + pad * scale + y][ox + pad * scale + x]
                        a = p[3] / 255
                        img[oy + pad * scale + y][ox + pad * scale + x] = tuple(round(p[i] * a + bg[i] * (1 - a)) for i in range(3)) + (255,)
    return img


ns["write_png"](ROOT / "tools" / "RingLineup_30_8x.png", sheet())
print("wrote", ROOT / "tools" / "RingLineup_30_8x.png")
if len(sys.argv) > 1:
    ns["write_png"](Path(sys.argv[1]), atlas())
    print("wrote", sys.argv[1])
