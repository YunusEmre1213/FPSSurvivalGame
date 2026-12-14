"""
Bozulma - sigara sesleri sentezi (numpy + scipy).
Calistir:  python -I synth_smoking_sfx.py <cikis_klasoru>
Uretir: SFX_Lighter_Open.wav, SFX_Lighter_Close.wav, SFX_Cig_Inhale.wav, SFX_Cig_Exhale.wav (44.1 kHz, 16 bit, mono)
"""
import os, sys
import numpy as np
from scipy.signal import butter, sosfilt
from scipy.io import wavfile

SR = 44100
rng = np.random.default_rng(7)


def bp(x, lo, hi, order=4):
    return sosfilt(butter(order, [lo, hi], btype='band', fs=SR, output='sos'), x)


def hp(x, f, order=2):
    return sosfilt(butter(order, f, btype='high', fs=SR, output='sos'), x)


def lp(x, f, order=2):
    return sosfilt(butter(order, f, btype='low', fs=SR, output='sos'), x)


def t_axis(sec):
    return np.arange(int(sec * SR)) / SR


def fade(x, fin=0.003, fout=0.03):
    n_in, n_out = int(fin * SR), int(fout * SR)
    if n_in: x[:n_in] *= np.linspace(0, 1, n_in)
    if n_out: x[-n_out:] *= np.linspace(1, 0, n_out)
    return x


def normalize(x, peak_db):
    return x / (np.abs(x).max() + 1e-9) * 10 ** (peak_db / 20)


def save(path, x):
    wavfile.write(path, SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))


def metal_hit(sec, modes, transient_ms=2.0, transient_gain=0.6, thud=None, seed=0):
    """Kucuk metal parca carpmasi: kisa gurultu darbesi + sonumlenen, hafif inharmonik rezonanslar."""
    r = np.random.default_rng(seed)
    t = t_axis(sec)
    x = np.zeros_like(t)
    n = int(transient_ms / 1000 * SR)
    burst = r.standard_normal(n) * np.exp(-np.linspace(0, 6, n))
    x[:n] += hp(burst, 1500) * transient_gain
    for f, decay, amp in modes:
        f = f * (1 + r.uniform(-0.01, 0.01))
        x += amp * np.sin(2 * np.pi * f * t + r.uniform(0, 6.28)) * np.exp(-t / decay)
    if thud:
        f, decay, amp = thud
        x += amp * np.sin(2 * np.pi * f * t) * np.exp(-t / decay)
    return x


def lighter_open():
    # Kapak menteseden doner ve acilir: once hafif surtunme, sonra parlak "cling".
    pre = 0.035
    t = t_axis(pre)
    scrape = bp(rng.standard_normal(len(t)), 2500, 9000) * np.linspace(0.05, 0.25, len(t))
    hit = metal_hit(0.38, [(3150, 0.09, 0.55), (4720, 0.07, 0.45), (6310, 0.05, 0.35), (8890, 0.035, 0.25), (11200, 0.02, 0.15)],
                    transient_ms=1.5, transient_gain=0.8, seed=3)
    x = np.concatenate([scrape, hit])
    return normalize(fade(x, 0.002, 0.08), -6)


def lighter_close():
    # Kapak govdeye kapanir: daha tok ve kisa "clack", hafif govde vurusu.
    hit = metal_hit(0.28, [(1820, 0.045, 0.7), (2730, 0.035, 0.5), (4100, 0.025, 0.35), (6900, 0.015, 0.2)],
                    transient_ms=3.0, transient_gain=1.0, thud=(210, 0.03, 0.5), seed=9)
    # ikinci minik sekme
    bounce = metal_hit(0.12, [(1900, 0.02, 0.25), (4300, 0.012, 0.15)], transient_ms=1.0, transient_gain=0.3, seed=12)
    x = hit.copy()
    off = int(0.018 * SR)
    x[off:off + len(bounce)] += bounce[: len(x) - off]
    return normalize(fade(x, 0.001, 0.05), -5)


def crackle(sec, rate_curve, seed=1):
    """Tutun citirtisi: seyrek, cok kisa, parlak tiklar."""
    r = np.random.default_rng(seed)
    n = int(sec * SR)
    x = np.zeros(n)
    t = np.arange(n) / SR
    density = rate_curve(t)  # tik/saniye
    p = density / SR
    idx = np.nonzero(r.random(n) < p)[0]
    for i in idx:
        L = int(r.uniform(0.0006, 0.0025) * SR)
        if i + L >= n: continue
        click = r.standard_normal(L) * np.exp(-np.linspace(0, 8, L)) * r.uniform(0.3, 1.0)
        x[i:i + L] += click
    return hp(x, 2500, 3)


def inhale():
    # Sigaradan nefes cekme: filtrenin icinden gecen hava ("ffff") + tutunun citirdamasi.
    sec = 1.25
    t = t_axis(sec)
    noise = rng.standard_normal(len(t))
    air = bp(noise, 700, 3400) * 0.8 + bp(noise, 3400, 7000) * 0.25
    env = np.clip(t / 0.18, 0, 1) ** 1.5 * np.clip((sec - t) / 0.25, 0, 1)
    wobble = 1 + 0.12 * np.sin(2 * np.pi * 3.1 * t) + 0.06 * np.sin(2 * np.pi * 7.3 * t + 1)
    air = air * env * wobble
    cr = crackle(sec, lambda tt: 8 + 45 * np.clip((tt - 0.12) / 0.5, 0, 1) * np.clip((sec - tt) / 0.3, 0, 1), seed=4)
    x = air * 0.55 + cr * 0.9
    x = lp(x, 9000)
    return normalize(fade(x, 0.01, 0.12), -10)


def exhale():
    # Dumani uflemek: alcak "hhhh", hizli baslar, yavasca biter; agiz rezonansi ~1.1 kHz.
    sec = 1.5
    t = t_axis(sec)
    noise = rng.standard_normal(len(t))
    breath = bp(noise, 250, 1800) * 0.9 + bp(noise, 900, 1400, 2) * 0.6 + bp(noise, 1800, 4500) * 0.18
    env = np.clip(t / 0.07, 0, 1) * np.exp(-np.maximum(t - 0.12, 0) / 0.55)
    flutter = 1 + 0.08 * np.sin(2 * np.pi * 5.2 * t)
    x = breath * env * flutter
    x = lp(x, 6000)
    return normalize(fade(x, 0.005, 0.2), -11)


def main(out):
    os.makedirs(out, exist_ok=True)
    save(os.path.join(out, 'SFX_Lighter_Open.wav'), lighter_open())
    save(os.path.join(out, 'SFX_Lighter_Close.wav'), lighter_close())
    save(os.path.join(out, 'SFX_Cig_Inhale.wav'), inhale())
    save(os.path.join(out, 'SFX_Cig_Exhale.wav'), exhale())
    print('ok')


if __name__ == '__main__':
    main(sys.argv[1])
