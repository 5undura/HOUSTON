"""HOUSTON 효과음 (2026-12-09). Run: python3 build_sfx.py
코드 합성 대신 파일로 굽는다: 여러 겹(타격음·몸체 공진·잡음) + 필터 + 작은 방 잔향.
결과: Assets/_Project/Resources/Audio/SFX_<이름>.wav (P2Sfx·P1Sounds가 자동으로 읽음)
외부 음원 없음 (저작권 걱정 없음).
"""
import os, wave, math
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Resources/Audio"))
os.makedirs(OUT, exist_ok=True)
SR = 44100
rng = np.random.default_rng(7)


def t_(sec): return np.arange(int(SR * sec)) / SR
def noise(sec): return rng.uniform(-1, 1, int(SR * sec))
def env_exp(sec, tau, attack=0.002):
    t = t_(sec); a = np.clip(t / attack, 0, 1) if attack > 0 else 1
    return a * np.exp(-t / tau)


def biquad(x, kind, f, q=0.707, gain_db=0):
    w = 2 * math.pi * f / SR; cw, sw = math.cos(w), math.sin(w); al = sw / (2 * q)
    if kind == "lp": b = [(1 - cw) / 2, 1 - cw, (1 - cw) / 2]; a = [1 + al, -2 * cw, 1 - al]
    elif kind == "hp": b = [(1 + cw) / 2, -(1 + cw), (1 + cw) / 2]; a = [1 + al, -2 * cw, 1 - al]
    elif kind == "bp": b = [al, 0, -al]; a = [1 + al, -2 * cw, 1 - al]
    b = np.array(b) / a[0]; a = np.array(a) / a[0]
    y = np.zeros_like(x); x1 = x2 = y1 = y2 = 0.0
    for i, xi in enumerate(x):
        yi = b[0] * xi + b[1] * x1 + b[2] * x2 - a[1] * y1 - a[2] * y2
        x2, x1, y2, y1 = x1, xi, y1, yi; y[i] = yi
    return y


def modes(sec, freqs, taus, amps):
    t = t_(sec); y = np.zeros_like(t)
    for f, tau, a in zip(freqs, taus, amps):
        y += a * np.sin(2 * math.pi * f * t + rng.uniform(0, 6)) * np.exp(-t / tau)
    return y


def reverb(x, size=0.35, mix=0.18, damp=4000):
    n = int(SR * size)
    ir = rng.standard_normal(n) * np.exp(-np.arange(n) / (SR * size / 5))
    ir = biquad(ir, "lp", damp)
    ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
    m = len(x) + n
    wet = np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(ir, m), m)[:m]
    out = np.zeros(m); out[:len(x)] = x
    return out * (1 - mix) + wet * mix


def pad(x, sec): return np.concatenate([x, np.zeros(int(SR * sec))])
def mix(*parts):
    n = max(len(p) for p in parts); y = np.zeros(n)
    for p in parts: y[:len(p)] += p
    return y


def save(name, x, peak=0.85, fade=0.01, loop=False):
    x = np.asarray(x, float)
    x = x - x.mean()                                  # 직류 성분 제거
    if loop:  # 끝과 처음을 겹쳐 이음매 없이
        c = int(SR * 0.4); head, tail = x[:c], x[-c:]
        w = np.linspace(0, 1, c)
        x = x[:-c].copy(); x[:c] = head * w + tail * (1 - w)
    else:
        f = int(SR * fade); x[-f:] *= np.linspace(1, 0, f)
        x[:64] *= np.linspace(0, 1, 64)                # 시작 딸깍 방지
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    print(name, f"{len(x) / SR:.2f}s")


def key():
    click = biquad(noise(0.006), "hp", 2500) * env_exp(0.006, 0.0015, 0)
    body = biquad(noise(0.05), "bp", 1400, 1.2) * env_exp(0.05, 0.008)
    res = modes(0.05, [1650, 3100], [0.006, 0.003], [0.25, 0.1])
    rel = pad(np.zeros(int(SR * 0.045)), 0)
    rel = np.concatenate([rel, biquad(noise(0.004), "hp", 3000) * 0.3])
    return reverb(mix(click * 0.8, body, res, rel), 0.18, 0.12)


