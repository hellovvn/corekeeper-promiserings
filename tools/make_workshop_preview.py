"""Steam Workshop preview image (thumbnail) for Promise Rings, built from the mod's own sprites.

    python tools/make_workshop_preview.py            ->  tools/WorkshopPreview_options.png (the SHEET options side by side)
    python tools/make_workshop_preview.py A2         ->  tools/WorkshopPreview.png (512x512, the upload)

Options: A (pair), A2 (pair under a big heart), A3 (pair joined by a heart trail),
A4 (pair inside a heart frame), A5 (A2 with a pink/blue heart),
A6 (A2 with the heart behind the rings), A7 (A2 with the rings leaning in),
D (ring box), E (light beams), F (heart constellation), G (valentine card), B (all 60 rings), C (Keepsake Bench).

Reads the installed sprites in Assets/PromiseRings/Art (run make_ring_perspective.py and
make_keepsake_bench.py with --install first) and scales them up with hard pixel edges.
Steam needs the preview to be smaller than 1 MiB; these PNGs are a few KB. Pure stdlib.
"""
import math
import random
import struct
import sys
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "Assets" / "PromiseRings" / "Art"
SIZE = 512

SHAPES = ["Heart", "Star", "Moon", "Bow", "Note"]
COLOURS = ["Ruby", "FireOpal", "Citrine", "RoseQuartz", "Pearl", "Diamond", "Emerald",
           "Turquoise", "Sapphire", "Amethyst", "Tanzanite", "Onyx"]


# ---- PNG in/out ----------------------------------------------------------------------------

def read_png(path):
    """8-bit RGBA, non-interlaced PNG -> rows of (r, g, b, a)."""
    data = path.read_bytes()
    pos, idat = 8, b""
    while pos < len(data):
        n = struct.unpack(">I", data[pos:pos + 4])[0]
        tag, body = data[pos + 4:pos + 8], data[pos + 8:pos + 8 + n]
        if tag == b"IHDR":
            w, h, depth, ctype = struct.unpack(">IIBB", body[:10])
            assert depth == 8 and ctype == 6, f"{path.name}: expected 8-bit RGBA"
        elif tag == b"IDAT":
            idat += body
        pos += 12 + n
    raw, stride, prev, rows, i = zlib.decompress(idat), w * 4, bytearray(w * 4), [], 0
    for _ in range(h):
        f, line = raw[i], bytearray(raw[i + 1:i + 1 + stride])
        i += 1 + stride
        for x in range(stride):
            a = line[x - 4] if x >= 4 else 0
            b = prev[x]
            c = prev[x - 4] if x >= 4 else 0
            if f == 1: line[x] = (line[x] + a) & 255
            elif f == 2: line[x] = (line[x] + b) & 255
            elif f == 3: line[x] = (line[x] + (a + b) // 2) & 255
            elif f == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                line[x] = (line[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        rows.append([tuple(line[k:k + 4]) for k in range(0, stride, 4)])
        prev = line
    return rows


def write_png(path, img):
    """Rows of (r, g, b) or (r, g, b, a) -> 8-bit PNG."""
    h, w = len(img), len(img[0])
    ctype = 6 if len(img[0][0]) == 4 else 2
    raw = bytearray()
    for row in img:
        raw.append(0)
        for p in row:
            raw.extend(p)
    def chunk(tag, body):
        return struct.pack(">I", len(body)) + tag + body + struct.pack(">I", zlib.crc32(tag + body) & 0xFFFFFFFF)
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, ctype, 0, 0, 0))
                     + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b""))


# ---- Drawing --------------------------------------------------------------------------------

