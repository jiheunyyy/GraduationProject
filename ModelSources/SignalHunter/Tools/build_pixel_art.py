"""Signal Hunter's own pixel pictures, drawn here as character maps (no outside source): the three hand signs
(rock, scissors, paper), the level-up trophy and the lure bell. Each is 16x16 art written at two pixels per art pixel, so the files
are 32x32 like the rest of Presentation/SignalIcons.
Usage: build_pixel_art.py <Assets/_Project/Games/SignalHunter/Presentation/SignalIcons> [preview.png]"""
import sys, os, zlib, struct

out = sys.argv[1]
preview = sys.argv[2] if len(sys.argv) > 2 else None

# . clear   # outline   s skin   d skin in shade   h skin in light   g gold   y gold in light   o gold in shade
# w white (shine)   r ribbon red
PALETTE = {
    '.': (0, 0, 0, 0), '#': (64, 40, 28, 255),
    's': (255, 206, 160, 255), 'd': (224, 158, 118, 255), 'h': (255, 234, 208, 255),
    'g': (255, 200, 72, 255), 'y': (255, 236, 150, 255), 'o': (214, 142, 44, 255),
    'w': (255, 255, 255, 255), 'r': (214, 84, 72, 255),
}

ART = {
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
    # A gold cup with two handles on a small base.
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
    'level_trophy': '''
................
..############..
.##yggggggggo##.
#.#ywgggggggo#.#
#.#ywgggggggo#.#
#.#yggggggggo#.#
.##yggggggggo##.
...#ygggggggo#..
....#yggggo#....
.....#yggo#.....
......#go#......
......#go#......
.....#yggo#.....
...##########...
...#yggggggo#...
...##########...
''',
}


def png(path, width, height, pixels):
    raw = b''.join(b'\x00' + bytes(v for p in pixels[y * width:(y + 1) * width] for v in p) for y in range(height))

    def chunk(kind, data):
        return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data) & 0xffffffff)
    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', width, height, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


def cells(name):
    rows = [r for r in ART[name].strip('\n').split('\n')]
    assert len(rows) == 16 and all(len(r) == 16 for r in rows), (name, [len(r) for r in rows])
    return rows


def scaled(rows, scale):
    return [PALETTE[rows[y // scale][x // scale]] for y in range(16 * scale) for x in range(16 * scale)]


for name in ART:
    png(os.path.join(out, name + '.png'), 32, 32, scaled(cells(name), 2))
    print(name)

if preview:
    # All pictures side by side, enlarged on a parchment and on a wood background, to look at.
    scale, names = 12, list(ART)
    cell, width, height = 16 * scale + 24, (16 * scale + 24) * len(names), (16 * scale + 24) * 2
    back = [(255, 243, 218, 255), (172, 120, 70, 255)]
    pixels = [back[y // cell] for y in range(height) for x in range(width)]
    for index, name in enumerate(names):
        art = scaled(cells(name), scale)
        for half in range(2):
            for y in range(16 * scale):
                for x in range(16 * scale):
                    p = art[y * 16 * scale + x]
                    if p[3]:
                        pixels[(half * cell + 12 + y) * width + index * cell + 12 + x] = p
    png(preview, width, height, pixels)
