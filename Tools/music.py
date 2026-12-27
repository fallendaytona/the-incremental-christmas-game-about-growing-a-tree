"""Makes the soundtrack: old carols (public domain) and a few tunes of our own, played by small synthesised instruments.
Run: python Tools/music.py [track...] (needs numpy and ffmpeg)."""
import sys

import numpy as np

from dsp import RATE, band, save

NAMES = {n: i for i, n in enumerate(["c", "c#", "d", "d#", "e", "f", "f#", "g", "g#", "a", "a#", "b"])}
NAMES.update({"db": 1, "eb": 3, "gb": 6, "ab": 8, "bb": 10})
CHORDS = {"": (0, 4, 7), "m": (0, 3, 7), "7": (0, 4, 7, 10), "m7": (0, 3, 7, 10), "M7": (0, 4, 7, 11), "6": (0, 4, 7, 9), "m6": (0, 3, 7, 9), "9": (0, 4, 10, 14), "dim": (0, 3, 6, 9), "sus": (0, 5, 7)}
rng = np.random.default_rng(24)


def pitch(name):
    """'c#4' to a MIDI number."""
    return NAMES[name[:-1]] + 12 * (int(name[-1]) + 1)


def tune(text):
    """'c4:1 r:2 e4' to (note or None, beats). The length carries over until the next one is given."""
    out, length = [], 1.0
    for word in text.split():
        if word == "|":
            continue
        if ":" in word:
            word, n = word.split(":")
            length = float(n)
        out.append((None if word == "r" else pitch(word), length))
    return out


def chord(name, low):
    """Chord tones from the given MIDI number upwards, and the root."""
    size = 2 if len(name) > 1 and name[1] in "#b" else 1
    root = NAMES[name[:size].lower()]
    return sorted(low + (root + s - low) % 12 for s in CHORDS[name[size:]]), root


# ---- Instruments: frequency, seconds held, loudness -> samples ----

def shape(n, attack, decay):
    t = np.arange(n) / RATE
    return t, np.minimum(1, t / attack) * np.exp(-t / decay)


def musicbox(hz, held, v):
    t, e = shape(int(2.4 * RATE), 0.002, 0.55)
    return v * e * (np.sin(2 * np.pi * hz * t) + 0.35 * np.sin(2 * np.pi * hz * 3.01 * t) * np.exp(-t * 9) + 0.2 * np.sin(2 * np.pi * hz * 6.2 * t) * np.exp(-t * 25))


def celesta(hz, held, v):
    t, e = shape(int(2.8 * RATE), 0.003, 0.8)
    return v * e * np.sin(2 * np.pi * hz * t + 1.4 * v * np.exp(-t * 7) * np.sin(2 * np.pi * hz * 4 * t))


def vibes(hz, held, v):
    t, e = shape(int((held + 1.6) * RATE), 0.004, 0.9)
    return v * e * (1 + 0.22 * np.sin(2 * np.pi * 5.2 * t)) * (np.sin(2 * np.pi * hz * t) + 0.18 * np.sin(2 * np.pi * hz * 4 * t) * np.exp(-t * 6))


def keys(hz, held, v):
    """Electric piano."""
    n = int((held + 0.5) * RATE)
    t, e = shape(n, 0.004, 1.3)
    e *= np.minimum(1, np.maximum(0, (held + 0.45 - t) / 0.4))
    return v * e * (np.sin(2 * np.pi * hz * t + 0.9 * v * np.exp(-t * 3) * np.sin(2 * np.pi * hz * t)) + 0.25 * np.sin(2 * np.pi * hz * 1.003 * t) + 0.08 * np.exp(-t * 14) * np.sin(2 * np.pi * hz * 14 * t))


def pluck(hz, held, v, bright=0.55, ring=0.996):
    """A plucked string: noise that runs around a loop as long as one period and loses its edge."""
    period = max(2, int(RATE / hz))
    n = int(1.6 * RATE)
    burst = band(rng.standard_normal(period * 2), 60, 1200 + 7000 * bright)[:period]
    out = np.empty(n + period)
    out[:period] = burst / np.max(np.abs(burst))
    for i in range(period, n + period, period):
        last = out[i - period:i]
        piece = ring * (0.5 * last + 0.5 * np.roll(last, 1))
        out[i:i + period] = piece[: len(out[i:i + period])]
    e = np.minimum(1, np.maximum(0, (held + 0.5 - np.arange(n) / RATE) / 0.4))
    return v * out[:n] * e


