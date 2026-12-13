"""P1 패널에 인쇄된 흐린 글자를 읽기 쉽게 조인다.
새로 그리지 않고 원래 글자의 번진 가장자리만 조여서 녹·때·잔무늬가 그대로 남는다. 수리 패널 초록 버튼 옆의 PWR만 POWER로 바꾼다.
원본 T_P1_*.png는 건드리지 않고 Resources/P1/PanelText/에 복사본을 만든다. 실행 중에 P1PanelText.cs가 바꿔 끼운다.
글자 위치는 build_p1_*.py의 A.text 값과 같다 (128px 기준 → 4배).
Run: python build_p1_panel_text.py [저장할 폴더]
"""
import os, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.environ.get("HOUSTON_REPO") or os.path.abspath(os.path.join(HERE, "..", "..", ".."))
TEX = os.path.join(REPO, "Assets", "_Project", "Textures", "P1")
RES = os.path.join(REPO, "Assets", "_Project", "Resources", "P1")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(RES, "PanelText")

AMOUNT, SIGMA = 1.6, 2.6            # 조이는 세기, 번진 폭(px)
DARKER, BRIGHTER = -0.5, 0.45       # 한계: 글자 둘레가 까맣게 뜨거나 하얗게 튀지 않게
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], float) / 16 - 0.47


def blur(x, s):
    if x.ndim == 3: return np.stack([blur(x[..., i], s) for i in range(x.shape[2])], -1)
    r = int(3 * s) + 1; k = np.exp(-np.arange(-r, r + 1) ** 2 / (2 * s * s)); k /= k.sum()
    p = np.pad(x, r, mode="edge")
    for ax in (0, 1): p = np.apply_along_axis(lambda v: np.convolve(v, k, "valid"), ax, p)
    return p


def feather(h, w, n=5):
    y = np.minimum(np.arange(h) + 1, np.arange(h)[::-1] + 1) / n; x = np.minimum(np.arange(w) + 1, np.arange(w)[::-1] + 1) / n
    return np.clip(np.minimum(y[:, None], x[None]), 0, 1)[..., None]


def quant(p, x0, y0):
    """psxify_textures.py와 같은 15비트 색 + 4x4 디더"""
    yy, xx = np.mgrid[y0:y0 + p.shape[0], x0:x0 + p.shape[1]]
    return np.clip(np.floor(np.clip(p + BAYER[yy % 4, xx % 4][..., None] * 8, 0, 255) / 8) * 8 + 4, 0, 255)


def box(cell, fx, fy, s, pad=6):
    """A.text(cell, fx, fy, s)가 그려진 자리 (512px)"""
    x0, y0, x1, y1 = cell; x = (x0 + int(fx * (x1 - x0))) * 4; y = (y0 + int(fy * (y1 - y0))) * 4
    return max(0, x - pad), max(0, y - pad), min(512, x + (4 * len(s) - 1) * 4 + pad), min(512, y + 20 + pad)


def boxes():
    b = {}
    F = (0, 0, 96, 96); X = lambda x: (x + .75) / 1.5; Y = lambda y: (.75 - y) / 1.5
    b["T_P1_RepairPanel_02"] = [(20, 258, 128, 296), box(F, X(-.62), Y(-.412), "FUSE"), box(F, X(.17), Y(.158), "POWER"),
                                (162, 384, 254, 424), (256, 384, 304, 472), (304, 384, 406, 414)] + \
                               [box(F, X(s) - .016, Y(-.352), "1") for s in (.17, .31, .45, .59)]
    D = (0, 0, 128, 40); U = (0, 40, 128, 90); X8 = lambda x: (x + .8) / 1.6
    b["T_P1_NavConsole_01"] = [box(D, X8(-.475), .83, "NAV", 5), (400, 100, 486, 142), box(U, X8(-.54), .014 / .62, "POSITION"), (256, 360, 512, 424)]
    F = (0, 0, 96, 84); Yc = lambda y: (.65 - y) / 1.3
    b["T_P1_CameraPanel_01"] = [box(F, X(-.70), Yc(-.34), "CAM"), box(F, X(.10), Yc(-.02), "SCAN"), (384, 192, 512, 256)]
    X9 = lambda x: (x + .85) / 1.7; Yd = lambda y: (.25 - y) / .5
    b["T_P1_SystemPC_01"] = [box(D, X9(.27), Yd(z + .031), l) for l, z in (("PWR", .14), ("COMM", .05), ("CAM", -.04), ("MOVE", -.13))] + \
                            [box(D, X9(.495), Yd(-.142), "REBOOT"), (242, 196, 364, 242), (256, 320, 512, 384)]
    return b


