"""Builds the complete Beambloom brand kit in Brand/ from the logo kit and the app icon kit.

Inputs (already inside Brand/): 01_Logo (Tools/make_logo_kit.py), 02_AppIcon (Tools/make_icon_kit.py), 09_Fonts
Output:  Brand/03_Lockups ... 08_Guidelines

Usage: python make_brand_kit.py
"""
import os
import textwrap
import random
import shutil
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Brand")
LOGO_KIT = os.path.join(ROOT, "Brand", "01_Logo")
ICON_KIT = os.path.join(ROOT, "Brand", "02_AppIcon")
FONT_FILE = os.path.join(ROOT, "Brand", "09_Fonts", "Fredoka[wdth,wght].ttf")
SHOT = os.path.join(ROOT, "Screenshots", "v16_level11_bloom.png")
STUDIO = "Girinci Games"

# Brand palette
NIGHT_TOP = (26, 33, 66)      # #1A2142
NIGHT_BOT = (11, 14, 26)      # #0B0E1A
INK = (21, 23, 53)            # #151735
MOON = (255, 255, 255)
LILAC = (203, 211, 255)       # #CBD3FF
VIOLET = (91, 75, 196)        # #5B4BC4
SPARKLE = (255, 246, 207)     # #FFF6CF
BEAM_PURPLE = (178, 128, 255)  # #B280FF
BEAM_CYAN = (102, 224, 255)   # #66E0FF
BEAM_YELLOW = (255, 214, 117)  # #FFD675
BEAM_WHITE = (247, 250, 255)  # #F7FAFF
BEAM_GREEN = (115, 255, 140)  # #73FF8C
BEAM_RED = (255, 107, 102)    # #FF6B66
PAPER = (244, 245, 250)       # #F4F5FA
TEXT_DARK = (30, 34, 60)
TEXT_MUTED = (110, 116, 150)

PALETTE = [
    ("Night", "#1A2142", NIGHT_TOP, "Backgrounds, top of the night gradient"),
    ("Deep Night", "#0B0E1A", NIGHT_BOT, "Backgrounds, bottom of the gradient"),
    ("Ink", "#151735", INK, "Logo outline, dark text"),
    ("Moon", "#FFFFFF", MOON, "Logo face, light text"),
    ("Lilac", "#CBD3FF", LILAC, "Logo face shade, soft accents"),
    ("Violet", "#5B4BC4", VIOLET, "Logo depth, buttons, highlights"),
    ("Beam White", "#F7FAFF", BEAM_WHITE, "Gameplay beam color"),
    ("Beam Yellow", "#FFD675", BEAM_YELLOW, "Gameplay beam color"),
    ("Beam Purple", "#B280FF", BEAM_PURPLE, "Gameplay beam color"),
    ("Beam Cyan", "#66E0FF", BEAM_CYAN, "Gameplay beam color"),
    ("Beam Green", "#73FF8C", BEAM_GREEN, "Gameplay beam color"),
    ("Beam Red", "#FF6B66", BEAM_RED, "Gameplay beam color"),
]


# ---------------- basics ----------------

BALOO_FILE = os.path.join(ROOT, "Brand", "09_Fonts", "Baloo2[wght].ttf")


def font(size, weight=b"Bold", file=FONT_FILE):
    f = ImageFont.truetype(file, size)
    f.set_variation_by_name(weight)
    return f


def save(img, *parts):
    p = os.path.join(OUT, *parts)
    os.makedirs(os.path.dirname(p), exist_ok=True)
    if p.lower().endswith((".jpg", ".jpeg")):
        img.convert("RGB").save(p, quality=92)
    else:
        img.save(p, optimize=True)
    return img


def fit_w(img, w):
    return img.resize((max(1, w), max(1, round(img.height * w / img.width))), Image.LANCZOS)


def fit_h(img, h):
    return img.resize((max(1, round(img.width * h / img.height)), max(1, h)), Image.LANCZOS)