def pizz(hz, held, v):
    x = pluck(hz, 0.1, v, 0.25, 0.975)
    t = np.arange(len(x)) / RATE
    return x * np.exp(-t * 7) + v * 0.6 * np.sin(2 * np.pi * hz * t) * np.exp(-t * 11)


def bass(hz, held, v):
    n = int((held + 0.25) * RATE)
    t, e = shape(n, 0.006, 0.7)
    e *= np.minimum(1, np.maximum(0, (held + 0.2 - t) / 0.18))
    return v * e * np.tanh(1.5 * (np.sin(2 * np.pi * hz * t) + 0.35 * np.sin(4 * np.pi * hz * t) * np.exp(-t * 5) + 0.12 * np.exp(-t * 40) * np.sin(2 * np.pi * hz * 7 * t)))


def pad(hz, held, v):
    n = int((held + 1.6) * RATE)
    t = np.arange(n) / RATE
    x = sum(np.sin(2 * np.pi * hz * d * k * t + p) / k ** 1.7 for d, p in ((0.997, 0), (1, 1), (1.004, 2)) for k in range(1, 6))
    return 0.4 * v * x * np.minimum(1, t / min(0.9, held * 0.5)) * np.minimum(1, np.maximum(0, (held + 1.5 - t) / 1.5)) ** 1.5


def choir(hz, held, v):
    n = int((held + 0.9) * RATE)
    t = np.arange(n) / RATE
    x = np.zeros(n)
    for d in (0.994, 1.0, 1.007):
        phase = 2 * np.pi * np.cumsum(hz * d * (1 + 0.004 * np.sin(2 * np.pi * (4.8 + d) * t + d * 40))) / RATE
        x += sum(np.sin(k * phase) / k * (np.exp(-((k * hz - 650) / 350) ** 2) + 0.45 * np.exp(-((k * hz - 1100) / 300) ** 2) + 0.12) for k in range(1, 12))
    return 0.55 * v * x * np.minimum(1, t / 0.22) * np.minimum(1, np.maximum(0, (held + 0.8 - t) / 0.8))


def kick(v):
    t = np.arange(int(0.32 * RATE)) / RATE
    return v * np.sin(2 * np.pi * (46 * t + 5 * (1 - np.exp(-t * 28)))) * np.exp(-t * 11)


def brush(v, length=0.16):
    n = int(length * 2.5 * RATE)
    t = np.arange(n) / RATE
    return v * 0.5 * band(rng.standard_normal(n), 1800, 7000, 1) * np.minimum(1, t / 0.012) * np.exp(-t / length * 2.2)


def rim(v):
    t = np.arange(int(0.08 * RATE)) / RATE
    return v * (np.sin(2 * np.pi * 1700 * t) + 0.6 * np.sin(2 * np.pi * 980 * t)) * np.exp(-t * 70)


def sleigh(v):
    n = int(0.3 * RATE)
    t = np.arange(n) / RATE
    x = sum(np.sin(2 * np.pi * f * t + p) for p, f in enumerate((5230, 6110, 7340, 8120, 9410)))
    return v * 0.16 * x * (1 + 0.6 * np.sin(2 * np.pi * 27 * t)) * np.minimum(1, t / 0.006) * np.exp(-t * 15)