def tighten(a, o, b):
    """밝기만 조인다 (색과 잔무늬는 그대로)"""
    x0, y0, x1, y1 = b; p = 12
    X0, Y0, X1, Y1 = max(0, x0 - p), max(0, y0 - p), min(512, x1 + p), min(512, y1 + p)
    R = o[Y0:Y1, X0:X1].astype(float); lum = R.mean(2); l = blur(lum, .7)
    out = R * (1 + np.clip(AMOUNT * (l - blur(lum, SIGMA)) / np.maximum(l, 28), DARKER, BRIGHTER))[..., None]
    f = np.zeros(l.shape + (1,)); f[y0 - Y0:y1 - Y0, x0 - X0:x1 - X0] = feather(y1 - y0, x1 - x0)
    cur = a[Y0:Y1, X0:X1].astype(float)
    new = quant(cur * (1 - f) + out * f, X0, Y0)
    a[Y0:Y1, X0:X1] = np.where(f > 0, new, cur)


POWER = ("110.111.10001.111.110",      # 3x5 글꼴. W만 5칸 (작게 찍으면 3칸 W는 N처럼 보인다)
         "101.101.10001.100.101",
         "110.101.10101.110.110",
         "100.101.10101.100.101",
         "100.111.01010.111.101")


def power_label(a):
    """초록 버튼 옆 PWR → POWER. 원래 텍스처와 같은 3x5 글꼴을 조금 작게, 비슷하게 번지게 찍는다. 모니터 테두리 앞까지만 쓴다."""
    x0, y0, x1, y1 = 136, 4, 212, 40
    R = a[y0:y1, x0:x1].astype(float); src = a[y0:y1, x0 + 78:x1 + 78].astype(float)   # 옆의 글자 없는 판
    m = np.clip((blur(R.mean(2), 1) - blur(src.mean(2), 1) - 6) / 10, 0, 1); m[:, 54:] = 0
    for _ in range(4):
        p = np.pad(m, 1); m = np.maximum.reduce([p[1:-1, 1:-1], p[:-2, 1:-1], p[2:, 1:-1], p[1:-1, :-2], p[1:-1, 2:]])
    m = np.minimum(blur(m, 1.5)[..., None], feather(*m.shape, 4)); base = R * (1 - m) + src * m
    W, H = 62, 16
    cells = np.array([[float(v == "1") for v in row] for row in POWER])
    big = np.kron(cells, np.ones((18, 13)))                                             # 줄이면 글자 한 칸이 약 3.1 x 3.2 px. 배선판 테두리 위쪽 칸 높이에 맞춘다
    big = blur(np.pad(big, 6), 2.6)
    cov = np.asarray(Image.fromarray((big * 255).astype(np.uint8)).resize((W + 3, H + 3), Image.BOX), float) / 255
    cov = np.clip((cov - .22) / .6, 0, 1)
    c = np.zeros(m.shape[:2]); oy, ox = 7, 11; c[oy:oy + cov.shape[0], ox:ox + cov.shape[1]] = cov
    halo = np.clip(blur(c, 2.0) * .4, 0, .25)[..., None]; c = c[..., None]
    shade = blur(base.mean(2), 6); shade = (shade / shade.mean())[..., None]
    paint = np.array([216, 199, 165.]) * (1 + .6 * (shade - 1)) + (src - blur(src, 2)) * 1.6
    a[y0:y1, x0:x1] = quant(base * (1 - halo) * (1 - c) + paint * c, x0, y0)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for n, bs in boxes().items():
        o = np.asarray(Image.open(os.path.join(TEX, n + ".png")).convert("RGB")).copy(); a = o.copy()
        for b in bs: tighten(a, o, b)
        if n == "T_P1_RepairPanel_02": power_label(a)
        Image.fromarray(a.astype(np.uint8)).save(os.path.join(OUT, n + "_Text.png"))
