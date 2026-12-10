"""Builds Beambloom's app icon kit from in-game renders (see IconStudio.cs).

Inputs (1024x1024 PNG screenshots from the game, in <render_dir>):
  full.png            complete icon (background + pieces), square framing
  adaptive_bg.png     background only, framed for Android adaptive icons
  adaptive_black.png  pieces over black  } same framing as adaptive_bg;
  adaptive_white.png  pieces over white  } together they give the transparent foreground
  adaptive_mono.png   pieces over black with bloom off (themed icon source, optional)

Usage: python make_icon_kit.py <render_dir> <out_dir>
"""
import os
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

IOS_SIZES = [1024, 180, 167, 152, 120, 87, 80, 76, 60, 58, 40, 29, 20]
DENSITIES = {"mdpi": 1.0, "hdpi": 1.5, "xhdpi": 2.0, "xxhdpi": 3.0, "xxxhdpi": 4.0}


def load(path):
    return np.asarray(Image.open(path).convert("RGB")).astype(np.float64) / 255.0


def to_img(arr, mode="RGB"):
    return Image.fromarray(np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8), mode)


def extract_foreground(black, white):
    """Difference matting: the same pieces over black and over white give color + alpha."""
    alpha = np.clip(1.0 - (white - black).mean(axis=2), 0.0, 1.0)
    safe = np.maximum(alpha, 1e-3)[..., None]
    color = np.where(alpha[..., None] > 1e-3, black / safe, 0.0)
    return np.clip(color, 0, 1), alpha


def monochrome(black):
    """Android 13+ themed icon: one flat shape. Keep only the bright pieces (beam, petals, mirrors)
    and drop the soft glow and the dark well, so the petal outlines stay as gaps."""
    lum = black @ np.array([0.2126, 0.7152, 0.0722])
    hard = np.clip((lum - 0.62) / 0.12, 0.0, 1.0)
    img = to_img(hard, "L").filter(ImageFilter.GaussianBlur(0.6))
    a = np.asarray(img).astype(np.float64) / 255.0
    return np.dstack([np.ones_like(a), np.ones_like(a), np.ones_like(a), a])


def resize(img, size):
    return img.resize((size, size), Image.LANCZOS)


def mask(size, shape):
    m = Image.new("L", (size * 4, size * 4), 0)
    d = ImageDraw.Draw(m)
    s = size * 4 - 1
    if shape == "circle":
        d.ellipse((0, 0, s, s), fill=255)
    elif shape == "squircle":  # close to the iOS / Pixel shape for previews
        d.rounded_rectangle((0, 0, s, s), radius=int(size * 4 * 0.2237), fill=255)
    elif shape == "rounded":  # legacy Android rounded square
        d.rounded_rectangle((0, 0, s, s), radius=int(size * 4 * 0.12), fill=255)
    else:
        d.rectangle((0, 0, s, s), fill=255)
    return m.resize((size, size), Image.LANCZOS)


def masked(img, shape):
    out = img.convert("RGBA")
    out.putalpha(mask(img.width, shape))
    return out


def crop_visible(img):
    """Adaptive icons are 108dp with only the middle 72dp visible."""
    w = img.width
    m = int(round(w * 18 / 108))
    return img.crop((m, m, w - m, w - m))


def save(img, *parts):
    path = os.path.join(*parts)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save(path, optimize=True)
    return path


