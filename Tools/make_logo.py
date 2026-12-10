"""Beambloom logo: game-style wordmark built on an OFL font (free for commercial use, logos included).

Fonts live in Brand/09_Fonts with their OFL licence files. The script dresses the type like a mobile
game logo: bouncy baseline, chunky extrusion, sticker outline, glossy two-tone face.

Usage: python make_logo.py <out_dir> <font> [scheme ...] [--lower]
  font:   lilita | fredoka | titan | baloo
  scheme: beam | ice | sunset
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from scipy.ndimage import binary_fill_holes, distance_transform_edt

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT_DIR = os.path.join(ROOT, "Brand", "09_Fonts")
SS = 2           # supersampling
XH = 250         # x-height in final pixels; every effect size is a share of it

FONTS = {
    # name: (file, variation, tracking as share of x-height)
    "lilita": ("LilitaOne-Regular.ttf", None, 0.02),
    "fredoka": ("Fredoka[wdth,wght].ttf", b"Bold", 0.03),
    "titan": ("TitanOne-Regular.ttf", None, 0.0),
    "baloo": ("Baloo2[wght].ttf", b"ExtraBold", 0.02),
}


def hexc(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)


SCHEMES = {
    # name: (word1 face top, face bottom, extrusion), (word2 ...), outline ink
    "beam": ((hexc("#E9FBFF"), hexc("#5FD8FF"), hexc("#2A6FD1")),
             (hexc("#FFF4C2"), hexc("#FFC145"), hexc("#D9762B")), hexc("#161B36")),
    "ice": ((hexc("#FFFFFF"), hexc("#9EEBFF"), hexc("#3A63D6")),
            (hexc("#FFFFFF"), hexc("#9EEBFF"), hexc("#3A63D6")), hexc("#141A33")),
    "sunset": ((hexc("#FFF4C2"), hexc("#FFC145"), hexc("#D9762B")),
               (hexc("#FFE0EE"), hexc("#FF77AE"), hexc("#C23D7E")), hexc("#1B1F3B")),
    # Gradient schemes: color stops (face top, face bottom, extrusion) spread across the letters.
    "moon": {"stops": [(hexc("#FFFFFF"), hexc("#CBD3FF"), hexc("#5B4BC4"))], "ink": hexc("#151735")},
    "aurora": {"stops": [(hexc("#E8FFF8"), hexc("#4FE0C0"), hexc("#1C8A8A")),
                         (hexc("#F4ECFF"), hexc("#B68CFF"), hexc("#6542C8"))], "ink": hexc("#141634")},
    "prism": {"stops": [(hexc("#E6FBFF"), hexc("#5CD6FF"), hexc("#2B6CD4")),
                        (hexc("#F1EAFF"), hexc("#A98BFF"), hexc("#5B40C9")),
                        (hexc("#FFE6F2"), hexc("#FF86BE"), hexc("#B8357A"))], "ink": hexc("#151734")},
    "dawn": {"stops": [(hexc("#FFF8E8"), hexc("#FFB36B"), hexc("#C8553D"))], "ink": hexc("#24162E")},
    "mint": {"stops": [(hexc("#F0FFF9"), hexc("#5FE3B8"), hexc("#16857A"))], "ink": hexc("#0F2027")},
}


def letter_colors(scheme, i, n, split):
    """(face top, face bottom, extrusion) for letter i, and the outline ink."""
    sc = SCHEMES[scheme]
    if isinstance(sc, tuple):
        w1, w2, ink = sc
        return (w1 if i < split else w2), ink
    stops, ink = sc["stops"], sc["ink"]
    if len(stops) == 1:
        return stops[0], ink
    t = i / max(1, n - 1) * (len(stops) - 1)
    k = min(int(t), len(stops) - 2)
    f = t - k
    return tuple(mix(a, b, f).astype(np.float32) for a, b in zip(stops[k], stops[k + 1])), ink


def cov(d):
    return np.clip(d + 0.5, 0, 1)


def mix(a, b, t):
    return np.asarray(a) * (1 - t) + np.asarray(b) * t


def shift(a, ox, oy, fill=0.0):
    out = np.full_like(a, fill)
    hh, ww = a.shape
    out[max(0, oy):hh + min(0, oy), max(0, ox):ww + min(0, ox)] = \
        a[max(0, -oy):hh - max(0, oy), max(0, -ox):ww - max(0, ox)]
    return out


def sweep(mask, dx, dy, steps):
    out = mask.copy()
    for k in range(1, steps + 1):
        out = np.maximum(out, shift(mask, int(round(dx * k)), int(round(dy * k))))
    return out


def signed_dist(mask):
    inside = mask >= 0.5
    return np.where(inside, -distance_transform_edt(inside), distance_transform_edt(~inside)).astype(np.float32)


def over(rgb, a, color, alpha):
    al = alpha[..., None]
    rgb[:] = rgb * (1 - al) + color * al
    a[:] = a + alpha * (1 - a)


def star_sdf(xs, ys, cx, cy, r):
    dx, dy = np.abs(xs - cx) / r, np.abs(ys - cy) / r
    return (np.sqrt(dx) + np.sqrt(dy) - 1) * r * 0.5


def load_font(name, size):
    file, var, track = FONTS[name]
    f = ImageFont.truetype(os.path.join(FONT_DIR, file), size)
    if var:
        f.set_variation_by_name(var)
    return f, track


def render(font_name, scheme, text="Beambloom", split=4, flat=False, xh=XH, sparkles=False):
    """flat=True returns only the letter shapes (alpha) for one-color versions."""
    cols = [letter_colors(scheme, i, len(text), split) for i in range(len(text))]
    ink = cols[0][1]
    cols = [c for c, _ in cols]
    px = xh * SS
    # Font size whose x-height is px.
    probe, _ = load_font(font_name, 1000)
    bb = probe.getbbox("x", anchor="ls")
    size = int(1000 * px / (bb[3] - bb[1]))
    font, track = load_font(font_name, size)
    asc = -font.getbbox("bl", anchor="ls")[1] / px   # ascender height in x-heights

    bounce = [0.04, 0.0, -0.04, 0.02, -0.03, 0.03, -0.02, 0.03, -0.03]
    rots = [-4, -2, 2, -2, 3, -3, 3, -2, 3]

    adv = [font.getlength(ch) for ch in text]
    width = sum(adv) + track * px * (len(text) - 1)
    margin = 0.6 * px
    W = int(width + 2 * margin)
    Hh = int((asc + 0.3) * px + 2 * margin)
    base_y = margin + asc * px

    ys, xs = np.mgrid[0:Hh, 0:W].astype(np.float32)
    rgb = np.zeros((Hh, W, 3), np.float32)
    al = np.zeros((Hh, W), np.float32)

    faces, exts, words, tops = [], [], [], []
    x = margin
    for i, ch in enumerate(text):
        img = Image.new("L", (W, Hh), 0)
        by = base_y - bounce[i] * px
        ImageDraw.Draw(img).text((x, by), ch, font=font, fill=255, anchor="ls")
        cx, cy = x + adv[i] / 2, by - 0.5 * px
        img = img.rotate(rots[i], resample=Image.BICUBIC, center=(cx, cy))
        f = np.asarray(img).astype(np.float32) / 255
        faces.append(f)
        exts.append(sweep(f, 0.18, 1.0, int(0.17 * px)))
        words.append(0 if i < split else 1)
        top = asc if ch in "Bbl" else 1.0
        tops.append((by - top * px, by))
        x += adv[i] + track * px

    stars = [(margin - 0.3 * px, base_y - (asc + 0.25) * px, 0.2 * px),
             (x - track * px + 0.18 * px, base_y - 1.25 * px, 0.14 * px)]
    # The final logo has no sparkles (removed on request); kept optional for experiments.
    star_d = [star_sdf(xs, ys, sx, sy, r) for sx, sy, r in stars] if sparkles else []
    if flat:
        shape = np.maximum.reduce(faces + [cov(-s) for s in star_d])
        return None, shape, (W // SS, Hh // SS)
    union = np.maximum.reduce(faces + exts + [cov(-s) for s in star_d])

    # Drop shadow + chunky outer outline (one sticker shape for the whole word).
    sil = cov(0.085 * px - signed_dist(union))
    shadow = np.asarray(Image.fromarray((sil * 255).astype(np.uint8)).filter(
        ImageFilter.GaussianBlur(0.07 * px))).astype(np.float32) / 255
    over(rgb, al, np.zeros(3, np.float32), shift(shadow, 0, int(0.08 * px)) * 0.5)
    over(rgb, al, ink, sil)

    yl = (base_y - ys) / px
    for c, e, f in zip(cols, exts, faces):
        ex = c[2]
        over(rgb, al, mix(ex, ex * 0.6, np.clip(0.3 - yl / 0.35, 0, 1)[..., None]), np.clip(e - f, 0, 1))

    for (top, bot, ex), f, (ty, by) in zip(cols, faces, tops):
        d = signed_dist(f)
        over(rgb, al, ink, cov(0.028 * px - d))
        t = np.clip((ys - ty) / (by - ty), 0, 1)
        over(rgb, al, mix(top, bot, np.clip((t - 0.1) / 0.8, 0, 1)[..., None]), f)
        # Shading follows the outer contour only (counters filled), so the holes stay clean.
        dF = signed_dist(binary_fill_holes(f >= 0.5).astype(np.float32))
        low = f * cov(-dF - 0.02 * px) * cov(shift(dF, 0, -int(0.09 * px), 1e4))
        over(rgb, al, mix(bot, ex, 0.45), low * 0.55)
        gloss = cov(-d - 0.06 * px) * cov(-dF - 0.06 * px) * \
            cov(shift(dF, int(0.08 * px), int(0.1 * px), 1e4) + 0.02 * px)
        over(rgb, al, np.ones(3, np.float32), gloss * 0.85)

    for s in star_d:
        over(rgb, al, hexc("#FFF6CF"), cov(-s))
    return rgb, al, (W // SS, Hh // SS)


def crop_box(alpha, pad):
    ys, xs = np.nonzero(alpha > 0.01)
    return (max(0, xs.min() - pad), max(0, ys.min() - pad), xs.max() + pad, ys.max() + pad)


def bg_dark(h, w):
    t = np.linspace(0, 1, h)[:, None, None]
    g = mix(hexc("#1A2142"), hexc("#0B0E1A"), t) * np.ones((1, w, 1))
    yy, xx = np.mgrid[0:h, 0:w]
    r = np.hypot((xx - w / 2) / (w * 0.5), (yy - h / 2) / (h * 0.6))
    return np.clip(g + np.exp(-r * r * 2)[..., None] * hexc("#2C3A7A") * 0.35, 0, 1)


def main(out, font_name, names):
    os.makedirs(out, exist_ok=True)
    text = "Beambloom"
    if "--lower" in names:
        names = [n for n in names if n != "--lower"]
        text = "beambloom"
    for n in names or ["beam"]:
        rgb, al, size = render(font_name, n, text)
        img = Image.fromarray((np.dstack([np.clip(rgb, 0, 1), al]) * 255 + 0.5).astype(np.uint8), "RGBA")
        img = img.resize(size, Image.LANCZOS)
        img = img.crop(crop_box(np.asarray(img)[..., 3] / 255, 24))
        tag = f"{font_name}_{n}" + ("" if text[0] == "B" else "_lower")
        img.save(os.path.join(out, f"logo_{tag}_transparent.png"))
        w, h = img.size
        bg = Image.fromarray((bg_dark(h + 160, w + 240) * 255).astype(np.uint8), "RGB").convert("RGBA")
        bg.alpha_composite(img, (120, 80))
        bg.convert("RGB").save(os.path.join(out, f"logo_{tag}_dark.png"))
        print("wrote", tag, img.size)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], sys.argv[3:])
