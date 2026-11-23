"""Trim silence and set the peak of short UI sounds; writes 16-bit WAV. Usage: build_audio.py <packs> <out>"""
import sys, os, wave, struct

packs, out = sys.argv[1], sys.argv[2]

def find(name):
    for dp, dn, fn in os.walk(packs):
        if name in fn and '__MACOSX' not in dp:
            return os.path.join(dp, name)
    raise SystemExit('missing ' + name)

def read(path):
    w = wave.open(path, 'rb')
    ch, sw, sr, n = w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes()
    raw = w.readframes(n); w.close()
    if sw == 2:
        s = [v / 32768.0 for v in struct.unpack('<%dh' % (len(raw) // 2), raw)]
    elif sw == 3:
        s = [int.from_bytes(raw[i:i+3], 'little', signed=True) / 8388608.0 for i in range(0, len(raw) - 2, 3)]
    else:
        raise SystemExit('unsupported sample width in ' + path)
    return ch, sr, [s[i:i+ch] for i in range(0, len(s) - ch + 1, ch)]

def process(source, name, peak, tail=0.12):
    ch, sr, frames = read(find(source))
    top = max(abs(v) for f in frames for v in f)
    loud = [i for i, f in enumerate(frames) if max(abs(v) for v in f) > top * 0.01]
    a = max(0, loud[0] - int(sr * 0.005)); b = min(len(frames), loud[-1] + int(sr * tail))
    frames = frames[a:b]; gain = peak / top
    fade = int(sr * 0.02)
    data = bytearray()
    for i, f in enumerate(frames):
        g = gain * min(1.0, (len(frames) - i) / float(fade))
        for v in f:
            data += struct.pack('<h', max(-32767, min(32767, int(round(v * g * 32767)))))
    w = wave.open(os.path.join(out, name + '.wav'), 'wb')
    w.setnchannels(ch); w.setsampwidth(2); w.setframerate(sr); w.writeframes(bytes(data)); w.close()
    print('%-8s <- %-24s %.2fs peak %.2f -> %.2f' % (name, source, len(frames) / float(sr), top, peak))

process('Wood Block1.wav', 'click', 0.55)
process('Wood Block2.wav', 'back', 0.55)
process('Modern4.wav', 'error', 0.6)
process('Menu_Select_00.wav', 'confirm', 0.7)
process('metal-clash.wav', 'craft', 0.8)
process('leather_inventory.wav', 'equip', 0.8)
process('Pickup_Gold_00.wav', 'coins', 0.75)
process('turn_page.wav', 'book', 0.8)
