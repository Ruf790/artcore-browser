"""Renders the ArtCore Browser icon into assets/icon.ico (all sizes) and assets/logo.png (256 px). Needs Pillow.

The ArtCore tile of the other programs (blue → purple → pink, a gloss on top) with a white globe:
the rim, the equator, two meridians and a line of latitude above and below."""
import os
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
S = 1024  # drawn big, scaled down for every size


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def gradient(size):
    c0, c1, c2 = (0x1F, 0x6B, 0xFF), (0x7A, 0x3C, 0xF0), (0xE8, 0x3E, 0x8C)
    img = Image.new("RGB", (size, size))
    px = img.load()
    for y in range(size):
        for x in range(size):
            t = (x + y) / (2 * (size - 1))
            px[x, y] = lerp(c0, c1, t / 0.55) if t < 0.55 else lerp(c1, c2, (t - 0.55) / 0.45)
    return img


def tile(size, small):
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    m = int(size * 8 / 256)
    box = (m, m, size - m, size - m)
    radius = int((size - 2 * m) * 0.235)
    if not small:
        shadow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        ImageDraw.Draw(shadow).rounded_rectangle((box[0], box[1] + size // 64, box[2], box[3] + size // 64), radius, fill=(0, 0, 0, 70))
        img = Image.alpha_composite(img, shadow.filter(ImageFilter.GaussianBlur(size / 90)))
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle(box, radius, fill=255)
    body = gradient(size).convert("RGBA")
    img.paste(body, (0, 0), mask)
    # gloss
    gloss = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    gd = ImageDraw.Draw(gloss)
    gd.ellipse((box[0] - size * 0.15, box[1] - size * 0.6, box[2] + size * 0.15, box[1] + size * 0.42), fill=(255, 255, 255, 46))
    gmask = Image.new("L", (size, size), 0)
    gmask.paste(mask, (0, 0))
    gloss.putalpha(Image.composite(gloss.getchannel("A"), Image.new("L", (size, size), 0), gmask))
    img = Image.alpha_composite(img, gloss)
    return img


def globe(img, size, small):
    d = ImageDraw.Draw(img)
    c = size / 2
    r = size * (0.27 if small else 0.255)
    w = max(2, int(size * (0.05 if small else 0.034)))
    white = (255, 255, 255, 255)
    d.ellipse((c - r, c - r, c + r, c + r), outline=white, width=w)
    if small:
        d.line((c - r, c, c + r, c), fill=white, width=w)
        d.line((c, c - r, c, c + r), fill=white, width=w)
        return
    d.line((c - r, c, c + r, c), fill=white, width=w)
    for k in (0.45,):
        d.ellipse((c - r * k, c - r, c + r * k, c + r), outline=white, width=w)
    for yy in (-0.52, 0.52):
        y = c + r * yy
        half = (r * r - (r * yy) ** 2) ** 0.5
        d.line((c - half + w, y, c + half - w, y), fill=white, width=w)


def render(n):
    small = n <= 24
    big = tile(S, small)
    globe(big, S, small)
    return big.resize((n, n), Image.LANCZOS)


def main():
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    imgs = [render(n) for n in sizes]
    out = os.path.join(ROOT, "assets", "icon.ico")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    imgs[-1].save(out, format="ICO", sizes=[(n, n) for n in sizes], append_images=imgs[:-1])
    imgs[-1].save(os.path.join(ROOT, "assets", "logo.png"))
    print("saved", out)


if __name__ == "__main__":
    main()
