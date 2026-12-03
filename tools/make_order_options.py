"""Preview sheet: different orders for the 12 ring colours in the Keepsake Bench.

The bench shows each shape's 12 colours as two crafting windows of 3x2 slots, filled row by row.
This draws each candidate order with the real icons, so orders can be compared side by side.

    python tools/make_order_options.py [Shape]   ->  tools/RingOrder_options_<Shape>.png
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART = os.path.join(ROOT, "Assets", "PromiseRings", "Art")

OPTIONS = [
    ("Before", "the old order (C was chosen)",
     ["RoseQuartz", "Sapphire", "Emerald", "Citrine", "Amethyst", "Turquoise",
      "Ruby", "Tanzanite", "Onyx", "Pearl", "Diamond", "FireOpal"]),
    ("A  Rainbow", "colour wheel, then pinks and neutrals",
     ["Ruby", "FireOpal", "Citrine", "Emerald", "Turquoise", "Sapphire",
      "Tanzanite", "Amethyst", "RoseQuartz", "Diamond", "Pearl", "Onyx"]),
    ("B  Rainbow snake", "rainbow that turns back on row 2, so columns match",
     ["Ruby", "FireOpal", "Citrine", "Sapphire", "Turquoise", "Emerald",
      "Amethyst", "Tanzanite", "RoseQuartz", "Onyx", "Pearl", "Diamond"]),
    ("C  Warm | Cool", "warm + white stones left, cool + dark stones right",
     ["Ruby", "FireOpal", "Citrine", "RoseQuartz", "Pearl", "Diamond",
      "Emerald", "Turquoise", "Sapphire", "Amethyst", "Tanzanite", "Onyx"]),
    ("D  Deep over light", "each column = a deep stone above its soft partner",
     ["Ruby", "Amethyst", "Sapphire", "RoseQuartz", "Tanzanite", "Diamond",
      "FireOpal", "Emerald", "Onyx", "Citrine", "Turquoise", "Pearl"]),
    ("E  Romantic first", "love colours on page 1, the rest on page 2",
     ["RoseQuartz", "Ruby", "Amethyst", "Pearl", "Diamond", "Tanzanite",
      "FireOpal", "Citrine", "Emerald", "Turquoise", "Sapphire", "Onyx"]),
]

S = 4            # icon scale (16 px -> 64 px)
SLOT = 22 * S // 1 + 8
GAP = 6
PAD = 10
WOOD = (176, 120, 64)
WOOD_DARK = (122, 78, 38)
SLOT_BG = (150, 98, 50)
SLOT_EDGE = (110, 70, 34)
BG = (34, 38, 56)


def window(colours, shape):
    w = PAD * 2 + 3 * SLOT + 2 * GAP
    h = PAD * 2 + 2 * SLOT + GAP
    img = Image.new("RGB", (w, h), WOOD)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, w - 1, h - 1], outline=WOOD_DARK, width=4)
    for i, c in enumerate(colours):
        x = PAD + (i % 3) * (SLOT + GAP)
        y = PAD + (i // 3) * (SLOT + GAP)
        d.rectangle([x, y, x + SLOT - 1, y + SLOT - 1], fill=SLOT_BG, outline=SLOT_EDGE, width=3)
        icon = Image.open(os.path.join(ART, f"PromiseRing{shape}{c}.png")).convert("RGBA")
        icon = icon.resize((16 * S, 16 * S), Image.NEAREST)
        img.paste(icon, (x + (SLOT - 16 * S) // 2, y + (SLOT - 16 * S) // 2), icon)
    return img


def main():
    shape = sys.argv[1] if len(sys.argv) > 1 else "Star"
    try:
        font = ImageFont.truetype("arialbd.ttf", 22)
        small = ImageFont.truetype("arial.ttf", 16)
    except OSError:
        font = small = ImageFont.load_default()
    first = window(OPTIONS[0][2][:6], shape)
    ww, wh = first.size
    row_w = 2 * ww + 24
    row_h = wh + 60
    sheet = Image.new("RGB", (row_w + 40, 20 + row_h * len(OPTIONS)), BG)
    d = ImageDraw.Draw(sheet)
    for r, (name, note, order) in enumerate(OPTIONS):
        assert sorted(order) == sorted(OPTIONS[0][2]), name
        y = 20 + r * row_h
        d.text((20, y), name, font=font, fill=(255, 236, 200))
        d.text((20 + d.textlength(name, font=font) + 16, y + 5), note, font=small, fill=(190, 196, 220))
        sheet.paste(window(order[:6], shape), (20, y + 34))
        sheet.paste(window(order[6:], shape), (20 + ww + 24, y + 34))
    out = os.path.join(ROOT, "tools", f"RingOrder_options_{shape}.png")
    sheet.save(out)
    print(out)


if __name__ == "__main__":
    main()
