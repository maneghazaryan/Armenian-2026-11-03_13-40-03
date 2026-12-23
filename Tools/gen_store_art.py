#!/usr/bin/env python3
"""Render the Google Play listing art into Build/GooglePlay:

  icon-512.png      512x512, the store icon (the app icon from gen_icon.py, scaled down)
  feature-1024x500.png  the feature graphic: the letter card on the left, name and tagline on the right

Phone screenshots (1080x1920, Build/GooglePlay/screenshots) are taken from the web build in headless
Chrome at a 360x640 phone screen with 3x pixels.

    pip install pillow
    python3 Tools/gen_icon.py && python3 Tools/gen_store_art.py
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
FONTS = ROOT / "Assets" / "Resources" / "Fonts"
ARMENIAN = FONTS / "NotoSansArmenian-Regular.ttf"
LATIN = FONTS / "NotoSans-Regular.ttf"  # has Cyrillic
OUT = ROOT / "Build" / "GooglePlay"

RED = (0xB5, 0x33, 0x2E)
PAPER = (0xFF, 0xF8, 0xF0)
ORANGE = (0xF2, 0x8C, 0x38)
PEACH = (0xFF, 0xE7, 0xD1)
INK = (0x3C, 0x32, 0x28)


def text(draw, xy, s, font, fill, bold=0, anchor="la"):
    draw.text(xy, s, font=font, fill=fill, stroke_width=bold, stroke_fill=fill, anchor=anchor)


def feature():
    w, h = 1024, 500
    img = Image.new("RGB", (w, h), RED)
    d = ImageDraw.Draw(img)

    # Faint alphabet in the background, like a page of a primer.
    faint = ImageFont.truetype(str(ARMENIAN), 64)
    row = "ԱԲԳԴԵԶԷԸԹԺԻԼԽԾԿՀՁՂՃՄՅՆՇՈՉՊՋՌՍՎՏՐՑՒՓՔՕՖ" * 2
    for i, y in enumerate(range(-20, h, 92)):
        d.text((-40 - (i % 2) * 46, y), "  ".join(row[i * 5:]), font=faint, fill=(0xBF, 0x45, 0x3F))

    # Letter card with primer lines, as in the app.
    cx, cy, size = 250, 250, 360
    box = (cx - size // 2, cy - size // 2, cx + size // 2, cy + size // 2)
    d.rounded_rectangle((box[0] + 8, box[1] + 12, box[2] + 8, box[3] + 12), 44, fill=(0x8E, 0x26, 0x22))
    d.rounded_rectangle(box, 44, fill=PAPER)
    big = ImageFont.truetype(str(ARMENIAN), 250)
    asc, _ = big.getmetrics()
    em = 250
    base = cy + 0.46 * em * 0.765 + 10  # baseline so the capital sits in the middle
    for frac, alpha in ((0, 150), (0.492, 45), (0.765, 45)):
        y = base - frac * em
        d.line((box[0] + 30, y, box[2] - 30, y), fill=(INK[0], INK[1], INK[2]) if alpha > 100 else (0xE2, 0xD9, 0xCF), width=4 if alpha > 100 else 3)
    text(d, (cx, base), "Ա", big, RED, bold=6, anchor="ms")

    # Name and tagline.
    x = 500
    title = ImageFont.truetype(str(LATIN), 132)
    text(d, (x, 210), "Айб", title, PAPER, bold=4, anchor="ls")
    sub = ImageFont.truetype(str(LATIN), 40)
    text(d, (x + 4, 280), "Читаем по-армянски", sub, PAPER, bold=1)
    text(d, (x + 4, 330), "с нуля, по уроку в день", sub, PEACH)

    # A small "free" badge.
    small = ImageFont.truetype(str(LATIN), 30)
    label = "Бесплатно, без рекламы"
    l, t, r, b = d.textbbox((0, 0), label, font=small, stroke_width=1)
    bx, by = x + 4, 400
    d.rounded_rectangle((bx, by, bx + r - l + 40, by + b - t + 22), 26, fill=ORANGE)
    text(d, (bx + 20 - l, by + 11 - t), label, small, (0xFF, 0xFF, 0xFF), bold=1)
    return img


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    icon = Image.open(ROOT / "Assets" / "Art" / "AppIcon.png").convert("RGB")
    icon.resize((512, 512), Image.LANCZOS).save(OUT / "icon-512.png", optimize=True)
    feature().save(OUT / "feature-1024x500.png", optimize=True)
    for p in sorted(OUT.glob("*.png")):
        print(p.relative_to(ROOT))


if __name__ == "__main__":
    main()
