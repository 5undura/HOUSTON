"""HOUSTON 효과음 v3 - 공포 톤 (2026-12-12). Run: python3 build_sfx_dark.py
사용자: "사운드들이 처음 의도한 공포스러움과 거리가 멀다, 경박하다" → Kenney UI 효과음(밝고 짧은 게임 UI 소리)을 전부 걷어내고
무겁고 둔하고 울리는 소리로 다시 합성. 외부 음원 없음.
방향: 높은 삑 소리 대신 낮은 음, 깨끗한 사각파 대신 낡은 스피커처럼 찌그러지고 먹먹하게, 마른 소리 대신 철제 벙커 울림,
배경은 저음 웅웅거림 + 멀리서 금속이 삐걱이는 소리. 같은 이름으로 덮어써서 코드 수정 없이 바뀐다.
결과: Assets/_Project/Resources/Audio/SFX_<이름>.wav  (예전 버전: build_sfx.py 합성 / build_sfx_kenney.py)
"""
import os, wave, math
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Resources/Audio"))
SR = 44100
rng = np.random.default_rng(1312)


def t_(sec): return np.arange(int(SR * sec)) / SR
def noise(sec): return rng.uniform(-1, 1, int(SR * sec))
def brown(sec):
    x = np.cumsum(rng.standard_normal(int(SR * sec))); x -= np.linspace(x[0], x[-1], len(x))
    return x / (np.max(np.abs(x)) + 1e-9)
def env(sec, attack, tau):
    t = t_(sec); return np.clip(t / max(attack, 1e-4), 0, 1) * np.exp(-np.maximum(t - attack, 0) / tau)
def swell(sec):
    t = t_(sec); return np.sin(np.pi * t / sec) ** 2


def biquad(x, kind, f, q=0.707):
    w = 2 * math.pi * f / SR; cw, sw = math.cos(w), math.sin(w); al = sw / (2 * q)
    if kind == "lp": b = [(1 - cw) / 2, 1 - cw, (1 - cw) / 2]
    elif kind == "hp": b = [(1 + cw) / 2, -(1 + cw), (1 + cw) / 2]
    else: b = [al, 0, -al]
    a = [1 + al, -2 * cw, 1 - al]
    b0, b1, b2 = (v / a[0] for v in b); a1, a2 = a[1] / a[0], a[2] / a[0]
    y = np.empty_like(x); x1 = x2 = y1 = y2 = 0.0
    for i in range(len(x)):
        xi = x[i]; yi = b0 * xi + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, xi, y1, yi; y[i] = yi
    return y


def modes(sec, freqs, taus, amps):
    t = t_(sec); y = np.zeros_like(t)
    for f, tau, a in zip(freqs, taus, amps):
        y += a * np.sin(2 * math.pi * f * t + rng.uniform(0, 6)) * np.exp(-t / tau)
    return y


# 철제 벙커 잔향: 길고 어두운 꼬리 + 금속 공진(울림)
def metal_ir(size, damp, ring=(173, 291, 412, 587)):
    n = int(SR * size); t = np.arange(n) / SR
    ir = rng.standard_normal(n) * np.exp(-t / (size / 4.5))
    ir = biquad(ir, "lp", damp)
    for f in ring: ir += 0.025 * np.sin(2 * math.pi * f * t) * np.exp(-t / (size / 3))
    return ir / (np.sqrt(np.sum(ir ** 2)) + 1e-9)


IR_ROOM = metal_ir(2.3, 1700)      # 관제실·조종석
IR_BIG = metal_ir(4.5, 1100)       # 멀리서 들리는 소리


def verb(x, ir=None, wet=0.35, tail=0.0):
    ir = IR_ROOM if ir is None else ir
    x = np.concatenate([x, np.zeros(int(SR * tail))])
    m = len(x) + len(ir)
    w = np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(ir, m), m)[:len(x)]
    return x * (1 - wet) + w * wet


def crush(x, drive=3.0):          # 낡은 스피커처럼 찌그러짐
    return np.tanh(x * drive) / np.tanh(drive)


def speaker(x, lo=280, hi=2600):  # 작은 금속 스피커 대역
    return biquad(biquad(x, "hp", lo), "lp", hi)


def mix(*parts):
    n = max(len(p) for p in parts); y = np.zeros(n)
    for p in parts: y[:len(p)] += p
    return y


