"""Contact sheet of generated levels: start state on the left, solution with beams on the right.

    python preview.py OUT_DIR FIRST LAST sheet.png
"""
import glob, os, pickle, sys
from PIL import Image, ImageDraw, ImageFont
import beams, rockets

CELL = 22
BW, BH = beams.W * CELL, beams.H * CELL
BG, GRIDC, TXT = (27, 31, 52), (40, 45, 72), (220, 224, 240)
RGB = {1: (167, 120, 255), 2: (70, 215, 235), 4: (255, 205, 70), 8: (245, 245, 250), 16: (90, 225, 120), 32: (255, 95, 95)}
PAIR = {0: 'o', 1: '<>', 2: 'hex'}


def mix(need):
    cs = [RGB[b] for b in RGB if need & b]
    return tuple(sum(c[i] for c in cs) // len(cs) for i in range(3))


def ctr(c):
    return c[0] * CELL + CELL // 2, (beams.H - 1 - c[1]) * CELL + CELL // 2


def board(lv, st, show_beams):
    im = Image.new('RGB', (BW, BH), BG)
    d = ImageDraw.Draw(im)
    for x in range(beams.W):
        for y in range(beams.H):
            cx, cy = ctr((x, y))
            d.point((cx, cy), fill=GRIDC)
    if show_beams:
        for s, b in beams.beams(lv, st).items():
            col = RGB[lv[s][2]]
            pts = [ctr(s)] + [ctr(c) for c in b['visited']]
            # portals jump: draw segments only between neighbours
            for a, c in zip(pts, pts[1:]):
                if abs(a[0] - c[0]) + abs(a[1] - c[1]) <= CELL:
                    d.line([a, c], fill=col, width=2)
    r = CELL // 2 - 3
    for c, p in lv.items():
        x, y = ctr(c)
        k = p[0]
        if k == 'S':
            d.ellipse([x - 5, y - 5, x + 5, y + 5], fill=RGB[p[2]])
            dx, dy = beams.DIRS[p[1]]
            d.line([x, y, x + dx * 9, y - dy * 9], fill=RGB[p[2]], width=3)
        elif k == 'M':
            s = st.get(c, p[1])
            seg = {0: ((-r, 0), (r, 0)), 2: ((0, -r), (0, r)), 1: ((-r, r), (r, -r)), 3: ((-r, -r), (r, r))}[s]
            d.line([x + seg[0][0], y + seg[0][1], x + seg[1][0], y + seg[1][1]],
                   fill=(200, 205, 230) if p[2] else (120, 125, 150), width=3)
        elif k == 'B':
            d.rectangle([x - r + 2, y - r + 2, x + r - 2, y + r - 2], fill=(95, 100, 125))
        elif k in 'FI':
            d.regular_polygon((x, y, r), 6, fill=mix(p[1]))
            if k == 'I':
                d.rectangle([x - r, y - r, x + r, y + r], outline=(170, 215, 255), width=2)
        elif k == 'P':
            n = {0: 40, 1: 4, 2: 6}[p[1]]
            d.regular_polygon((x, y, r), n, rotation=45 if n == 4 else 0, outline=(190, 170, 255), width=2)
        elif k == 'R':
            dx, dy = beams.DIRS[p[1]]
            tip = (x + dx * r, y - dy * r)
            px, py = -dy, -dx
            d.polygon([tip, (x - dx * r + px * 5, y + dy * r + py * 5), (x - dx * r - px * 5, y + dy * r - py * 5)], fill=(245, 110, 100))
    return im


def tile(rec):
    lv, sol = rec['lv'], rec['sol']
    st0 = beams.start_state(lv)
    post = rockets.post(lv)
    im = Image.new('RGB', (BW * 2 + 6, BH + 34), (236, 238, 245))
    im.paste(board(lv, st0, True), (0, 34))
    im.paste(board(post, {**beams.start_state(post), **sol}, True), (BW + 6, 34))
    d = ImageDraw.Draw(im)
    f = ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf', 13)
    g = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 11)
    d.text((2, 1), f"{rec['level']}  {rec['tier']}", font=f, fill=(25, 25, 25))
    d.text((2, 18), f"{rec['chapter']} · target {rec['target']:.0f} · bots {rec['difficulty']:.0f}", font=g, fill=(90, 90, 90))
    return im


def main():
    out, a, b, path = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), sys.argv[4]
    recs = []
    for n in range(a, b + 1):
        f = os.path.join(out, f'L{n:04d}.pkl')
        if os.path.exists(f):
            recs.append(pickle.load(open(f, 'rb')))
    cols = 5
    tw, th = BW * 2 + 6, BH + 34
    rows = (len(recs) + cols - 1) // cols
    sheet = Image.new('RGB', (cols * (tw + 14) + 14, rows * (th + 14) + 14), (236, 238, 245))
    for i, r in enumerate(recs):
        sheet.paste(tile(r), (14 + (i % cols) * (tw + 14), 14 + (i // cols) * (th + 14)))
    sheet.save(path)


if __name__ == '__main__':
    main()
