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


# ---- Words with consonants: the names, the curses and everything else that has to have some bite ----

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
    source = iir([0.35], [1, -0.65], 1 - 2 * (phase % 1))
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


def finish(name, x, mean=-11.0, peak=0.76):
    """Saves a take at the loudness of the others: its average in decibels, and never over the peak."""
    x = band(x, 160, 7500, 1)
    x = x / np.max(np.abs(x))
    # The harder it is pressed, the louder it gets at the same peak.
    for press in np.linspace(0.6, 9, 40):
        y = np.tanh(x * press)
        y = y / np.max(np.abs(y)) * peak
        if 20 * np.log10(np.sqrt(np.mean(y * y))) >= mean: break
    save(name, y)


# As they are spoken. Two takes each: called across the yard, and mentioned in passing.
NAMES = {
    "Boris": "boris", "Gunnar": "gunar", "Helga": "helga", "Dieter": "diter", "Pekka": "peka", "Olga": "olga", "Tibor": "tibor", "Knut": "knut", "Greta": "greta", "Igor": "igor", "Magda": "magda", "Rolf": "rolf", "Ingrid": "ingrid", "Otto": "oto",
    "Mirko": "mirko", "Hilda": "hilda", "Bjorn": "byorn", "Dagmar": "dagmar", "Bruno": "bruno", "Edna": "edna", "Lars": "lars", "Dennis": "denis", "Berta": "berta", "Anders": "anders", "Wanda": "wanda", "Yuri": "yuri", "Elke": "elke", "Torben": "torben",
}
for i, (name, sounds) in enumerate(NAMES.items()):
    rng = np.random.default_rng(5000 + i)
    vowels = [k for k, c in enumerate(sounds) if c in "aeiou"]
    finish(f"GnomeName{name}_1", word(rng, sounds, 300, [1, 1.25, 1.35, 0.95], 1.15, 0.35, {vowels[0]: 1.5, vowels[-1]: 1.7}))
    finish(f"GnomeName{name}_2", word(rng, sounds, 270, [1.12, 1.1, 0.95, 0.85], 1, 0.5, {vowels[0]: 1.3}))

# Name: words, pitch, tune, speed, roughness, wobble. No language has these words, which is just as well.
WORDS = {
    "GnomeCurse": (["krutsnok", "gorbladok", "skrakatorf", "frataknak", "rakamrut", "bugardam", "drekaboltsa", "potsnagur"], 270, [1.25, 1.4, 1.05, 0.72], 0.92, 1.1, 0.01),
    "GnomeKick": (["huf", "ugh", "hop", "ohuf", "akh"], 330, [1.5, 1, 0.6], 0.95, 1.0, 0),
    "GnomeFly": (["waaaaa", "yaiaaa", "woaoaa"], 430, [0.8, 1.35, 1.3, 1.05, 0.75], 1.5, 0.3, 0.05),
    "GnomeGruff": (["grumeldor bokan", "brodegrum", "rabarok grun", "dormagral uk", "grogamor tabran", "umbraro gorn"], 190, [1.05, 1.1, 0.95, 0.8], 1, 1.7, 0.01),
    "GnomeWail": (["oooiaaaa", "noaaaaoo", "aaaiooo"], 350, [1, 1.45, 1.2, 0.95, 0.7], 1.5, 0.25, 0.07),
}
for name, (words, pitch, tune, speed, rough, wobble) in WORDS.items():
    for take, sounds in enumerate(words, 1):
        rng = np.random.default_rng(7000 + 31 * take + len(name) * 101)
        finish(f"{name}_{take}", word(rng, sounds, pitch * rng.uniform(0.9, 1.12), tune, speed, rough, None, wobble))

# Whispers, for those who are not here.
for take, sounds in enumerate(["sihata", "fusiki to", "hisa kun", "saho te"], 1):
    finish(f"GnomeWhisper_{take}", word(np.random.default_rng(7700 + take), sounds, 260, [1, 1], 1, 0.3, None, 0, 1), -13)

# Opera: one long vowel per note, on a scale, with a tremble the back row can hear.
ARIAS = [[(0, "o"), (4, "a"), (7, "a"), (12, "a")], [(12, "i"), (7, "o"), (9, "a")], [(0, "a"), (7, "o"), (4, "a")], [(7, "a"), (5, "e"), (4, "o"), (0, "o")], [(0, "o"), (12, "a")]]
for take, aria in enumerate(ARIAS, 1):
    rng = np.random.default_rng(7900 + take)
    sung = [word(rng, rng.choice(["l", "m", "r"]) + v * 2, 250 * 2 ** (note / 12), [0.96, 1, 1, 1], 1.15, 0.1, {2: 3.2 if k == len(aria) - 1 else 1}, 0.045) for k, (note, v) in enumerate(aria)]
    finish(f"GnomeOpera_{take}", np.concatenate(sung))
print("voices done")
