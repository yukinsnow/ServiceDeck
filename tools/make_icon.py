"""Render the ServiceDeck application icon as a multi-resolution .ico."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "assets" / "ServiceDeck.ico"
PREVIEW = ROOT / "screenshots" / "icon-256.png"

SIZE = 1024


def lerp(a, b, t):
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def rounded_mask(size, radius):
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size - 1, size - 1), radius, fill=255)
    return mask


def gradient(size, c1, c2, diagonal=True):
    img = Image.new("RGBA", (size, size))
    px = img.load()
    for y in range(size):
        for x in range(size):
            t = ((x + y) / (2 * size - 2)) if diagonal else (y / (size - 1))
            px[x, y] = (*lerp(c1, c2, t), 255)
    return img


canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
tile = gradient(SIZE, (22, 33, 76), (79, 70, 229), True)
mask = rounded_mask(SIZE, 232)
canvas.paste(tile, (0, 0), mask)

# Soft top-left highlight for depth.
glow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
gd = ImageDraw.Draw(glow)
gd.ellipse((-260, -360, 760, 560), fill=(125, 211, 252, 82))
glow = glow.filter(ImageFilter.GaussianBlur(96))
canvas = Image.alpha_composite(canvas, Image.composite(glow, Image.new("RGBA", canvas.size, (0, 0, 0, 0)), mask))

d = ImageDraw.Draw(canvas, "RGBA")


def server_bar(top, bottom, accent):
    left, right = 128, 896
    d.rounded_rectangle((left, top, right, bottom), radius=78, fill=(255, 255, 255, 250))
    cy = (top + bottom) // 2
    d.ellipse((left + 64, cy - 25, left + 114, cy + 25), fill=accent)
    d.rounded_rectangle((left + 164, cy - 13, right - 116, cy + 13), radius=13, fill=(51, 55, 112, 225))
    d.rounded_rectangle((right - 82, cy - 24, right - 34, cy + 24), radius=12, fill=(199, 210, 254, 255))


server_bar(156, 430, (34, 211, 238))
server_bar(566, 840, (167, 139, 250))

# Online indicator overlapping the lower-right corner.
cx, cy, r = 824, 820, 128
d.ellipse((cx - r - 28, cy - r - 28, cx + r + 28, cy + r + 28), fill=(79, 70, 229, 255))
d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(52, 211, 153, 255))
d.ellipse((cx - r + 29, cy - r + 29, cx + r - 29, cy + r - 29), outline=(255, 255, 255, 140), width=14)

canvas.resize((256, 256), Image.Resampling.LANCZOS).save(PREVIEW)
OUT.parent.mkdir(parents=True, exist_ok=True)
canvas.save(OUT, sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)])
print(f"icon -> {OUT} ({OUT.stat().st_size} bytes)")