class Track:
    """Notes are placed in beats. What rings past the end wraps to the start, so the file loops."""

    def __init__(self, bpm, beats, swing=0.0):
        self.beat, self.swing = 60 / bpm, swing
        self.n = int(beats * self.beat * RATE)
        self.dry, self.wet = np.zeros((self.n, 2)), np.zeros((self.n, 2))

    def put(self, at, x, pan=0.0, room=0.25):
        # Swing delays the second half of every beat.
        if self.swing and abs(at % 1 - 0.5) < 0.01:
            at += self.swing
        start = int(at * self.beat * RATE) + int(rng.normal(0, 0.003) * RATE)
        where = (start + np.arange(len(x))) % self.n
        for side, gain in enumerate((np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4))):
            np.add.at(self.dry[:, side], where, x * gain * (1 - room * 0.5))
            np.add.at(self.wet[:, side], where, x * gain * room)

    def play(self, voice, note, at, beats, v=0.5, pan=0.0, room=0.25):
        self.put(at, voice(440 * 2 ** ((note - 69) / 12), beats * self.beat * 0.96, v * rng.uniform(0.9, 1.08)), pan, room)

    def melody(self, voice, notes, at, v=0.5, pan=0.0, room=0.3, shift=0):
        for note, beats in notes:
            if note is not None:
                self.play(voice, note + shift, at, beats, v * (1.08 if at % 2 < 0.01 else 1), pan, room)
            at += beats
        return at

    def finish(self, name, seconds=1.9, low=45, high=14000):
        n = int(seconds * 1.6 * RATE)
        t = np.arange(n) / RATE
        size = self.n
        out = self.dry.copy()
        for side in range(2):
            tail = band(rng.standard_normal(n), 180, 5200, 1) * np.exp(-t / seconds * 5) * np.minimum(1, t / 0.012)
            tail /= np.sqrt(np.sum(tail ** 2))
            # Circular, so the reverb of the last bar is there when the first one starts again.
            padded = np.zeros(size)
            np.add.at(padded, np.arange(n) % size, tail)
            out[:, side] += 0.8 * np.fft.irfft(np.fft.rfft(self.wet[:, side]) * np.fft.rfft(padded), size)
        hz = np.fft.rfftfreq(size, 1 / RATE)
        gain = 1 / np.sqrt((1 + (hz / high) ** 4) * (1 + (low / np.maximum(hz, 1e-3)) ** 4))
        for side in range(2):
            out[:, side] = np.fft.irfft(np.fft.rfft(out[:, side]) * gain, size)
        out /= np.sqrt(np.mean(out ** 2)) / 0.13
        save(name, np.tanh(out) * 0.92, 4)
        print(f"{name}: {size / RATE:.0f} s, peak {np.max(np.abs(np.tanh(out))):.2f}")


def comp(t, chords, at, voice, rhythm, low, v, pan=0.0, room=0.25, length=0.45):
    """Chords, one per bar entry (name, beats), struck at the given beats of a bar."""
    for name, beats in chords:
        notes, _ = chord(name, low)
        for r in rhythm:
            if r < beats:
                for k, note in enumerate(notes):
                    t.play(voice, note, at + r + k * 0.012, length, v, pan + (k - 1.5) * 0.12, room)
        at += beats
    return at


def walk(t, chords, at, voice, v, pattern, low=33):
    """Bass line: pattern lists (beat, step, length); step 0 is the root, 1 the third, 2 the fifth, 3 the octave."""
    for name, beats in chords:
        notes, root = chord(name, low)
        base = low + (root - low) % 12
        third = CHORDS[name[2 if len(name) > 1 and name[1] in "#b" else 1:]][1]
        for b, step, length in pattern:
            if b < beats:
                t.play(voice, base + (0, third, 7, 12)[step], at + b, length, v, 0, 0.08)
        at += beats


def bars(text, beats):
    return [(c, beats) for c in text.split()]


# ---- The tracks ----

def deck():
    """Deck the Halls as a sleepy music box. Title screen and first steps."""
    t = Track(84, 72)
    a = tune("g5:1.5 f5:.5 e5:1 d5 c5 d5 e5 c5 d5:.5 e5 f5 d5 e5:1.5 d5:.5 c5:1 b4 c5:2")
    b = tune("d5:1.5 e5:.5 f5:1 d5 e5:1.5 f5:.5 g5:1 d5 e5:.5 f#5 g5:1 a5:.5 b5 c6:1 b5 a5 g5:2")
    c = tune("g5:1.5 f5:.5 e5:1 d5 c5 d5 e5 c5 a5:.5 a5 a5 a5 g5:1.5 f5:.5 e5:1 d5 c5:2")
    chords = bars("C C G7 C C C G7 C G7 C D7 G C C F G7", 4)
    for i, part in enumerate((a, a, b, c)):
        t.melody(musicbox, part, i * 16, 0.5, 0.15, 0.5)
        t.melody(celesta, part, i * 16, 0.12, -0.3, 0.7, -12)
    at = 0
    for name, beats in chords:
        notes, _ = chord(name, 48)
        for k in range(8):
            t.play(musicbox, notes[(0, 1, 2, 1, 0, 2, 1, 2)[k]] + (12 if k % 4 == 2 else 0), at + k / 2, 0.5, 0.15, -0.35, 0.5)
        for note in notes:
            t.play(pad, note, at, beats, 0.09, 0, 0.6)
        at += beats
    for note in chord("CM7", 48)[0] + [72, 79]:
        t.play(pad, note, 64, 7, 0.09, 0, 0.7)
    t.melody(musicbox, tune("e6:1 d6 c6 g5 e5:2 c5"), 64, 0.3, 0.2, 0.7)
    t.finish("Music_1_DeckTheHalls", 2.8)


