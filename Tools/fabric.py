# fabric.py   draws the knit and the twill layer (10 and 11) into the bottom row of both surface textures. Needs numpy and Pillow.
import os
import numpy as np
from PIL import Image
N = 1024
D = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Art', 'Textures')
rng = np.random.default_rng(24)
y, x = np.mgrid[0:N, 0:N].astype(float) / N
y = 1 - y  # up in the picture is up on the cloth

def fuzz(sx, sy):
    """Tileable noise from -1 to 1, stretched along one axis."""
    f = np.fft.fft2(rng.standard_normal((N, N)))
    ky, kx = np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N, indexing='ij')
    v = np.real(np.fft.ifft2(f * np.exp(-(kx / sx) ** 2 - (ky / sy) ** 2)))
    return v / np.abs(v).max()

def knit(columns=16, rows=20):
    # Every stitch is a V: two strands that lean towards the middle of their column. Each row hangs in the one below it.
    best = np.zeros((N, N)); u = x * columns; shine = np.zeros((N, N))
    for side in (-1, 1):
        cx = np.floor(u) + 0.5 + side * 0.24
        for k in (-1, 0, 1):
            r = np.floor(y * rows) + k + 0.5
            px, py = u - cx, (y * rows - r) * columns / rows
            a = side * 0.42
            along, across = px * np.sin(a) + py * np.cos(a), px * np.cos(a) - py * np.sin(a)
            h = 1 - (along / 0.78) ** 2 - (across / 0.265) ** 2
            h = np.sqrt(np.clip(h, 0, 1)) * (1 - 0.18 * (along / 0.78))
            strand = 0.09 * np.sin((along * 3.2 + across * 5) * 2 * np.pi)
            shine = np.where(h > best, strand, shine)
            best = np.maximum(best, h)
    h = best + shine * (best > 0.1) + 0.06 * fuzz(160, 160)
    return h, 0.30 + 0.62 * np.clip(h, 0, 1.1) ** 0.8, 0.93, 0.010

def twill(lines=48):
    d = (x + y) * lines
    h = 0.5 + 0.5 * np.cos(d * 2 * np.pi)
    h = h * (0.8 + 0.2 * np.cos((x - y) * lines * 2 * np.pi)) + 0.18 * fuzz(300, 60) + 0.12 * fuzz(8, 8)
    return h, 0.62 + 0.22 * h, 0.80, 0.0022

def save(name, tiles, mode):
    path = os.path.join(D, name); old = np.asarray(Image.open(path).convert(mode))[:5 * N]
    Image.fromarray(np.vstack([old, np.hstack(tiles)]), mode).save(path)

colour, normal = [], []
for h, c, rough, depth in (knit(), twill()):
    c = np.clip(c, 0, 1); a = np.full((N, N), rough)
    colour.append((np.dstack([c, c, c, a]) * 255).round().astype(np.uint8))
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * N / 2 * depth; gy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * N / 2 * depth
    n = np.dstack([-gx, -gy, np.ones((N, N))]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    normal.append(((n * 0.5 + 0.5) * 255).round().astype(np.uint8))
    lin = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4).mean()
    print('Average in Surface.shader: float4(%.3f, %.3f, %.3f, %.2f)' % (lin, lin, lin, rough))
save('SurfaceColour.png', colour, 'RGBA'); save('SurfaceNormal.png', normal, 'RGB')
