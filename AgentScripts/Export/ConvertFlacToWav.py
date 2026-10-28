"""FLAC -> 16-bit mono WAV at 44.1 kHz (simple decimation after averaging; the sources are 96 kHz)."""
import sys, os, glob, numpy as np, soundfile as sf
src, dst = sys.argv[1], sys.argv[2]; os.makedirs(dst, exist_ok=True)
for p in sorted(glob.glob(os.path.join(src, '*.flac'))):
    data, rate = sf.read(p, dtype='float32')
    if data.ndim > 1: data = data.mean(axis=1)
    target = 44100
    if rate != target:
        n = int(len(data) * target / rate)
        x = np.linspace(0, len(data) - 1, n); data = np.interp(x, np.arange(len(data)), data).astype('float32')
    out = os.path.join(dst, os.path.splitext(os.path.basename(p))[0] + '.wav')
    sf.write(out, data, target, subtype='PCM_16'); print(os.path.basename(out), f'{len(data)/target:.2f}s')
