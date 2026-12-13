"""P1 외부 카메라 관측 사진 v03: 흑백 저조도 스캔 느낌의 잔해 HX-12 WREN.
단서는 v02(build_p1_wreck_photo.py)와 같다: 주황 띠 1줄, 직사각 태양 패널 2장, 접시 안테나, 선체 번호는 "HX-"까지만.
색은 단서인 주황 띠에만 남긴다. 게임 화면 글자와 겹치므로 사진 안에는 글자를 넣지 않는다.
씬과 자동 점검이 T_P1_WreckObservation_02를 이름으로 쓰므로 같은 파일에 저장한다.
Run: python build_p1_wreck_scan.py [저장할 파일]
"""
import os, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P1/T_P1_WreckObservation_02.png"))
W, H, S = 620, 420, 2                      # 카메라 모니터(0.62 x 0.42 m)와 같은 비율이라 빈 곳 없이 꽉 찬다. 2배로 그려서 줄인다
w, h = W * S, H * S
rng = np.random.default_rng(1212)
yy, xx = np.mgrid[0:h, 0:w].astype(float)
A = np.radians(7); CX, CY = 648, 432       # 오른쪽으로 갈수록 내려가는 기체
X = (xx - CX) * np.cos(A) + (yy - CY) * np.sin(A); Y = -(xx - CX) * np.sin(A) + (yy - CY) * np.cos(A)
R0 = 100.


def blur(a, sy, sx=None):
    sx = sy if sx is None else sx
    for ax, s in ((0, sy), (1, sx)):
        if s <= 0: continue
        r = int(3 * s) + 1; k = np.exp(-np.arange(-r, r + 1) ** 2 / (2 * s * s)); k /= k.sum()
        a = np.apply_along_axis(lambda v: np.convolve(np.pad(v, r, mode="edge"), k, "valid"), ax, a)
    return a


def noise(sy, sx=None):
    n = blur(rng.standard_normal((h, w)), sy, sx); return n / n.std()


def seg(x0, y0, x1, y1, t, soft=1.):
    """기체 좌표의 선분 (0~1)"""
    dx, dy = x1 - x0, y1 - y0; u = np.clip(((X - x0) * dx + (Y - y0) * dy) / (dx * dx + dy * dy), 0, 1)
    return np.clip((t - np.hypot(X - x0 - u * dx, Y - y0 - u * dy)) / soft + .5, 0, 1)


rough, grime, fine = noise(26, 34), noise(7, 16), noise(2, 6)
X /= 1.08; Y /= 1.08; X += 1.1 * noise(5, 9) + .5 * noise(1.5); Y += 1.1 * noise(5, 9) + .5 * noise(1.5)      # 윤곽이 자로 그은 듯하지 않게
lum = np.zeros((h, w)); edge = np.zeros((h, w))

# 태양 패널 2장: 위는 온전, 아래는 끝이 뜯김
for sgn, far in ((-1, 300), (1, 262)):
    t = sgn * Y; lean = -.10 * (t - R0) * sgn; x0, x1 = -262 + lean, -138 + lean
    end = far if sgn < 0 else far + 13 * np.sin(X * .11) + 9 * np.sin(X * .31 + 1) - .22 * (X + 200)
    m = (X > x0) & (X < x1) & (t > R0 - 12) & (t < end)
    cell = np.floor((t - R0) / 29); tone = .17 + .07 * np.sin(cell * 2.3 + 1) + .05 * grime + .03 * fine
    rows = np.abs((t - R0) / 29 - np.round((t - R0) / 29)) * 29 < 1.5
    cols = np.abs(X - (x0 + x1) / 2) < 1.2
    lum = np.where(m, np.clip(tone, .05, 1), lum)
    edge += m * (rows * (.40 + .22 * grime) + cols * .16)
    edge += m * (((X - x0) < 3.5) * (.62 + .2 * rough) + ((x1 - X) < 3.5) * (.66 + .2 * rough) + ((end - t) < 4) * .75)

