"""Signal Hunter's own pixel pictures, drawn here as character maps (no outside source): the five icons the icon
pack (build_soul_icons.ps1) has no picture for.
- SMALL: 16x16 maps written at two pixels per art pixel (the three hand signs, the lure bell).
- LARGE: a 32x32 map (the lock). Its one-pixel dark outline is added around whatever was drawn.
All are written as 32x32 files like the rest of Presentation/SignalIcons.
Usage: build_pixel_art.py <Assets/_Project/Games/SignalHunter/Presentation/SignalIcons> [preview.png]"""
import sys, os, zlib, struct

out = sys.argv[1]
preview = sys.argv[2] if len(sys.argv) > 2 else None
SIZE = 32

# ---------------------------------------------------------------- 16x16 pictures

# . clear   # outline   s skin   d skin in shade   h skin in light   g gold   y gold in light   o gold in shade
# w white (shine)   r ribbon red
PALETTE = {
    '.': (0, 0, 0, 0), '#': (64, 40, 28, 255),
    's': (255, 206, 160, 255), 'd': (224, 158, 118, 255), 'h': (255, 234, 208, 255),
    'g': (255, 200, 72, 255), 'y': (255, 236, 150, 255), 'o': (214, 142, 44, 255),
    'w': (255, 255, 255, 255), 'r': (214, 84, 72, 255),
}

SMALL = {
    # A fist seen from the front: four knuckles in a row, the thumb folded across below them.
    'sign_rock': '''
................
................
...###.###.##...
..#hhs#hss#ss##.
..#sss#sss#ss#s#
..#sss#sss#ss#s#
.##sss#sss#ss#s#
#ss###########s#
#sssssssssss#ss#
#sssssssssss#sd#
.#ddddddddd#ssd#
..#ssssssssssd#.
..#sssssssssdd#.
...#ddddddddd#..
....#########...
................
''',
    # Two fingers up in a V, the others held down by the thumb.
    'sign_scissors': '''
..##......##....
.#hs#....#hs#...
.#ss#....#ss#...
.#ss#...#ss#....
..#ss#..#ss#....
..#ss#.#ss#.....
...#ss##ss#.....
...#ss#ss####...
..##sssss#ss#s#.
.#s#ssss#sss#s#.
.#ss########ss#.
.#sssssssssssd#.
..#sssssssssd#..
..#dsssssssdd#..
...#dddddddd#...
....########....
''',
    # An open hand, fingers together and the thumb out to the side.
    'sign_paper': '''
.....##.##......
....#hs#hs###...
..###ss#ss#hs#..
.#hs#ss#ss#ss##.
.#ss#ss#ss#ss#s#
.#ss#ss#ss#ss#s#
.#ss#ss#ss#ss#s#
.#ss#ss#ss#ss#s#
.#sssssssssss#s#
##ssssssssssssd#
#h#sssssssssssd#
#ss#ssssssssssd#
.#sssssssssssd#.
..#ssssssssdd#..
...#dddddddd#...
....########....
''',
    # A round jingle bell on a red loop: the slit across its lower half ends in the hole the sound comes out of.
    'lure_bell': '''
.......##.......
......#rr#......
.....#r##r#.....
......#rr#......
.....######.....
...##yyyggg##...
..#yywygggggo#..
..#ywwggggggo#..
..#yygggggggo#..
..#ygggggggoo#..
..#g########o#..
..#ggg##gggoo#..
...#ggggggoo#...
....##ggoo##....
......####......
................
''',
}


def small(name):
    rows = SMALL[name].strip('\n').split('\n')
    assert len(rows) == 16 and all(len(r) == 16 for r in rows), (name, [len(r) for r in rows])
    return [PALETTE[rows[y // 2][x // 2]] for y in range(SIZE) for x in range(SIZE)]


# ---------------------------------------------------------------- 32x32 pictures

# . clear   # outline   W a A steel from light to dark   y g o gold from light to dark
INK = {
    '.': (0, 0, 0, 0), '#': (0x17, 0x11, 0x1A, 255),
    'W': (0xEC, 0xEE, 0xF0, 255), 'a': (0xB2, 0xBC, 0xC2, 255), 'A': (0x87, 0x91, 0x98, 255),
    'y': (0xFF, 0xDE, 0x5D, 255), 'g': (0xFF, 0xBF, 0x36, 255), 'o': (0xCB, 0x8C, 0x37, 255),
}

LARGE = {
    # A gold padlock with a steel shackle and a keyhole. Rows may stop short of the right edge.
    'lock': '''
................................
................................
................................
............WWWWWWWW
..........WWaaaaaaaaaA
.........WaaaaaaaaaaaAA
.........Waa........aAA
.........Waa........aAA
.........Waa........aAA
.........Waa........aAA
.........Waa........aAA
.........Waa........aAA
.........Waa........aAA
.........Waa........aAA
.......yyyyyyyyyyyyyyyyyy
......yggggggggggggggggggo
......yggggggggggggggggggo
......yggggggggggggggggggo
......ygggggggg##ggggggggo
......yggggggg####gggggggo
......yggggggg####gggggggo
......ygggggggg##ggggggggo
......ygggggggg##ggggggggo
......ygggggggg##ggggggggo
......ygggggggg##ggggggggo
......yggggggggggggggggggo
......yggggggggggggggggggo
......gooooooooooooooooooo
.......oooooooooooooooooo
''',
}


def large(name):
    g = [['.'] * SIZE for _ in range(SIZE)]
    for y, row in enumerate(LARGE[name].strip('\n').split('\n')):
        for x, key in enumerate(row):
            g[y][x] = key
    cells = [(x, y) for y in range(SIZE) for x in range(SIZE)]
    edge = [(x, y) for x, y in cells if g[y][x] != '.' and (x in (0, SIZE - 1) or y in (0, SIZE - 1))]
    assert not edge, (name, 'reaches the border, no room for the outline', edge[:4])
    # The outline: every clear pixel that touches the picture on a side becomes the dark line.
    line = [(x, y) for x, y in cells if g[y][x] == '.' and any(
        0 <= x + i < SIZE and 0 <= y + j < SIZE and g[y + j][x + i] != '.' for i, j in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
    for x, y in line:
        g[y][x] = '#'
    return [INK[g[y][x]] for y in range(SIZE) for x in range(SIZE)]


# ---------------------------------------------------------------- files

def png(path, width, height, pixels):
    raw = b''.join(b'\x00' + bytes(v for p in pixels[y * width:(y + 1) * width] for v in p) for y in range(height))

    def chunk(kind, data):
        return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data) & 0xffffffff)
    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', width, height, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


pictures = {name: small(name) for name in SMALL}
pictures.update({name: large(name) for name in LARGE})

for name, pixels in pictures.items():
    png(os.path.join(out, name + '.png'), SIZE, SIZE, pixels)
    print(name)

if preview:
    # Every picture enlarged, once on parchment and once on wood, to look at.
    scale, names = 6, list(pictures)
    cell = SIZE * scale + 16
    width, height = cell * len(names), cell * 2
    back = [(255, 243, 218, 255), (172, 120, 70, 255)]
    sheet = [back[y // cell] for y in range(height) for x in range(width)]
    for index, name in enumerate(names):
        for half in range(2):
            left, top = index * cell + 8, half * cell + 8
            for y in range(SIZE * scale):
                for x in range(SIZE * scale):
                    p = pictures[name][(y // scale) * SIZE + x // scale]
                    if p[3]:
                        sheet[(top + y) * width + left + x] = p
    png(preview, width, height, sheet)
