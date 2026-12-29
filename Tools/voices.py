"""Makes the names, whispers and opera of the gnomes with a small formant synthesiser. Everything else is recorded, see gnomes.py. Run: python Tools/voices.py (needs numpy and ffmpeg)."""
import numpy as np

from dsp import RATE, band, iir, save, soften

# Resonances, loudness of the voice, loudness of the breath and its range in hertz, and seconds.
SOUNDS = {
    "a": (980, 1650, 3300, 1, 0.02, 0, 0, 0.13), "e": (650, 2400, 3500, 1, 0.02, 0, 0, 0.12), "i": (400, 2900, 3900, 1, 0.02, 0, 0, 0.12), "o": (620, 1100, 3200, 1, 0.02, 0, 0, 0.13), "u": (420, 950, 3000, 1, 0.02, 0, 0, 0.12),
    "m": (320, 1150, 2700, 0.45, 0, 0, 0, 0.07), "n": (320, 1900, 3100, 0.45, 0, 0, 0, 0.065), "l": (430, 1350, 3500, 0.6, 0, 0, 0, 0.065), "r": (480, 1450, 2100, 0.65, 0.03, 1000, 4000, 0.09), "w": (330, 760, 2600, 0.5, 0, 0, 0, 0.06), "y": (330, 2900, 3700, 0.6, 0.02, 0, 0, 0.055),
    "b": (300, 850, 2600, 0.14, 0, 300, 1800, 0.05), "d": (320, 2100, 3300, 0.14, 0, 3000, 7000, 0.045), "g": (300, 2300, 2900, 0.14, 0, 1500, 3500, 0.05),
    "p": (320, 850, 2600, 0, 0, 400, 2200, 0.06), "t": (350, 2100, 3300, 0, 0, 3500, 8000, 0.055), "k": (330, 2300, 2900, 0, 0, 1500, 4000, 0.06),
    "s": (400, 2100, 3400, 0, 0.55, 4500, 9500, 0.1), "f": (380, 1100, 2700, 0, 0.3, 1500, 8000, 0.09), "h": (700, 1700, 3300, 0, 0.35, 700, 4500, 0.06), " ": (500, 1500, 3000, 0, 0, 0, 0, 0.05),
}
BURSTS = {"b": 0.35, "d": 0.4, "g": 0.5, "p": 0.8, "t": 0.9, "k": 1}


def glide(points, n, seconds):
    """A curve through the middles of the sounds, rounded off, because a mouth takes its time."""
    smooth = max(1, int(seconds * RATE))
    curve = np.interp(np.arange(n), [p[0] for p in points], [p[1] for p in points])
    padded = np.pad(curve, smooth, mode="edge")
    window = np.hanning(smooth + 2)[1:-1]
    return np.convolve(padded, window / window.sum(), "same")[smooth:-smooth]


def follow(x, hz, width):
    """A resonance that moves while it sounds."""
    r = np.exp(-np.pi * width / RATE)
    turn = 2 * r * np.cos(2 * np.pi * hz / RATE)
    gain = 1 - turn + r * r
    out, a, b, rr = np.empty(len(x)), 0.0, 0.0, r * r
    for i, (v, t) in enumerate(zip((x * gain).tolist(), turn.tolist())):
        a, b = v + t * a - rr * b, a
        out[i] = a
    return out


