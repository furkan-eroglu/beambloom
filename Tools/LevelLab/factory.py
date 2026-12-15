"""Level factory: generate candidates, grade them with the bots, fill the difficulty curve.

    python factory.py FIRST LAST [--per-slot K] [--out DIR]

For every level number in FIRST..LAST it builds candidates with the chapter's pieces (curve.py),
keeps only those that pass every layout rule, has the bots play each one, and picks the
candidate whose difficulty index is closest to the curve's target. Results go to DIR as one
pickle per level (lv, sol, measured difficulty, target), ready for export.
"""
import argparse, os, pickle, random, sys, time
from multiprocessing import Pool
import beams, rockets, bots, curve
from beams import gen, solve, roll_start, checklist, search_size, start_state, portals_needed, taps

LETTERS = ['W', 'Y', 'P', 'C', 'G', 'R']
GRADE_RUNS = 24


def sample_spec(rng, n):
    first, _, ch = curve.chapter(n)
    intro = curve.is_intro(n)
    lo, hi = ch['beams']
    nb = 1 if intro else rng.randint(lo, hi)
    colors = LETTERS[:max(1, ch['colors'])]
    groups = []
    for i in range(nb):
        col = colors[i % len(colors)] if i < len(colors) else rng.choice(colors)
        if groups and not intro and rng.random() < ch['multi']:
            # A flower that needs two colors: two beams meet on it.
            g = rng.choice(groups)
            if col not in g:
                g.append(col)
                continue
        groups.append([col])
    pairs = ch['pairs'] if not intro else min(1, ch['pairs'])
    iced = ch['iced'] if not intro else min(1, ch['iced'])
    if pairs and not intro:
        pairs = rng.randint(1, pairs)
    if iced and not intro:
        iced = rng.randint(1, min(iced, len(groups)))
    # Levels before the chapter's own piece may still use earlier ones.
    if not intro and n > 111 and ch['pairs'] == 0 and rng.random() < 0.3:
        pairs = 1
    # The first levels teach tapping alone: no decoys or pass-through mirrors yet.
    early = n <= 8
    return dict(
        groups=groups,
        turns=(1, 2) if intro else (1, 3),
        decoy=0 if intro or early else rng.randint(*ch['decoy']),
        npass=0 if intro or early else rng.randint(*ch['npass']),
        stone=ch['stone'] if not intro else 0,
        pairs=list(rng.sample([0, 1, 2], pairs)) if pairs else [],
        iced=iced,
    )


def candidate(rng, spec):
    """One level that obeys every rule (unique solution, spacing, no idle pieces), or None."""
    g = gen(rng, spec['groups'], spec['turns'], spec['decoy'], spec['npass'], spec['pairs'], 0.85, range(99))
    if not g:
        return None
    lv, want, path = g
    if sum(1 for c, p in lv.items() if p[0] == 'M' and c not in want) != spec['decoy']:
        return None
    sols = solve(lv, 8)
    for _ in range(spec['stone']):
        alts = [s for s in sols if s != want]
        if not alts:
            break
        cells = set()
        for a in alts:
            for b in beams.beams(lv, {**start_state(lv), **a}).values():
                cells |= set(b['visited'])
        cand = [c for c in cells if beams.okspot(lv, c, path)]
        rng.shuffle(cand)
        for c in cand:
            l2 = dict(lv)
            l2[c] = ('B',)
            s2 = solve(l2, 8)
            if s2 and want in s2 and len(s2) < len(sols):
                lv, sols = l2, s2
                break
        else:
            break
    if len(sols) != 1 or set(sols[0]) != set(want):
        return None
    sol = sols[0]
    if spec['pairs'] and not portals_needed(lv):
        return None
    n = search_size(lv)
    for c, p in lv.items():
        if p[0] == 'M' and c not in sol:
            l2 = dict(lv)
            del l2[c]
            if search_size(l2) >= n:
                return None  # a decoy that changes nothing
    if spec['iced']:
        L = rockets.add_rockets(rng, lv, sol, path, spec['iced'])
        if not L:
            return None
        L = rockets.roll_start6(rng, L, sol)
        if not L or rockets.checklist6(L)[0]:
            return None
        return L, sol
    L = roll_start(rng, lv, sol)
    if not L or checklist(L)[0]:
        return None
    return L, sol


def grade(lv, seed):
    m = {p: bots.measure(lv, p, runs=GRADE_RUNS, seed=seed) for p in bots.PROFILES}
    return round(100.0 * sum(w * m[p]['effort'] / bots.MAX_TAPS for p, w in
                             {'casual': 0.3, 'average': 0.5, 'expert': 0.2}.items()), 1)


def make_level(args):
    n, per_slot, out, budget = args
    rng = random.Random(n * 7919)
    want = curve.target(n)
    found, t0, tries = [], time.time(), 0
    while len(found) < per_slot and time.time() - t0 < budget:
        tries += 1
        spec = sample_spec(rng, n)
        c = candidate(rng, spec)
        if not c:
            continue
        lv, sol = c
        d = grade(lv, n)
        found.append((abs(d - want), d, lv, sol, spec))
        # Close enough: stop early.
        if abs(d - want) <= 3:
            break
    if not found:
        return n, None
    found.sort(key=lambda f: f[0])
    _, d, lv, sol, spec = found[0]
    with open(os.path.join(out, f'L{n:04d}.pkl'), 'wb') as fh:
        pickle.dump(dict(level=n, lv=lv, sol=sol, difficulty=d, target=want, spec=spec,
                         chapter=curve.chapter(n)[1], tier=curve.tier(n)), fh)
    return n, (d, want, len(found), tries, round(time.time() - t0, 1))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('first', type=int)
    ap.add_argument('last', type=int)
    ap.add_argument('--per-slot', type=int, default=12)
    ap.add_argument('--budget', type=float, default=240.0, help='seconds per level at most')
    ap.add_argument('--out', default=os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out'))
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    jobs = [(n, a.per_slot, a.out, a.budget) for n in range(a.first, a.last + 1)
            if not os.path.exists(os.path.join(a.out, f'L{n:04d}.pkl'))]
    with Pool() as pool:
        for n, r in pool.imap_unordered(make_level, jobs):
            if r:
                d, want, k, tries, sec = r
                print(f'{n:4d} {curve.chapter(n)[1]:<24} target {want:5.1f} got {d:5.1f}  ({k} graded, {tries} tries, {sec}s)', flush=True)
            else:
                print(f'{n:4d} nothing found', flush=True)


if __name__ == '__main__':
    sys.exit(main())
