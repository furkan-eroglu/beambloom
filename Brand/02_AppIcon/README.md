# Beambloom app icon kit

Rendered from the game itself (real mirrors, beam and flower), so the icon always matches the game.
Layout: "staircase" — a white beam enters bottom-left, reflects off two mirrors and blooms a white flower.

## Contents

| Folder | What | Where it goes |
|---|---|---|
| `master/icon_full_1024.png` | Full icon, square, opaque | Source for iOS + Play Store |
| `master/adaptive_background_1024.png` | Android adaptive background layer | |
| `master/adaptive_foreground_1024.png` | Android adaptive foreground layer (transparent) | |
| `master/adaptive_monochrome_1024.png` | Android 13+ themed icon shape | |
| `master/adaptive_composite_1024.png` | Background + foreground, for review | |
| `master/legacy_square_192.png`, `legacy_round_192.png` | Pre-Android 8 launcher icons | |
| `ios/AppIcon-*.png` | All iOS sizes, 1024 = App Store marketing icon (no alpha) | Xcode asset catalog |
| `android/playstore-icon-512.png` | Google Play listing icon | Play Console |
| `android/res/mipmap-*` | Launcher icons per density + `mipmap-anydpi-v26` adaptive XML | Android `res/` |
| `preview/icon_preview_sheet.png` | How it looks on iOS / Android shapes, sizes, light and dark | Review only |

Unity is already wired: **Beambloom ▸ Setup App Icon** copies `master/` into
`Assets/_Project/Art/AppIcon` and fills Player Settings (default, iOS, Android adaptive / round / legacy).
Unity's adaptive slot takes background + foreground; the monochrome layer is in `android/res` for manual use.

## Safe zones used

- iOS / Play Store: pieces span ~78% of the square (corners get rounded by the system).
- Android adaptive: every piece sits inside the 66dp safe circle of the 108dp layer, so no launcher mask cuts it.

## Regenerate

1. Build the PC EXE (Beambloom ▸ Build ▸ Windows).
2. Render the four layers (1024×1024 window):
   `Beambloom.exe -bbicon stairs -bbiconmode full  -bbiconfill 0.78   -bbtest "w 9; s full; q"           -bbout <dir>`
   `Beambloom.exe -bbicon stairs -bbiconmode bg    -bbiconcircle 0.29 -bbtest "w 9; s adaptive_bg; q"    -bbout <dir>`
   `Beambloom.exe -bbicon stairs -bbiconmode black -bbiconcircle 0.29 -bbtest "w 9; s adaptive_black; q" -bbout <dir>`
   `Beambloom.exe -bbicon stairs -bbiconmode white -bbiconcircle 0.29 -bbtest "w 9; s adaptive_white; q" -bbout <dir>`
   `Beambloom.exe -bbicon stairs -bbiconmode mono  -bbiconcircle 0.29 -bbtest "w 14; s adaptive_mono; q"  -bbout <dir>` (themed icon, bloom off)
3. `python Tools/make_icon_kit.py <dir> Brand/02_AppIcon`
4. In Unity: Beambloom ▸ Setup App Icon.

## Palette

| Role | Hex |
|---|---|
| Background (one even color, like the game) | `#181D34` |
| Beam (icon) | `#F7FAFF` |
| Beam white / yellow / purple / cyan / green / red (game) | `#F7FAFF` / `#FFD675` / `#B280FF` / `#66E0FF` / `#73FF8C` / `#FF6B66` |
| Mirror glass | `#C7DBFF` |
