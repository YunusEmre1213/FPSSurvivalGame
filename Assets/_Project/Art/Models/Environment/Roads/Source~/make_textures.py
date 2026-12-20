# Yol kenari dokulari: T_RoadWood (direk/tabela ahsabi, dikey lif), T_SignAtlas (8 satir ok tabelasi yazisi)
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
out = sys.argv[1]
def field(h, w, scale, seed):
    r = np.random.default_rng(seed); fy = np.fft.fftfreq(h)[:, None] ** 2; fx = np.fft.fftfreq(w)[None, :] ** 2
    a = np.fft.ifft2(np.fft.fft2(r.standard_normal((h, w))) * np.exp(-(fy * (h / scale) ** 2 + fx * (w / scale) ** 2))).real
    return (a - a.mean()) / (a.std() + 1e-9)

# --- ahsap: lif dikey (v boyunca)
N = 512
fine = field(N, N, 1.0, 1)
grain = np.sin(np.linspace(0, 70 * np.pi, N)[None, :] + field(N, N, 3, 2) * 2.5 + field(N, N, 25, 3) * 0.3)
grain = np.repeat(grain[:1], N, 0) * 0 + grain
streak = field(N, N, 6, 4)
base = np.array([0.33, 0.27, 0.21]); grey = np.array([0.4, 0.38, 0.35])
t = np.clip(0.5 + streak * 0.25, 0, 1)
col = base * (1 - t[..., None]) + grey * t[..., None]
col *= (1 + 0.08 * grain + 0.05 * field(N, N, 40, 5))[..., None]
xx = np.linspace(0, 1, N)[None, :]
cracks = np.clip(1 - np.abs(np.sin(xx * 2 * np.pi * 7 + field(N, N, 3, 6) * 0.9)) * 30, 0, 1) * (field(N, N, 5, 7) > 0.4)
col *= (1 - 0.45 * cracks)[..., None]
Image.fromarray((np.clip(col, 0, 1) * 255).astype(np.uint8)).save(f'{out}/T_RoadWood_BaseMap.png')

# --- tabela atlasi: 8 satir, her satir 1024x128 (soluk boyali tahta + siyah boya yazi)
W, H, ROWS = 1024, 1024, 8
names = ['KİLİSE', 'MEZARLIK', 'KÖY', 'GÖL', 'KN-7', 'KAMP', 'TEHLİKE', 'GİRMEYİN']
paint = [(0.62, 0.58, 0.5), (0.6, 0.57, 0.48), (0.63, 0.6, 0.52), (0.58, 0.6, 0.55), (0.5, 0.53, 0.42), (0.62, 0.58, 0.5), (0.68, 0.6, 0.38), (0.68, 0.6, 0.38)]
img = np.zeros((H, W, 3))
for i in range(ROWS):
    y0 = i * 128
    w = field(128, W, 2, 10 + i)
    t = np.clip(0.8 + w * 0.12 + field(128, W, 8, 20 + i) * 0.18, 0, 1)       # boyanin dokuldugu yerler
    row = np.array(paint[i]) * t[..., None] + np.array([0.32, 0.26, 0.2]) * (1 - t[..., None])
    row *= (1 + 0.06 * np.sin(np.linspace(0, 40 * np.pi, W))[None, :] * (1 + field(128, W, 3, 30 + i) * 0.5))[..., None]
    img[y0:y0 + 128] = row
txt = Image.new('L', (W, H), 0); d = ImageDraw.Draw(txt)
f = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 78)
for i, n in enumerate(names):
    tw = d.textlength(n, font=f); d.text(((W - 120 - tw) / 2 + 20, i * 128 + 18), n, font=f, fill=255)
t = np.array(txt.filter(ImageFilter.GaussianBlur(1.0))) / 255.0
t *= np.clip(field(H, W, 4, 40) * 0.35 + 0.95, 0, 1)
red = np.zeros(ROWS); red[6] = red[7] = 1
ink = np.zeros((H, W, 3)) + np.array([0.06, 0.05, 0.05])
for i in (6, 7): ink[i * 128:(i + 1) * 128] = np.array([0.45, 0.06, 0.04])
img = img * (1 - t[..., None]) + ink * t[..., None]
Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(f'{out}/T_SignAtlas_BaseMap.png')
print('ok')
