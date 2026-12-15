"""Difficulty curve and content schedule.

Difficulty follows the sawtooth casual-puzzle studios use: inside every block of ten levels
the difficulty dips after each peak, with a "hard" level at 5 and 9 and a "super hard" one
at 10. Underneath, a baseline rises quickly over the first levels and then flattens, so
level 800 is not ten times harder than level 80: the rhythm matters more than the slope.

The schedule decides which pieces a level may use. A new element arrives on its own in an
easy level, then gets mixed with everything known so far.
"""
import math

# Offset from the baseline by position inside a block of ten (1..10).
BLOCK = {1: -14, 2: -10, 3: -4, 4: 0, 5: 16, 6: -12, 7: -2, 8: 4, 9: 18, 10: 28}
HARD, SUPER_HARD = {5, 9}, {10}


def baseline(n):
    """Rises from about 8 to about 45 over the first ~300 levels, then creeps up slowly."""
    return 8 + 37 * (1 - math.exp(-n / 110)) + 4 * math.log1p(max(0, n - 300) / 300)


def target(n):
    pos = (n - 1) % 10 + 1
    t = baseline(n) + BLOCK[pos]
    # The very first levels teach the controls: keep them flat and easy.
    if n <= 6:
        t = min(t, 4 + n)
    # A new piece is introduced in an easy level.
    if is_intro(n):
        t = min(t, 6.0)
    return max(1.0, min(92.0, t))


def tier(n):
    pos = (n - 1) % 10 + 1
    return 'super hard' if pos in SUPER_HARD and n > 10 else 'hard' if pos in HARD and n > 4 else ''


# Chapters: (first level, name, generator settings). Later chapters keep everything before them.
# Only pieces that already exist in the game. A new mechanic slots in as a new chapter.
CHAPTERS = [
    (1, 'mirrors', dict(colors=1, beams=(1, 1), multi=0.0, decoy=(0, 1), npass=(0, 1), stone=0, pairs=0, iced=0)),
    (16, 'colors', dict(colors=3, beams=(2, 3), multi=0.0, decoy=(0, 1), npass=(0, 1), stone=0, pairs=0, iced=0)),
    (41, 'shared flowers', dict(colors=4, beams=(2, 4), multi=0.5, decoy=(0, 1), npass=(0, 1), stone=0, pairs=0, iced=0)),
    (61, 'stones', dict(colors=5, beams=(2, 4), multi=0.4, decoy=(0, 1), npass=(0, 1), stone=1, pairs=0, iced=0)),
    (81, 'decoys and pass mirrors', dict(colors=6, beams=(2, 4), multi=0.4, decoy=(0, 2), npass=(0, 2), stone=1, pairs=0, iced=0)),
    (111, 'portals', dict(colors=6, beams=(1, 3), multi=0.3, decoy=(0, 1), npass=(0, 1), stone=1, pairs=1, iced=0)),
    (151, 'rockets', dict(colors=6, beams=(1, 3), multi=0.3, decoy=(0, 1), npass=(0, 1), stone=1, pairs=0, iced=1)),
    (201, 'garden mix', dict(colors=6, beams=(2, 4), multi=0.4, decoy=(0, 2), npass=(0, 2), stone=1, pairs=2, iced=2)),
]


def chapter(n):
    cur = CHAPTERS[0]
    for ch in CHAPTERS:
        if ch[0] <= n:
            cur = ch
    return cur


def is_intro(n):
    """The first level of a chapter shows its new piece alone, easily."""
    return any(ch[0] == n for ch in CHAPTERS)


if __name__ == '__main__':
    for n in list(range(1, 41)) + [100, 200, 300, 500, 1000]:
        print(f'{n:5d} {target(n):5.1f} {tier(n):10s} {chapter(n)[1]}')