def elevator():
    """Elevator Pitch, our own: a bossa for people who are on their way up. Working hours."""
    t = Track(112, 128)
    chords = bars("Dm7 G9 CM7 A7 Dm7 G9 CM7 C6", 4) * 2 + bars("FM7 Fm6 CM7 A7 Dm7 G9 Em7 A7", 4) + bars("Dm7 G9 CM7 A7 Dm7 G9 C6 C6", 4)
    comp(t, chords, 0, keys, (0, 1.5, 3), 55, 0.17, -0.25, 0.25)
    walk(t, chords, 0, bass, 0.36, ((0, 0, 1.4), (1.5, 2, 0.5), (2, 2, 1.4), (3.5, 0, 0.5)))
    a = tune("r:1 a4:.5 c5 f5:1.5 e5:.5 | d5:1 b4:.5 f5:1.5 e5:1 | e5:1.5 d5:.5 b4:1 g4 | c#5:2.5 r:1.5")
    a2 = tune("r:1 a4:.5 c5 f5:1.5 g5:.5 | a5:1 f5:.5 d5:1.5 b4:1 | c5:3 r:1 | r:4")
    b = tune("a5:1.5 g5:.5 e5:1 c5 | ab5:1.5 g5:.5 f5:1 d5 | g5:1.5 e5:.5 b4:1 e5 | g5:2 e5:1 c#5 | f5:1.5 e5:.5 d5:1 a4 | b4:1.5 d5:.5 f5:1 a5 | g5:3 r:1 | e5:1 c#5 g5:2")
    t.melody(vibes, a + a2, 32, 0.4, 0.3, 0.4)
    t.melody(vibes, b, 64, 0.4, 0.3, 0.4)
    t.melody(vibes, a + a2, 96, 0.4, 0.3, 0.4)
    t.melody(celesta, a + a2, 96, 0.13, -0.4, 0.5, 12)
    for beat in range(128):
        t.put(beat, brush(0.13, 0.05), 0.4, 0.15)
        t.put(beat + 0.5, brush(0.2, 0.07), 0.4, 0.15)
        if beat % 2 == 0:
            t.put(beat, kick(0.42), 0, 0.05)
        if beat % 8 in (0, 3, 6):
            t.put(beat + (0.5 if beat % 8 == 3 else 0), rim(0.11), -0.4, 0.3)
    t.finish("Music_2_ElevatorPitch", 1.3)


def wenceslas():
    """Good King Wenceslas in a smoky lounge. The king is on expenses."""
    t = Track(118, 160, 0.16)
    line = "f5:1 f5 f5 g5 f5 f5 c5:2 d5:1 c5 d5 e5 f5:2 f5"
    rest = "c6:1 bb5 a5 g5 a5 g5 f5:2 d5:1 c5 d5 e5 f5:2 f5 c5:1 c5 d5 e5 f5 f5 g5:2 c6:1 bb5 a5 g5 f5:2 bb5 f5:4"
    first = bars("F6 F7 Bb6 F6 F6 F7 Gm7 F6", 4)
    second = bars("F6 Dm7 Gm7 F6 C9 Dm7 Gm7 C7 F6", 4)
    chords = (first + second) * 2 + bars("Gm7 C7 F6 F6 Gm7 C7", 4)
    comp(t, chords, 0, keys, (0.5, 2, 3.5), 53, 0.16, -0.3, 0.25, 0.3)
    walk(t, chords, 0, bass, 0.4, ((0, 0, 0.9), (1, 1, 0.9), (2, 2, 0.9), (3, 3, 0.9)), 34)
    t.melody(pluck, tune(line + " " + line + " " + rest), 0, 0.36, 0.2, 0.35)
    solo = tune("r:1 a5:.5 c6 d6:1 c6:.5 a5 | f5:1 eb5 c5:2 | d5:.5 f5 a5 g5 f5:1 d5 | c5:2 r:2 | r:.5 c5 f5 a5 c6:1 a5 | eb6:1.5 d6:.5 c6:1 a5 | bb5:.5 a5 g5 f5 e5:1 g5 | f5:2 r:2")
    t.melody(vibes, solo, 68, 0.36, 0.25, 0.4)
    t.melody(pluck, tune(rest), 100, 0.36, 0.2, 0.35)
    t.melody(vibes, tune(rest), 100, 0.14, -0.35, 0.5, 12)
    t.melody(vibes, tune("d5:1 f5 a5 c6 bb5:2 g5 a5:3 r:1 r:4 bb5:1 g5 e5 d5 c5:4"), 136, 0.3, 0.2, 0.5)
    for beat in range(160):
        t.put(beat, brush(0.2 if beat % 2 else 0.12, 0.13), 0.35, 0.2)
        if beat % 2:
            t.put(beat + 0.5, brush(0.1, 0.05), 0.35, 0.2)
            t.put(beat, sleigh(0.1), -0.4, 0.3)
        if beat % 4 == 0:
            t.put(beat, kick(0.3), 0, 0.05)
    t.finish("Music_3_KingOnExpenses", 1.5)


