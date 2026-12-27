"""Makes the gnome voices: made-up words from a small formant synthesiser. Run: python Tools/voices.py (needs numpy and ffmpeg)."""
import numpy as np

from dsp import RATE, band, iir, save

# First three resonances of each vowel, in hertz, for a throat the size of a gnome's.
VOWELS = {"a": (980, 1650, 3300), "e": (650, 2400, 3500), "i": (400, 2900, 3900), "o": (620, 1100, 3200), "u": (420, 950, 3000), "m": (320, 1300, 2900)}


def resonate(x, hz, width):
    r = np.exp(-np.pi * width / RATE)
    a = [1, -2 * r * np.cos(2 * np.pi * hz / RATE), r * r]
    return iir([sum(a)], a, x)


def syllable(vowels, seconds, pitch, bend, hiss, rough, rng):
    """One syllable that glides from the first vowel to the last. Hiss is the consonant before it, 0 to 1."""
    n = int(seconds * RATE)
    t = np.linspace(0, 1, n)
    hz = pitch * (1 + bend * (t - 0.3)) * (1 + 0.025 * np.sin(2 * np.pi * 6.5 * t * seconds)) * (1 + rough * iir([0.02], [1, -0.98], rng.standard_normal(n)))
    phase = np.cumsum(hz) / RATE
    saw = 1 - 2 * (phase % 1)
    source = iir([0.35], [1, -0.65], saw) + 0.05 * rng.standard_normal(n)
    out = np.zeros(n)
    first, last = VOWELS[vowels[0]], VOWELS[vowels[-1]]
    for k, gain in enumerate((1.0, 0.65, 0.3)):
        a, b = (resonate(source, f[k], 90 + 60 * k) for f in (first, last))
        out += gain * (a * (1 - t) + b * t)
    envelope = np.minimum(1, t * seconds / 0.018) * np.minimum(1, (1 - t) * seconds / 0.06)
    out *= envelope
    if hiss > 0:
        m = int(0.045 * RATE)
        noise = band(rng.standard_normal(m), 2500, 7500) * np.hanning(m) * hiss * np.max(np.abs(out)) * 1.4
        out = np.concatenate([noise, np.zeros(max(0, n - m // 2))])[: n + m // 2] + np.concatenate([np.zeros(m // 2), out])
    return out


def phrase(rng, count, pitch, rise, speed, rough=0.6, words=None):
    parts = []
    for i in range(count):
        v = words[i % len(words)] if words else "".join(rng.choice(list("aeiou"), 2))
        share = i / max(1, count - 1)
        length = speed * rng.uniform(0.8, 1.25) * (1.5 if i == count - 1 else 1)
        parts.append(syllable(v, length, pitch * (1 + rise * share) * rng.uniform(0.9, 1.12), rng.uniform(-0.25, 0.25) + rise * 0.4, rng.choice([0, 0.5, 1]), rough, rng))
        parts.append(np.zeros(int(rng.uniform(0.005, 0.05) * RATE)))
    return np.concatenate(parts)


# Name: takes, syllables, pitch, rise over the phrase, seconds per syllable, roughness, fixed vowels.
MOODS = {
    "GnomeHello": (5, (2, 4), 330, 0.35, 0.13, 0.4, None),
    "GnomeWork": (7, (3, 6), 250, -0.12, 0.10, 0.9, None),
    "GnomeIdle": (6, (4, 8), 230, -0.2, 0.11, 0.9, None),
    "GnomeHit": (5, (1, 2), 420, -0.45, 0.24, 0.8, ["ao", "au", "ou"]),
    "GnomeCheer": (5, (2, 3), 360, 0.5, 0.21, 0.4, ["ie", "ei", "ai"]),
    "GnomeSalute": (2, (1, 1), 300, 0.3, 0.42, 0.3, ["oi"]),
}

for name, (takes, counts, pitch, rise, speed, rough, words) in MOODS.items():
    for take in range(1, takes + 1):
        rng = np.random.default_rng(1000 * len(name) + take * 7 + ord(name[5]))
        # Every take is another gnome.
        x = phrase(rng, int(rng.integers(counts[0], counts[1] + 1)), pitch * rng.uniform(0.82, 1.25), rise, speed, rough, words)
        x = band(x, 160, 6500, 1)
        x = np.tanh(x / np.max(np.abs(x)) * 2.2)
        save(f"{name}_{take}", x / np.max(np.abs(x)) * 0.8)
print("voices done")
