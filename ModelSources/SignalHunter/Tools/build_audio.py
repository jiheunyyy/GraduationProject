"""Builds Signal Hunter's 8-bit style sound effects from the downloaded packs: mixes to mono, trims silence,
sets a common loudness (RMS, with a peak ceiling) and writes 16-bit WAV.
Usage: build_audio.py <unpacked pack folder>... <Assets/_Project/Games/SignalHunter>"""
import sys, os, wave, struct, math

packs, game = sys.argv[1:-1], sys.argv[-1]


def find(name):
    for pack in packs:
        for dp, dn, fn in os.walk(pack):
            if name in fn and '__MACOSX' not in dp:
                return os.path.join(dp, name)
    raise SystemExit('missing ' + name)


def read(path):
    w = wave.open(path, 'rb')
    ch, sw, sr, n = w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes()
    raw = w.readframes(n); w.close()
    if sw == 1:
        s = [(b - 128) / 128.0 for b in raw]
    elif sw == 2:
        s = [v / 32768.0 for v in struct.unpack('<%dh' % (len(raw) // 2), raw)]
    elif sw == 3:
        s = [int.from_bytes(raw[i:i+3], 'little', signed=True) / 8388608.0 for i in range(0, len(raw) - 2, 3)]
    else:
        raise SystemExit('unsupported sample width in ' + path)
    return sr, [sum(s[i:i+ch]) / ch for i in range(0, len(s) - ch + 1, ch)]


def process(folder, name, source, rms_db, ceiling=0.5, tail=0.05):
    sr, mono = read(find(source))
    top = max(abs(v) for v in mono)
    loud = [i for i, v in enumerate(mono) if abs(v) > top * 0.01]
    mono = mono[max(0, loud[0] - int(sr * 0.005)):min(len(mono), loud[-1] + int(sr * tail))]
    rms = math.sqrt(sum(v * v for v in mono) / len(mono))
    gain = min(10 ** (rms_db / 20.0) / rms, ceiling / top)
    fade = int(sr * 0.02)
    data = bytearray()
    for i, v in enumerate(mono):
        g = gain * min(1.0, (len(mono) - i) / float(fade))
        data += struct.pack('<h', max(-32767, min(32767, int(round(v * g * 32767)))))
    out = os.path.join(game, folder)
    os.makedirs(out, exist_ok=True)
    w = wave.open(os.path.join(out, name + '.wav'), 'wb')
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr); w.writeframes(bytes(data)); w.close()
    print('%-16s <- %-28s %.2fs rms %5.1f dB peak %.2f' % (name, source, len(mono) / float(sr), 20 * math.log10(rms * gain), top * gain))


# Juhani Junkala: sfx_*   Little Robot Sound Factory (8-Bit): Craft/Open/Pickup/Jingle_*   FrogPog: level_up, level_passed
# Kenney (Interface Sounds, OGG decoded to WAV by AgentScripts/Setup/OggToWav.cs): everything a button press makes -
# click, back, confirm, equip and book are one family of plain clicks, not 8-bit blips (back and close are a click
# too, a little lower than the one that goes forward). What the workbench answers
# with when something cannot be made is a clear soft tone, not a buzz (that read as a battle sound): a low falling
# tone (error). Something made is a popup with a jingle of its own (craft: Little Robot Sound Factory's achievement
# jingle), as a level up is (levelup).
# The battle's own sounds are 8-bit like the spells: a burst when a spell lands, a whoosh when it misses, a rising
# alarm when the boss winds up, a blip for each second of its countdown, a heavy thud for a blow taken, a hop for a dodge.
MENU, HUNT, SPELLS = 'Resources/SignalAudio', 'Audio/Hunt', 'Audio/Spells'
process(MENU, 'click', 'click_001.wav', -27)
process(MENU, 'back', 'click_003.wav', -27)
process(MENU, 'confirm', 'select_001.wav', -27)
process(MENU, 'error', 'minimize_008.wav', -27)
process(MENU, 'coins', 'sfx_coin_double3.wav', -27)
process(MENU, 'craft', 'Jingle_Achievement_00.wav', -26, tail=0.2)
process(MENU, 'equip', 'drop_001.wav', -27)
process(MENU, 'book', 'open_001.wav', -27)
process(MENU, 'win', 'Jingle_Win_00.wav', -26, tail=0.2)
process(MENU, 'lose', 'Jingle_Lose_00.wav', -26, tail=0.2)
process(MENU, 'levelup', 'level_up.wav', -26, tail=0.2)
process(MENU, 'battle_hit', 'sfx_exp_shortest_hard9.wav', -26)
process(MENU, 'battle_miss', 'sfx_movement_jump12.wav', -27)
process(MENU, 'battle_tell', 'sfx_sound_nagger1.wav', -27)
process(MENU, 'battle_tick', 'sfx_sounds_Blip3.wav', -27)
process(MENU, 'battle_hurt', 'sfx_sounds_impact11.wav', -26)
process(MENU, 'battle_dodge', 'sfx_movement_jump2.wav', -27)
process(HUNT, 'hunt_success', 'level_passed.wav', -26, tail=0.2)
process(HUNT, 'hunt_failure', 'sfx_sounds_negative1.wav', -26, tail=0.2)
process(HUNT, 'hunt_flash', 'sfx_sounds_button12.wav', -27)
process(HUNT, 'hunt_startle', 'sfx_sounds_impact13.wav', -27)
process(SPELLS, 'spell_wind', 'sfx_wpn_sword3.wav', -26)
process(SPELLS, 'spell_lightning', 'sfx_wpn_laser9.wav', -26)
process(SPELLS, 'spell_earth', 'sfx_exp_short_hard12.wav', -26)
process(SPELLS, 'spell_fire', 'sfx_exp_short_soft1.wav', -26)
process(SPELLS, 'spell_ice', 'sfx_sounds_high4.wav', -26)
process(SPELLS, 'spell_punch', 'sfx_wpn_punch4.wav', -26)
process(SPELLS, 'spell_cut', 'sfx_wpn_sword1.wav', -26)