# 엔진 + 선체 + 둥근 뒤쪽 + 앞쪽 좁아지는 부분
nozzle = (X > -545) & (X < -455) & (np.abs(Y) < 44 + (-X - 455) * .16)
lum = np.where(nozzle, .30 + .16 * (Y < -8) + .07 * grime, lum)
edge += nozzle * ((np.abs(Y) > 40 + (-X - 455) * .16) | (X < -541)) * .45
R = np.where(X < -400, R0 * np.sqrt(np.clip(1 - ((X + 400) / 82) ** 2, 0, 1)), np.where(X > 262, R0 - (X - 262) * .42, R0))
hull = (X > -482) & (X < 346) & (np.abs(Y) < R); v = np.clip(Y / np.maximum(R, 1), -1, 1)
shade = np.clip(np.cos(np.arcsin(v) + .62), 0, 1) ** 1.5
col = np.floor((X + 480) / 74); row = np.floor((v + 1) * 2.2); tile = np.modf(np.abs(np.sin(col * 12.99 + row * 78.23) * 43758.5))[0]
dirt = np.clip((noise(13, 20) + .7 * noise(4, 7) + .4 * fine + .5 * np.abs(v) - .75) * 1.1, 0, 1)                # 그을음·벗겨진 자국
dirt *= np.clip(np.hypot((X + 368) / 88, (Y + 6) / 52) - .75, 0, 1)                 # 선체 번호 자리는 읽히게
body = (.09 + .76 * shade) * (.50 + .62 * tile) * (1 + .20 * grime + .13 * fine + .16 * rough) * (1 - .72 * dirt)
fx = (X + 480) / 74; fy = (v + 1) * 2.2
seam = (np.abs(fx - np.round(fx)) * 74 < 1.7) | (np.abs(fy - np.round(fy)) * R0 / 2.2 < 1.4)
body = np.where(seam, body * .45, body); lum = np.where(hull, np.clip(body, .03, 1), lum)
rim = hull & (np.abs(np.abs(Y) - R) < 4); edge += rim * np.where(Y < 0, .62 + .22 * rough, .16)

# 찢어진 앞부분: 검게 뚫리고 가장자리만 밝다
d = np.hypot((X - 262) / 108, (Y - 4) / 78) + .10 * grime + .13 * noise(11) + .10 * noise(4) + .07 * fine; hole = hull & (d < .72)
lip = hull & (np.abs(d - .77) < .055); lum = np.where(hull, lum * np.clip(.35 + (d - .72) * 1.1, .35, 1), lum); lum = np.where(hole, .035 + .03 * np.clip(fine, 0, 2), lum); edge += lip * (.42 + .30 * np.clip(grime, 0, 2))

# 뼈대만 남은 기수
for a in ((340, -66, 486, 14), (340, 66, 486, 14), (340, -66, 344, 66), (343, 4, 486, 14), (392, -38, 396, 46)): edge += seg(*a, 2.0) * (.60 + .25 * grime)
edge += seg(478, 10, 492, 16, 8) * .9 + seg(486, 18, 492, 58, 2) * .5

# 접시 안테나 (12/13 노션 확정안 "접시형 안테나": 예전 호 선 하나는 닻처럼 보여서 속이 찬 그릇 모양 + 받침대 + 수신기로)
edge += seg(196, -R0, 196, -214, 3.4) * (.80 + .15 * grime)
de = ((X - 196) / 86) ** 2 + ((Y + 228) / 34) ** 2
bowl = (de < 1) & (Y > -228)
edge += bowl * (.30 + .30 * np.clip((X - 150) / 90, 0, 1) + .08 * grime)          # 그릇 안쪽 (오른쪽이 밝게)
edge += (np.abs(np.sqrt(de) - 1) < .06) * (Y > -230) * (.85 + .2 * grime)        # 그릇 테두리
edge += seg(110, -228, 282, -228, 2.4) * .8                                        # 접시 입구
edge += seg(196, -228, 196, -268, 2.0) * .7 + seg(196, -270, 196, -274, 6) * .9   # 가운데 수신기

