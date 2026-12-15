"""Bot difficulty report for every level in the project.

    python report.py [runs]

Writes difficulty.csv next to this file: for each level and bot profile the win rate within
MAX_TAPS taps and the mean effort (taps, a give-up counts as MAX_TAPS), plus one difficulty
index 0-100 that weights the three profiles like a player population.
"""
import csv, glob, os, re, sys
from multiprocessing import Pool
import rockets, bots, beams

HERE = os.path.dirname(os.path.abspath(__file__))
LEVELS = os.path.join(HERE, '..', '..', 'Beambloom', 'Assets', '_Project', 'Data', 'Levels')
POPULATION = {'casual': 0.3, 'average': 0.5, 'expert': 0.2}


def level_files():
    fs = glob.glob(os.path.join(LEVELS, 'Level_*.asset'))
    return sorted(fs, key=lambda f: int(re.search(r'Level_(\d+)_', f).group(1)))


def features(lv):
    p = rockets.post(lv)
    sol = beams.solve(p, 2)
    return dict(
        mirrors=sum(1 for q in lv.values() if q[0] == 'M'),
        beams=sum(1 for q in lv.values() if q[0] == 'S'),
        pieces=len(lv),
        optimal=beams.taps(p, sol[0]) if sol else None,
        portals=sum(1 for q in lv.values() if q[0] == 'P') // 2,
        rockets=sum(1 for q in lv.values() if q[0] == 'R'),
    )


def difficulty(m):
    return round(100.0 * sum(w * m[p]['effort'] / bots.MAX_TAPS for p, w in POPULATION.items()), 1)


def measure_file(args):
    f, runs = args
    lv = rockets.load(f)
    m = {p: bots.measure(lv, p, runs=runs, seed=7) for p in bots.PROFILES}
    n = int(re.search(r'Level_(\d+)_', f).group(1))
    row = dict(level=n, name=os.path.basename(f)[len(f'Level_{n:02d}_'):-6], **features(lv))
    for p in bots.PROFILES:
        row[p + '_win'] = round(m[p]['win'], 2)
        row[p + '_effort'] = round(m[p]['effort'], 1)
    row['difficulty'] = difficulty(m)
    return row


def main():
    runs = int(sys.argv[1]) if len(sys.argv) > 1 else 100
    with Pool() as pool:
        rows = pool.map(measure_file, [(f, runs) for f in level_files()])
    out = os.path.join(HERE, 'difficulty.csv')
    with open(out, 'w', newline='') as fh:
        w = csv.DictWriter(fh, fieldnames=list(rows[0]))
        w.writeheader()
        w.writerows(rows)
    for r in rows:
        print(f"{r['level']:3d} {r['name']:<24} diff {r['difficulty']:5.1f}  win c/a/e "
              f"{r['casual_win']:.2f}/{r['average_win']:.2f}/{r['expert_win']:.2f}  optimal {r['optimal']}")


if __name__ == '__main__':
    main()
