"""GitHub social preview (1280x640) and README logo for Promise Rings, from the mod's own sprites.

    python tools/make_github_art.py          ->  tools/GitHubSocial_options.png  (S1 S2 / S3 S4)
                                                 tools/GitHubLogo_options.png    (L1-L5 on GitHub's light and dark page)
    python tools/make_github_art.py S1 L4    ->  tools/GitHubSocial.png (upload in the repo's Settings > Social preview)
                                                 tools/GitHubLogo.png   (shown at the top of the README)

Social: S1 (valentine card, like the Workshop thumbnail), S2 (night sky), S3 (light beams), S4 (all 60 rings).
Logo: L1 (pair), L2 (pair under a heart), L3 (single ring), L4 (valentine badge), L5 (pair + name).
Reuses the sprite reader, font and heart from make_workshop_preview.py. Pure stdlib.
"""
import math
import random
import sys

from make_workshop_preview import COLOURS, FONT, HEART, ROOT, SHAPES, ring, text_width, write_png

PINK, BLUE = (255, 140, 186), (140, 176, 255)
PINK_GLOW, BLUE_GLOW = (255, 120, 190), (110, 170, 255)


class Canvas:
    """RGBA image of any size; starts transparent unless a background is given."""

    def __init__(self, w, h, bg=(0, 0, 0, 0)):
        self.w, self.h = w, h
        self.px = [[bg] * w for _ in range(h)]

    def rect(self, x, y, w, h, col, a=1.0):
        for yy in range(max(0, y), min(self.h, y + h)):
            row = self.px[yy]
            for xx in range(max(0, x), min(self.w, x + w)):
                r, g, b, ba = row[xx]
                oa = a + ba / 255 * (1 - a)
                if oa:
                    k = a / oa
                    row[xx] = (*(round(c * k + o * (1 - k)) for c, o in zip(col, (r, g, b))), round(oa * 255))

    def blit(self, sprite, ox, oy, scale=1):
        for sy, row in enumerate(sprite):
            for sx, (r, g, b, a) in enumerate(row):
                if a:
                    self.rect(ox + sx * scale, oy + sy * scale, scale, scale, (r, g, b), a / 255)

    def glow(self, cx, cy, radius, col, strength=0.35, step=8):
        for y in range(cy - radius, cy + radius, step):
            for x in range(cx - radius, cx + radius, step):
                d = math.hypot(x + step / 2 - cx, y + step / 2 - cy) / radius
                if d < 1:
                    self.rect(x, y, step, step, col, strength * (1 - d) ** 1.6)

    def heart(self, cx, cy, scale, col):
        self.blit([[(*col, 255) if b == "1" else (0, 0, 0, 0) for b in row] for row in HEART],
                  cx - 4 * scale, cy - 3 * scale, scale)

    def text(self, s, cx, cy, scale, col=(255, 232, 244), shadow=(70, 20, 60)):
        for off, c in ((scale // 2, shadow), (0, col)):
            if c is None:
                continue
            x, y = cx - text_width(s, scale) // 2 + off, cy - 7 * scale // 2 + off
            for ch in s:
                for gy, line in enumerate(FONT[ch]):
                    for gx, bit in enumerate(line):
                        if bit == "1":
                            self.rect(x + gx * scale, y + gy * scale, scale, scale, c)
                x += (len(FONT[ch][0]) + 1) * scale

    def pair(self, cx, cy, scale, gap=14):
        """Rose quartz and sapphire heart rings, `gap` sprite pixels between their centres."""
        for sign, colour in ((-1, "RoseQuartz"), (1, "Sapphire")):
            self.blit(ring("Heart", colour), cx + sign * gap * scale // 2 - 8 * scale, cy - 8 * scale, scale)


# ---- Social preview ---------------------------------------------------------------------------

def night(top, bottom, seed=7):
    c = Canvas(1280, 640)
    for y in range(0, 640, 16):
        t = y / 624
        c.rect(0, y, 1280, 16, tuple(round(a + (b - a) * t) for a, b in zip(top, bottom)))
    rnd = random.Random(seed)
    for _ in range(110):
        s = rnd.choice([4, 4, 8])
        c.rect(rnd.randrange(2, 317) * 4, rnd.randrange(2, 157) * 4, s, s,
               rnd.choice([(255, 236, 250), (255, 186, 222), (190, 214, 255)]), 0.5)
    return c


def social_card():
    """S1: the Workshop thumbnail's valentine card, redrawn wide."""
    c = Canvas(1280, 640, (255, 226, 236, 255))
    c.rect(16, 16, 1248, 608, (255, 240, 246))
    # Hearts every 80 px, corners included; 44 in all, so the colours also alternate where the border closes.
    m, step, nx, ny = 40, 80, 15, 7
    pts = ([(m + i * step, m) for i in range(nx)] + [(1280 - m, m + i * step) for i in range(ny)]
           + [(1280 - m - i * step, 640 - m) for i in range(nx)] + [(m, 640 - m - i * step) for i in range(ny)])
    for i, (x, y) in enumerate(pts):
        c.heart(x, y, 3, PINK if i % 2 == 0 else BLUE)
    c.glow(528, 264, 176, PINK_GLOW, 0.3)
    c.glow(752, 264, 176, BLUE_GLOW, 0.3)
    c.pair(640, 264, 16)
    c.text("PROMISE RINGS", 640, 480, 10, (120, 30, 80), (255, 180, 210))
    return c


def social_night():
    """S2: the pair under a heart in a night sky."""
    c = night((52, 20, 52), (24, 14, 40))
    c.glow(640, 104, 144, (255, 110, 170), 0.45)
    c.heart(640, 104, 11, (255, 96, 160))
    c.glow(528, 296, 208, PINK_GLOW)
    c.glow(752, 296, 208, BLUE_GLOW)
    c.pair(640, 296, 15, 15)
    c.text("PROMISE RINGS", 640, 520, 11)
    return c


def social_beams():
    """S3: each ring in a beam of its own light, like a dropped ring in the game."""
    c = night((14, 12, 30), (40, 20, 52))
    for cx, col in ((480, (255, 110, 180)), (800, (100, 160, 255))):
        for w, a in ((176, 0.10), (120, 0.16), (64, 0.26), (24, 0.45)):
            for y in range(0, 400, 8):
                c.rect(cx - w // 2, y, w, 8, col, a * (y / 400) ** 0.6)
        c.glow(cx, 376, 176, col, 0.45)
    for cx, colour in ((480, "RoseQuartz"), (800, "Sapphire")):
        c.blit(ring("Heart", colour), cx - 104, 344 - 104, 13)
    c.heart(640, 330, 7, (255, 200, 230))
    c.text("PROMISE RINGS", 640, 540, 10)
    return c


def social_collection():
    """S4: all 60 rings, twelve gemstones by five shapes."""
    c = night((52, 20, 52), (24, 14, 40))
    c.text("PROMISE RINGS", 640, 92, 9)
    c.glow(640, 380, 480, (255, 120, 190), 0.2)
    for r, shape in enumerate(SHAPES):
        for i, colour in enumerate(COLOURS):
            c.blit(ring(shape, colour), 640 - 6 * 92 + i * 92 + 14, 160 + r * 84, 4)
    return c


# ---- README logo (transparent, so it sits on GitHub's light and dark pages) ----------------------

def logo_pair():
    c = Canvas(320, 160)
    c.pair(160, 80, 10)
    return c


def logo_heart():
    c = Canvas(320, 208)
    c.heart(160, 30, 7, (255, 96, 160))
    c.pair(160, 132, 10)
    return c


def logo_single():
    c = Canvas(160, 160)
    c.blit(ring("Heart", "RoseQuartz"), 0, 0, 10)
    return c


def logo_badge():
    c = Canvas(208, 208)
    for inset, col in ((0, PINK), (8, (255, 240, 246))):
        n = 208 - 2 * inset
        c.rect(inset + 16, inset, n - 32, n, col)
        c.rect(inset + 8, inset + 8, n - 16, n - 16, col)
        c.rect(inset, inset + 16, n, n - 32, col)
    c.heart(104, 44, 4, (255, 96, 160))
    c.pair(104, 118, 6)
    return c


def logo_wordmark():
    c = Canvas(480, 208)
    c.pair(240, 76, 9)
    c.text("PROMISE RINGS", 240, 182, 6, (224, 82, 151), None)
    return c


SOCIAL = {"S1": social_card, "S2": social_night, "S3": social_beams, "S4": social_collection}
LOGOS = {"L1": logo_pair, "L2": logo_heart, "L3": logo_single, "L4": logo_badge, "L5": logo_wordmark}


def save(name, c, alpha=False):
    out = ROOT / "tools" / name
    write_png(out, c.px if alpha else [[p[:3] for p in row] for row in c.px])
    print(f"wrote {out.relative_to(ROOT)}")


def main():
    if len(sys.argv) > 1:
        keys = [a.upper() for a in sys.argv[1:]]
        unknown = [k for k in keys if k not in SOCIAL and k not in LOGOS]
        if unknown:
            sys.exit(f"unknown option {', '.join(unknown)}; choose from {', '.join([*SOCIAL, *LOGOS])}")
        for key in keys:
            if key in SOCIAL:
                save("GitHubSocial.png", SOCIAL[key]())
            else:
                save("GitHubLogo.png", LOGOS[key](), alpha=True)
        return
    gap = 24
    sheet = Canvas(1280 * 2 + gap, 640 * 2 + gap, (128, 128, 128, 255))
    for i, make in enumerate(SOCIAL.values()):
        ox, oy = i % 2 * (1280 + gap), i // 2 * (640 + gap)
        for y, row in enumerate(make().px):
            sheet.px[oy + y][ox:ox + 1280] = row
    save("GitHubSocial_options.png", sheet)

    logos = [make() for make in LOGOS.values()]
    w, h = sum(c.w + 48 for c in logos) + 48, 288
    sheet = Canvas(w, h * 2, (255, 255, 255, 255))
    sheet.rect(0, h, w, h, (13, 17, 23))
    for top in (0, h):
        x = 48
        for c in logos:
            sheet.blit(c.px, x, top + (h - c.h) // 2)
            x += c.w + 48
    save("GitHubLogo_options.png", sheet)


if __name__ == "__main__":
    main()