# 선체 번호: HX- 까지만, 뒤는 긁힘
# 12/13: 3칸 폭 X가 "8"처럼 읽혀 5칸 폭 글꼴로
F = {"H": "10001.10001.11111.10001.10001", "X": "10001.01010.00100.01010.10001", "-": "00000.00000.11111.00000.00000"}
mark = np.zeros((h, w)); c = 8.
for n, ch in enumerate("HX-"):
    for r, line in enumerate(F[ch].split(".")):
        for k, bit in enumerate(line):
            if bit == "1": mark = np.maximum(mark, (np.abs(X - (-428 + (n * 6 + k + .5) * c)) <= c / 2) & (np.abs(Y - (-26 + (r + .5) * c)) <= c / 2))
lum = np.where(hull & (mark > 0), .03, np.where(hull & (np.abs(X + 368) < 72) & (np.abs(Y + 6) < 42), np.maximum(lum, .40 + .05 * grime), lum))
for k in range(7): edge += hull * seg(-290 + k * 4.5, -36 + 5 * (k % 3), -278 + k * 4.5, 22 - 4 * (k % 2), 1.5) * .34

# 주황 띠 1줄
band = hull & (X > -104) & (X < -62); ribs = .80 + .20 * np.cos(Y * .42)
lum = np.where(band, np.clip((.26 + .56 * shade) * ribs * (1 + .16 * grime + .12 * fine) * (1 - .45 * dirt), .08, 1), lum); edge *= np.where(band, .25, 1)

edge *= np.clip(.58 + .42 * noise(3, 10) + .30 * noise(16), np.where((X > 90) & (X < 300) & (Y < -R0), .45, .07), 1.25)                # 신호가 약해 윤곽이 군데군데 끊긴다

# 배경과 파편
bg = .030 + .012 * noise(3, 30) + .010 * rough
for _ in range(14):
    px, py, s = rng.uniform(40, w - 40), rng.uniform(30, h - 30), rng.uniform(1.2, 4.2); bg += (np.hypot((xx - px) / 1.7, yy - py) < s) * rng.uniform(.18, .6)
img = np.where((lum > 0), lum, bg) + np.clip(edge, 0, 1.1) * (.80 + .20 * np.clip(noise(1.2, 5), -2, 2))

# 스캔 느낌: 알갱이, 가로 줄, 번짐, 밝은 신호 줄
img = img * (.45 + .55 * blur(rng.gamma(1.1, 1 / 1.1, (h, w)), .8, 1.3)) ; img = img + .30 * blur(np.clip(img - .42, 0, 1), 7, 16)
img *= 1 + .085 * blur(rng.standard_normal((h, 1)), 1.0, 0) / .5
img = blur(np.clip(img, 0, None), .8, 1.5) + np.abs(noise(.7, 14)) * .016
for y0, amp, n in ((54, .85, 9), (92, .26, 6), (752, .34, 7), (784, .16, 5), (668, .12, 4)):
    for _ in range(n):
        a, l = rng.uniform(-60, w), rng.uniform(50, 300); line = np.clip(1 - np.abs(yy - y0 - .004 * xx) / 2.2, 0, 1) * ((xx > a) & (xx < a + l)); img += line * amp * rng.uniform(.25, .9)
img *= 1 - .42 * np.clip(((xx - w / 2) / (w * .56)) ** 2 + ((yy - h / 2) / (h * .60)) ** 2, 0, 1.5) / 1.5
img = np.clip(img, 0, 1.2) ** .92 * .98

tint = np.repeat(img[..., None], 3, 2) * np.array([1.0, 1.0, .98])
bm = np.clip(blur(band.astype(float), 1.5, 2.2), 0, 1)[..., None]
tint = tint * (1 - bm) + img[..., None] * np.array([1.28, .70, .08]) * bm
out = Image.fromarray((np.clip(tint, 0, 1) * 255).astype(np.uint8)).resize((W, H), Image.LANCZOS)
a = np.asarray(out).astype(float); n = rng.gamma(2.2, 1 / 2.2, (H, W, 1)); a = a * (.70 + .30 * n) + np.abs(rng.normal(0, 5.5, (H, W, 1)))   # 최종 크기의 굵은 알갱이
out = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)); out.save(OUT); print("saved", OUT)
