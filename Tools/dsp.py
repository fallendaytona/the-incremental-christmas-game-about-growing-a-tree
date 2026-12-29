"""Small sound helpers shared by voices.py and music.py. Needs numpy and ffmpeg."""
import subprocess
from pathlib import Path

import numpy as np

RATE = 44100
AUDIO = Path(__file__).resolve().parent.parent / "Assets" / "Audio"


def iir(b, a, x):
    """Runs the recursive filter b/a over x. Done in the frequency domain, which is fast without scipy."""
    n = len(x) + 16384
    z = np.exp(-2j * np.pi * np.arange(n // 2 + 1) / n)
    return np.fft.irfft(np.fft.rfft(x, n) * np.polyval(b[::-1], z) / np.polyval(a[::-1], z), n)[: len(x)]


def band(x, low, high, steep=2):
    """Keeps the range between low and high hertz."""
    n = len(x) + 4096
    hz = np.fft.rfftfreq(n, 1 / RATE)
    gain = 1 / np.sqrt((1 + (hz / high) ** (2 * steep)) * (1 + (low / np.maximum(hz, 1e-3)) ** (2 * steep)))
    return np.fft.irfft(np.fft.rfft(x, n) * gain, n)[: len(x)]


def soften(x, mean=-20.0, peak=0.5):
    """A voice that can be listened to for hours: nothing sharp on top, and as loud as the others on average, in decibels."""
    x = band(x, 110, 3400, 1)
    # The range in which the ear is most easily hurt.
    x = x - 0.45 * band(x, 1900, 4500, 2)
    x = x * 10 ** (mean / 20) / np.sqrt(np.mean(x[np.abs(x) > np.max(np.abs(x)) * 0.05] ** 2))
    # Only the few highest peaks are rounded off.
    return peak * np.tanh(x / peak)


def save(name, x, quality=5):
    """Writes mono (n) or stereo (n, 2) samples from -1 to 1 as Assets/Audio/name.ogg."""
    channels = 1 if x.ndim == 1 else 2
    subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-f", "s16le", "-ar", str(RATE), "-ac", str(channels), "-i", "-",
                    "-c:a", "libvorbis", "-q:a", str(quality), str(AUDIO / (name + ".ogg"))], input=(np.clip(x, -1, 1) * 32767).astype("<i2").tobytes(), check=True)
