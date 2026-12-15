"""Difficulty curve and content schedule.

Difficulty follows the sawtooth casual-puzzle studios use: inside every block of ten levels
the difficulty dips after each peak, with a "hard" level at 5 and 9 and a "super hard" one
at 10. Underneath, a baseline rises quickly over the first levels and then flattens, so
level 800 is not ten times harder than level 80: the rhythm matters more than the slope.

The schedule decides which pieces a level may use. A new element arrives on its own in an
easy level, then gets mixed with everything known so far.
"""
import math

# Where a level sits inside its block of ten, from 0 (the block's easiest) to 1 (its peak).
# The easy levels are only easy compared with their neighbours: the bottom of every block
# rises along with the rest, so level 11 is never easier than level 1.
SHAPE = {1: 0.0, 2: 0.12, 3: 0.3, 4: 0.4, 5: 0.75, 6: 0.18, 7: 0.42, 8: 0.55, 9: 0.85, 10: 1.0}
HARD, SUPER_HARD = {5, 9}, {10}
TUTORIAL = 10  # the first levels climb steadily, no dips


def floor(n):
    """Difficulty of a block's easiest level: rises steadily, then flattens."""
    return 6 + 26 * (1 - math.exp(-n / 140)) + 3 * math.log1p(max(0, n - 300) / 300)


def swing(n):
    """How far a block's peak rises above its floor."""
    return 12 + 30 * (1 - math.exp(-n / 110))


def target(n):
    if n <= TUTORIAL:
        return 1.0 + (floor(TUTORIAL + 1) + 2 - 1.0) * (n - 1) / (TUTORIAL - 1)
    pos = (n - 1) % 10 + 1
    t = floor(n) + swing(n) * SHAPE[pos]
    # A new piece comes in at the floor: easy for this point of the game, never trivial.
    if is_intro(n):
        t = floor(n)
    return max(1.0, min(92.0, t))


TUTORIAL_MIRRORS = [1, 1, 2, 2, 2, 2, 3, 3, 3, 3]
TUTORIAL_TAPS = [1, 2, 2, 3, 3, 3, 4, 4, 4, 5]


def min_mirrors(n):
    """Fewest mirrors a level may have at this point: the board gets busier over time."""
    if n <= TUTORIAL:
        return TUTORIAL_MIRRORS[n - 1]
    m = min(5, 3 + n // 25)
    return min(m, 4) if is_intro(n) else m


def min_taps(n):
    """Fewest taps the solution may need at this point."""
    if n <= TUTORIAL:
        return TUTORIAL_TAPS[n - 1]
    k = min(6, 3 + n // 20)
    return min(k, 5) if is_intro(n) else k


def tier(n):
    pos = (n - 1) % 10 + 1
    return 'super hard' if pos in SUPER_HARD and n > TUTORIAL else 'hard' if pos in HARD and n > TUTORIAL else ''


# Chapters: (first level, name, generator settings). Later chapters keep everything before them.
# Only pieces that already exist in the game. A new mechanic slots in as a new chapter.
CHAPTERS = [
    (1, 'mirrors', dict(must=None, colors=1, beams=(1, 1), multi=0.0, decoy=(0, 1), npass=(0, 1), stone=0, pairs=0, iced=0)),
    (16, 'colors', dict(must='colors', colors=3, beams=(2, 3), multi=0.0, decoy=(0, 1), npass=(0, 1), stone=0, pairs=0, iced=0)),
    (41, 'shared flowers', dict(must='multi', colors=4, beams=(2, 4), multi=0.5, decoy=(0, 1), npass=(0, 1), stone=0, pairs=0, iced=0)),
    (61, 'stones', dict(must='stone', colors=5, beams=(2, 4), multi=0.4, decoy=(0, 1), npass=(0, 1), stone=1, pairs=0, iced=0)),
    (81, 'decoys and pass mirrors', dict(must='decoy', colors=6, beams=(2, 4), multi=0.4, decoy=(0, 2), npass=(0, 2), stone=1, pairs=0, iced=0)),
    (111, 'portals', dict(must='portal', colors=6, beams=(1, 3), multi=0.3, decoy=(0, 1), npass=(0, 1), stone=1, pairs=1, iced=0)),
    (151, 'rockets', dict(must='rocket', colors=6, beams=(1, 3), multi=0.3, decoy=(0, 1), npass=(0, 1), stone=1, pairs=0, iced=1)),
    (201, 'garden mix', dict(must='mix', colors=6, beams=(2, 4), multi=0.4, decoy=(0, 2), npass=(0, 2), stone=1, pairs=2, iced=2)),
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
