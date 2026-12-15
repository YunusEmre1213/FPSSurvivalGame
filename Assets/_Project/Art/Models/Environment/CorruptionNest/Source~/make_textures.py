# Bozulma Yuvasi - dosenebilir (tileable) dokular. FFT ile uretilen gurultu dogal olarak periyodiktir.
# Calistir: python -I make_textures.py <cikti_klasoru>
import sys, os
import numpy as np
from PIL import Image

S = 1024
rng = np.random.default_rng(7)
fy = np.fft.fftfreq(S)[:, None]   # satir = V (lif boyunca)
fx = np.fft.fftfreq(S)[None, :]   # sutun = U (cevre)


def field(sx, sy, power=1.0, seed=0):
    """Anizotropik periyodik gurultu; sx/sy: o eksendeki tipik dalga boyu (piksel)."""
    w = np.random.default_rng(seed).standard_normal((S, S))
    k = np.sqrt((fx * sx) ** 2 + (fy * sy) ** 2)
    spec = np.fft.fft2(w) * np.exp(-k ** 2 * 2.0) * (1 + k) ** -power
    f = np.real(np.fft.ifft2(spec))
    return (f - f.mean()) / (f.std() + 1e-9)


def ridged(f):
    return 1 - np.abs(np.tanh(f * 1.4))


def normal_from_height(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
    n = np.dstack([-dx, dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)


def save(path, arr):
    Image.fromarray(arr).save(path)


def lerp(a, b, t):
    return a + (b - a) * t[..., None]


def main(out):
    os.makedirs(out, exist_ok=True)
    # ---------------- lif: U yonunde ince cizgiler, V boyunca uzun
    stri = field(6, 220, seed=1)            # ince uzunlamasina oluklar
    big = field(90, 400, seed=2)            # demet ici kalin bantlar
    blot = field(60, 60, seed=3)            # islak/kan lekeleri
    tendon = np.clip((field(10, 300, seed=4) - 1.6) * 2.5, 0, 1)  # seyrek soluk tendon seritleri
    h = 0.6 * stri + 0.4 * big
    t = np.clip(0.5 + 0.25 * h, 0, 1)
    dark = np.array([0.035, 0.018, 0.016]); mid = np.array([0.13, 0.05, 0.042]); pale = np.array([0.42, 0.33, 0.25]); red = np.array([0.22, 0.03, 0.025])
    col = lerp(dark, mid, t)
    col = lerp(col, red, np.clip((blot - 0.3) * 0.6, 0, 1) ** 1.5 * 0.6)
    col = lerp(col, pale, tendon * 0.75)
    smooth = np.clip(0.55 + 0.25 * np.clip(blot, -1, 1) - 0.2 * tendon - 0.15 * np.clip(-stri, 0, 1), 0, 1)
    rgba = np.dstack([np.clip(col, 0, 1) ** (1 / 2.2), smooth])
    save(os.path.join(out, 'T_Nest_Fiber_BaseMap.png'), (rgba * 255).astype(np.uint8))
    save(os.path.join(out, 'T_Nest_Fiber_Normal.png'), normal_from_height(0.8 * stri + 0.5 * big + 0.6 * tendon, 2.2))

    # ---------------- et (kalp / demet cekirdegi): izotropik yumrular + damar agi
    lump = field(40, 40, seed=11); veins = ridged(field(70, 70, seed=12)) ** 5; fine = field(5, 5, seed=13)
    t = np.clip(0.5 + 0.22 * lump + 0.08 * fine, 0, 1)
    col = lerp(np.array([0.05, 0.015, 0.014]), np.array([0.2, 0.05, 0.045]), t)
    col = lerp(col, np.array([0.03, 0.06, 0.05]), veins * 0.9)
    smooth = np.clip(0.7 + 0.15 * lump - 0.3 * veins, 0, 1)
    save(os.path.join(out, 'T_Nest_Flesh_BaseMap.png'), (np.dstack([np.clip(col, 0, 1) ** (1 / 2.2), smooth]) * 255).astype(np.uint8))
    save(os.path.join(out, 'T_Nest_Flesh_Normal.png'), normal_from_height(1.2 * lump + 0.4 * fine + 1.4 * veins, 1.6))
    glow = np.clip((veins - 0.35) * 1.8, 0, 1) * np.clip(0.4 + 0.6 * field(120, 120, seed=14), 0, 1)
    save(os.path.join(out, 'T_Nest_Flesh_Emission.png'), (np.dstack([glow * 0.42, glow, glow * 0.78]) * 255).astype(np.uint8))

    # ---------------- zar (koza): soluk mumsu, damarli
    mv = ridged(field(22, 34, seed=21)) ** 5; ml = field(70, 70, seed=22)
    t = np.clip(0.5 + 0.2 * ml, 0, 1)
    col = lerp(np.array([0.30, 0.27, 0.20]), np.array([0.46, 0.41, 0.31]), t)
    col = lerp(col, np.array([0.16, 0.05, 0.05]), mv * 0.85)
    save(os.path.join(out, 'T_Nest_Membrane_BaseMap.png'), (np.dstack([np.clip(col, 0, 1) ** (1 / 2.2), np.full((S, S), 0.82)]) * 255).astype(np.uint8))
    save(os.path.join(out, 'T_Nest_Membrane_Normal.png'), normal_from_height(0.5 * ml + 1.2 * mv, 1.4))
    g = np.clip((mv - 0.4) * 1.5, 0, 1) * 0.6 + 0.08
    save(os.path.join(out, 'T_Nest_Membrane_Emission.png'), (np.dstack([g * 0.42, g, g * 0.78]) * 255).astype(np.uint8))


if __name__ == '__main__':
    main(sys.argv[1])
