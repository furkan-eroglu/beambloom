"""Generates Beambloom's background music: a calm, seamless ambient loop.

Soft detuned pads moving slowly through four gentle chords, a low drone, airy noise
and sparse, very quiet crystal glints. Everything (envelopes and reverb) wraps around
the loop length, so the end flows back into the start without a seam.

Usage: python make_ambient.py <output.wav>
"""
import sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import fftconvolve, butter, sosfilt

SR = 44100
CHORD_SECONDS = 12.0
# Two passes over the progression with different voicings -> 96 s loop.
PROGRESSION = [
    [48, 55, 59, 62, 64],  # Cmaj9
    [45, 52, 55, 60, 64],  # Am9
    [41, 48, 52, 57, 60],  # Fmaj7
    [43, 50, 55, 57, 62],  # Gsus2/6
    [48, 52, 55, 59, 67],  # Cmaj7 (open)
    [45, 52, 57, 59, 64],  # Am(add9)
    [41, 48, 53, 57, 64],  # Fmaj7 (wide)
    [43, 50, 54, 57, 62],  # D/G-ish lift
]
LENGTH = int(SR * CHORD_SECONDS * len(PROGRESSION))
rng = np.random.default_rng(7)


def hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def circular_window(center, rise, hold, total):
    """Smooth bump (raised cosine in/out) placed on the circular timeline."""
    t = (np.arange(total) - center) % total
    t = np.where(t > total / 2, t - total, t)  # signed distance from center
    half = hold / 2
    a = np.abs(t)
    env = np.where(a <= half, 1.0, 0.0)
    fade = (a > half) & (a < half + rise)
    env[fade] = 0.5 + 0.5 * np.cos(np.pi * (a[fade] - half) / rise)
    return env


def pad_voice(freq, n):
    t = np.arange(n) / SR
    out = np.zeros(n)
    for detune in (-0.06, 0.0, 0.07):
        f = freq * 2 ** (detune / 12)
        ph = rng.uniform(0, 2 * np.pi)
        # Soft, mostly-fundamental tone with a touch of 2nd/3rd harmonics.
        out += np.sin(2 * np.pi * f * t + ph)
        out += 0.18 * np.sin(2 * np.pi * 2 * f * t + ph * 1.3)
        out += 0.06 * np.sin(2 * np.pi * 3 * f * t + ph * 0.7)
    # Very slow tremolo so the pad breathes.
    lfo = 1.0 + 0.12 * np.sin(2 * np.pi * t / rng.uniform(7, 13) + rng.uniform(0, 6.28))
    return out * lfo


def make():
    n = LENGTH
    left = np.zeros(n)
    right = np.zeros(n)
    step = int(SR * CHORD_SECONDS)

    # Pads: each chord swells in and crossfades into the next (circularly).
    for i, chord in enumerate(PROGRESSION):
        center = i * step + step // 2
        env = circular_window(center, rise=int(SR * 6.0), hold=int(SR * 6.5), total=n)
        for k, m in enumerate(chord):
            v = pad_voice(hz(m), n) * env * (0.9 if k == 0 else 0.55)
            pan = 0.5 + (k - 2) * 0.12
            left += v * np.cos(pan * np.pi / 2)
            right += v * np.sin(pan * np.pi / 2)

    # Low drone on C (period divides the loop -> seamless).
    t = np.arange(n) / SR
    drone = 0.35 * np.sin(2 * np.pi * hz(36) * t) * (0.8 + 0.2 * np.sin(2 * np.pi * t / (n / SR / 4)))
    left += drone
    right += drone

    # Airy filtered noise, barely there.
    sos = butter(2, [300, 2500], btype="band", fs=SR, output="sos")
    air = sosfilt(sos, rng.normal(0, 1, n + SR))[SR:] * 0.05
    air *= 0.6 + 0.4 * np.sin(2 * np.pi * t / (n / SR / 3)) ** 2
    left += air
    right += np.roll(air, SR // 3)

    # Sparse crystal glints from a C-major pentatonic, high and very soft.
    penta = [72, 74, 76, 79, 81, 84, 86, 88]
    count = 22
    times = np.sort(rng.uniform(0, n, count)).astype(int)
    for start in times:
        f = hz(rng.choice(penta))
        dur = int(SR * 3.5)
        tt = np.arange(dur) / SR
        tone = (np.sin(2 * np.pi * f * tt) + 0.25 * np.sin(2 * np.pi * f * 2.76 * tt) * np.exp(-tt * 3))
        tone *= np.exp(-tt * 1.4) * np.minimum(1, tt / 0.01) * rng.uniform(0.10, 0.18)
        pan = rng.uniform(0.2, 0.8)
        idx = (start + np.arange(dur)) % n
        np.add.at(left, idx, tone * np.cos(pan * np.pi / 2))
        np.add.at(right, idx, tone * np.sin(pan * np.pi / 2))

    # Gentle lowpass to keep everything warm and out of the way of the effects.
    sos_lp = butter(2, 3200, btype="low", fs=SR, output="sos")

    def warm(x):
        # Filter three loops back-to-back and keep the middle one: seamless.
        return sosfilt(sos_lp, np.concatenate([x, x, x]))[n:2 * n]

    left, right = warm(left), warm(right)

    # Long, soft reverb, applied circularly so the tail wraps into the start.
    ir_len = int(SR * 4.5)
    decay = np.exp(-np.arange(ir_len) / SR * 1.6)

    def reverb(x, seed):
        r = np.random.default_rng(seed)
        ir = r.normal(0, 1, ir_len) * decay
        ir = sosfilt(butter(1, 2500, fs=SR, output="sos"), ir)
        ir /= np.sqrt((ir ** 2).sum())
        wet = fftconvolve(x, ir)
        out = wet[:n].copy()
        tail = wet[n:]
        out[:len(tail)] += tail
        return out

    wl, wr = reverb(left, 1), reverb(right, 2)
    left = 0.45 * left + 0.9 * wl
    right = 0.45 * right + 0.9 * wr

    stereo = np.stack([left, right], axis=1)
    stereo /= np.abs(stereo).max()
    stereo *= 0.55  # leave headroom; the game plays it quietly anyway
    return stereo


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "ambient.wav"
    data = make()
    wavfile.write(out, SR, (data * 32767).astype(np.int16))
    print(f"wrote {out}: {len(data) / SR:.1f}s")