def word(rng, sounds, pitch, tune, speed=1, rough=0.6, stretch=None, wobble=0.02, breathy=0):
    """Says the sounds. Tune is the pitch at evenly spaced moments, as a factor. Stretch lengthens the sound with that number."""
    parts, at = [], 0
    for k, c in enumerate(sounds):
        seconds = SOUNDS[c][7] * speed * rng.uniform(0.92, 1.1) * (stretch or {}).get(k, 1)
        parts.append((c, at, at + int(seconds * RATE)))
        at = parts[-1][2]
    n = at + int(0.05 * RATE)
    time = np.arange(n) / RATE
    middle = lambda k: [((a + b) / 2, SOUNDS[c][k]) for c, a, b in parts]
    loud = []
    for c, a, b in parts:
        edge = min(int(0.012 * RATE), (b - a) // 3)
        loud += [(a + edge, SOUNDS[c][3]), (b - edge, SOUNDS[c][3])]
    voice = glide(loud, n, 0.014)
    # A rolled r beats.
    for c, a, b in parts:
        if c == "r": voice[a:b] *= 1 - 0.75 * np.clip(np.sin(2 * np.pi * 27 * (time[a:b] - time[a])), 0, 1)
    creak = iir([0.02], [1, -0.98], rng.standard_normal(n))
    hz = pitch * np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(tune)), tune) * (1 + wobble * np.sin(2 * np.pi * 6 * time)) * (1 + rough * creak)
    phase = np.cumsum(hz) / RATE
    # A soft throat: hardly any buzz.
    source = iir([0.15], [1, -0.85], 1 - 2 * (phase % 1)) * 2
    # A rough throat lets every second beat through more weakly.
    source *= 1 - min(0.7, rough * 0.35) * (np.floor(phase) % 2)
    source = source * (1 - breathy) + (0.05 + breathy * 0.6) * rng.standard_normal(n)
    source *= voice
    out = np.zeros(n)
    for k, gain in enumerate((1.0, 0.7, 0.35)): out += gain * follow(source, glide(middle(k), n, 0.035), 85 + 55 * k)
    top = np.max(np.abs(out)) + 1e-9
    for c, a, b in parts:
        low, high, breath = SOUNDS[c][5], SOUNDS[c][6], SOUNDS[c][4]
        if low == 0: continue
        if c in BURSTS:
            m = int(0.03 * RATE)
            noise = band(rng.standard_normal(m), low, high) * np.exp(-np.arange(m) / (0.008 * RATE)) * BURSTS[c]
            start = b - int(0.012 * RATE)
        else:
            m = b - a
            noise = band(rng.standard_normal(m), low, high) * np.hanning(m) * breath
            start = a
        m = min(m, n - start)
        out[start:start + m] += noise[:m] * top * 1.1
    out *= np.minimum(1, (time[-1] - time) / 0.05)
    return out


# As they are spoken. Two takes each: called across the yard, and mentioned in passing.
NAMES = {
    "Boris": "boris", "Gunnar": "gunar", "Helga": "helga", "Dieter": "diter", "Pekka": "peka", "Olga": "olga", "Tibor": "tibor", "Knut": "knut", "Greta": "greta", "Igor": "igor", "Magda": "magda", "Rolf": "rolf", "Ingrid": "ingrid", "Otto": "oto",
    "Mirko": "mirko", "Hilda": "hilda", "Bjorn": "byorn", "Dagmar": "dagmar", "Bruno": "bruno", "Edna": "edna", "Lars": "lars", "Dennis": "denis", "Berta": "berta", "Anders": "anders", "Wanda": "wanda", "Yuri": "yuri", "Elke": "elke", "Torben": "torben",
}
for i, (name, sounds) in enumerate(NAMES.items()):
    rng = np.random.default_rng(5000 + i)
    vowels = [k for k, c in enumerate(sounds) if c in "aeiou"]
    save(f"GnomeName{name}_1", soften(word(rng, sounds, 250, [1, 1.18, 1.22, 0.95], 1.15, 0.12, {vowels[0]: 1.5, vowels[-1]: 1.7})))
    save(f"GnomeName{name}_2", soften(word(rng, sounds, 220, [1.1, 1.08, 0.97, 0.88], 1, 0.15, {vowels[0]: 1.3})))

# Whispers, for those who are not here.
for take, sounds in enumerate(["sihata", "fusiki to", "hisa kun", "saho te"], 1):
    save(f"GnomeWhisper_{take}", soften(word(np.random.default_rng(7700 + take), sounds, 260, [1, 1], 1, 0.3, None, 0, 1), -24))

# Opera: one long vowel per note, on a scale, with a tremble the back row can hear.
ARIAS = [[(0, "o"), (4, "a"), (7, "a"), (12, "a")], [(12, "i"), (7, "o"), (9, "a")], [(0, "a"), (7, "o"), (4, "a")], [(7, "a"), (5, "e"), (4, "o"), (0, "o")], [(0, "o"), (12, "a")]]
for take, aria in enumerate(ARIAS, 1):
    rng = np.random.default_rng(7900 + take)
    sung = [word(rng, rng.choice(["l", "m", "r"]) + v * 2, 250 * 2 ** (note / 12), [0.96, 1, 1, 1], 1.15, 0.1, {2: 3.2 if k == len(aria) - 1 else 1}, 0.045) for k, (note, v) in enumerate(aria)]
    save(f"GnomeOpera_{take}", soften(np.concatenate(sung)))
print("voices done")
