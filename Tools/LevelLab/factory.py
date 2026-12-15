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
    must = ch['must']
    lo, hi = ch['beams']
    nb = lo if intro else rng.randint(lo, hi)
    # The chapter's own piece is in its intro and in most of its levels.
    feature = intro or rng.random() < 0.65
    multi = ch['multi']
    if must == 'multi':
        multi = 1.0 if feature else 0.25
    colors = LETTERS[:max(1, ch['colors'])]
    groups = []
    for i in range(nb):
        col = colors[i % len(colors)] if i < len(colors) else rng.choice(colors)
        if groups and rng.random() < multi:
            # A flower that needs two colors: two beams meet on it.
            g = rng.choice(groups)
            if col not in g:
                g.append(col)
                continue
        groups.append([col])
    if must == 'multi' and feature and all(len(g) == 1 for g in groups) and len(groups) > 1:
        groups[0] += groups.pop()

    pairs = iced = 0
    if must == 'portal':
        pairs = 1 if intro else (rng.randint(1, 2) if feature else 0)
    elif must == 'rocket':
        iced = 1 if intro or feature else 0
    elif must == 'mix':
        pairs = rng.randint(0, 2)
        iced = rng.randint(0 if pairs else 1, 2)
    # Pieces from earlier chapters keep turning up.
    if not intro and must != 'mix':
        if n >= 111 and not pairs and rng.random() < 0.3:
            pairs = 1
        if n >= 151 and not iced and rng.random() < 0.3:
            iced = 1
    iced = min(iced, len(groups))

    # The first levels teach tapping alone: no decoys or pass-through mirrors yet.
    plain = n <= 8 or (intro and must != 'decoy')
    decoy = 0 if plain else rng.randint(*ch['decoy'])
    npass = 0 if plain else rng.randint(*ch['npass'])
    if must == 'decoy' and feature and decoy + npass == 0:
        decoy = 1
    return dict(
        groups=groups,
        # A one-beam intro may bend more, so it is not a trivial short path.
        turns=(2, 4) if intro and nb == 1 else (1, 3),
        decoy=decoy,
        npass=npass,
        stone=ch['stone'],
        pairs=list(rng.sample([0, 1, 2], pairs)) if pairs else [],
        iced=iced,
        need=must if feature else None,
    )


def has_feature(lv, spec):
    need = spec['need']
    kinds = [p[0] for p in lv.values()]
    if need == 'stone':
        return 'B' in kinds
    if need == 'multi':
        return any(p[0] in 'FI' and bin(p[1]).count('1') > 1 for p in lv.values())
    if need == 'portal':
        return 'P' in kinds
    if need == 'rocket':
        return 'R' in kinds
    return True


def solved_turns(lv, sol):
    """Shape of the solution: each beam's sequence of turns. Used to spot look-alike levels."""
    post = rockets.post(lv)
    shape = []
    for s, b in beams.beams(post, {**start_state(post), **sol}).items():
        d = beams.DIRS[post[s][1]]
        prev, turns = s, []
        for c in b['visited']:
            step = (c[0] - prev[0], c[1] - prev[1])
            if abs(step[0]) + abs(step[1]) == 1 and step != d:
                turns.append('L' if (d[0] * step[1] - d[1] * step[0]) > 0 else 'R')
                d = step
            elif abs(step[0]) + abs(step[1]) != 1:
                turns.append('P')
            prev = c
        shape.append(''.join(turns))
    return tuple(sorted(shape))


def signature(lv, sol):
    kinds = sorted(p[0] for p in lv.values())
    return (tuple(kinds), taps(rockets.post(lv), sol), solved_turns(lv, sol))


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
    n, per_slot, out, budget, salt, avoid = args
    rng = random.Random(n * 7919 + salt * 104729)
    want = curve.target(n)
    found, t0, tries = [], time.time(), 0
    while len(found) < per_slot and time.time() - t0 < budget:
        tries += 1
        spec = sample_spec(rng, n)
        c = candidate(rng, spec)
        if not c:
            continue
        lv, sol = c
        if not has_feature(lv, spec):
            continue
        if sum(1 for p in lv.values() if p[0] == 'M') < curve.min_mirrors(n):
            continue
        if taps(rockets.post(lv), sol) < curve.min_taps(n):
            continue
        if signature(lv, sol) in avoid:
            continue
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
        pickle.dump(dict(level=n, lv=lv, sol=sol, difficulty=d, target=want, spec=spec, signature=signature(lv, sol),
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
    path = lambda n: os.path.join(a.out, f'L{n:04d}.pkl')
    todo = [n for n in range(a.first, a.last + 1) if not os.path.exists(path(n))]
    salt = {n: 0 for n in range(a.first, a.last + 1)}
    for rnd in range(4):
        if not todo:
            break
        # Shapes already used nearby: a level must not look like one of its 30 neighbours.
        near = {}
        for n in todo:
            near[n] = set()
            for m in range(max(1, n - 30), n + 31):
                if m != n and m not in todo and os.path.exists(path(m)):
                    near[n].add(pickle.load(open(path(m), 'rb'))['signature'])
        jobs = [(n, a.per_slot, a.out, a.budget, salt[n], near[n]) for n in todo]
        with Pool() as pool:
            for n, r in pool.imap_unordered(make_level, jobs):
                if r:
                    d, want, k, tries, sec = r
                    print(f'{n:4d} {curve.chapter(n)[1]:<24} target {want:5.1f} got {d:5.1f}  ({k} graded, {tries} tries, {sec}s)', flush=True)
                else:
                    print(f'{n:4d} nothing found', flush=True)
        # Look-alikes made in the same round (they did not see each other): redo the later one.
        recs = {n: pickle.load(open(path(n), 'rb')) for n in range(a.first, a.last + 1) if os.path.exists(path(n))}
        todo = []
        for n in sorted(recs):
            if any(recs[m]['signature'] == recs[n]['signature'] for m in range(max(1, n - 30), n) if m in recs):
                os.remove(path(n))
                salt[n] += 1
                todo.append(n)
        todo += [n for n in range(a.first, a.last + 1) if n not in recs and n not in todo]
        if todo:
            print(f'round {rnd + 1}: redoing {len(todo)} look-alike or missing levels', flush=True)

if __name__ == '__main__':
    sys.exit(main())
