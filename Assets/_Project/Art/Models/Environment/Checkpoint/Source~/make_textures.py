# Bozulma - Askeri kontrol noktasi dokulari (numpy + PIL). Calistir: python -I make_textures.py <cikti_klasoru>
import sys, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter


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


def font(size, bold=True):
    for f in (r'C:\Windows\Fonts\arialbd.ttf' if bold else r'C:\Windows\Fonts\arial.ttf', r'C:\Windows\Fonts\segoeuib.ttf'):
        if os.path.exists(f): return ImageFont.truetype(f, size)
    return ImageFont.load_default()


def main(out):
    os.makedirs(out, exist_ok=True)
    S = (1024, 1024)
    yy, xx = np.mgrid[0:S[0], 0:S[1]]

    # --- kum torbasi: kaba cuval dokuma + toprak lekeleri
    weave = np.sin(xx * np.pi / 3.0) * np.sin(yy * np.pi / 3.0)
    wr = field(S, 40, 40, 1); dirt = field(S, 120, 120, 2); fine = field(S, 4, 4, 3)
    t = np.clip(0.5 + 0.18 * wr + 0.1 * fine + 0.08 * weave, 0, 1)
    col = lerp([0.24, 0.21, 0.14], [0.42, 0.37, 0.25], t)
    col = lerp(col, [0.16, 0.12, 0.08], np.clip(dirt - 0.4, 0, 1) * 0.8)
    Image.fromarray(srgb(col, np.full(S, 0.12))).save(os.path.join(out, 'T_Sandbag_BaseMap.png'))
    Image.fromarray(normal_from_height(0.35 * weave + 1.4 * wr + 0.3 * fine, 1.5)).save(os.path.join(out, 'T_Sandbag_Normal.png'))

    # --- ceset torbasi: koyu kaucuk, kirisiklik, toz
    wrinkle = np.abs(field(S, 30, 140, 11)) * -1 + field(S, 80, 80, 12) * 0.5
    dust = np.clip(field(S, 60, 60, 13) - 0.6, 0, 1)
    col = lerp([0.018, 0.02, 0.022], [0.05, 0.052, 0.05], np.clip(0.5 + 0.2 * wrinkle, 0, 1))
    col = lerp(col, [0.22, 0.2, 0.17], dust * 0.6)
    Image.fromarray(srgb(col, np.clip(0.62 - 0.5 * dust + 0.05 * wrinkle, 0, 1))).save(os.path.join(out, 'T_BodyBag_BaseMap.png'))
    Image.fromarray(normal_from_height(1.6 * wrinkle, 2.0)).save(os.path.join(out, 'T_BodyBag_Normal.png'))

    # --- bariyer kolu: kirmizi/beyaz seritler (U = uzunluk boyunca), kir ve pas
    A = (128, 1024)
    ay, ax = np.mgrid[0:A[0], 0:A[1]]
    stripe = ((ax // 128) % 2).astype(float)
    grime = field(A, 30, 30, 21); rust = np.clip(field(A, 15, 15, 22) - 1.8, 0, 1)
    col = lerp([0.55, 0.05, 0.04], [0.8, 0.78, 0.72], stripe)
    col = lerp(col, [0.18, 0.15, 0.12], np.clip(grime * 0.25 + 0.2 + (ay / A[0]) * 0.25, 0, 1) * 0.6)
    col = lerp(col, [0.3, 0.13, 0.05], rust)
    Image.fromarray(srgb(col, np.full(A, 0.35))).save(os.path.join(out, 'T_GateArm_BaseMap.png'))

    # --- karantina tabelasi
    W, H = 1024, 640
    img = Image.new('RGB', (W, H), (205, 190, 40))
    d = ImageDraw.Draw(img)
    d.rectangle([18, 18, W - 18, H - 18], outline=(20, 18, 16), width=14)
    d.rectangle([40, 40, W - 40, 190], fill=(160, 20, 18))
    def centered(text, y, f, fill):
        w = d.textlength(text, font=f); d.text(((W - w) / 2, y), text, font=f, fill=fill)
    centered('DUR!', 52, font(120), (240, 235, 225))
    centered('KARANTİNA BÖLGESİ', 228, font(80), (20, 18, 16))
    centered('GİRİŞ KESİNLİKLE YASAKTIR', 345, font(58), (20, 18, 16))
    centered('İzinsiz girenlere ateş açılacaktır.', 430, font(44, False), (30, 26, 22))
    centered('BÖLGE KOMUTANLIĞI', 520, font(40), (60, 50, 40))
    arr = np.asarray(img).astype(float) / 255.0
    arr = arr ** 2.2
    T = (H, W)
    grime = field(T, 60, 60, 31); rust = np.clip(field(T, 20, 20, 32) - 1.9, 0, 1) * 0.7
    streak = np.clip(field(T, 8, 200, 33) - 0.8, 0, 1) * np.clip((np.mgrid[0:H, 0:W][0] / H), 0, 1)
    arr = lerp(arr, [0.12, 0.09, 0.06], np.clip(grime * 0.18 + 0.18, 0, 1) * 0.5)
    arr = lerp(arr, [0.28, 0.12, 0.05], np.clip(rust + streak * 0.7, 0, 1))
    rng = np.random.default_rng(34)
    for _ in range(7):  # kursun delikleri
        cy, cx = rng.integers(60, H - 60), rng.integers(60, W - 60); r = rng.integers(7, 12)
        m = (np.mgrid[0:H, 0:W][0] - cy) ** 2 + (np.mgrid[0:H, 0:W][1] - cx) ** 2
        arr = lerp(arr, [0.33, 0.3, 0.27], ((m < (r * 2.2) ** 2) & (m >= r * r)).astype(float) * 0.8)
        arr = lerp(arr, [0.01, 0.01, 0.01], (m < r * r).astype(float))
    Image.fromarray(srgb(arr, np.full(T, 0.25))).save(os.path.join(out, 'T_Sign_BaseMap.png'))

    # --- not kagidi (pano ustu): sararmis kagit, karalanmis el yazisi satirlari (okunmaz)
    W, H = 512, 704
    img = Image.new('RGB', (W, H), (214, 204, 176))
    d = ImageDraw.Draw(img)
    rng = np.random.default_rng(41)
    y = 60
    d.text((40, 22), 'KAYIT - KN-7', font=font(30), fill=(40, 40, 70))
    while y < H - 60:
        x = 40
        while x < W - 60:
            wlen = rng.integers(25, 90)
            pts = [(x + i * 4, y + rng.normal(0, 2.2)) for i in range(wlen // 4)]
            d.line(pts, fill=(35, 35, 75), width=2)
            x += wlen + rng.integers(8, 18)
        y += rng.integers(26, 34)
    d.line([(60, 520), (420, 590)], fill=(140, 20, 20), width=5)
    img = img.filter(ImageFilter.GaussianBlur(0.6))
    arr = np.asarray(img).astype(float) / 255.0
    arr = arr ** 2.2
    P = (H, W)
    stain = np.clip(field(P, 50, 50, 42) - 0.5, 0, 1)
    arr = lerp(arr, [0.3, 0.2, 0.08], stain * 0.45)
    Image.fromarray(srgb(arr, np.full(P, 0.1))).save(os.path.join(out, 'T_Note_BaseMap.png'))

    # --- suruklenme izi: uzunlamasina koyu cizikler (alfa ile), U = genislik, V = uzunluk
    D = (1024, 256)
    dy_, dx_ = np.mgrid[0:D[0], 0:D[1]]
    across = dx_ / D[1]
    lines = np.clip(field(D, 3, 260, 51) * 0.8 + 0.3, 0, 1)
    edge = np.clip(1 - np.abs(across - 0.5) * 2.2, 0, 1) ** 0.7
    breakup = np.clip(field(D, 40, 120, 52) * 0.6 + 0.7, 0, 1)
    alpha = np.clip(lines * edge * breakup * 1.4, 0, 1)
    col = lerp([0.07, 0.035, 0.025], [0.2, 0.05, 0.035], np.clip(field(D, 30, 60, 53) * 0.3 + 0.4, 0, 1))
    Image.fromarray(srgb(col, alpha)).save(os.path.join(out, 'T_DragMark_BaseMap.png'))

    # --- beton yol bariyeri: gri beton, kir akintilari, ust kenarda soluk kirmizi/beyaz serit
    C = (1024, 1024)
    cy_, cx_ = np.mgrid[0:C[0], 0:C[1]]
    pores = field(C, 3, 3, 61); blot = field(C, 90, 90, 62); drip = np.clip(field(C, 10, 300, 63) - 0.6, 0, 1)
    t = np.clip(0.5 + 0.15 * blot + 0.06 * pores, 0, 1)
    col = lerp([0.36, 0.36, 0.34], [0.55, 0.54, 0.5], t)
    col = lerp(col, [0.16, 0.15, 0.13], np.clip(drip * (cy_ / C[0]) * 1.4 + np.clip(-blot - 0.8, 0, 1) * 0.5, 0, 1))
    band = (cy_ < 140).astype(float)  # V ustu (UV'de ust bant) serit
    stripe = (((cx_ + cy_ * 0) // 128) % 2).astype(float)
    col = lerp(col, lerp([0.5, 0.08, 0.06], [0.78, 0.76, 0.7], stripe) * 0.85, band * np.clip(0.75 + 0.25 * blot, 0, 1))
    Image.fromarray(srgb(col, np.full(C, 0.18))).save(os.path.join(out, 'T_Concrete_BaseMap.png'))
    Image.fromarray(normal_from_height(0.6 * pores + 0.8 * blot - 1.5 * drip, 1.2)).save(os.path.join(out, 'T_Concrete_Normal.png'))

    # --- tel orgu (chain-link): 512 px = 0.5 m, 8 baklava; alfa = tel
    K = (512, 512); ky, kx = np.mgrid[0:K[0], 0:K[1]].astype(float); per = 64.0
    wav = 2.0 * np.sin(kx / per * np.pi * 2)
    def dl(q):
        m = np.mod(q, per); return np.minimum(m, per - m) / np.sqrt(2)
    d = np.minimum(dl(kx + ky + wav), dl(kx - ky + wav))
    wire = np.clip((3.2 - d) / 1.2, 0, 1)
    rust = np.clip(field(K, 40, 40, 71) - 0.35, 0, 1) * 1.6
    col = lerp([0.62, 0.63, 0.6], [0.36, 0.22, 0.12], np.clip(rust, 0, 1)) * (0.75 + 0.25 * np.clip(1 - d / 3, 0, 1))[..., None]
    Image.fromarray(srgb(col, wire)).save(os.path.join(out, 'T_ChainLink_BaseMap.png'))

    # --- HESCO: 1024 px = 1 m; bej jeotekstil + 7.6 cm tel izgara + altta camur
    Hs = (1024, 1024); hy, hx = np.mgrid[0:Hs[0], 0:Hs[1]].astype(float)
    weave = field(Hs, 2, 2, 81); blot = field(Hs, 120, 120, 82); streak = field(Hs, 6, 160, 83)
    col = lerp([0.47, 0.4, 0.28], [0.62, 0.55, 0.4], np.clip(0.5 + 0.2 * blot + 0.08 * weave + 0.1 * streak, 0, 1))
    mud = np.clip((hy / Hs[0]) * 1.0 - 0.62 + 0.2 * field(Hs, 30, 12, 84), 0, 1)  # goruntu alti = v 0 = blok tabani
    col = lerp(col, [0.2, 0.15, 0.1], np.clip(mud * 1.8, 0, 0.9))
    g = 78.0
    def gl(q):
        m = np.mod(q, g); return np.minimum(m, g - m)
    grid = np.clip((4.0 - np.minimum(gl(hx), gl(hy))) / 1.5, 0, 1)
    col = lerp(col, [0.33, 0.33, 0.31], grid * 0.9)
    Image.fromarray(srgb(col, np.clip(0.15 + 0.35 * grid, 0, 1))).save(os.path.join(out, 'T_Hesco_BaseMap.png'))
    Image.fromarray(normal_from_height(0.3 * weave + 0.6 * streak + 1.6 * grid, 1.4)).save(os.path.join(out, 'T_Hesco_Normal.png'))



if __name__ == '__main__':
    main(sys.argv[1])
