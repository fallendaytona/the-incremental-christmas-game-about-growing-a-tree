"""Makes the loop of a snowball rolling: a soft, dark rumble with a little crumble on top. Run: python Tools/rolling.py"""
import numpy as np

from dsp import RATE, save

SECONDS = 9
n = SECONDS * RATE
rng = np.random.default_rng(5)
hz = np.fft.rfftfreq(n, 1 / RATE)


def noise(low, high, tilt):
    """Built from its spectrum, so it is periodic and loops without a seam."""
    gain = np.maximum(hz, 20) ** tilt / np.sqrt((1 + (hz / high) ** 6) * (1 + (low / np.maximum(hz, 1e-3)) ** 6))
    x = np.fft.irfft(gain * np.exp(2j * np.pi * rng.random(len(hz))), n)
    return x / np.sqrt(np.mean(x ** 2))


# The ball is never quite round: slow swells instead of a beat.
swell = 1 + 0.16 * noise(0.3, 1.6, 0)
crumbs = noise(700, 2100, -0.5) * np.clip(noise(3, 14, 0), 0, 3) ** 1.5
x = noise(45, 260, -0.7) * swell + 0.10 * crumbs
save("Rolling_1", np.tanh(x / np.max(np.abs(x)) * 1.6) * 0.75, 4)
