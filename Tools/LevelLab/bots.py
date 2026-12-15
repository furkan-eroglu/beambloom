"""Simulated players for difficulty measurement.

A bot plays a level the way a person does: it looks at where the beams go now, taps a mirror,
looks again. It never sees the solution. Each bot profile has a different skill:

  - how far it thinks ahead on one mirror (1 tap, or up to 3 taps "in its head"),
  - how noisy its choices are (softmax temperature),
  - how often it pokes a mirror no beam touches yet (exploration),
  - how well it remembers board states it has already tried,
  - whether, when no single mirror helps, it thinks about two mirrors together.

Running many games per level gives a distribution of taps-to-solve and a give-up rate,
the same kind of numbers big puzzle studios get from their play-testing bots.
"""
import math, random
from rockets import post, target
from beams import beams, start_state, COL

MAX_TAPS = 150


def bits(n):
    return bin(n).count('1')


class Game:
    """Board state while playing: rockets launch and ice melts as in the game."""

    def __init__(self, lv):
        self.lv = dict(lv)
        self.st = start_state(lv)
        self.rot = [c for c, p in lv.items() if p[0] == 'M' and p[2]]
        self.settle()

    def settle(self):
        while True:
            hit = [b['end'][1] for b in beams(self.lv, self.st).values() if b['end'][0] == 'R']
            if not hit:
                return
            for c in hit:
                if c in self.lv and self.lv[c][0] == 'R':
                    t = target(self.lv, c)
                    del self.lv[c]
                    if t:
                        self.lv[t] = ('F', self.lv[t][1])

    def tap(self, c):
        self.st[c] = (self.st[c] + 1) % 4
        self.settle()

    def key(self):
        return tuple(self.st[c] for c in self.rot), sum(1 for p in self.lv.values() if p[0] == 'R')


def evaluate(lv, st):
    """What a player can see: lit flowers, beams on the right flower, rockets lit, beams lost."""
    bs = beams(lv, st)
    got = {}
    score = 0.0
    for c, b in bs.items():
        kind, cell = b['end']
        col = lv[c][2]
        if kind == 'F':
            got[cell] = got.get(cell, 0) | col
        elif kind == 'R':
            score += 6.0
        elif kind == 'I':
            score += 0.5
    solved = True
    for c, p in lv.items():
        if p[0] == 'F':
            need, g = p[1], got.get(c, 0)
            if (g & need) == need:
                score += 10.0
            else:
                solved = False
                score += 4.0 * bits(g & need) / bits(need)
            if g & ~need:
                score -= 2.0
        elif p[0] in 'IR':
            solved = False
    return score, solved


PROFILES = {
    # name: (lookahead taps, temperature, exploration, memory, chance to think in pairs when stuck)
    'casual': (1, 2.0, 0.20, 0.3, 0.0),
    'average': (2, 1.2, 0.12, 0.6, 0.35),
    'expert': (3, 0.6, 0.06, 0.9, 1.0),
}


def play(lv, profile, rng, max_taps=MAX_TAPS):
    """One game. Returns taps used (or None if the bot gave up)."""
    look, temp, explore, memory, pairs = PROFILES[profile]
    g = Game(lv)
    seen = {g.key(): 1}
    taps = 0
    best, stuck = -1e9, 0
    while taps < max_taps:
        score, solved = evaluate(g.lv, g.st)
        if solved:
            return taps
        # The longer nothing gets better, the more willing the player is to break what already works.
        if score > best + 0.01:
            best, stuck = score, 0
        else:
            stuck += 1
        heat = temp * (1.0 + stuck / 4.0)
        on_path = set()
        for b in beams(g.lv, g.st).values():
            on_path.update(c for c in b['visited'] if c in g.st)
        cands = [c for c in g.rot if c in on_path]
        if not cands or rng.random() < explore:
            cands = g.rot
        rcount = sum(1 for p in g.lv.values() if p[0] == 'R')

        def judge(st, k):
            s, done = evaluate(g.lv, st)
            if done:
                s += 100.0
            key = (tuple(st[m] for m in g.rot), rcount)
            if key in seen and rng.random() < memory:
                s -= 10.0 * seen[key]
            return s - 0.15 * k

        options = []
        for c in cands:
            st = dict(g.st)
            for k in range(1, look + 1):
                st[c] = (st[c] + 1) % 4
                options.append((judge(st, k), ((c, k),)))
        if max(o[0] for o in options) <= score + 0.01 and rng.random() < pairs:
            # Stuck: no single mirror makes anything better. Think about two mirrors at once.
            for i, c1 in enumerate(cands):
                for c2 in cands[i + 1:]:
                    for k1 in range(1, 4):
                        for k2 in range(1, 4):
                            st = dict(g.st)
                            st[c1] = (st[c1] + k1) % 4
                            st[c2] = (st[c2] + k2) % 4
                            options.append((judge(st, k1 + k2), ((c1, k1), (c2, k2))))
        top = max(o[0] for o in options)
        weights = [math.exp((o[0] - top) / heat) for o in options]
        r = rng.random() * sum(weights)
        for w, o in zip(weights, options):
            r -= w
            if r <= 0:
                break
        for c, k in o[1]:
            for _ in range(k):
                g.tap(c)
                taps += 1
        key = g.key()
        seen[key] = seen.get(key, 0) + 1
    return None


def measure(lv, profile, runs=100, seed=0, max_taps=MAX_TAPS):
    rng = random.Random(seed)
    res = [play(lv, profile, rng, max_taps) for _ in range(runs)]
    wins = sorted(t for t in res if t is not None)
    win_rate = len(wins) / runs
    # Taps a give-up costs: the whole budget. Mean over all games is the "effort" number.
    effort = sum(t if t is not None else max_taps for t in res) / runs
    median = wins[len(wins) // 2] if wins else None
    return dict(win=win_rate, effort=effort, median=median)