def save(name, x, peak=0.8, loop=False, fade=0.03):
    x = np.asarray(x, float); x = x - x.mean()
    if loop:
        c = int(SR * 0.8); head, tail = x[:c], x[-c:]; w = np.linspace(0, 1, c)
        x = x[:-c].copy(); x[:c] = head * w + tail * (1 - w)
    else:
        f = int(SR * fade); x[-f:] *= np.linspace(1, 0, f); x[:64] *= np.linspace(0, 1, 64)
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    sp = np.abs(np.fft.rfft(x[:SR * 3])); fr = np.fft.rfftfreq(min(len(x), SR * 3), 1 / SR)
    print(f"{name:20s} {len(x) / SR:5.2f}s  centroid {(sp * fr).sum() / sp.sum():5.0f} Hz")


# ---------- 짧은 소리 ----------
def key():          # 낡은 기계식 키: 둔한 '턱' (밝은 틱 대신)
    body = modes(0.16, [120, 270, 540], [0.03, 0.016, 0.008], [1, .45, .2])
    hit = biquad(noise(0.02), "lp", 1800) * env(0.02, 0.0005, 0.004)
    return verb(mix(body, hit * .6), wet=.18, tail=.25)


def enter():        # 단말기 확인음: 낮고 무표정한 두 음, 살짝 어긋남
    t = t_(0.5)
    tone = np.where(t < 0.18, np.sin(2 * math.pi * 147 * t), np.sin(2 * math.pi * 139 * t))
    tone += 0.45 * np.sin(2 * math.pi * 294.6 * t) + 0.3 * np.sin(2 * math.pi * 73.5 * t)
    tone *= np.where(t < 0.18, 1, 0.8) * np.clip((0.42 - t) / 0.08, 0, 1) * np.clip(t / 0.01, 0, 1)
    return verb(crush(speaker(tone, 120, 1800), 2), wet=.3, tail=.6)


def error():        # 오류: 낮게 긁는 버저, 반음 어긋난 두 음이 맥놀이
    t = t_(0.9)
    saw = lambda f: 2 * ((t * f) % 1) - 1
    z = (saw(73) + saw(77.3) + .5 * saw(36.6)) * 0.45
    gate = ((t % 0.3) < 0.24).astype(float) * (t < 0.84)
    return verb(crush(speaker(z, 90, 1500), 2.5) * gate, wet=.35, tail=.9)


def beep():         # 환자 모니터: 차갑고 가는 삐, 길게 울림 (병원 같은)
    t = t_(0.16)
    z = np.sin(2 * math.pi * 784 * t) * env(0.16, 0.004, 0.05)
    return verb(z, IR_BIG, wet=.45, tail=1.1)


def click():        # 스위치: 무거운 금속 '철컥'
    hit = biquad(noise(0.03), "lp", 2200) * env(0.03, 0.0005, 0.005)
    body = modes(0.4, [95, 212, 880], [0.09, 0.05, 0.025], [1, .6, .2])
    return verb(mix(hit, body), wet=.28, tail=.6)


def press():        # 조종석 버튼: 눌리는 '텅' + 철판 울림
    hit = biquad(noise(0.04), "lp", 1500) * env(0.04, 0.001, 0.008)
    body = modes(0.6, [64, 160, 361, 910], [0.16, 0.09, 0.05, 0.02], [1, .6, .35, .12])
    return verb(mix(hit * .8, body), wet=.32, tail=.8)


def lever():        # 레버: 녹슨 래칫 → 묵직하게 떨어짐 + 긴 울림
    rat = np.zeros(int(SR * 0.55))
    for k in range(7):
        s = int(SR * (0.03 + k * 0.06 + rng.uniform(-.008, .008)))
        b = modes(0.05, [620 + rng.uniform(-40, 40), 1450], [0.01, 0.006], [1, .4])
        rat[s:s + len(b)] += b[:len(rat) - s] * (0.4 + 0.06 * k)
    s = int(SR * 0.5)
    thud = np.zeros(int(SR * 1.4)); thud[:len(rat)] += rat
    slam = modes(1.4, [41, 87, 196, 351], [0.55, 0.35, 0.18, 0.1], [1, .8, .45, .25])
    slam[:int(SR * .02)] += biquad(noise(0.02), "lp", 1200) * 2
    thud[s:s + len(slam)] += slam[:len(thud) - s] * 1.6
    return verb(thud, IR_BIG, wet=.4, tail=1.5)


def pill():         # 약통: 플라스틱 통 안에서 알약 굴러가는 둔한 소리
    y = np.zeros(int(SR * 0.6))
    for k in range(9):
        s = int(SR * (k * 0.045 + rng.uniform(0, .02)))
        b = modes(0.03, [1900 + rng.uniform(-300, 300), 3100], [0.004, 0.003], [1, .4]) * rng.uniform(.3, 1)
        y[s:s + len(b)] += b[:len(y) - s]
    return verb(biquad(y, "lp", 3500), wet=.2, tail=.3)


