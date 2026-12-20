# Kesik agac ucu: yillik halkalar, catlaklar, kenarda kabuk. Disk dokunun ortasinda, yaricap 0.47.
import sys, numpy as np
from PIL import Image
out = sys.argv[1]; N = 512
def field(n, scale, seed):
    r = np.random.default_rng(seed); f = np.fft.fftfreq(n)[:, None] ** 2 + np.fft.fftfreq(n)[None, :] ** 2
    a = np.fft.ifft2(np.fft.fft2(r.standard_normal((n, n))) * np.exp(-f * (n / scale) ** 2)).real
    return (a - a.mean()) / (a.std() + 1e-9)
y, x = (np.mgrid[0:N, 0:N] + 0.5) / N - 0.5
r = np.sqrt(x * x + y * y) / 0.47; ang = np.arctan2(y, x)
warp = field(N, 3, 1) * 0.025 + field(N, 12, 2) * 0.003
rr = r + warp
rings = 0.5 + 0.5 * np.sin(rr * 2 * np.pi * 16 + field(N, 2, 3) * 0.8)
rings = rings ** 3
light = np.array([0.62, 0.5, 0.36]); dark = np.array([0.42, 0.31, 0.2])
col = light * (1 - rings[..., None] * 0.55) + dark * rings[..., None] * 0.55
# yaslanma: kenara dogru grilesme ve kararma, ortada koyu oz
age = np.clip(rr, 0, 1)
grey = np.array([0.38, 0.36, 0.33])
col = col * (1 - age[..., None] * 0.45) + grey * age[..., None] * 0.45
col *= (0.75 + 0.25 * np.clip(rr * 4, 0, 1))[..., None]
# radyal catlaklar
cr = np.zeros((N, N))
for k, a0 in enumerate(np.random.default_rng(4).uniform(-np.pi, np.pi, 6)):
    d = np.abs(np.angle(np.exp(1j * (ang - a0 - warp * 8)))) * rr
    cr = np.maximum(cr, np.clip(1 - d / 0.012, 0, 1) * (rr > 0.15 + 0.4 * (k % 3) / 3))
col *= (1 - cr * 0.7)[..., None]
col *= (1 + field(N, 60, 5) * 0.05)[..., None]
# kabuk halkasi
bark = np.clip((rr - 0.92) * 20, 0, 1)
col = col * (1 - bark[..., None]) + np.array([0.2, 0.15, 0.11]) * bark[..., None]
Image.fromarray((np.clip(col, 0, 1) * 255).astype(np.uint8)).save(f'{out}/T_LogEnd_BaseMap.png')
print('ok')
