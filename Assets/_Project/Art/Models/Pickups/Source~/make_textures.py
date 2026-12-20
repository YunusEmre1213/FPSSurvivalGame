# Mermi kutusu dokusu: ust yari = yan yuz (sablon yazili), alt yari = duz boyali metal.
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
out = sys.argv[1]; N = 1024; rng = np.random.default_rng(7)

def field(n, scale, seed):
    r = np.random.default_rng(seed); f = np.fft.fftfreq(n)[:, None] ** 2 + np.fft.fftfreq(n)[None, :] ** 2
    a = np.fft.ifft2(np.fft.fft2(r.standard_normal((n, n))) * np.exp(-f * (n / scale) ** 2)).real
    return (a - a.mean()) / (a.std() + 1e-9)

base = np.array([0.20, 0.235, 0.14])                     # zeytin yesili boya (sRGB)
n1, n2, n3 = field(N, 40, 1), field(N, 8, 2), field(N, 3, 3)
col = base[None, None, :] * (1 + 0.07 * n1[..., None] + 0.015 * n3[..., None])
# boya aşınmasi: kenarlara yakin ve leke leke cikmis metal
yy, xx = np.mgrid[0:N, 0:N] / N
ex = np.where(yy < 0.5, np.minimum(xx, 1 - xx) / 2, np.minimum(xx % 0.5, 0.5 - xx % 0.5))   # ust yari tek parca yuz
edge = np.minimum(ex, np.minimum(yy % 0.5, 0.5 - yy % 0.5)) * 2
wear = np.clip((0.035 - edge) * 30 + n2 * 0.25 + n3 * 0.2 - 0.1, 0, 1) + np.clip(n2 * 0.5 + n3 * 0.4 - 1.9, 0, 1)
wear = np.clip(wear, 0, 1)
metal = np.array([0.36, 0.35, 0.33])
col = col * (1 - wear[..., None]) + metal * wear[..., None]
# pas ve kir lekeleri
rust = np.clip(field(N, 18, 4) * 0.5 + n3 * 0.3 - 1.3, 0, 1) * 0.6
col = col * (1 - rust[..., None]) + np.array([0.28, 0.15, 0.07]) * rust[..., None]
dirt = np.clip(1.0 - yy * 2 % 1.0 * 4, 0, 1) * 0.35        # her yuzun alt kenarinda kir
col = col * (1 - dirt[..., None] * 0.5)
img = Image.fromarray((np.clip(col, 0, 1) * 255).astype(np.uint8))

# sablon yazi (sadece ust yari = yan yuz)
txt = Image.new('L', (N, N // 2), 0); d = ImageDraw.Draw(txt)
fb = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 150); fs = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 62)
def center(t, f, y):
    w = d.textlength(t, font=f); d.text(((N - w) / 2, y), t, font=f, fill=255)
center('9x19 mm', fb, 95); center('FİŞEK', fs, 290)
d.rectangle([60, 40, N - 60, 52], fill=255); d.rectangle([60, N // 2 - 52, N - 60, N // 2 - 40], fill=255)
# sablon kopruleri ve silinmis boya
t = np.array(txt.filter(ImageFilter.GaussianBlur(0.8))) / 255.0
chip = np.clip(field(N, 6, 5)[:N // 2] * 0.4 + 1.0, 0, 1)
t = t * chip * 0.92
c = np.array(img).astype(float) / 255.0
yel = np.array([0.78, 0.66, 0.22])
c[:N // 2] = c[:N // 2] * (1 - t[..., None]) + yel * t[..., None]
Image.fromarray((np.clip(c, 0, 1) * 255).astype(np.uint8)).save(f'{out}/T_AmmoCan_BaseMap.png')

# yukseklik -> normal (aşınma girintisi + boya dokusu)
h = n3 * 0.15 + field(N, 1.5, 6) * 0.08 - wear * 0.6 - rust * 0.3
gx = np.roll(h, -1, 1) - np.roll(h, 1, 1); gy = np.roll(h, -1, 0) - np.roll(h, 1, 0)
s = 2.0; nx, ny, nz = -gx * s, gy * s, np.ones_like(h)
l = np.sqrt(nx * nx + ny * ny + nz * nz)
nrm = np.stack([nx / l, ny / l, nz / l], -1) * 0.5 + 0.5
Image.fromarray((nrm * 255).astype(np.uint8)).save(f'{out}/T_AmmoCan_Normal.png')
print('ok')