def paper():        # 종이: 마른 바스락 (높은 쉭 소리 대신 낮게)
    z = biquad(biquad(noise(0.35), "bp", 1600, 0.6), "lp", 3800)
    z *= swell(0.35) * (0.6 + 0.4 * np.abs(np.sin(t_(0.35) * 37)))
    return verb(z, wet=.18, tail=.3)


def focus():        # 가까이 보기: 숨 들이쉬는 듯한 낮은 바람
    z = biquad(biquad(noise(0.6), "bp", 520, 0.7), "lp", 1400) * swell(0.6)
    z += biquad(brown(0.6), "hp", 120) * swell(0.6) * 0.15
    return verb(z, wet=.25, tail=.4)


def swivel():       # 의자: 녹슨 축 삐걱 (낮게 늘어지는 마찰)
    t = t_(0.7)
    f = 210 + 60 * np.sin(2 * math.pi * 1.3 * t) + rng.standard_normal(len(t)).cumsum() * 0.05
    ph = 2 * math.pi * np.cumsum(f) / SR
    z = (np.sin(ph) + .5 * np.sin(2 * ph) + .3 * np.sin(3.1 * ph)) * swell(0.7)
    z *= 0.6 + 0.4 * (np.sin(2 * math.pi * 23 * t) > 0)
    return verb(biquad(z, "lp", 2200) * .7 + biquad(brown(0.7), "lp", 300) * swell(0.7) * .3, wet=.3, tail=.6)


def fluo_tick():    # 형광등 깜빡임: 안정기 '틱' + 짧게 지직거리는 120Hz 윙 (깜빡일 때마다 하나씩)
    hit = biquad(noise(0.012), "bp", 2600, 1.5) * env(0.012, 0.0003, 0.002)
    ring = modes(0.08, [1830, 3420], [0.01, 0.006], [1, .5]) * .35
    t = t_(0.16)
    buzz = np.sign(np.sin(2 * math.pi * 120 * t)) * (1 + 0.5 * np.sign(np.sin(2 * math.pi * 240 * t))) * env(0.16, 0.002, 0.05)
    buzz = biquad(biquad(buzz, "hp", 200), "lp", 3000) * .25
    return verb(mix(hit, ring, buzz), wet=.2, tail=.3)


# ---------- 반복음 ----------
def hum():          # 관제실 배경 (소름 버전): 서로 어긋난 저음이 느리게 맥놀이, 환풍구에서 숨 쉬는 듯한 바람,
                    # 멀리서 철판 긁는 소리, 벽 너머 세 번 두드림, 귀울림 같은 가는 고음. 24초 반복이라 패턴이 잘 안 들킴
    sec = 24
    t = t_(sec)
    # 1) 전원 웅웅 + 반음 어긋난 저음 덩어리 (55/58.3Hz, 110/116.5Hz → 초당 3번 일렁임)
    z = sum(a * np.sin(2 * math.pi * f * t + i) for i, (f, a) in enumerate(
        [(50, .14), (100, .22), (150, .14), (55, .18), (58.3, .16), (110, .14), (116.5, .12), (164.8, .06), (174.6, .05)]))
    z *= 0.75 + 0.25 * np.sin(2 * math.pi * 0.07 * t)
    z += biquad(biquad(brown(sec), "hp", 50), "lp", 320) * 0.45
    # 2) 환풍구 숨소리: 들이쉼·내쉼처럼 느린 바람 덩어리, 불규칙한 간격
    for start, L in [(1.5, 3.0), (7.8, 2.4), (11.0, 3.4), (17.5, 2.8)]:
        g = t_(L); breath = biquad(biquad(noise(L), "bp", 420, 0.9), "lp", 900) * np.sin(np.pi * g / L) ** 3
        breath *= 0.7 + 0.3 * np.sin(2 * math.pi * 3.1 * g)
        s0 = int(SR * start); z[s0:s0 + len(breath)] += verb(breath, IR_BIG, wet=.5)[:len(breath)] * 0.55
    # 3) 멀리서 철판 긁힘: 음높이가 미끄러지는 금속 마찰
    for start, L, f0, f1 in [(5.0, 2.2, 340, 250), (19.5, 1.8, 290, 410)]:
        g = t_(L); fm = np.linspace(f0, f1, len(g)) * (1 + 0.02 * np.sin(2 * math.pi * 7 * g))
        ph = 2 * math.pi * np.cumsum(fm) / SR
        scrape = (np.sin(ph) + .6 * np.sin(2.01 * ph) + .3 * np.sin(3.7 * ph)) * np.sin(np.pi * g / L) ** 2
        scrape = biquad(scrape * (0.5 + 0.5 * (rng.random(len(g)) > .3)), "lp", 1500)
        s0 = int(SR * start); z[s0:s0 + len(scrape)] += verb(scrape, IR_BIG, wet=.85)[:len(scrape)] * 0.3
    # 4) 벽 너머 둔하게 세 번 두드림 (한 번만)
    for k, dt in enumerate([0, .55, 1.05]):
        knock = modes(0.5, [70, 143, 260], [0.12, 0.07, 0.04], [1, .5, .25])
        knock[:int(SR * .01)] += biquad(noise(0.01), "lp", 600) * 1.5
        knock = verb(biquad(knock, "lp", 500), IR_BIG, wet=.75, tail=1.0)
        s0 = int(SR * (14.0 + dt)); z[s0:s0 + len(knock)] += knock[:len(z) - s0] * (0.5 - 0.08 * k)
    # 5) 귀울림처럼 가는 고음, 아주 작게 떠다님
    whine = np.sin(2 * math.pi * (3150 + 40 * np.sin(2 * math.pi * 0.05 * t)) * t) * (0.5 + 0.5 * np.sin(2 * math.pi * 0.031 * t)) ** 2
    z += whine * 0.012
    return z