def night(w, h, stars=True, seed=7):
    """The game's night gradient with a soft center light and a few faint stars."""
    t = np.linspace(0, 1, h)[:, None, None]
    top, bot = np.array(NIGHT_TOP) / 255, np.array(NIGHT_BOT) / 255
    g = (top * (1 - t) + bot * t) * np.ones((1, w, 1))
    yy, xx = np.mgrid[0:h, 0:w]
    r = np.hypot((xx - w / 2) / (w * 0.55), (yy - h * 0.45) / (h * 0.6))
    g = np.clip(g + np.exp(-r * r * 2)[..., None] * np.array([44, 58, 122]) / 255 * 0.35, 0, 1)
    img = Image.fromarray((g * 255).astype(np.uint8), "RGB").convert("RGBA")
    if stars:
        rnd = random.Random(seed)
        layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(layer)
        n = int(w * h / 9000)
        s = max(w, h) / 1500
        for _ in range(n):
            x, y = rnd.uniform(0, w), rnd.uniform(0, h)
            rr = rnd.choice((0.8, 1.0, 1.3, 1.8)) * s
            a = int(rnd.uniform(40, 150))
            d.ellipse((x - rr, y - rr, x + rr, y + rr), fill=(220, 228, 255, a))
        img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(0.4 * s)))
    return img


def paper(w, h):
    return Image.new("RGBA", (w, h), PAPER + (255,))


def place(bg, img, cx, cy):
    bg.alpha_composite(img, (int(cx - img.width / 2), int(cy - img.height / 2)))
    return bg


def mask_shape(size, shape, radius=0.2237):
    m = Image.new("L", (size * 4, size * 4), 0)
    d = ImageDraw.Draw(m)
    s = size * 4 - 1
    if shape == "circle":
        d.ellipse((0, 0, s, s), fill=255)
    else:
        d.rounded_rectangle((0, 0, s, s), radius=int(size * 4 * radius), fill=255)
    return m.resize((size, size), Image.LANCZOS)


def icon_tile(size, shape="squircle", shadow=True):
    """App icon as it appears on a home screen (rounded), optional soft shadow."""
    ic = ICON.resize((size, size), Image.LANCZOS).convert("RGBA")
    ic.putalpha(mask_shape(size, shape))
    if not shadow:
        return ic
    pad = int(size * 0.18)
    out = Image.new("RGBA", (size + 2 * pad, size + 2 * pad), (0, 0, 0, 0))
    sh = Image.new("RGBA", out.size, (0, 0, 0, 0))
    sm = Image.new("L", out.size, 0)
    sm.paste(mask_shape(size, shape), (pad, pad + int(size * 0.04)))
    sh.putalpha(sm.filter(ImageFilter.GaussianBlur(size * 0.05)).point(lambda v: int(v * 0.45)))
    out.alpha_composite(sh)
    out.alpha_composite(ic, (pad, pad))
    return out


def text(d, xy, s, size, fill, weight=b"Bold", anchor="la", file=FONT_FILE):
    d.text(xy, s, font=font(size, weight, file), fill=fill, anchor=anchor)


def tint(img, color):
    out = Image.new("RGBA", img.size, color + (255,))
    out.putalpha(img.getchannel("A"))
    return out


# ---------------- sources ----------------

LOGO = Image.open(os.path.join(LOGO_KIT, "master", "beambloom_logo.png")).convert("RGBA")
LOGO_WHITE = Image.open(os.path.join(LOGO_KIT, "master", "beambloom_logo_white.png")).convert("RGBA")
ICON = Image.open(os.path.join(ICON_KIT, "master", "icon_full_1024.png")).convert("RGB")
ICON_MONO = Image.open(os.path.join(ICON_KIT, "master", "adaptive_monochrome_1024.png")).convert("RGBA")
# Visual x-height of the master logo, used as the clear-space unit "x".
X_UNIT = 250 / LOGO.height  # share of the logo height


# ---------------- lockups ----------------

