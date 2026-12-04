"""Draw Aster's logo and write every icon the app and the website use.

The mark is a black pill (the island) with two white capsule eyes and a small
pink sparkle. Geometry is in units with the origin at the pill's centre; the
website draws the same numbers in website/src/components/aster-mark.tsx.

Three versions come out of it:
  full   48 px and up: pill, eyes and sparkle on a transparent background.
  small  16 to 32 px: the pill alone, eyes snapped to whole pixels.
  tile   apple-touch-icon: the full mark on an opaque dark square.
Transparent icons get a faint light rim so the black pill doesn't vanish on a
dark taskbar; on a light background the rim can't be seen.

    python -I tools/make-icons.py [--sheet preview.png]
"""

import argparse
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
SS = 16  # supersampling factor

INK = (10, 10, 11, 255)
EYE = (255, 255, 255, 255)
PINK = (246, 166, 200, 255)  # Aster's accent, #F6A6C8
TILE = (28, 28, 31, 255)
RIM = (255, 255, 255, 64)

PILL_W, PILL_H = 524, 306
EYE_W, EYE_H, EYE_DX = 34, 72, 51
SPARK_X, SPARK_Y, SPARK_R = 242, -161, 39
SPARK_K = 0.332  # the star's inner corners, as a fraction of its radius

LEFT, RIGHT = -PILL_W / 2, SPARK_X + SPARK_R
TOP, BOTTOM = SPARK_Y - SPARK_R, PILL_H / 2

# size: (pill height, eye width, eye height, eye offset from centre), in pixels.
# The pill fills the width, rim included.
SMALL = {16: (10, 2, 4, 2), 20: (12, 2, 4, 2), 24: (14, 3, 6, 2.5), 32: (18, 3, 6, 3.5)}


def star(cx, cy, r):
    k = r * SPARK_K
    return [
        (cx, cy - r), (cx + k, cy - k), (cx + r, cy), (cx + k, cy + k),
        (cx, cy + r), (cx - k, cy + k), (cx - r, cy), (cx - k, cy - k),
    ]  # fmt: skip


def stadium(d, cx, cy, w, h, fill):
    d.rounded_rectangle(
        (cx - w / 2, cy - h / 2, cx + w / 2 - 1, cy + h / 2 - 1),
        radius=min(w, h) / 2,
        fill=fill,
    )


def canvas(size, bg=(0, 0, 0, 0)):
    big = Image.new("RGBA", (size * SS, size * SS), bg)
    return big, ImageDraw.Draw(big)


def shrink(big, size):
    # Average in premultiplied alpha so the rim's edge doesn't go grey.
    return big.convert("RGBa").resize((size, size), Image.BOX).convert("RGBA")


def mark(d, cx, cy, scale, rim):
    w, h = PILL_W * scale, PILL_H * scale
    if rim:
        stadium(d, cx, cy, w + 2 * rim, h + 2 * rim, RIM)
    stadium(d, cx, cy, w, h, INK)
    for side in (-1, 1):
        stadium(d, cx + side * EYE_DX * scale, cy, EYE_W * scale, EYE_H * scale, EYE)
    d.polygon(star(cx + SPARK_X * scale, cy + SPARK_Y * scale, SPARK_R * scale), fill=PINK)


def full(size):
    big, d = canvas(size)
    s = size * SS
    # The pill sits in the middle; the sparkle sets how wide it can be.
    mark(d, s / 2, s / 2, 0.92 * s / (2 * RIGHT), max(1.0, size / 100) * SS)
    return shrink(big, size)


def small(size):
    pill_h, eye_w, eye_h, eye_dx = SMALL[size]
    big, d = canvas(size)
    c = size * SS / 2
    stadium(d, c, c, size * SS, pill_h * SS, RIM)
    stadium(d, c, c, (size - 2) * SS, (pill_h - 2) * SS, INK)
    for side in (-1, 1):
        stadium(d, c + side * eye_dx * SS, c, eye_w * SS, eye_h * SS, EYE)
    return shrink(big, size)


def tile(size):
    big, d = canvas(size, TILE)
    s = size * SS
    mark(d, s / 2, s / 2, 0.62 * s / PILL_W, max(1.0, size / 120) * SS)
    return shrink(big, size)


def icon(size):
    return small(size) if size in SMALL else full(size)


def svg():
    def num(v):
        return f"{v:g}"

    def rect(x, y, w, h, fill):
        return (
            f'  <rect x="{num(x)}" y="{num(y)}" width="{num(w)}" height="{num(h)}" '
            f'rx="{num(min(w, h) / 2)}" fill="{fill}"/>'
        )

    pts = " ".join(f"{num(round(x, 2))},{num(round(y, 2))}" for x, y in star(SPARK_X, SPARK_Y, SPARK_R))
    lines = [
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{num(LEFT)} {num(TOP)} '
        f'{num(RIGHT - LEFT)} {num(BOTTOM - TOP)}">',
        "  <title>Aster</title>",
        rect(-PILL_W / 2, -PILL_H / 2, PILL_W, PILL_H, "#0A0A0B"),
        *(rect(side * EYE_DX - EYE_W / 2, -EYE_H / 2, EYE_W, EYE_H, "#FFFFFF") for side in (-1, 1)),
        f'  <polygon points="{pts}" fill="#F6A6C8"/>',
        "</svg>",
        "",
    ]
    return "\n".join(lines)


def sheet(path):
    """Every output on a light and a dark taskbar colour, with small sizes zoomed."""
    sizes = [16, 20, 24, 32, 48, 64]
    zoom = 8
    out = Image.new("RGBA", (1500, 2 * 380), (0, 0, 0, 255))
    for row, bg in enumerate([(243, 243, 243, 255), (32, 32, 32, 255)]):
        band = Image.new("RGBA", (1500, 380), bg)
        x = 20
        for size in sizes:
            band.alpha_composite(icon(size), (x, 20))
            x += size + 20
        x = 20
        for size in (16, 20, 24, 32):
            band.alpha_composite(icon(size).resize((size * zoom, size * zoom), Image.NEAREST), (x, 100))
            x += size * zoom + 20
        band.alpha_composite(full(256), (x, 100))
        out.alpha_composite(band, (0, row * 380))
    out.alpha_composite(tile(180), (1500 - 200, 20))
    out.convert("RGB").save(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--sheet", type=Path, help="also write a preview of every size here")
    args = parser.parse_args()

    assets = ROOT / "src" / "DynamicIsland" / "Assets"
    public = ROOT / "website" / "public"
    brand = ROOT / "docs" / "brand"
    brand.mkdir(parents=True, exist_ok=True)

    ico_sizes = [16, 20, 24, 32, 48, 64, 128, 256]
    frames = [icon(s) for s in ico_sizes]
    frames[-1].save(
        assets / "icon.ico",
        format="ICO",
        sizes=[(s, s) for s in ico_sizes],
        append_images=frames[:-1],
    )
    full(256).save(assets / "icon.png")
    full(256).save(public / "icon.png")
    small(32).save(public / "favicon-32.png")
    tile(180).save(public / "apple-touch-icon.png")
    (brand / "aster-mark.svg").write_text(svg(), encoding="utf-8", newline="\n")

    if args.sheet:
        sheet(args.sheet)


if __name__ == "__main__":
    main()