def alarm():        # 조종석 경보: 느리게 오르내리는 낮은 경적, 트라이톤으로 불안하게
    sec = 2.4; t = t_(sec)
    f = 104 + 46 * (0.5 - 0.5 * np.cos(2 * math.pi * t / sec))
    ph = 2 * math.pi * np.cumsum(f) / SR; ph2 = 2 * math.pi * np.cumsum(f * 1.414) / SR
    z = np.sign(np.sin(ph)) * .6 + np.sign(np.sin(ph2)) * .35
    return verb(crush(speaker(z, 110, 1400), 1.8), wet=.4)


def engine():       # 엔진: 몸으로 느껴지는 저음 진동 + 선체 떨림
    sec = 9; t = t_(sec)
    z = sum(a * np.sin(2 * math.pi * f * t + i) for i, (f, a) in enumerate([(33, .4), (66.5, .38), (99, .3), (133, .22), (199, .12)]))
    z *= 0.8 + 0.2 * np.sin(2 * math.pi * 6.3 * t)                 # 엔진 맥동
    z += biquad(biquad(brown(sec), "hp", 70), "lp", 450) * 0.6
    z += biquad(noise(sec), "bp", 620, 3) * 0.08 * (0.6 + 0.4 * np.sin(2 * math.pi * 0.37 * t))   # 선체 떨림
    return z


def announce():     # 알아들을 수 없는 방송: 찌그러진 금속 스피커 + 큰 공간 울림
    sec = 7.0; y = np.zeros(int(SR * sec)); pos = 0.3
    while pos < sec - 0.6:
        L = rng.uniform(0.12, 0.38); g = t_(L)
        f0 = rng.uniform(95, 140) * (1 - 0.15 * g / L)
        ph = 2 * math.pi * np.cumsum(f0) / SR
        src = np.sign(np.sin(ph)) * 0.5 + biquad(noise(L), "lp", 3000) * 0.2
        formant = biquad(src, "bp", rng.choice([500, 700, 1100, 1700]), 3) * 3
        s = int(SR * pos); y[s:s + len(formant)] += formant * np.sin(np.pi * g / L)
        pos += L + (rng.uniform(0.35, 0.8) if rng.random() < .25 else rng.uniform(0.02, 0.08))
    y = crush(speaker(y, 350, 2400), 4) + biquad(noise(sec), "bp", 1500, 0.7) * 0.05
    return verb(y, IR_BIG, wet=.55)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    save("SFX_Key", key(), 0.5); save("SFX_Enter", enter(), 0.6); save("SFX_Error", error(), 0.75)
    save("SFX_Beep", beep(), 0.55); save("SFX_Click", click(), 0.6); save("SFX_Press", press(), 0.7)
    save("SFX_Lever", lever(), 0.9); save("SFX_Pill", pill(), 0.5); save("SFX_Paper", paper(), 0.45)
    save("SFX_Focus", focus(), 0.5); save("SFX_Swivel", swivel(), 0.55)
    save("SFX_Hum", hum(), 0.7, loop=True); save("SFX_P1_Alarm_Loop", alarm(), 0.7, loop=True)
    save("SFX_P1_Engine_Loop", engine(), 0.8, loop=True); save("SFX_P1_Announce_Loop", announce(), 0.6, loop=True)
    save("SFX_FluoTick", fluo_tick(), 0.6)   # 맨 끝: 앞 소리들의 난수 순서를 안 바꾸게