def enter():
    k = key() * 1.2
    t = t_(0.14)
    tone = (np.sign(np.sin(2 * math.pi * 1180 * t)) * 0.5 + np.sin(2 * math.pi * 1180 * t)) * 0.12
    tone = biquad(tone, "lp", 3500) * np.clip(t / 0.004, 0, 1) * (t < 0.06) + \
           biquad(np.sin(2 * math.pi * 1570 * t) * 0.15, "lp", 4000) * (t >= 0.07) * np.exp(-(t - 0.07) / 0.05)
    return mix(k, pad(np.zeros(int(SR * 0.02)), 0), np.concatenate([np.zeros(int(SR * 0.02)), tone]))


def error():
    t = t_(0.5)
    saw = 2 * ((t * 146) % 1) - 1
    buzz = biquad(saw, "lp", 900) * (0.6 + 0.4 * np.sin(2 * math.pi * 35 * t))
    gate = ((t < 0.18) | ((t > 0.26) & (t < 0.44))).astype(float)
    gate = biquad(gate, "lp", 200)
    return reverb(buzz * gate, 0.3, 0.15)


def beep():
    t = t_(0.12)
    s = np.sin(2 * math.pi * 1000 * t) + 0.15 * np.sin(2 * math.pi * 2000 * t)
    e = np.clip(t / 0.005, 0, 1) * np.clip((0.1 - t) / 0.02, 0, 1)
    return reverb(s * e * 0.5, 0.2, 0.1)


def lever():
    ratchet = np.zeros(int(SR * 0.25))
    for i in range(5):
        p = int(SR * (0.02 + i * 0.035))
        c = biquad(noise(0.01), "bp", 3200, 2) * env_exp(0.01, 0.002, 0)
        ratchet[p:p + len(c)] += c * (0.4 + 0.1 * i)
    thud = biquad(noise(0.4), "lp", 300) * env_exp(0.4, 0.05) * 1.6
    metal = modes(0.9, [182, 421, 763, 1310, 2110], [0.25, 0.18, 0.12, 0.08, 0.05], [0.6, 0.5, 0.35, 0.25, 0.15])
    hit = np.concatenate([np.zeros(int(SR * 0.2)), mix(thud, metal)])
    return reverb(mix(ratchet, hit), 0.45, 0.22)


def pill():
    y = np.zeros(int(SR * 0.5))
    for _ in range(26):
        p = int(SR * rng.uniform(0, 0.38) ** 1.3)
        c = biquad(noise(0.006), "bp", rng.uniform(3000, 6000), 3) * env_exp(0.006, 0.0012, 0) * rng.uniform(0.3, 1)
        y[p:p + len(c)] += c
    cap = modes(0.08, [900, 2300], [0.02, 0.01], [0.3, 0.15])
    return reverb(mix(y, cap * 0.5), 0.2, 0.12)


def paper():
    n = noise(0.42)
    hp = biquad(n, "hp", 1800)
    am = np.abs(biquad(rng.standard_normal(len(n)), "lp", 30)); am /= am.max()
    t = t_(0.42)
    crinkle = np.zeros_like(n)
    for _ in range(40):
        p = int(rng.uniform(0, len(n) - 300)); crinkle[p:p + 200] += biquad(noise(200 / SR), "bp", 5000, 2) * rng.uniform(.2, .6)
    return reverb((hp * am + crinkle) * np.sin(np.pi * t / 0.42), 0.15, 0.1)


def focus():
    t = t_(0.35); n = noise(0.35)
    y = np.zeros_like(n); lp = 0.0
    for i in range(len(n)):
        a = 0.01 + 0.15 * (t[i] / 0.35)
        lp += (n[i] - lp) * a; y[i] = lp
    return y * np.sin(np.pi * t / 0.35) ** 2 * 2


def click():
    return mix(biquad(noise(0.03), "bp", 2400, 1.5) * env_exp(0.03, 0.004, 0), modes(0.03, [2900], [0.004], [0.2]))


def press():
    down = mix(biquad(noise(0.02), "bp", 1800, 1.4) * env_exp(0.02, 0.003, 0), modes(0.08, [620, 1480], [0.02, 0.01], [0.35, 0.15]))
    up = biquad(noise(0.012), "bp", 2600, 2) * env_exp(0.012, 0.002, 0) * 0.5
    return reverb(mix(down, np.concatenate([np.zeros(int(SR * 0.09)), up])), 0.25, 0.14)