def lockup_horizontal(h):
    """Icon left, wordmark right. h = icon height."""
    ic = icon_tile(h, shadow=False)
    lg = fit_h(LOGO, int(h * 0.92))
    gap = int(h * 0.22)
    out = Image.new("RGBA", (ic.width + gap + lg.width, h), (0, 0, 0, 0))
    out.alpha_composite(ic, (0, 0))
    out.alpha_composite(lg, (ic.width + gap, (h - lg.height) // 2))
    return out


def lockup_stacked(w):
    """Icon above wordmark. w = wordmark width."""
    lg = fit_w(LOGO, w)
    isz = int(w * 0.42)
    ic = icon_tile(isz, shadow=False)
    gap = int(w * 0.04)
    out = Image.new("RGBA", (w, isz + gap + lg.height), (0, 0, 0, 0))
    out.alpha_composite(ic, ((w - isz) // 2, 0))
    out.alpha_composite(lg, (0, isz + gap))
    return out


def build_lockups():
    for name, img in (("lockup_horizontal", lockup_horizontal(512)), ("lockup_stacked", lockup_stacked(2000))):
        save(img, "03_Lockups", f"{name}.png")
        w, h = img.size
        pad = int(max(w, h) * 0.12)
        bg = night(w + 2 * pad, h + 2 * pad, stars=False)
        save(place(bg, img, bg.width / 2, bg.height / 2).convert("RGB"), "03_Lockups", f"{name}_on_dark.png")
        bg = paper(w + 2 * pad, h + 2 * pad)
        save(place(bg, img, bg.width / 2, bg.height / 2).convert("RGB"), "03_Lockups", f"{name}_on_light.png")


# ---------------- splash / loading ----------------

def splash(w, h, studio=True):
    bg = night(w, h)
    lg = fit_w(LOGO, int(w * 0.78))
    place(bg, lg, w / 2, h * 0.44)
    if studio:
        d = ImageDraw.Draw(bg)
        text(d, (w / 2, h * 0.93), STUDIO.upper(), int(w * 0.028), (190, 198, 235), b"SemiBold", "mm")
    return bg.convert("RGB")


def build_splash():
    for name, (w, h) in {"splash_1080x1920": (1080, 1920), "splash_iphone_1290x2796": (1290, 2796),
                         "splash_ipad_2048x2732": (2048, 2732)}.items():
        save(splash(w, h), "05_Splash", f"{name}.png")
    # Logo-only layer for Unity's own splash screen (transparent, the background is set in Player Settings).
    save(fit_w(LOGO, 1600), "05_Splash", "unity_splash_logo.png")


# ---------------- social ----------------

def banner(w, h, logo_w, safe=None, icon=False):
    bg = night(w, h)
    cx, cy = w / 2, h / 2
    if safe:
        cx, cy = safe[0] + safe[2] / 2, safe[1] + safe[3] / 2
    lg = fit_w(LOGO, logo_w)
    if icon:
        lk = lockup_horizontal(int(lg.height / 0.92))
        lk = fit_w(lk, logo_w)
        place(bg, lk, cx, cy)
    else:
        place(bg, lg, cx, cy)
    return bg.convert("RGB")


def build_social():
    # Avatars: the app icon, platforms crop it themselves (circle or rounded square).
    save(ICON.resize((1024, 1024), Image.LANCZOS), "04_Social", "avatar_1024.png")
    save(ICON.resize((512, 512), Image.LANCZOS), "04_Social", "avatar_512.png")
    save(banner(1500, 500, 1000), "04_Social", "x_twitter_header_1500x500.png")
    save(banner(2560, 1440, 1300, safe=(507, 508, 1546, 423)), "04_Social", "youtube_banner_2560x1440.png")
    save(banner(1640, 624, 1000), "04_Social", "facebook_cover_1640x624.png")
    save(banner(1080, 1080, 880), "04_Social", "instagram_post_1080x1080.png")
    save(splash(1080, 1920, studio=False), "04_Social", "instagram_story_1080x1920.png")
    save(banner(1200, 630, 900), "04_Social", "og_share_image_1200x630.png")
    save(banner(960, 540, 700), "04_Social", "discord_banner_960x540.png")


# ---------------- store ----------------

def phone(screen, h):
    """Simple modern phone frame around a screen image."""
    sw = int(h * 0.462)
    sc = screen.convert("RGBA").resize((sw, h), Image.LANCZOS)
    m = Image.new("L", sc.size, 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, sw - 1, h - 1), radius=int(sw * 0.11), fill=255)
    sc.putalpha(m)
    b = int(sw * 0.045)
    out = Image.new("RGBA", (sw + 2 * b, h + 2 * b), (0, 0, 0, 0))
    d = ImageDraw.Draw(out)
    d.rounded_rectangle((0, 0, out.width - 1, out.height - 1), radius=int(sw * 0.13), fill=(18, 20, 34, 255))
    d.rounded_rectangle((2, 2, out.width - 3, out.height - 3), radius=int(sw * 0.13) - 2, outline=(70, 76, 110, 255), width=3)
    out.alpha_composite(sc, (b, b))
    return out


def build_store():
    shutil.copy(os.path.join(LOGO_KIT, "store", "google_play_feature_1024x500.png"),
                os.path.join(OUT, "06_Store", "google_play_feature_1024x500.png"))
    shutil.copy(os.path.join(ICON_KIT, "android", "playstore-icon-512.png"),
                os.path.join(OUT, "06_Store", "google_play_icon_512.png"))
    shutil.copy(os.path.join(ICON_KIT, "ios", "AppIcon-1024.png"),
                os.path.join(OUT, "06_Store", "app_store_icon_1024.png"))
    # Store screenshot template (6.7" iPhone, 1290x2796): headline + device with gameplay.
    w, h = 1290, 2796
    bg = night(w, h, seed=3)
    d = ImageDraw.Draw(bg)
    text(d, (w / 2, 300), "Bend the light.", 112, MOON, b"Bold", "mm")
    text(d, (w / 2, 430), "Make it bloom.", 112, LILAC, b"Bold", "mm")
    ph = phone(Image.open(SHOT), 2000)
    place(bg, ph, w / 2, 560 + ph.height / 2)
    save(bg.convert("RGB"), "06_Store", "screenshot_template_1290x2796.png")


# ---------------- web / desktop ----------------

def build_web():
    sq = ICON.convert("RGBA")
    for s in (16, 32, 48):
        save(sq.resize((s, s), Image.LANCZOS), "07_Web", f"favicon-{s}.png")
    sq.save(os.path.join(OUT, "07_Web", "favicon.ico"), sizes=[(16, 16), (32, 32), (48, 48)])
    save(ICON.resize((180, 180), Image.LANCZOS), "07_Web", "apple-touch-icon.png")
    for s in (192, 512):
        save(sq.resize((s, s), Image.LANCZOS), "07_Web", f"android-chrome-{s}.png")
    os.makedirs(os.path.join(OUT, "07_Web", "desktop"), exist_ok=True)
    rnd = icon_tile(256, shadow=False)
    rnd.save(os.path.join(OUT, "07_Web", "desktop", "beambloom.ico"),
             sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])


# ---------------- guidelines (PDF) ----------------

PW, PH = 1920, 1080


def page(title=None, num=None, dark=False):
    bg = night(PW, PH, stars=dark) if dark else paper(PW, PH)
    d = ImageDraw.Draw(bg)
    if title:
        text(d, (110, 90), title, 64, TEXT_DARK)
        d.rectangle((110, 178, 190, 184), fill=VIOLET)
    if num is not None:
        col = (170, 178, 215) if dark else TEXT_MUTED
        text(d, (110, PH - 60), "BEAMBLOOM  ·  BRAND GUIDELINES", 20, col, b"SemiBold", "ls")
        text(d, (PW - 110, PH - 60), f"{num:02d}", 20, col, b"SemiBold", "rs")
    return bg, d


def para(d, xy, lines, size=28, fill=TEXT_DARK, gap=1.5, weight=b"Regular"):
    x, y = xy
    for ln in lines:
        text(d, (x, y), ln, size, fill, weight)
        y += int(size * gap)
    return y


def cross(d, box, ok):
    x0, y0, x1, y1 = box
    c = (46, 170, 110) if ok else (226, 72, 86)
    cx, cy, r = x1 - 34, y0 + 34, 22
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=c)
    if ok:
        d.line((cx - 10, cy, cx - 3, cy + 8, cx + 11, cy - 8), fill=(255, 255, 255), width=5)
    else:
        d.line((cx - 9, cy - 9, cx + 9, cy + 9), fill=(255, 255, 255), width=5)
        d.line((cx - 9, cy + 9, cx + 9, cy - 9), fill=(255, 255, 255), width=5)


def guidelines():
    pages = []

    # 1. Cover
    bg, d = page(dark=True)
    place(bg, fit_w(LOGO, 1250), PW / 2, PH * 0.44)
    text(d, (PW / 2, PH * 0.70), "BRAND GUIDELINES", 34, (200, 208, 245), b"SemiBold", "mm")
    text(d, (PW / 2, PH * 0.75), f"v1.0  ·  {STUDIO}", 24, (150, 158, 200), b"Regular", "mm")
    pages.append(bg)

    # 2. Brand essence
    bg, d = page("The brand", 2)
    para(d, (110, 250), [
        "Beambloom is a calm, relaxing light-reflection puzzle game.",
        "Players bend beams of light with mirrors until a flower blooms.",
        "",
        "Personality:  calm  ·  warm  ·  playful  ·  clever  ·  for everyone",
        "",
        "The logo is a soft, rounded cartoon wordmark: friendly and easy to read,",
        "lit like moonlight on a night sky. The app icon shows the game itself:",
        "a white beam reflecting off two mirrors into a white flower.",
    ], 34)
    place(bg, icon_tile(300), 1560, 520)
    pages.append(bg)

    # 3. Primary logo
    bg, d = page("Primary logo", 3)
    panel = night(1700, 560, stars=False)
    place(panel, fit_w(LOGO, 1300), 850, 280)
    bg.alpha_composite(panel, (110, 240))
    para(d, (110, 840), [
        "Always lowercase: beambloom.  Set in Fredoka Bold with a navy outline, violet depth and a",
        "white-to-lilac glossy face. Use the supplied files only; never retype or rebuild the logo.",
    ], 28)
    pages.append(bg)

    # 4. Clear space & minimum size
    bg, d = page("Clear space & minimum size", 4)
    lw = 1100
    lg = fit_w(LOGO, lw)
    x = int(lg.height * X_UNIT)
    ox, oy = 200, 330
    panel = Image.new("RGBA", (lw + 2 * x, lg.height + 2 * x), (229, 231, 243, 255))
    pd = ImageDraw.Draw(panel)
    for i in range(0, panel.width, 24):
        pd.line((i, 0, i + 12, 0), fill=VIOLET, width=3)
        pd.line((i, panel.height - 2, i + 12, panel.height - 2), fill=VIOLET, width=3)
    for i in range(0, panel.height, 24):
        pd.line((0, i, 0, i + 12), fill=VIOLET, width=3)
        pd.line((panel.width - 2, i, panel.width - 2, i + 12), fill=VIOLET, width=3)
    panel.alpha_composite(lg, (x, x))
    for (bx, by) in ((0, 0), (panel.width - x, panel.height - x)):
        pd.rectangle((bx, by, bx + x - 1, by + x - 1), fill=(91, 75, 196, 70))
        text(pd, (bx + x / 2, by + x / 2), "x", 40, VIOLET, b"Bold", "mm")
    bg.alpha_composite(panel, (ox, oy))
    para(d, (ox, oy + panel.height + 40), [
        "x = height of the letter \"o\". Keep at least x of empty space on every side.",
    ], 28)
    text(d, (1560, 330), "Minimum size", 34, TEXT_DARK)
    para(d, (1560, 390), ["Digital: 160 px wide", "Print: 30 mm wide"], 28)
    small = fit_w(LOGO, 160)
    sp = night(260, 110, stars=False)
    place(sp, small, 130, 55)
    bg.alpha_composite(sp, (1560, 500))
    text(d, (1560, 640), "Below that size use the app icon.", 24, TEXT_MUTED, b"Regular")
    pages.append(bg)

    # 5. Variations
    bg, d = page("Logo variations", 5)
    cells = [
        ("On dark (primary)", night(820, 300, stars=False), LOGO),
        ("On light", paper(820, 300), LOGO),
        ("One color: white", Image.new("RGBA", (820, 300), (54, 62, 110, 255)), LOGO_WHITE),
        ("One color: ink", Image.new("RGBA", (820, 300), (255, 255, 255, 255)), tint(LOGO_WHITE, INK)),
    ]
    for i, (label, cb, lg) in enumerate(cells):
        cx, cy = 110 + (i % 2) * 880, 240 + (i // 2) * 390
        place(cb, fit_w(lg, 680), 410, 150)
        if label == "On light":
            ImageDraw.Draw(cb).rectangle((0, 0, 819, 299), outline=(214, 218, 232), width=2)
        bg.alpha_composite(cb, (cx, cy))
        text(d, (cx, cy + 315), label, 26, TEXT_DARK, b"SemiBold")
    pages.append(bg)

    # 6. Don'ts
    bg, d = page("Please don't", 6)
    base = fit_w(LOGO, 440)
    tiles = []
    t = night(520, 260, stars=False); place(t, base.resize((440, int(base.height * 1.7))), 260, 130); tiles.append(("Stretch or squash", t))
    t = night(520, 260, stars=False); place(t, base.rotate(14, expand=True, resample=Image.BICUBIC), 260, 130); tiles.append(("Rotate", t))
    rec = np.asarray(base).astype(np.float32); rec[..., :3] = rec[..., [2, 0, 1]]
    t = night(520, 260, stars=False); place(t, Image.fromarray(rec.astype(np.uint8), "RGBA"), 260, 130); tiles.append(("Change the colors", t))
    busy = Image.new("RGBA", (520, 260)); bd = ImageDraw.Draw(busy)
    for k in range(0, 520, 40):
        bd.rectangle((k, 0, k + 20, 260), fill=(255, 190, 90, 255)); bd.rectangle((k + 20, 0, k + 40, 260), fill=(90, 200, 255, 255))
    place(busy, base, 260, 130); tiles.append(("Busy backgrounds", busy))
    t = night(520, 260, stars=False)
    d2 = ImageDraw.Draw(t); d2.text((260, 130), "Beambloom", font=ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf", 70), fill=(255, 255, 255), anchor="mm")
    tiles.append(("Retype in another font", t))
    t = night(520, 260, stars=False)
    glow = base.filter(ImageFilter.GaussianBlur(14))
    place(t, tint(glow, (255, 80, 200)), 260, 130); place(t, base, 260, 130); tiles.append(("Add effects", t))
    for i, (label, tb) in enumerate(tiles):
        cx, cy = 110 + (i % 3) * 580, 240 + (i // 3) * 360
        bg.alpha_composite(tb, (cx, cy))
        cross(d, (cx, cy, cx + 520, cy + 260), False)
        text(d, (cx, cy + 280), label, 26, TEXT_DARK, b"SemiBold")
    pages.append(bg)

    # 7. App icon
    bg, d = page("App icon", 7)
    place(bg, icon_tile(420), 330, 520)
    x0 = 650
    for i, s in enumerate((180, 120, 80, 48)):
        place(bg, icon_tile(s), x0 + 60 + sum((180, 120, 80, 48)[:i]) + i * 60 + s / 2, 420)
    text(d, (x0 + 40, 560), "Android adaptive & themed", 30, TEXT_DARK, b"SemiBold")
    comp = Image.open(os.path.join(ICON_KIT, "master", "adaptive_composite_1024.png")).convert("RGBA")
    m = int(1024 * 18 / 108)
    vis = comp.crop((m, m, 1024 - m, 1024 - m)).resize((170, 170), Image.LANCZOS)
    vis.putalpha(mask_shape(170, "circle"))
    bg.alpha_composite(vis, (x0 + 40, 620))
    mono = ICON_MONO.crop((m, m, 1024 - m, 1024 - m)).resize((170, 170), Image.LANCZOS)
    disc = Image.new("RGBA", (170, 170), (214, 227, 255, 255))
    disc.alpha_composite(tint(mono, (32, 54, 110)))
    disc.putalpha(mask_shape(170, "circle"))
    bg.alpha_composite(disc, (x0 + 250, 620))
    para(d, (x0 + 480, 620), [
        "The icon is rendered from the game itself:",
        "same mirrors, same beam, same flower.",
        "Never redraw it, add text to it or put a",
        "frame or badge around it.",
    ], 26)
    pages.append(bg)

    # 8. Lockups
    bg, d = page("Logo + icon lockups", 8)
    panel = night(1700, 300, stars=False)
    place(panel, fit_h(lockup_horizontal(200), 200), 850, 150)
    bg.alpha_composite(panel, (110, 230))
    panel = night(820, 420, stars=False)
    place(panel, fit_h(lockup_stacked(1000), 360), 410, 210)
    bg.alpha_composite(panel, (110, 570))
    para(d, (990, 600), [
        "Horizontal: banners, websites, trailers.",
        "Stacked: square spaces, splash screens,",
        "press kits and posters.",
        "",
        "Keep the spacing exactly as supplied.",
    ], 28)
    pages.append(bg)

    # 9. Colors
    bg, d = page("Colors", 9)
    for i, (name, hx, rgb, use) in enumerate(PALETTE):
        # Brand colors on the top row, the six beam colors (all glow equally in game) below.
        row, col = (0, i) if i < 6 else (1, i - 6)
        cx, cy = 110 + col * 285, 250 + row * 380
        d.rounded_rectangle((cx, cy, cx + 255, cy + 190), radius=22, fill=rgb,
                            outline=(214, 218, 232) if rgb[0] > 240 and rgb[1] > 240 else None, width=2)
        text(d, (cx, cy + 210), name, 28, TEXT_DARK, b"SemiBold")
        text(d, (cx, cy + 248), f"{hx}  RGB {rgb[0]} {rgb[1]} {rgb[2]}", 18, TEXT_MUTED, b"Regular")
        para(d, (cx, cy + 276), textwrap.wrap(use, 26), 17, TEXT_MUTED)
    pages.append(bg)

    # 10. Typography
    bg, d = page("Typography", 10)
    # Fredoka is the logo's typeface (and brand headlines); every in-game text is set in Baloo 2.
    text(d, (110, 250), "Fredoka", 120, TEXT_DARK, b"Bold")
    text(d, (110, 400), "Aa Bb Cc Dd Ee Ff Gg Hh Ii Jj Kk 0123456789", 44, TEXT_DARK, b"SemiBold")
    rows = [(b"Bold", "Bold — the logo, store and banner headlines"), (b"SemiBold", "SemiBold — taglines, studio name")]
    y = 500
    for wgt, s in rows:
        text(d, (110, y), s, 40, TEXT_DARK, wgt)
        y += 70
    para(d, (110, y + 20), ["Brand art only, never in the game. Fredoka is missing three",
                            "Turkish letters, so Turkish headlines use Baloo 2."], 26, TEXT_MUTED)
    text(d, (1150, 250), "Baloo 2", 72, TEXT_DARK, b"ExtraBold", file=BALOO_FILE)
    para(d, (1150, 350), ["All in-game text, in every language:", "ExtraBold — titles, buttons, level numbers",
                          "SemiBold — labels, captions, menus"], 26, TEXT_MUTED)
    text(d, (1150, 500), "LEVEL 11  ·  SEVİYE 11", 46, TEXT_DARK, b"ExtraBold", file=BALOO_FILE)
    text(d, (1150, 560), "Işığı yönlendir, çiçeği aç!", 40, TEXT_DARK, b"SemiBold", file=BALOO_FILE)
    text(d, (1150, 630), "Ç Ğ İ Ö Ş Ü  ç ğ ı ö ş ü", 36, TEXT_DARK, b"SemiBold", file=BALOO_FILE)
    para(d, (110, 860), ["Both fonts: SIL Open Font License 1.1, free for commercial use."], 26, TEXT_MUTED)
    pages.append(bg)

    # 11. In use
    bg, d = page("In use", 11)
    ph = phone(splash(1080, 1920, studio=True).resize((540, 960)), 640)
    place(bg, ph, 330, 600)
    ph = phone(Image.open(SHOT), 640)
    place(bg, ph, 720, 600)
    fg = Image.open(os.path.join(LOGO_KIT, "store", "google_play_feature_1024x500.png")).convert("RGBA")
    fg = fit_w(fg, 820)
    bg.alpha_composite(fg, (990, 250))
    text(d, (990, 670), "Store feature graphic", 24, TEXT_MUTED, b"SemiBold")
    sq = banner(1080, 1080, 880).convert("RGBA").resize((300, 300))
    bg.alpha_composite(sq, (990, 720))
    text(d, (1310, 760), "Social post", 24, TEXT_MUTED, b"SemiBold")
    pages.append(bg)

    # 12. Back cover
    bg, d = page(dark=True)
    place(bg, fit_h(lockup_stacked(1000), 420), PW / 2, PH * 0.45)
    text(d, (PW / 2, PH * 0.85), STUDIO, 30, (190, 198, 235), b"SemiBold", "mm")
    pages.append(bg)

    rgb = [p.convert("RGB") for p in pages]
    path = os.path.join(OUT, "08_Guidelines", "Beambloom_Brand_Guidelines.pdf")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    rgb[0].save(path, save_all=True, append_images=rgb[1:], resolution=144)
    for i, p in enumerate(rgb, 1):
        save(p.resize((960, 540), Image.LANCZOS), "08_Guidelines", "pages", f"page_{i:02d}.png")


def main():
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(os.path.join(OUT, "06_Store"), exist_ok=True)
    build_lockups()
    build_splash()
    build_social()
    build_store()
    build_web()
    guidelines()
    print("brand kit written to", OUT)


if __name__ == "__main__":
    main()
