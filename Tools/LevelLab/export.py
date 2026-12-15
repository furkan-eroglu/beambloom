"""Write factory output into the Unity project as the game's level list.

    python export.py [OUT_DIR]

Replaces every Level_*.asset in Data/Levels with Level_0001.asset ... from OUT_DIR, keeps the
GUID of an asset that already has the same file name, and rewrites LevelSet_Main in order.
Also writes OUT_DIR/taps/NNNN.txt: the tap script that solves each level (for the PC auto-test).
"""
import glob, os, pickle, re, sys, uuid
import rockets

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, '..', '..', 'Beambloom', 'Assets', '_Project', 'Data')
LEVELS = os.path.join(DATA, 'Levels')
META = """fileFormatVersion: 2
guid: {guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 11400000
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, 'out')
    recs = [pickle.load(open(f, 'rb')) for f in sorted(glob.glob(os.path.join(out, 'L*.pkl')))]
    numbers = [r['level'] for r in recs]
    if numbers != list(range(1, len(recs) + 1)):
        sys.exit(f'level numbers have gaps: {numbers[:5]}...')

    keep = {}
    for f in glob.glob(os.path.join(LEVELS, 'Level_*.asset')):
        name = os.path.basename(f)
        meta = f + '.meta'
        if re.fullmatch(r'Level_\d{4}\.asset', name) and os.path.exists(meta):
            keep[name] = re.search(r'guid: ([0-9a-f]+)', open(meta).read()).group(1)
        else:
            os.remove(f)
            if os.path.exists(meta):
                os.remove(meta)

    os.makedirs(os.path.join(out, 'taps'), exist_ok=True)
    guids = []
    for r in recs:
        name = f"Level_{r['level']:04d}.asset"
        path = os.path.join(LEVELS, name)
        rockets.write(path, r['lv'])
        guid = keep.pop(name, None) or uuid.uuid4().hex
        with open(path + '.meta', 'w', newline='\n') as fh:
            fh.write(META.format(guid=guid))
        guids.append(guid)
        lv = rockets.load(path)
        if lv != r['lv']:
            sys.exit(f'{name}: asset does not read back the same')
        with open(os.path.join(out, 'taps', f"{r['level']:04d}.txt"), 'w') as fh:
            fh.write(rockets.tapscript(lv, r['sol']))
    for name in keep:  # numbered levels beyond the new list
        os.remove(os.path.join(LEVELS, name))
        os.remove(os.path.join(LEVELS, name + '.meta'))

    setp = os.path.join(DATA, 'LevelSet_Main.asset')
    t = open(setp).read()
    head = t[:t.index('  levels:') + len('  levels:\n')]
    tail_m = re.search(r'\n  [a-zA-Z_]+:', t[len(head):])
    tail = t[len(head) + tail_m.start() + 1:] if tail_m else ''
    body = ''.join(f'  - {{fileID: 11400000, guid: {g}, type: 2}}\n' for g in guids)
    with open(setp, 'w', newline='\n') as fh:
        fh.write(head + body + tail)
    print(f'exported {len(recs)} levels')


if __name__ == '__main__':
    main()