def heist():
    """God Rest Ye Merry, Gentlemen on tiptoe: somebody is moving the furniture at night."""
    t = Track(126, 160)
    line = "e4:1 | e4 b4 b4 a4 | g4 f#4 e4 d4 | e4 f#4 g4 a4 | b4:3"
    middle = "b4:1 | c5 a4 b4 c5 | d5 e5 b4 a4 | g4 e4 f#4 g4 | a4:2 g4:1 a4 | b4:2 c5:1 b4 | b4 a4 g4 f#4 | e4:2 g4:.5 f#4 e4:1 | e4:3"
    chords = bars("Em Em C B7 Em Em C B7 Am G Em D G B7 Em Em", 4)
    for start in (0, 80):
        t.melody(pizz, tune(line + " " + line + " " + middle), start - 1 if start else 159, 0.6, 0.2, 0.35)
    t.melody(celesta, tune(line + " " + line + " " + middle), 79, 0.2, -0.35, 0.5, 12)
    for start in (0, 80):
        walk(t, chords, start, bass, 0.32, ((0, 0, 0.35), (1, 2, 0.35), (2, 0, 0.35), (3, 2, 0.35)), 28)
        comp(t, chords, start, pizz, (1.5, 2.5), 55, 0.2, -0.3, 0.3, 0.2)
    bridge = bars("Em B7 Em B7", 4)
    for start in (64, 144):
        walk(t, bridge, start, bass, 0.32, ((0, 0, 0.35), (0.5, 0, 0.35), (2, 2, 0.35), (3, 1, 0.35)), 28)
        t.melody(pizz, tune("e5:.5 r b4 r g4 r e4 r | d#5 r b4 r a4 r f#4 r | e5 e5 r b4 r g4 b4 r | d#5 r f#5 r b5:1 r"), start, 0.45, 0.3, 0.4)
        t.melody(choir, tune("e4:4 d#4 e4 f#4"), start, 0.16, -0.2, 0.6)
    for beat in range(160):
        t.put(beat + 0.5, brush(0.12, 0.04), 0.45, 0.2)
        if beat % 4 == 0:
            t.put(beat, kick(0.4), 0, 0.1)
        if beat % 4 == 2:
            t.put(beat, rim(0.12), -0.45, 0.4)
        if beat >= 80 and beat % 2:
            t.put(beat, sleigh(0.09), 0.5, 0.3)
    t.finish("Music_4_FurnitureHeist", 1.6)


def bells():
    """Shchedryk, the Carol of the Bells: four notes that never stop, like the quarterly figures. Late game."""
    t = Track(156, 192)
    cell = tune("bb5:1 a5:.5 bb5 g5:1")
    chords = (bars("Gm Gm Eb Cm Gm Gm Eb D7", 3) + bars("Gm F Eb D7 Gm Bb Cm D7", 3)) * 4
    level = lambda bar: 0.25 + 0.25 * np.sin(np.pi * bar / 64) ** 0.7
    for bar in range(64):
        v = level(bar)
        t.melody(musicbox if bar < 8 or bar >= 56 else celesta, cell, bar * 3, 0.9 * v, 0.25, 0.45)
        if 16 <= bar < 56:
            t.melody(musicbox, cell, bar * 3, 0.5 * v, -0.35, 0.5, 12)
        notes, root = chord(chords[bar][0], 55)
        if bar >= 8:
            for k in range(6):
                t.play(pizz, notes[(0, 1, 2, 1, 2, 1)[k] % len(notes)], bar * 3 + k / 2, 0.3, 0.6 * v, -0.2, 0.35)
        if 8 <= bar < 60:
            t.play(bass, 31 + (root - 31) % 12, bar * 3, 2.6, 0.7 * v, 0, 0.1)
        if 24 <= bar < 56:
            for note in notes[:3]:
                t.play(choir, note + (12 if bar >= 40 else 0), bar * 3, 2.9, 0.3 * v, (note % 3 - 1) * 0.4, 0.6)
        if 16 <= bar < 56:
            t.put(bar * 3, kick(0.9 * v), 0, 0.15)
            for b in (1, 2):
                t.put(bar * 3 + b, sleigh(0.4 * v), 0.4, 0.3)
    high = "d6:3 d6 c6 bb5 | g5 a5 bb5 a5"
    t.melody(celesta, tune(high + " " + high), 96, 0.3, -0.1, 0.6)
    t.finish("Music_5_QuarterlyBells", 2.4)


