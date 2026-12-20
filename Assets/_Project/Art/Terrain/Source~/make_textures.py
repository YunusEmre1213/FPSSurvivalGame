# Bozulma - arazi dokulari (numpy + PIL). Calistir: python -I make_textures.py <cikti_klasoru>
# T_Corrupt_Ground: yuvanin cevresine yayilan bozulmus toprak (kararmis, catlak, lifli kok damarlari, soluk kuf lekeleri).
import sys, os
import numpy as np
from PIL import Image


def field(S, sx, sy, seed, power=1.0):
    fy = np.fft.fftfreq(S[0])[:, None]; fx = np.fft.fftfreq(S[1])[None, :]
    w = np.random.default_rng(seed).standard_normal(S)
    k = np.sqrt((fx * sx) ** 2 + (fy * sy) ** 2)
    f = np.real(np.fft.ifft2(np.fft.fft2(w) * np.exp(-k ** 2 * 2.0) * (1 + k) ** -power))
    return (f - f.mean()) / (f.std() + 1e-9)


def normal_from_height(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
    n = np.dstack([-dx, dy, np.ones_like(h)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)


def lerp(a, b, t):
    return np.asarray(a) + (np.asarray(b) - np.asarray(a)) * t[..., None]


def srgb(c, alpha=None):
    c = np.clip(c, 0, 1) ** (1 / 2.2)
    if alpha is not None: c = np.dstack([c, np.clip(alpha, 0, 1)])
    return (c * 255).astype(np.uint8)


def ridge(f, width):
    return np.clip(1 - np.abs(f) / width, 0, 1)


def main(out):
    os.makedirs(out, exist_ok=True)
    S = (1024, 1024)
    soil = field(S, 6, 6, 1); clod = field(S, 40, 40, 2); big = field(S, 140, 140, 3)
    # lifli kok damarlari: iki olcekte sirt gurultusu
    veins = np.maximum(ridge(field(S, 70, 70, 4), 0.16), 0.75 * ridge(field(S, 30, 30, 5), 0.12))
    veins *= np.clip(0.4 + 0.6 * (field(S, 90, 90, 6) * 0.5 + 0.5), 0, 1)
    cracks = ridge(field(S, 110, 110, 7), 0.05) * np.clip(field(S, 60, 60, 8) + 0.3, 0, 1)
    mold = np.clip(field(S, 50, 50, 9) - 1.4, 0, 1) * 1.2 * np.clip(0.5 + 0.5 * field(S, 4, 4, 10), 0, 1)

    t = np.clip(0.5 + 0.18 * big + 0.12 * clod + 0.07 * soil, 0, 1)
    col = lerp([0.025, 0.02, 0.022], [0.075, 0.058, 0.052], t)          # kararmis toprak
    col = lerp(col, [0.16, 0.035, 0.05], np.clip(veins, 0, 1) * 0.8)     # koyu bordo damarlar
    col = lerp(col, [0.015, 0.012, 0.012], np.clip(cracks * 1.2, 0, 1))  # catlaklar
    col = lerp(col, [0.17, 0.19, 0.15], np.clip(mold, 0, 0.55))          # soluk kuf
    smooth = np.clip(0.12 + 0.35 * veins - 0.1 * mold, 0, 1)            # damarlar nemli/parlak
    Image.fromarray(srgb(col, smooth)).save(os.path.join(out, 'T_Corrupt_Ground_BaseMap.png'))
    h = 0.5 * clod + 0.25 * soil + 1.6 * veins - 1.8 * cracks + 0.4 * mold
    Image.fromarray(normal_from_height(h, 2.2)).save(os.path.join(out, 'T_Corrupt_Ground_Normal.png'))


if __name__ == '__main__':
    main(sys.argv[1])
