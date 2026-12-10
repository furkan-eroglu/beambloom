# Beambloom logo kit

Wordmark: **beambloom** (lowercase), set in **Fredoka Bold** with game-style dressing:
bouncy baseline, purple extrusion, navy sticker outline, glossy white-to-lilac face.
Color scheme: "moon".

## Contents

| Folder | File | Use |
|---|---|---|
| `master/` | `beambloom_logo.png` | Full-resolution transparent master (main menu, splash, anywhere) |
| | `beambloom_logo_on_dark.png` / `_on_light.png` | Logo on the game's night background / on a light background |
| | `beambloom_logo_white.png` / `_navy.png` | One-color versions (over photos, merch, small print) |
| `sizes/` | `beambloom_logo_{2048,1024,512,256}.png` | Transparent, ready-made widths |
| `store/` | `google_play_feature_1024x500.png` | Google Play feature graphic |
| | `square_2048.png`, `banner_1920x1080.png` | Social / press / trailer end card |
| `preview/` | `logo_kit_preview.png` | Review sheet |
| `license/` | `Fredoka-OFL.txt` | Font licence |

Unity copy: `Beambloom/Assets/_Project/Art/Logo/beambloom_logo_2048.png`.

## Colors

| Role | Hex |
|---|---|
| Face top / bottom | `#FFFFFF` / `#CBD3FF` |
| Extrusion | `#5B4BC4` |
| Outline (ink) | `#151735` |

## Licence

Fredoka is released under the SIL Open Font License 1.1: free for commercial use, including logos,
app store art and in-game images. The font file itself must not be sold on its own.

## Regenerate

`python Tools/make_logo_kit.py` (writes this folder; fonts are read from `Brand/09_Fonts`).
