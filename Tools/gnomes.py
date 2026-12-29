"""Cuts the gnome voices out of recorded mouth noises. Run: python Tools/gnomes.py <folder> (needs numpy and ffmpeg).

The folder holds three CC0 packs from https://opengameart.org, which are not part of this repository:
  minion/    the Minion_*.wav files of "Steampunk Fantasy Voices" by xathien, without the "Minion_" in front
  creature/  "80 CC0 creature SFX" by rubberduck
  tiny/      "Tiny creatures sounds" by fvcalderan
Names, whispers and opera still come from voices.py, because nobody recorded those."""
import subprocess
import sys
from pathlib import Path

import numpy as np

from dsp import RATE, band, save, soften

SOURCE = Path(sys.argv[1])


def load(name, pitch):
    """One recording without the silence around it. The pitch changes the length as well, as on a tape."""
    file = next(SOURCE.glob(f"*/{name}.*"))
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(file), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, np.float32).astype(float)
    loud = np.flatnonzero(np.abs(x) > np.max(np.abs(x)) * 0.03)
    x = x[loud[0]:loud[-1] + 1]
    x = np.interp(np.arange(0, len(x) - 1, pitch), np.arange(len(x)), x)
    fade_in, fade_out = int(0.006 * RATE), min(len(x) // 3, int(0.05 * RATE))
    x[:fade_in] *= np.linspace(0, 1, fade_in)
    x[-fade_out:] *= np.linspace(1, 0, fade_out) ** 2
    # Pieces of one sentence have to be equally loud.
    return x / np.sqrt(np.mean(x * x))


# Name: takes. A take is one recording or a few in a row, each with its pitch.
TAKES = {
    # Said to somebody: short, friendly mumbling.
    "GnomeHello": ["cute_01", "cute_07 cute_02:1.1", "ooh:1.3 cute_08", "cute_06:0.9", "weird_02 cute_08:1.1"],
    "GnomeWork": ["cute_02:0.9 cute_08:0.95 cute_10:0.85", "misc_09:1.4 cute_08:0.9", "cute_10:0.8 cute_03:0.95", "troll_01:1.5 cute_02:0.85 misc_08:0.7", "cute_09:0.8 cute_08:0.8", "weird_01:1.2 cute_10:0.8", "cute_08:0.85 troll_03:1.6 cute_02:0.8"],
    "GnomeIdle": ["ooh:1.3", "misc_09:1.3", "grunt_02:1.4 cute_08:0.75", "snore:0.9", "burp_01:0.95", "cute_10:0.75"],
    "GnomeSalute": ["troll_03:1.7 cute_08:0.95", "cute_07:0.9"],
    "GnomeCheer": ["laugh:0.8", "howl:0.95", "cute_01:1.1 howl:1.05", "Attack_002:0.8", "Sword_002:0.9"],
    # Things that hurt.
    "GnomeHit": ["hurt_03:0.95", "hurt_05:1.5", "DieImpact_001:0.9", "DieSword_001:0.8", "hurt_04:1.3"],
    "GnomeKick": ["hurt_04:1.5", "grunt_05:0.9", "hurt_03:1.1", "misc_08:0.9", "cough_02:1.2"],
    "GnomeFly": ["DieCliff_001:0.75", "DieSpike_002:0.75", "DieSpike_001:0.7"],
    "GnomeWail": ["howl:0.8", "OnFire_001:0.85", "Feared_001:0.85"],
    # Bad temper, lower down.
    "GnomeCurse": ["troll_01:1.4 grunt_02:1.6 hurt_05:1.3", "troll_02:1.4 cute_08:0.7", "monster_03:1.2 troll_03:1.3", "burp_02:0.9 troll_01:1.2", "misc_04:1.5 troll_03:1.4 hurt_05:1.2", "grunt_01:1.5 misc_09:1.2", "hurt_05:1.3 troll_02:1.25", "Attack_001:0.8"],
    "GnomeGruff": ["troll_02", "grunt_01:1.1 troll_01", "misc_04:1.1 grunt_02", "misc_09:0.95", "monster_06:1.1 troll_03", "troll_03:0.9 troll_01:0.95"],
}
for name, takes in TAKES.items():
    for number, take in enumerate(takes, 1):
        parts = []
        for piece in take.split():
            file, _, pitch = piece.partition(":")
            parts += [load(file, float(pitch or 1)), np.zeros(int(0.035 * RATE))]
        save(f"{name}_{number}", soften(np.concatenate(parts[:-1])))
print("gnomes done")
