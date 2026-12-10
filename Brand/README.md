# Beambloom brand kit

Everything for the Beambloom name, logo and icon, in one place. Start with
`08_Guidelines/Beambloom_Brand_Guidelines.pdf` (12 pages: logo, clear space, variations, don'ts,
app icon, lockups, colors, typography, examples).

| Folder | Contents |
|---|---|
| `01_Logo` | Wordmark "beambloom": transparent master, on dark / light, one-color white / navy, widths 2048–256 |
| `02_AppIcon` | App icon kit: iOS sizes, Android adaptive / themed / legacy layers, Play Store 512, preview sheet |
| `03_Lockups` | Icon + wordmark, horizontal and stacked, transparent / on dark / on light |
| `04_Social` | Avatars, X header, YouTube banner (2560×1440, logo in the safe area), Facebook cover, Instagram post + story, link-share (OG) image, Discord banner |
| `05_Splash` | Portrait splash screens (1080×1920, iPhone 1290×2796, iPad 2048×2732) + logo layer for Unity's splash |
| `06_Store` | App Store icon 1024, Play icon 512, Play feature graphic 1024×500, store screenshot template 1290×2796 |
| `07_Web` | favicon.ico + PNGs, apple-touch-icon, android-chrome 192/512, Windows desktop `beambloom.ico` |
| `08_Guidelines` | Brand guidelines PDF + page previews |
| `09_Fonts` | Fredoka (logo, brand headlines) and Baloo 2 (all in-game text, every language) with their OFL licences |

## Key rules

- The name is always written in lowercase in the logo: **beambloom**. In running text: Beambloom.
- Use only the supplied files; never retype, recolor, stretch, rotate or add effects to the logo.
- Clear space: the height of the letter "o" on every side. Minimum width: 160 px / 30 mm; below that use the app icon.
- Fredoka is for the logo and brand headlines only; all in-game text is Baloo 2. Fredoka has no ğ, ş, İ, so Turkish headlines also use Baloo 2.

## Colors

| Name | Hex | Use |
|---|---|---|
| Night | `#1A2142` | Background gradient top |
| Deep Night | `#0B0E1A` | Background gradient bottom |
| Ink | `#151735` | Logo outline, dark text |
| Moon | `#FFFFFF` | Logo face, light text |
| Lilac | `#CBD3FF` | Logo face shade, soft accents |
| Violet | `#5B4BC4` | Logo depth, buttons, highlights |
| Beam White / Yellow / Purple / Cyan / Green / Red | `#F7FAFF` / `#FFD675` / `#B280FF` / `#66E0FF` / `#73FF8C` / `#FF6B66` | Gameplay beams (all glow equally) |

## Licences

Fredoka and Baloo 2: SIL Open Font License 1.1, free for commercial use, including logos, store art
and in-game text. The font files must not be sold on their own.

## Regenerate

1. `python Tools/make_logo_kit.py` (logo into `01_Logo`, fonts from `09_Fonts`)
2. `python Tools/make_icon_kit.py <render_dir> Brand/02_AppIcon` (app icon, see `02_AppIcon/README.md`)
3. `python Tools/make_brand_kit.py` (lockups, social, splash, store, web, guidelines)
