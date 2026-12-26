#!/usr/bin/env python3
"""Draw the picture for Ե: the letter as a ladle of soup, with the missing top arc of the Russian
«е» added in orange. Writes Assets/Resources/Pictures/l_ye.bytes (PNG).

    pip install pillow
    python3 Tools/gen_picture_ye.py
"""
import io
import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
FONT = ROOT / "Assets" / "Resources" / "Fonts" / "NotoSansArmenian-Regular.ttf"
OUT = ROOT / "Assets" / "Resources" / "Pictures" / "l_ye.bytes"
K = 4                      # drawn larger, then scaled down for smooth edges
W, H = 300 * K, 400 * K
INK = (0x2B, 0x2A, 0x33, 255)
ORANGE = (0xF2, 0x8C, 0x38, 255)


def main():
    img = Image.new("RGBA", (W, H), (255, 255, 255, 0))
    d = ImageDraw.Draw(img)
    font = ImageFont.truetype(str(FONT), 340 * K)
    stroke = 9 * K
    l, t, r, b = d.textbbox((0, 0), "Ե", font=font, stroke_width=stroke)
    x, y = (W - (r - l)) / 2 - l, H - 8 * K - b
    d.text((x, y), "Ե", font=font, fill=INK, stroke_width=stroke, stroke_fill=INK)
    left, top, right, bottom = img.getchannel("A").getbbox()
    width = right - left

    # The crossbar: the first inked row right of the stem, seen from above.
    a = img.getchannel("A")
    col = int(left + width * 0.6)
    rows = [v for v in range(int(top), int(bottom)) if a.getpixel((col, v)) > 128]
    bar_top = rows[0]
    bar_bottom = next(v for v in range(bar_top, int(bottom)) if a.getpixel((col, v)) <= 128)

    # Soup: waves inside the bowl.
    for i in range(3):
        wy = bar_bottom + (30 + i * 27) * K
        x0, x1 = left + width * 0.32, left + width * (0.86 if i < 1 else 0.68)
        pts = [(px, wy + 4 * K * math.sin((px - x0) / (6.5 * K))) for px in range(int(x0), int(x1), K)]
        d.line(pts, fill=INK, width=4 * K, joint="curve")

    # The arc the Russian «е» has and Ե has not: from the top of the stem over to the end of the bar.
    pen = 40 * K
    x0, x1 = left + 24 * K, right - 24 * K  # middle of the stem; the end of the bar
    y0, y1 = top + 4 * K, bar_top + 4 * K
    cx, rx, ry = (x0 + x1) / 2, (x1 - x0) / 2, 92 * K
    arc = Image.new("RGBA", (W, H), (255, 255, 255, 0))
    pencil = ImageDraw.Draw(arc)
    for n in range(601):
        ang = math.pi * n / 600
        px = cx - rx * math.cos(ang)
        py = y0 + (y1 - y0) * n / 600 - ry * math.sin(ang)
        pencil.ellipse((px - pen / 2, py - pen / 2, px + pen / 2, py + pen / 2), fill=ORANGE)
    arc.alpha_composite(img)  # the letter itself stays on top, whole
    img = arc

    box = img.getbbox()
    img = img.crop((box[0] - 4 * K, box[1] - 4 * K, box[2] + 4 * K, box[3] + 4 * K))
    img = img.resize((img.width // K, img.height // K), Image.LANCZOS)
    buf = io.BytesIO()
    img.save(buf, "PNG", optimize=True)
    OUT.write_bytes(buf.getvalue())
    print(OUT.relative_to(ROOT), img.size)


if __name__ == "__main__":
    main()