def canvas(top=(34, 18, 48), bottom=(96, 36, 84), seed=7):
    """Night-sky gradient in 16 px bands, with a few pixel sparkles."""
    img = []
    for y in range(SIZE):
        t = (y // 16) / (SIZE // 16 - 1)
        img.append([tuple(round(top[i] + (bottom[i] - top[i]) * t) for i in range(3))] * SIZE)
    rnd = random.Random(seed)
    for _ in range(46):
        x, y, s = rnd.randrange(8, SIZE - 8) // 4 * 4, rnd.randrange(8, SIZE - 8) // 4 * 4, rnd.choice([4, 4, 8])
        col = rnd.choice([(255, 236, 250), (255, 186, 222), (190, 214, 255)])
        rect(img, x, y, s, s, col, 0.55)
    return img


def rect(img, x, y, w, h, col, a=1.0):
    for yy in range(max(0, y), min(SIZE, y + h)):
        row = img[yy]
        for xx in range(max(0, x), min(SIZE, x + w)):
            row[xx] = blend(row[xx], col, a)


def blend(bg, c, a):
    return tuple(round(c[i] * a + bg[i] * (1 - a)) for i in range(3))


def blit(img, sprite, ox, oy, scale):
    for sy, row in enumerate(sprite):
        for sx, (r, g, b, a) in enumerate(row):
            if a:
                rect(img, ox + sx * scale, oy + sy * scale, scale, scale, (r, g, b), a / 255)


def glow(img, cx, cy, radius, col, strength=0.35):
    """Soft round glow in 8 px steps, so it stays pixel-art."""
    step = 8
    for y in range(cy - radius, cy + radius, step):
        for x in range(cx - radius, cx + radius, step):
            d = math.hypot(x + step / 2 - cx, y + step / 2 - cy) / radius
            if d < 1:
                rect(img, x, y, step, step, col, strength * (1 - d) ** 1.6)


HEART = ["01100110", "11111111", "11111111", "01111110", "00111100", "00011000"]

# 5x7 pixel font, just the letters the titles need.
FONT = {
    "P": ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
    "R": ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
    "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
    "M": ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
    "I": ["11111", "00100", "00100", "00100", "00100", "00100", "11111"],
    "S": ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
    "E": ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
    "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
    "G": ["01110", "10001", "10000", "10111", "10001", "10001", "01110"],
    "C": ["01110", "10001", "10000", "10000", "10000", "10001", "01110"],
    "-": ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
    " ": ["000", "000", "000", "000", "000", "000", "000"],
}


def text_width(s, scale):
    return sum((len(FONT[ch][0]) + 1) * scale for ch in s) - scale


def text(img, s, cy, scale, col=(255, 232, 244), shadow=(70, 20, 60)):
    x = (SIZE - text_width(s, scale)) // 2
    y = cy - 7 * scale // 2
    for ch in s:
        glyph = FONT[ch]
        for gy, line in enumerate(glyph):
            for gx, bit in enumerate(line):
                if bit == "1":
                    rect(img, x + gx * scale + scale // 2, y + gy * scale + scale // 2, scale, scale, shadow)
                    rect(img, x + gx * scale, y + gy * scale, scale, scale, col)
        x += (len(glyph[0]) + 1) * scale


def pixel_heart(img, cx, cy, scale, col):
    blit(img, [[(*col, 255) if b == "1" else (0, 0, 0, 0) for b in row] for row in HEART],
         cx - 4 * scale, cy - 3 * scale, scale)


def ring(shape, colour, held=False):
    return read_png(ART / f"PromiseRing{shape}{colour}{'Held' if held else ''}.png")


# ---- Options ---------------------------------------------------------------------------------

def option_a():
    """A pair: two big heart rings facing each other, a little heart between them."""
    img = canvas()
    text(img, "PROMISE RINGS", 70, 6)
    glow(img, 150, 300, 150, (255, 120, 190))
    glow(img, 362, 300, 150, (110, 170, 255))
    blit(img, ring("Heart", "RoseQuartz"), 150 - 96, 300 - 96, 12)
    blit(img, ring("Heart", "Sapphire"), 362 - 96, 300 - 96, 12)
    pixel_heart(img, 256, 300, 5, (255, 110, 170))
    text(img, "CO-OP", 462, 4, col=(255, 196, 226))
    return img


def option_b():
    """The collection: all 60 rings in a 12 x 5 grid under the title."""
    img = canvas()
    text(img, "PROMISE RINGS", 76, 6)
    scale, cell = 2, 40
    x0 = (SIZE - 12 * cell) // 2 + (cell - 16 * scale) // 2
    y0 = 156
    for r, shape in enumerate(SHAPES):
        for c, colour in enumerate(COLOURS):
            blit(img, ring(shape, colour), x0 + c * cell, y0 + r * (cell + 22), scale)
    pixel_heart(img, 256, 470, 4, (255, 110, 170))
    return img


def option_c():
    """The Keepsake Bench with a pair of rings floating above it."""
    img = canvas()
    text(img, "PROMISE RINGS", 70, 6)
    bench = read_png(ART / "KeepsakeBench_down.png")
    glow(img, 256, 400, 140, (255, 200, 140), 0.25)
    blit(img, bench, 256 - 8 * 10, 470 - 18 * 10, 10)
    for cx, shape, colour, tint in [(150, "Heart", "RoseQuartz", (255, 120, 190)),
                                    (362, "Heart", "Sapphire", (110, 170, 255))]:
        glow(img, cx, 195, 90, tint)
        blit(img, ring(shape, colour), cx - 56, 195 - 56, 7)
    pixel_heart(img, 256, 195, 4, (255, 110, 170))
    return img


def option_a2():
    """The pair, close: two rings leaning together under a big heart, title below."""
    img = canvas(top=(52, 20, 52), bottom=(24, 14, 40))
    glow(img, 256, 120, 120, (255, 110, 170), 0.45)
    pixel_heart(img, 256, 120, 11, (255, 96, 160))
    glow(img, 180, 300, 140, (255, 120, 190))
    glow(img, 332, 300, 140, (110, 170, 255))
    blit(img, ring("Heart", "RoseQuartz"), 180 - 88, 300 - 88, 11)
    blit(img, ring("Heart", "Sapphire"), 332 - 88, 300 - 88, 11)
    text(img, "PROMISE RINGS", 452, 6)
    return img


def option_a3():
    """The pair, apart: rings at opposite corners, joined by a trail of little hearts."""
    img = canvas(top=(20, 18, 52), bottom=(84, 30, 80))
    text(img, "PROMISE RINGS", 60, 6)
    glow(img, 130, 210, 120, (255, 120, 190))
    glow(img, 382, 380, 120, (110, 170, 255))
    blit(img, ring("Heart", "RoseQuartz"), 130 - 72, 210 - 72, 9)
    blit(img, ring("Heart", "Sapphire"), 382 - 72, 380 - 72, 9)
    for i, t in enumerate([0.3, 0.43, 0.57, 0.7]):
        x, y = round(130 + (382 - 130) * t), round(210 + (380 - 210) * t)
        mix = tuple(round(a + (b - a) * t) for a, b in zip((255, 110, 170), (120, 170, 255)))
        pixel_heart(img, x, y, 3 + (i in (1, 2)), mix)
    return img


def option_a4():
    """The pair inside a heart: a big pixel-heart frame around both rings."""
    img = canvas(top=(30, 16, 44), bottom=(70, 26, 70))
    text(img, "PROMISE RINGS", 60, 6)
    s = 40  # heart frame, 8 x 6 cells of 40 px
    ox, oy = 256 - 4 * s, 300 - 3 * s
    for gy, line in enumerate(HEART):
        for gx, b in enumerate(line):
            if b == "1":
                rect(img, ox + gx * s, oy + gy * s, s, s, (255, 120, 180), 0.22)
    glow(img, 256, 270, 170, (255, 150, 200), 0.3)
    blit(img, ring("Heart", "RoseQuartz"), 190 - 64, 250 - 64, 8)
    blit(img, ring("Heart", "Sapphire"), 322 - 64, 250 - 64, 8)
    text(img, "CO-OP", 470, 4, col=(255, 196, 226))
    return img


def split_heart(img, cx, cy, scale, left=(255, 96, 160), right=(96, 150, 255)):
    """Big pixel heart, left half pink and right half blue."""
    for gy, line in enumerate(HEART):
        for gx, b in enumerate(line):
            if b == "1":
                rect(img, cx - 4 * scale + gx * scale, cy - 3 * scale + gy * scale, scale, scale,
                     left if gx < 4 else right)


def sparkle(img, cx, cy, s, col=(255, 240, 250)):
    """Four-point pixel sparkle."""
    rect(img, cx - s // 2, cy - s * 2, s, s * 4, col)
    rect(img, cx - s * 2, cy - s // 2, s * 4, s, col)


def option_a5():
    """A2 with a two-colour heart: half rose quartz, half sapphire."""
    img = canvas(top=(52, 20, 52), bottom=(24, 14, 40))
    glow(img, 200, 120, 110, (255, 110, 170), 0.4)
    glow(img, 312, 120, 110, (100, 150, 255), 0.4)
    split_heart(img, 256, 120, 11)
    glow(img, 180, 300, 140, (255, 120, 190))
    glow(img, 332, 300, 140, (110, 170, 255))
    blit(img, ring("Heart", "RoseQuartz"), 180 - 88, 300 - 88, 11)
    blit(img, ring("Heart", "Sapphire"), 332 - 88, 300 - 88, 11)
    text(img, "PROMISE RINGS", 452, 6)
    return img


def option_a6():
    """A2 with the heart behind the rings, framing them, and sparkles around."""
    img = canvas(top=(52, 20, 52), bottom=(24, 14, 40))
    glow(img, 256, 230, 210, (255, 110, 170), 0.4)
    pixel_heart(img, 256, 230, 34, (150, 46, 104))
    glow(img, 190, 250, 110, (255, 120, 190))
    glow(img, 322, 250, 110, (110, 170, 255))
    blit(img, ring("Heart", "RoseQuartz"), 190 - 72, 250 - 72, 9)
    blit(img, ring("Heart", "Sapphire"), 322 - 72, 250 - 72, 9)
    for x, y, k in [(96, 96, 4), (420, 120, 4), (430, 330, 3), (84, 330, 3), (256, 400, 3)]:
        sparkle(img, x, y, k)
    text(img, "PROMISE RINGS", 452, 6)
    return img


def option_a7():
    """A2 with the rings leaning in, one a bit higher, and two small hearts rising."""
    img = canvas(top=(52, 20, 52), bottom=(24, 14, 40))
    glow(img, 256, 110, 120, (255, 110, 170), 0.45)
    pixel_heart(img, 256, 110, 10, (255, 96, 160))
    pixel_heart(img, 168, 176, 3, (255, 150, 200))
    pixel_heart(img, 352, 168, 3, (150, 190, 255))
    glow(img, 184, 288, 140, (255, 120, 190))
    glow(img, 328, 312, 140, (110, 170, 255))
    blit(img, ring("Heart", "RoseQuartz"), 184 - 88, 288 - 88, 11)
    blit(img, ring("Heart", "Sapphire"), 328 - 88, 312 - 88, 11)
    text(img, "PROMISE RINGS", 456, 6)
    return img


def flat(col):
    return [[col] * SIZE for _ in range(SIZE)]


def option_d():
    """Ring box: an open velvet jewellery box holding the pair, title above."""
    img = canvas(top=(40, 18, 44), bottom=(70, 30, 60))
    text(img, "PROMISE RINGS", 64, 6)
    glow(img, 256, 300, 230, (255, 190, 220), 0.3)
    # lid (open, behind) and its inner satin
    rect(img, 96, 150, 320, 110, (60, 14, 30))
    rect(img, 104, 158, 304, 94, (120, 28, 58))
    rect(img, 120, 170, 272, 70, (176, 60, 96))
    rect(img, 120, 170, 272, 8, (220, 110, 146))
    rect(img, 96, 252, 320, 8, (232, 172, 60))            # gold hinge trim
    # base
    rect(img, 80, 300, 352, 150, (60, 14, 30))
    rect(img, 88, 308, 336, 134, (140, 34, 66))
    rect(img, 88, 308, 336, 10, (196, 74, 110))
    rect(img, 80, 370, 352, 8, (232, 172, 60))             # gold band
    rect(img, 240, 366, 32, 18, (255, 220, 120))           # clasp
    # cushion with two slots
    rect(img, 96, 262, 320, 52, (210, 70, 110))
    rect(img, 96, 262, 320, 8, (240, 130, 166))
    for cx in (186, 326):
        rect(img, cx - 40, 286, 80, 14, (120, 24, 56))
    blit(img, ring("Heart", "RoseQuartz"), 186 - 64, 290 - 112, 8)
    blit(img, ring("Heart", "Sapphire"), 326 - 64, 290 - 112, 8)
    pixel_heart(img, 256, 212, 3, (255, 230, 240))
    return img


def option_e():
    """Light beams: each ring stands in a beam of its colour, like a dropped legendary item."""
    img = canvas(top=(14, 12, 30), bottom=(40, 20, 52))
    for cx, col in ((176, (255, 110, 180)), (336, (100, 160, 255))):
        for i, (w, a) in enumerate(((120, 0.10), (80, 0.16), (44, 0.26), (16, 0.45))):
            for y in range(0, 380, 8):
                rect(img, cx - w // 2, y, w, 8, col, a * (y / 380) ** 0.6)
        glow(img, cx, 360, 120, col, 0.45)
    blit(img, ring("Heart", "RoseQuartz"), 176 - 72, 330 - 72, 9)
    blit(img, ring("Heart", "Sapphire"), 336 - 72, 330 - 72, 9)
    pixel_heart(img, 256, 200, 4, (255, 200, 230))
    text(img, "PROMISE RINGS", 462, 6)
    return img


def option_f():
    """Constellation: small stars trace a heart in the night sky, the rings sit on it."""
    img = canvas(top=(10, 12, 34), bottom=(36, 22, 64), seed=3)
    text(img, "PROMISE RINGS", 60, 6)
    cx, cy, r = 256, 280, 9.5
    pts = []
    for k in range(28):
        t = 2 * math.pi * k / 28
        x = 16 * math.sin(t) ** 3
        y = -(13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))
        pts.append((round(cx + x * r), round(cy + y * r)))
    for i, (x, y) in enumerate(pts):
        x2, y2 = pts[(i + 1) % len(pts)]
        for j in range(1, 4):
            rect(img, round(x + (x2 - x) * j / 4) - 2, round(y + (y2 - y) * j / 4) - 2, 4, 4, (200, 170, 255), 0.35)
    for i, (x, y) in enumerate(pts):
        if i % 2 == 0:
            sparkle(img, x, y, 4, (255, 236, 250))
        else:
            rect(img, x - 4, y - 4, 8, 8, (220, 200, 255))
    glow(img, 196, 270, 100, (255, 120, 190))
    glow(img, 316, 270, 100, (110, 170, 255))
    blit(img, ring("Heart", "RoseQuartz"), 196 - 56, 262 - 56, 7)
    blit(img, ring("Heart", "Sapphire"), 316 - 56, 262 - 56, 7)
    return img


def option_g():
    """Valentine card: pastel pink card with a straight border of hearts, the pair in the middle."""
    img = flat((255, 226, 236))
    rect(img, 16, 16, SIZE - 32, SIZE - 32, (255, 240, 246))
    # Border: hearts at equal steps around a square, corners included, pink and blue taking turns
    # all the way round (4 x 9 = 36 hearts, an even number, so it also alternates where it closes).
    lo, hi, n = 44, SIZE - 44, 9
    at = [round(lo + (hi - lo) * i / n) for i in range(n + 1)]   # lands exactly on both corners
    ring_pts = ([(at[i], lo) for i in range(n)] + [(hi, at[i]) for i in range(n)]
                + [(at[n - i], hi) for i in range(n)] + [(lo, at[n - i]) for i in range(n)])
    for i, (x, y) in enumerate(ring_pts):
        pixel_heart(img, x, y, 2, (255, 140, 186) if i % 2 == 0 else (140, 176, 255))
    glow(img, 186, 236, 120, (255, 140, 190), 0.3)
    glow(img, 326, 236, 120, (120, 170, 255), 0.3)
    blit(img, ring("Heart", "RoseQuartz"), 186 - 80, 236 - 80, 10)
    blit(img, ring("Heart", "Sapphire"), 326 - 80, 236 - 80, 10)
    text(img, "PROMISE RINGS", 392, 5, col=(120, 30, 80), shadow=(255, 180, 210))
    return img


OPTIONS = {"A": option_a, "A2": option_a2, "A3": option_a3, "A4": option_a4, "A5": option_a5,
           "A6": option_a6, "A7": option_a7, "B": option_b, "C": option_c, "D": option_d,
           "E": option_e, "F": option_f, "G": option_g}
SHEET = ["A2", "D", "E", "F", "G"]


def main():
    if len(sys.argv) > 1:
        key = sys.argv[1].upper()
        out = ROOT / "tools" / "WorkshopPreview.png"
        write_png(out, OPTIONS[key]())
        print(f"wrote {out} ({out.stat().st_size:,} bytes, option {key})")
        return
    gap = 24
    imgs = [OPTIONS[k]() for k in SHEET]
    sheet = []
    for y in range(SIZE):
        row = []
        for i, im in enumerate(imgs):
            if i:
                row += [(24, 20, 30)] * gap
            row += im[y]
        sheet.append(row)
    out = ROOT / "tools" / "WorkshopPreview_options.png"
    write_png(out, sheet)
    print(f"wrote {out}")


if __name__ == "__main__":
    main()
