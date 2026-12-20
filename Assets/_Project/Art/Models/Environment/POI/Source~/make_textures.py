# Kesif noktasi dokulari: kanvas, cuval bezi, kumas, kul/komur. Calistir: python make_textures.py
import numpy as np
from PIL import Image
import os
OUT = os.path.join(os.path.dirname(__file__), '..', 'Textures')
def field(n, scale, seed):
    r = np.random.default_rng(seed); f = np.fft.fftfreq(n)[:, None]**2 + np.fft.fftfreq(n)[None, :]**2
    s = np.fft.ifft2(np.fft.fft2(r.standard_normal((n, n))) * np.exp(-f * (n / scale)**2 * 0.5)).real
    return (s - s.min()) / (s.max() - s.min())
def save(a, name): Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name))
n = 512; y, x = np.mgrid[0:n, 0:n]
rng = np.random.default_rng(3)
# kanvas: soluk haki, dokuma + lekeler + su izi
weave = 0.5 + 0.5 * np.sin(x * np.pi / 2) * np.sin(y * np.pi / 2)
stain = field(n, 6, 1); mold = field(n, 18, 2)
base = np.array([0.42, 0.42, 0.32])
c = base[None, None, :] * (0.9 + 0.08 * weave[..., None]) * (0.75 + 0.35 * stain[..., None])
c = c * (1 - 0.35 * np.clip((mold[..., None] - 0.62) * 4, 0, 1)) + np.array([0.08, 0.1, 0.06]) * np.clip((mold[..., None] - 0.62) * 4, 0, 1)
drip = (np.clip((field(n, 3, 4) - 0.5) * 3, 0, 1) * (y / n) ** 2)[..., None]
save(c * (1 - 0.3 * drip), 'T_Kanvas_BaseMap.png')
# cuval bezi: kaba dokuma, acik kahve
w2 = (0.5 + 0.5 * np.sin(x * np.pi / 1.5)) * 0.5 + (0.5 + 0.5 * np.sin(y * np.pi / 1.5)) * 0.5
grain = rng.random((n, n)) * 0.15
c = np.array([0.5, 0.4, 0.27])[None, None, :] * (0.72 + 0.25 * w2[..., None] + grain[..., None]) * (0.8 + 0.3 * field(n, 8, 5)[..., None])
save(c, 'T_Cuval_BaseMap.png')
# kumas: solmus koyu mavi/gri ceket, yamali
c = np.array([0.17, 0.19, 0.22])[None, None, :] * (0.8 + 0.4 * field(n, 10, 6)[..., None]) * (0.92 + 0.08 * weave[..., None])
patch = (np.abs(x - 330) < 60) & (np.abs(y - 180) < 45)
c[patch] = c[patch] * 0.6 + np.array([0.3, 0.2, 0.12]) * 0.5
save(c, 'T_Kumas_BaseMap.png')
# kul / komur
f = field(n, 14, 7); g = rng.random((n, n))
c = np.stack([0.32 + 0.2 * f, 0.31 + 0.19 * f, 0.29 + 0.18 * f], -1) * (0.85 + 0.15 * g[..., None])
save(c, 'T_Kul_BaseMap.png')
cracks = np.clip(1 - np.abs(field(n, 20, 8) - 0.5) * 18, 0, 1)
c = np.stack([0.05 + 0.04 * f, 0.045 + 0.035 * f, 0.04 + 0.03 * f], -1) + cracks[..., None] * np.array([0.12, 0.05, 0.02]) * 0.6
save(c, 'T_Komur_BaseMap.png')
print('ok')
# kagit: sararmis, el yazisi satirlari, kat izi, kir
from PIL import ImageDraw
h, w = 512, 360
p = np.ones((h, w, 3)) * np.array([0.78, 0.74, 0.62]) * (0.88 + 0.14 * field(512, 6, 9)[:h, :w, None])
p *= (1 - 0.18 * np.clip((field(512, 3, 10)[:h, :w, None] - 0.6) * 4, 0, 1))
p[h // 2 - 1:h // 2 + 1] *= 0.85
im = Image.fromarray((np.clip(p, 0, 1) * 255).astype(np.uint8)); d = ImageDraw.Draw(im)
r2 = np.random.default_rng(11)
for k in range(17):
    y0 = 40 + k * 26; x0 = 30; xe = int(r2.uniform(200, 330)) if k % 6 != 5 else int(r2.uniform(90, 160))
    x = x0
    while x < xe:
        wl = int(r2.uniform(12, 42)); pts = [(x + i, y0 + 3 * np.sin(i * 0.9 + r2.uniform(0, 3)) + r2.uniform(-1, 1)) for i in range(wl)]
        d.line(pts, fill=(38, 34, 40), width=2); x += wl + int(r2.uniform(6, 11))
im.save(os.path.join(OUT, 'T_Kagit_BaseMap.png'))
print('kagit ok')