def night():
    """Night Shift, our own: hardly anything happens, on full pay for nobody."""
    t = Track(60, 96)
    chords = bars("CM7 Em7 FM7 Fm6 CM7 Am7 Dm7 G9 FM7 Em7 Am7 Fm6", 8)
    at = 0
    for name, beats in chords:
        notes, root = chord(name, 48)
        for k, note in enumerate(notes):
            t.play(pad, note, at + k * 0.15, beats, 0.13, (k - 1.5) * 0.35, 0.7)
        t.play(pad, 36 + root, at, beats, 0.16, 0, 0.3)
        for k, step in enumerate((0, 2, 1)):
            t.play(keys, notes[step] + (12 if k else 0), at + 4 + k, 2 if k == 2 else 1, 0.12, -0.3, 0.6)
        at += beats
    line = "r:2 g5:1.5 e5:.5 d5:4 | r:2 b4:1 d5 g5:4 | r:1 a5 g5 e5 c5:4 | r:2 d5:1 c5 ab4:4 | r:2 e5:1.5 g5:.5 b5:4 | r:1 c6 b5 g5 e5:4 | r:2 f5:1 a5 d5:4 | r:2 b4:1 f5 e5:4 | r:1 c5 e5 a5 g5:4 | r:2 d5:1 b4 g4:4 | r:2 c5:1 e5 a5:4 | r:1 ab5 g5 d5 c5:4"
    t.melody(musicbox, tune(line), 0, 0.34, 0.2, 0.8)
    t.finish("Music_6_NightShift", 3.8)


def hold():
    """Jingle Bells as the telephone queue plays it. Your joy is important to us."""
    t = Track(138, 144, 0.12)
    a = "e5:1 e5 e5:2 | e5:1 e5 e5:2 | e5:1 g5 c5:1.5 d5:.5 | e5:4 | f5:1 f5 f5:1.5 f5:.5 | f5:1 e5 e5 e5:.5 e5 |"
    one, two = a + " e5:1 d5 d5 e5 | d5:2 g5", a + " g5:1 g5 f5 d5 | c5:4"
    chords = bars("C C C C F C D7 G7 C C C C F C G7 C", 4)
    extra = bars("Am7 D7 Dm7 G7", 4)
    for start in (0, 80):
        t.melody(vibes if start else pluck, tune(one + " " + two), start, 0.38, 0.2, 0.3)
        walk(t, chords, start, bass, 0.38, ((0, 0, 0.8), (2, 2, 0.8)), 36)
        comp(t, chords, start, keys, (1, 3), 55, 0.2, -0.3, 0.25, 0.25)
    t.melody(celesta, tune(one + " " + two), 80, 0.14, -0.4, 0.4, 12)
    walk(t, extra, 64, bass, 0.38, ((0, 0, 0.8), (1, 1, 0.8), (2, 2, 0.8), (3, 1, 0.8)), 36)
    comp(t, extra, 64, keys, (0.5, 1.5, 2.5, 3.5), 55, 0.17, -0.3, 0.25, 0.25)
    t.melody(vibes, tune("e6:1 c6 a5 g5 f#5 a5 c6 d6 c6 a5 f5 d5 b4 d5 f5 g5"), 64, 0.33, 0.25, 0.4)
    for beat in range(144):
        t.put(beat, sleigh(0.17 if beat % 2 else 0.1), 0.35, 0.25)
        t.put(beat + 0.5, sleigh(0.07), 0.35, 0.25)
        t.put(beat, kick(0.4) if beat % 2 == 0 else brush(0.32, 0.1), 0, 0.15)
    t.finish("Music_7_PleaseHold", 1.2)


TRACKS = {f.__name__: f for f in (deck, elevator, wenceslas, heist, bells, night, hold)}
for name in sys.argv[1:] or TRACKS:
    TRACKS[name]()
