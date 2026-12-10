"""Generates Beambloom's synthesized UI/reward sounds (C major, matching the ambient loop).

  bloom    : rising crystal arpeggio that lands on a warm, shimmering major chord ("I did it!")
  continue : soft two-note bell confirm (G5 -> C6)

Usage: python make_sfx.py <output_folder>
"""
import os
import sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import fftconvolve, butter, sosfilt

SR = 48000
rng = np.random.default_rng(11)


def hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def bell(freq, dur, decay=2.2, bright=1.0):
    """Glassy bell: fundamental + soft harmonics + one inharmonic shimmer partial."""
    t = np.arange(int(SR * dur)) / SR
    attack = np.minimum(1.0, t / 0.004)
    out = np.sin(2 * np.pi * freq * t) * np.exp(-t * decay)
    out += 0.35 * bright * np.sin(2 * np.pi * freq * 2 * t) * np.exp(-t * decay * 1.6)
    out += 0.12 * bright * np.sin(2 * np.pi * freq * 3 * t) * np.exp(-t * decay * 2.4)
    out += 0.10 * bright * np.sin(2 * np.pi * freq * 4.17 * t) * np.exp(-t * decay * 3.5)
    return out * attack


def pad(freq, dur, rise, release):
    t = np.arange(int(SR * dur)) / SR
    env = np.minimum(1.0, t / rise) * np.clip((dur - t) / release, 0, 1) ** 2
    out = np.zeros_like(t)
    for d in (-0.07, 0.0, 0.08):
        f = freq * 2 ** (d / 12)
        out += np.sin(2 * np.pi * f * t) + 0.15 * np.sin(2 * np.pi * 2 * f * t)
    return out * env / 3


def place(buf, sig, at, pan=0.5, gain=1.0):
    i = int(at * SR)
    n = min(len(sig), buf.shape[0] - i)
    buf[i:i + n, 0] += sig[:n] * gain * np.cos(pan * np.pi / 2)
    buf[i:i + n, 1] += sig[:n] * gain * np.sin(pan * np.pi / 2)


def reverb(buf, seconds=2.2, mix=0.35):
    n = int(SR * seconds)
    out = np.zeros_like(buf)
    decay = np.exp(-np.arange(n) / SR * (6.0 / seconds))
    for ch in range(2):
        ir = rng.normal(0, 1, n) * decay
        ir = sosfilt(butter(1, 4000, fs=SR, output="sos"), ir)
        ir /= np.sqrt((ir ** 2).sum())
        out[:, ch] = fftconvolve(buf[:, ch], ir)[:buf.shape[0]]
    return buf * (1 - mix) + out * mix


def finish(buf, peak=0.7):
    n = int(SR * 0.05)
    buf[-n:] *= np.linspace(1, 0, n)[:, None]
    buf /= np.abs(buf).max()
    return buf * peak


def make_bloom():
    dur = 4.2
    buf = np.zeros((int(SR * dur), 2))
    # Rising arpeggio, slightly accelerating, panned left -> right.
    notes = [67, 72, 76, 79, 84, 88]  # G4 C5 E5 G5 C6 E6
    t = 0.0
    for k, m in enumerate(notes):
        place(buf, bell(hz(m), 2.0, decay=2.6, bright=0.8), t, pan=0.25 + 0.1 * k, gain=0.55 + 0.06 * k)
        t += 0.085 - 0.006 * k
    land = t + 0.03
    # Landing: bright top note + warm C major chord swelling underneath.
    place(buf, bell(hz(91), 3.0, decay=1.4, bright=0.6), land, pan=0.6, gain=0.75)  # G6
    place(buf, bell(hz(96), 2.5, decay=1.8, bright=0.4), land + 0.02, pan=0.4, gain=0.35)  # C7
    for m, p in zip([48, 55, 60, 64, 67], [0.4, 0.6, 0.45, 0.55, 0.5]):
        place(buf, pad(hz(m), dur - land - 0.05, rise=0.12, release=2.6), land - 0.04, pan=p, gain=0.32)
    # Sparkle: tiny high glints scattered after the landing.
    for _ in range(14):
        m = rng.choice([84, 88, 91, 96, 100])
        place(buf, bell(hz(m), 0.8, decay=6.0, bright=0.3), land + rng.uniform(0.05, 1.3),
              pan=rng.uniform(0.15, 0.85), gain=rng.uniform(0.06, 0.12))
    buf = sosfilt(butter(2, 9000, fs=SR, output="sos"), buf, axis=0)
    return finish(reverb(buf, 2.6, 0.4))


def make_continue():
    dur = 1.3
    buf = np.zeros((int(SR * dur), 2))
    place(buf, bell(hz(79), 1.2, decay=4.5, bright=0.5), 0.0, pan=0.45, gain=0.6)   # G5
    place(buf, bell(hz(84), 1.2, decay=3.6, bright=0.5), 0.09, pan=0.55, gain=0.8)  # C6
    buf = sosfilt(butter(2, 8000, fs=SR, output="sos"), buf, axis=0)
    return finish(reverb(buf, 1.4, 0.3), 0.6)


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    for name, fn in [("SFX_Bloom_Synth.wav", make_bloom), ("SFX_Continue.wav", make_continue)]:
        data = fn()
        wavfile.write(os.path.join(out, name), SR, (data * 32767).astype(np.int16))
        print("wrote", name, f"{len(data) / SR:.1f}s")
