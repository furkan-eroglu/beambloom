"""Exports the Beambloom logo kit (chosen: Fredoka font, lowercase, "moon" colors).

Usage: python make_logo_kit.py [out_dir]   (default: Brand/01_Logo)
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_logo as ml  # noqa: E402

FONT, SCHEME, TEXT = "fredoka", "moon", "beambloom"
NAVY = (21, 23, 53)
LIGHT_BG = (244, 245, 250)


def to_rgba(rgb, al, size):
    img = Image.fromarray((np.dstack([np.clip(rgb, 0, 1), al]) * 255 + 0.5).astype(np.uint8), "RGBA")
    return img.resize(size, Image.LANCZOS)


def crop(img, pad):
    return img.crop(ml.crop_box(np.asarray(img)[..., 3] / 255, pad))


def flat(alpha_img, color):
    out = Image.new("RGBA", alpha_img.size, color + (255,))
    out.putalpha(alpha_img.getchannel("A"))
    return out


def fit_width(img, w):
    return img.resize((w, round(img.height * w / img.width)), Image.LANCZOS)


def dark_bg(w, h):
    return Image.fromarray((ml.bg_dark(h, w) * 255).astype(np.uint8), "RGB").convert("RGBA")


def on_bg(logo, bg, logo_w):
    lg = fit_width(logo, logo_w)
    bg = bg.copy()
    bg.alpha_composite(lg, ((bg.width - lg.width) // 2, (bg.height - lg.height) // 2))
    return bg.convert("RGB")


def save(img, out, *parts):
    p = os.path.join(out, *parts)
    os.makedirs(os.path.dirname(p), exist_ok=True)
    img.save(p, optimize=True)
    return p


def main(out):
    rgb, al, size = ml.render(FONT, SCHEME, TEXT)
    logo = crop(to_rgba(rgb, al, size), 24)
    _, shape, size = ml.render(FONT, SCHEME, TEXT, flat=True)
    shape_img = Image.fromarray((np.clip(shape, 0, 1) * 255 + 0.5).astype(np.uint8), "L").resize(size, Image.LANCZOS)
    rgba = Image.new("RGBA", size, (255, 255, 255, 0))
    rgba.putalpha(shape_img)
    shape_img = crop(rgba, 24)

    # Masters
    save(logo, out, "master", "beambloom_logo.png")
    pad_w, pad_h = int(logo.width * 1.18), int(logo.height * 1.6)
    save(on_bg(logo, dark_bg(pad_w, pad_h), logo.width), out, "master", "beambloom_logo_on_dark.png")
    save(on_bg(logo, Image.new("RGBA", (pad_w, pad_h), LIGHT_BG + (255,)), logo.width), out, "master", "beambloom_logo_on_light.png")
    save(flat(shape_img, (255, 255, 255)), out, "master", "beambloom_logo_white.png")
    save(flat(shape_img, NAVY), out, "master", "beambloom_logo_navy.png")

    # Ready-made widths (transparent)
    for w in (2048, 1024, 512, 256):
        save(fit_width(logo, w), out, "sizes", f"beambloom_logo_{w}.png")

    # Store / marketing
    save(on_bg(logo, dark_bg(1024, 500), 820), out, "store", "google_play_feature_1024x500.png")
    save(on_bg(logo, dark_bg(2048, 2048), 1600), out, "store", "square_2048.png")
    save(on_bg(logo, dark_bg(1920, 1080), 1400), out, "store", "banner_1920x1080.png")

    make_preview(logo, shape_img, out)
    print("logo kit written to", out)


def make_preview(logo, shape, out):
    W, H = 1800, 1260
    sheet = Image.new("RGB", (W, H), (236, 238, 243))
    d = ImageDraw.Draw(sheet)
    f = ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf", 26)
    sheet.paste(on_bg(logo, dark_bg(W, 520), 1400), (0, 0))
    d.text((24, 540), "Light background", font=f, fill=(30, 34, 50))
    light = on_bg(logo, Image.new("RGBA", (860, 300), LIGHT_BG + (255,)), 760)
    sheet.paste(light, (20, 580))
    d.text((940, 540), "One color (white / navy)", font=f, fill=(30, 34, 50))
    wbg = Image.new("RGBA", (840, 140), NAVY + (255,))
    wbg.alpha_composite(fit_width(flat(shape, (255, 255, 255)), 700), (70, 10))
    sheet.paste(wbg.convert("RGB"), (940, 580))
    nbg = Image.new("RGBA", (840, 140), (255, 255, 255, 255))
    nbg.alpha_composite(fit_width(flat(shape, NAVY), 700), (70, 10))
    sheet.paste(nbg.convert("RGB"), (940, 740))
    d.text((24, 900), "Small sizes", font=f, fill=(30, 34, 50))
    x = 20
    for w in (520, 320, 200, 120):
        sm = on_bg(logo, dark_bg(w + 40, int(w * 0.3) + 30), w)
        sheet.paste(sm, (x, 940))
        x += sm.width + 30
    save(sheet, out, "preview", "logo_kit_preview.png")


if __name__ == "__main__":
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(root, "Brand", "01_Logo"))