def swivel():
    sec = 0.55; t = t_(sec)
    fc = 700 + 400 * np.sin(np.pi * t / sec)
    stick = (np.sin(2 * math.pi * np.cumsum(38 + 25 * np.sin(np.pi * t / sec)) / SR) > 0.7).astype(float)
    src = noise(sec) * (0.3 + stick)
    y = np.zeros_like(src)
    for i in range(0, len(src), 2048):
        y[i:i + 2048] = biquad(src[i:i + 2048], "bp", float(fc[i]), 4)
    return reverb(y * np.sin(np.pi * t / sec), 0.3, 0.15)


def hum():
    sec = 8.4; t = t_(sec)
    tone = sum(a * np.sin(2 * math.pi * f * t) for f, a in [(50, .5), (100, .25), (150, .12), (250, .05)])
    brown = np.cumsum(rng.standard_normal(len(t))); brown -= biquad(brown, "lp", 2); brown /= np.abs(brown).max()
    vent = biquad(noise(sec), "bp", 420, 0.6) * (0.8 + 0.2 * np.sin(2 * math.pi * 0.12 * t))
    return tone * 0.4 + biquad(brown, "lp", 180) * 0.6 + vent * 0.12


def alarm():
    sec = 2.4; t = t_(sec)
    f = np.where((t % 1.2) < 0.6, 560, 440)
    ph = 2 * math.pi * np.cumsum(f) / SR
    saw = (ph / (2 * math.pi)) % 1 * 2 - 1
    y = biquad(saw, "lp", 2200) + 0.3 * np.sin(ph * 2)
    gate = biquad(((t % 0.6) < 0.5).astype(float), "lp", 60)
    return reverb(y * gate, 0.6, 0.3)[:len(t) + int(SR * 0.4)]


def engine():
    sec = 6.4; t = t_(sec)
    brown = np.cumsum(rng.standard_normal(len(t))); brown -= biquad(brown, "lp", 1); brown /= np.abs(brown).max()
    rumble = biquad(brown, "lp", 110) * 1.2
    sub = np.sin(2 * math.pi * 38 * t) * (0.7 + 0.3 * np.sin(2 * math.pi * 0.7 * t)) * 0.5
    whine = np.sin(2 * math.pi * (880 + 6 * np.sin(2 * math.pi * 0.3 * t)) * t) * 0.04
    hiss = biquad(noise(sec), "bp", 2500, 0.7) * 0.05
    return rumble + sub + whine + hiss


def announce():
    sec = 6.4; t = t_(sec)
    f0 = 118 + 18 * np.sin(2 * math.pi * 0.9 * t) + 10 * np.sin(2 * math.pi * 3.1 * t)
    ph = 2 * math.pi * np.cumsum(f0) / SR
    buzz = (ph / (2 * math.pi)) % 1 * 2 - 1
    syl = np.clip(np.sin(2 * math.pi * 4.3 * t + 2 * np.sin(2 * math.pi * 0.7 * t)), 0, 1) ** 0.6
    pauses = biquad(((t % 3.2) < 2.4).astype(float), "lp", 8)
    v = np.zeros_like(buzz)
    for i in range(0, len(buzz), 2205):   # 모음 바꾸기 (0.05초마다 다른 포먼트)
        f1, f2 = rng.choice([(700, 1200), (400, 2000), (300, 900), (600, 1700), (500, 1500)])
        seg = buzz[i:i + 2205]
        v[i:i + 2205] = biquad(seg, "bp", float(f1), 5) + 0.6 * biquad(seg, "bp", float(f2), 6)
    v = np.tanh(v * syl * pauses * 3)                     # 스피커 찌그러짐
    v = biquad(biquad(v, "hp", 400), "lp", 2800)
    return reverb(v, 1.2, 0.45)[:len(t) + int(SR * 0.4)]


if __name__ == "__main__":
    # 12/9 나머지는 실제 녹음(Kenney CC0)으로 교체 → build_sfx_kenney.py. 여기서는 합성이 더 맞는 셋만 굽는다.
    save("SFX_Beep", beep())
    save("SFX_P1_Alarm_Loop", alarm(), peak=0.8, loop=True)
    save("SFX_P1_Announce_Loop", announce(), peak=0.75, loop=True)