def main(src, out):
    full = load(os.path.join(src, "full.png"))
    bg = load(os.path.join(src, "adaptive_bg.png"))
    black = load(os.path.join(src, "adaptive_black.png"))
    fg_color, fg_alpha = extract_foreground(black, load(os.path.join(src, "adaptive_white.png")))

    full_img = to_img(full)
    bg_img = to_img(bg)
    fg_img = to_img(np.dstack([fg_color, fg_alpha]), "RGBA")
    # Themed icon shape comes from a bloom-free render so the flower keeps its petals.
    mono_src = os.path.join(src, "adaptive_mono.png")
    mono_img = to_img(monochrome(load(mono_src) if os.path.exists(mono_src) else black), "RGBA")
    composite = Image.alpha_composite(bg_img.convert("RGBA"), fg_img).convert("RGB")

    # Masters
    save(full_img, out, "master", "icon_full_1024.png")
    save(bg_img, out, "master", "adaptive_background_1024.png")
    save(fg_img, out, "master", "adaptive_foreground_1024.png")
    save(mono_img, out, "master", "adaptive_monochrome_1024.png")
    save(composite, out, "master", "adaptive_composite_1024.png")

    # iOS: square, opaque (no alpha allowed), the system rounds the corners itself.
    for s in IOS_SIZES:
        save(resize(full_img, s), out, "ios", f"AppIcon-{s}.png")

    # Google Play listing: 512x512, full square, Play applies its own mask.
    save(resize(full_img, 512), out, "android", "playstore-icon-512.png")

    # Android launcher icons per density.
    visible = crop_visible(composite)
    for name, k in DENSITIES.items():
        layer = int(round(108 * k))
        legacy = int(round(48 * k))
        d = os.path.join(out, "android", "res", f"mipmap-{name}")
        save(resize(fg_img, layer), d, "ic_launcher_foreground.png")
        save(resize(bg_img, layer), d, "ic_launcher_background.png")
        save(resize(mono_img, layer), d, "ic_launcher_monochrome.png")
        save(masked(resize(visible, legacy), "rounded"), d, "ic_launcher.png")
        save(masked(resize(visible, legacy), "circle"), d, "ic_launcher_round.png")

    # Masters for Unity's legacy / round Android icon slots.
    save(masked(resize(visible, 192), "rounded"), out, "master", "legacy_square_192.png")
    save(masked(resize(visible, 192), "circle"), out, "master", "legacy_round_192.png")

    xml = """<?xml version="1.0" encoding="utf-8"?>
<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
    <background android:drawable="@mipmap/ic_launcher_background" />
    <foreground android:drawable="@mipmap/ic_launcher_foreground" />
    <monochrome android:drawable="@mipmap/ic_launcher_monochrome" />
</adaptive-icon>
"""
    for n in ("ic_launcher.xml", "ic_launcher_round.xml"):
        p = os.path.join(out, "android", "res", "mipmap-anydpi-v26", n)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p, "w", encoding="utf-8") as f:
            f.write(xml)

    make_preview(full_img, visible, mono_img, out)
    print("kit written to", out)


def make_preview(full_img, visible, mono_img, out):
    W, H = 1900, 1180
    sheet = Image.new("RGB", (W, H), (236, 238, 243))
    dark = Image.new("RGB", (W // 2, 560), (28, 30, 38))
    sheet.paste(dark, (W // 2, 600))

    # Big hero
    sheet.paste(masked(resize(full_img, 520), "squircle"), (40, 40), masked(resize(full_img, 520), "squircle"))

    # iOS sizes
    x = 620
    for s in (180, 120, 87, 60, 40):
        im = masked(resize(full_img, s), "squircle")
        sheet.paste(im, (x, 40 + (180 - s) // 2), im)
        x += s + 30

    # Android launcher shapes (the visible 72dp area of the adaptive icon)
    x = 620
    for shape in ("circle", "squircle", "rounded", "square"):
        im = masked(resize(visible, 180), shape)
        sheet.paste(im, (x, 280), im)
        x += 210

    # Themed (monochrome) icon as Android 13 draws it: tinted shape on a tinted disc
    for i, (bgc, fgc) in enumerate((((214, 227, 255), (32, 54, 110)), ((40, 52, 84), (198, 214, 255)))):
        disc = Image.new("RGBA", (180, 180), bgc + (255,))
        shape = crop_visible(mono_img)
        tint = Image.new("RGBA", shape.size, fgc + (255,))
        tint.putalpha(shape.getchannel("A"))
        disc = Image.alpha_composite(disc, resize(tint, 180))
        disc = masked(disc.convert("RGB"), "circle")
        pos = (620 + 4 * 210, 280) if i == 0 else (620 + 4 * 210 + 200, 280)
        sheet.paste(disc, pos, disc)

    # On light and dark home screens
    for side, base in ((0, (236, 238, 243)), (1, (28, 30, 38))):
        ox = side * (W // 2) + 60
        for j, s in enumerate((150, 110, 76)):
            im = masked(resize(full_img, s), "squircle")
            sheet.paste(im, (ox + j * 200, 680 + (150 - s) // 2), im)
            im2 = masked(resize(visible, s), "circle")
            sheet.paste(im2, (ox + j * 200, 900 + (150 - s) // 2), im2)

    save(sheet, out, "preview", "icon_preview_sheet.png")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
