"""Copies the spell effect sheets Signal Hunter uses out of the three downloaded packs (unchanged, renamed) and writes
Tools/spell_fx.tsv: per spell the sheet, its grid, frame count, length, size, pivot and whether it stands on the ground.
AgentScripts/Setup/ApplySpellEffects.cs reads that table and links the sheets to the spells.
Usage: build_fx.py <PVFX Foundry folder> <Magic Pack 9 folder> <Free Pixel Effects Pack folder> <Assets/_Project/Games/SignalHunter>"""
import sys, os, json, shutil

pvfx, ansimuz, codemanu, game = sys.argv[1:5]
out = os.path.join(game, 'Effects', 'Spells')
os.makedirs(out, exist_ok=True)
# PVFX effects are drawn to one scale: this many of their pixels make one target height.
PIXELS_PER_TARGET = 96.0
MAX_SECONDS = 1.2
# A small effect is still shown large enough to read on a phone.
MIN_SIZE = 0.8
rows = []


def find(root, name):
    for dp, dn, fn in os.walk(root):
        if name in fn and '__MACOSX' not in dp:
            return os.path.join(dp, name)
    raise SystemExit('missing ' + name)


def add(spell, sheet, source, columns, grid_rows, frames, seconds, size, pivot, ground):
    shutil.copyfile(source, os.path.join(out, sheet + '.png'))
    rows.append('\t'.join(str(v) for v in (spell, sheet, columns, grid_rows, frames, '%.3f' % min(seconds, MAX_SECONDS), '%.3f' % size,
                                           '%.3f' % pivot[0], '%.3f' % pivot[1], int(ground))))


def foundry(spell, effect):
    """PVFX Foundry 'lit/grid' sheet: equal cells, left to right, top to bottom, with a manifest."""
    folder = os.path.join(pvfx, 'effects', effect, 'lit', 'grid')
    m = json.load(open(os.path.join(folder, 'manifest.json'), encoding='utf-8'))
    w, h = m['source_size']; frames = m['frames']
    places = sorted({(f['sheet']['x'], f['sheet']['y']) for f in frames})
    columns = len({x for x, y in places}); grid_rows = len({y for x, y in places})
    assert all(f['sheet']['width'] == w and f['sheet']['height'] == h for f in frames), effect
    assert [(f['sheet']['x'] // w, f['sheet']['y'] // h) for f in frames] == [(i % columns, i // columns) for i in range(len(frames))], effect
    seconds = sum(f['duration']['numerator_ms'] / f['duration']['denominator'] for f in frames) / 1000.0
    # An effect whose pivot is at the bottom of its frame grows from the ground; the others are centred on the
    # target (the fight is seen from the front, so the pack's "points right" origin is not used).
    ground = m['pivot'][1] >= h * .75
    pivot = (m['pivot'][0] / w, 1 - m['pivot'][1] / h) if ground else (.5, .5)
    add(spell, 'pvfx_' + effect.replace('/', '_'), os.path.join(folder, 'sprite-sheet.png'), columns, grid_rows, len(frames), seconds, max(MIN_SIZE, h / PIXELS_PER_TARGET), pivot, ground)


foundry('ATK-001', 'wind/wind-blade')
foundry('ATK-002', 'wind/tornado')
foundry('ATK-003', 'melee/sword-combo')
foundry('ATK-005', 'nature/earth-spike')
foundry('ATK-006', 'impacts/crater-impact')
foundry('ATK-008', 'nature/rockfall')
foundry('ATK-009', 'ice/ice-spike')
foundry('ATK-012', 'lightning/chain-lightning')
foundry('ATK-013', 'impacts/hit-spark')
foundry('ATK-014', 'melee/quickdraw-slash')
foundry('ATK-015', 'impacts/punch-hit')
foundry('ATK-016', 'melee/greatsword-sweep')
foundry('ATK-017', 'wind/air-burst')
foundry('ATK-018', 'impacts/crit-hit')
foundry('ATK-019', 'melee/axe-smear')
foundry('ATK-020', 'melee/shield-bash')
foundry('ATK-021', 'melee/scythe-reap')
# ansimuz, Gothicvania Magic Pack 9: one row of frames. The bolt comes down to the ground; the bomb bursts on the target.
add('ATK-004', 'ansimuz_lightning', find(ansimuz, 'Lightning.png'), 10, 1, 10, .7, 1.5, (.5, .08), True)
add('ATK-007', 'ansimuz_fire_bomb', find(ansimuz, 'Fire-bomb.png'), 14, 1, 14, .9, 1.1, (.5, .5), False)
# CodeManu, Free Pixel Effects Pack: square grids of 100-pixel frames; the last cells of a sheet are empty.
add('ATK-011', 'codemanu_weaponhit', find(codemanu, '10_weaponhit_spritesheet.png'), 6, 6, 31, .6, 1.3, (.5, .5), False)
add('ATK-010', 'codemanu_freezing', find(codemanu, '19_freezing_spritesheet.png'), 10, 10, 86, 1.2, 1.3, (.5, .5), False)

rows.sort()
table = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'spell_fx.tsv')
with open(table, 'w', encoding='utf-8', newline='\n') as f:
    f.write('spell\tsheet\tcolumns\trows\tframes\tseconds\tsize\tpivot_x\tpivot_y\tground\n' + '\n'.join(rows) + '\n')
for r in rows:
    print(r)
