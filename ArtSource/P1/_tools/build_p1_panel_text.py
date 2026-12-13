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
    b["T_P1_NavConsole_01"] = [box(D, X8(-.475), .83, "NAV", 5), box(U, X8(-.54), .014 / .62, "POSITION")]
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


# 버튼 글자: 3x5 글꼴, N·W·S만 폭을 넓힌다 (3칸 N·W는 서로 비슷해 보인다)
GLYPH = {
    "0": "111.101.101.101.111", "1": "010.110.010.010.111", "2": "111.001.111.100.111", "3": "111.001.011.001.111",
    "4": "101.101.111.001.001", "5": "111.100.111.001.111", "6": "111.100.111.101.111", "7": "111.001.010.010.010",
    "8": "111.101.111.101.111", "9": "111.101.111.001.111", "C": "111.100.100.100.111", "E": "111.100.110.100.111",
    "N": "10001.11001.10101.10011.10001", "W": "10001.10001.10101.11011.10001", "S": "1111.1000.1111.0001.1111",
    "A": "010.101.111.101.101", "G": "1111.1000.1011.1001.1111", "O": "1111.1001.1001.1001.1111", "T": "111.010.010.010.010", "U": "101.101.101.101.111",
    "B": "1110.1001.1110.1001.1110", "D": "1110.1001.1001.1001.1110", "F": "111.100.110.100.100", "I": "111.010.010.010.111",
    "M": "10001.11011.10101.10001.10001", "P": "1110.1001.1110.1000.1000", "R": "1110.1001.1110.1010.1001",
    "V": "101.101.101.101.010", "Y": "101.101.010.010.010", "-": "00.00.11.00.00",
}


def word(text, cw, ch, soft=.75):
    """글자를 칸 크기 cw x ch px로 찍은 0~1 그림. POWER와 같은 정도로 번진다."""
    rows = [[], [], [], [], []]
    for n, c in enumerate(text):
        for r, row in enumerate(GLYPH[c].split(".")):
            rows[r] += ([0.] if n else []) + [float(v) for v in row]
    g = np.array(rows); K = 4
    big = np.kron(g, np.ones((int(round(ch * K)), int(round(cw * K)))))
    pad = 2 * K; big = blur(np.pad(big, pad), soft * K)
    h, w = big.shape[0] // K, big.shape[1] // K
    c = np.asarray(Image.fromarray((big * 255).astype(np.uint8)).resize((w, h), Image.BOX), float) / 255
    return np.clip((c - .22) / .6, 0, 1)


def restamp(a, o, rect, text, cw, ch, edge=3, ink=(44, 36, 30)):
    """어두운 글자가 찍힌 밝은 판: 흐린 글자를 주변 바탕으로 메우고 같은 자리에 또렷하게 다시 찍는다."""
    x0, y0, x1, y1 = rect; R = o[y0:y1, x0:x1].astype(float); h, w = R.shape[:2]
    L = blur(R.mean(2), .8); m = (L < np.percentile(L[edge:-edge, edge:-edge], 85) * .86).astype(float)
    m[:edge] = m[-edge:] = 0; m[:, :edge] = m[:, -edge:] = 0
    for _ in range(2):
        p = np.pad(m, 1); m = np.maximum.reduce([p[1:-1, 1:-1], p[:-2, 1:-1], p[2:, 1:-1], p[1:-1, :-2], p[1:-1, 2:]])
    k = 1 - m; k[:edge] = k[-edge:] = 0; k[:, :edge] = k[:, -edge:] = 0          # 테두리 그늘은 메우는 데 쓰지 않는다
    wgt = blur(k, 4.0)[..., None]; plain = blur(R * k[..., None], 4.0) / np.maximum(wgt, 1e-3)
    med = np.median(R[k > 0], axis=0); t = np.clip(wgt * 4, 0, 1); plain = plain * t + med * (1 - t)
    hf = (R - blur(R, 2.0))[k > 0]; rng = np.random.default_rng(x0 * 7 + y0)
    grain = blur(hf[rng.integers(0, len(hf), (h, w))], .6) * 1.2
    s = np.clip(blur(m, .9), 0, 1)[..., None]; base = R * (1 - s) + (plain + grain) * s
    g = word(text, cw, ch); gh, gw = g.shape; c = np.zeros((h, w)); oy, ox = (h - gh) // 2, (w - gw) // 2
    c[oy:oy + gh, ox:ox + gw] = g; c = c[..., None] * .94
    shade = blur(base.mean(2), 5); shade = (shade / shade.mean())[..., None]
    a[y0:y1, x0:x1] = quant(base * (1 - c) + (np.array(ink, float) * shade + grain) * c, x0, y0)


def nav_keys(a, o):
    """1번(항법) 패널: 숫자·방향 버튼과 표시등 이름표. 가운데 전진 버튼은 move_atlas의 GO를 쓴다."""
    for i, k in enumerate("1234567890CENSWE"):
        x, y = 256 + 32 * (i % 8), 360 + 32 * (i // 8)
        restamp(a, o, (x, y, x + 32, y + 32), k, 3.9, 4.2)
    status_plate(a, o)


def status_plate(a, o):
    """표시등 아래 이름표 MOVE → STATUS. 그 자리는 누르는 버튼이 아니라 조종 상태 표시등이라 헷갈린다.
    원래 글자가 판 위쪽 테두리까지 번져 있어서 안쪽을 깨끗한 판 색으로 통째로 메운다."""
    x0, y0, x1, y1 = 400, 100, 486, 142; R = o[y0:y1, x0:x1].astype(float); h, w = R.shape[:2]
    clean = o[126:132, 412:470].astype(float)                          # 글자 아래 깨끗한 줄
    m = np.zeros((h, w)); m[8:35, 7:76] = 1; m = np.clip(blur(m, 1.0), 0, 1)[..., None]
    rim = np.zeros((h, w)); rim[6:37, 5:78] = 1; rim = np.clip(blur(rim, 1.1), 0, 1)[..., None]
    rng = np.random.default_rng(5); hf = (clean - blur(clean, 1.5)).reshape(-1, 3)
    grain = blur(hf[rng.integers(0, len(hf), (h, w))], .6) * 1.5
    plain = np.median(clean.reshape(-1, 3), axis=0) * .94 + grain + blur(rng.standard_normal((h, w)), 5)[..., None] * 60
    base = R * (1 - rim) + np.array([58, 47, 39.]) * rim; base = base * (1 - m) + plain * m
    g = word("STATUS", 2.6, 3.4); gh, gw = g.shape; c = np.zeros((h, w)); oy, ox = 21 - gh // 2, 41 - gw // 2
    c[oy:oy + gh, ox:ox + gw] = g; c = c[..., None] * .94
    a[y0:y1, x0:x1] = quant(base * (1 - c) + (np.array([44, 36, 30.]) + grain) * c, x0, y0)


def move_atlas(a, o):
    """전진 버튼용: 같은 그림에서 N 칸만 GO (버튼이 N 버튼을 복사한 것이라 같은 자리를 쓴다)"""
    b = a.copy(); restamp(b, o, (384, 392, 416, 424), "GO", 2.9, 4.2)
    return b


PAINT = (216, 199, 165)


def relight(a, o, rect, cov, paint=PAINT, thr=14, at=None):
    """어두운 판에 밝은 글자: 흐린 글자를 둘레 바탕으로 메우고, 원래 글자가 있던 가운데에 cov(0~1 그림)를 찍는다."""
    x0, y0, x1, y1 = rect; P = 14                                             # 둘레까지 봐야 바탕색을 안다
    X0, Y0, X1, Y1 = max(0, x0 - P), max(0, y0 - P), min(512, x1 + P), min(512, y1 + P)
    R = o[Y0:Y1, X0:X1].astype(float); h, w = R.shape[:2]; L = blur(R.mean(2), .8)
    inside = np.zeros((h, w)); inside[y0 - Y0:y1 - Y0, x0 - X0:x1 - X0] = 1
    ref = np.percentile(L[inside > 0], 35); m = (L > ref + thr) * inside
    ys, xs = np.nonzero(m); cy, cx = (np.percentile(ys, 2) + np.percentile(ys, 98)) / 2, (np.percentile(xs, 2) + np.percentile(xs, 98)) / 2
    if at: cx, cy = at[0] - X0, at[1] - Y0
    for _ in range(3):
        p = np.pad(m, 1); m = np.maximum.reduce([p[1:-1, 1:-1], p[:-2, 1:-1], p[2:, 1:-1], p[1:-1, :-2], p[1:-1, 2:]])
    m = m * inside; k = (1 - m) * inside
    wgt = blur(k, 3.5)[..., None]; med = np.median(R[k > 0], axis=0)
    plain = blur(R * k[..., None], 3.5) / np.maximum(wgt, 1e-3); t = np.clip(wgt * 5, 0, 1); plain = plain * t + med * (1 - t)
    hf = np.clip((R - blur(R, 2.0))[k > 0], -9, 9); rng = np.random.default_rng(x0 * 7 + y0)
    grain = blur(hf[rng.integers(0, len(hf), (h, w))], .6) * 1.3
    f = np.clip(blur(m, .9), 0, 1)[..., None] * inside[..., None]; base = R * (1 - f) + (plain + grain) * f
    gh, gw = cov.shape; oy, ox = int(round(cy - gh / 2)), int(round(cx - gw / 2)); oy, ox = max(0, oy), max(0, ox)
    c = np.zeros((h, w)); c[oy:oy + gh, ox:ox + gw] = cov[:h - oy, :w - ox]
    halo = np.clip(blur(c, 2.0) * .4, 0, .25)[..., None]; c = c[..., None] * .94
    col = np.array(paint, float) + grain * 1.6 + blur(rng.standard_normal((h, w)), 3)[..., None] * 60
    out = quant(base * (1 - halo) * (1 - c) + col * c, X0, Y0)
    ch = ((f + c + halo) > .02); cur = a[Y0:Y1, X0:X1].astype(float); a[Y0:Y1, X0:X1] = np.where(ch, out, cur)


def icon(w, h, on, off):
    """사각형으로 된 그림 (흰 부분 on, 파낸 부분 off; 칸 안의 0~1 위치)"""
    K = 8; g = np.zeros((h * K, w * K))
    for v, rs in ((1., on), (0., off)):
        for x0, y0, x1, y1 in rs: g[int(y0 * h * K):int(y1 * h * K), int(x0 * w * K):int(x1 * w * K)] = v
    c = np.asarray(Image.fromarray((blur(g, .7 * K) * 255).astype(np.uint8)).resize((w, h), Image.BOX), float) / 255
    return np.clip((c - .22) / .6, 0, 1)


def off_plate(a, o):
    """스위치 판의 OFF: 번진 글자가 판 아래 그늘과 한 덩어리라, 위쪽 ON 자리의 깨끗한 판을 옮겨 깔고 다시 찍는다."""
    x0, y0, x1, y1 = 258, 444, 302, 470; h, w = y1 - y0, x1 - x0
    top = o[412:418, x0:x1].astype(float); flat = np.repeat(top.mean(0, keepdims=True), h, 0); flat = blur(flat, 3)
    rng = np.random.default_rng(9); hf = (top - blur(top, 1.5)).reshape(-1, 3); grain = blur(hf[rng.integers(0, len(hf), (h, w))], .6) * 1.5
    m = np.zeros((h, w)); m[3:-2, 2:-2] = 1; m = np.clip(blur(m, 1.4), 0, 1)[..., None]
    base = o[y0:y1, x0:x1].astype(float) * (1 - m) + (flat * .92 + grain) * m
    g = word("OFF", 2.8, 3.5); gh, gw = g.shape; c = np.zeros((h, w)); oy, ox = (h - gh) // 2, (w - gw) // 2
    c[oy:oy + gh, ox:ox + gw] = g; c = c[..., None] * .94
    a[y0:y1, x0:x1] = quant(base * (1 - c) + (np.array([44, 36, 30.]) + grain) * c, x0, y0)


def labels(n, a, o):
    """나머지 글자 전부 (2·3·4번 패널과 1번의 NAV·POSITION)"""
    B = boxes()[n]
    if n == "T_P1_NavConsole_01":
        relight(a, o, B[0], word("NAV", 3.5, 4)); relight(a, o, B[1], word("POSITION", 3.4, 4))
    if n == "T_P1_CameraPanel_01":
        relight(a, o, B[0], word("CAM", 3.5, 4)); relight(a, o, B[1], word("SCAN", 3.3, 4))
        W = (236, 230, 216)
        relight(a, o, (396, 195, 436, 221), icon(64, 32, [(.30, .30, .70, .80), (.37, .16, .51, .32)], [(.43, .42, .57, .68)]), W, 40, (416, 208))
        relight(a, o, (462, 195, 498, 222), icon(64, 32, [(.33, .16, .67, .28), (.38, .36, .62, .86)], [(.455, .44, .485, .76), (.515, .44, .545, .76)]), W, 40, (480, 208))
    if n == "T_P1_SystemPC_01":
        relight(a, o, B[0], word("PWR", 3.2, 4), at=(362, 31))                  # 아래 줄들과 왼쪽을 맞춘다
        for b, t, w in zip(B[1:], ("COMM", "CAM", "MOVE", "REBOOT"), (3.0, 3.4, 3.3, 3.3)): relight(a, o, b, word(t, w, 4))
        restamp(a, o, (254, 203, 354, 231), "SYSTEM", 3.3, 4)
        for i, k in enumerate("1234567890CE"):
            x, y = 256 + 32 * (i % 8), 320 + 32 * (i // 8); restamp(a, o, (x, y, x + 32, y + 32), k, 3.9, 4.2)
    if n == "T_P1_RepairPanel_02":
        relight(a, o, (22, 262, 122, 292), word("DANGER", 3.2, 4), (236, 218, 194), 40, (73, 277))
        relight(a, o, B[1], word("FUSE", 3.6, 4)); relight(a, o, B[2], word("POWER", 3.3, 4))
        for b, t in zip(B[6:], "1234"): relight(a, o, b, word(t, 3.9, 4))
        restamp(a, o, (162, 387, 252, 418), "R-3", 4.0, 4.2)
        restamp(a, o, (258, 385, 302, 410), "ON", 3.1, 3.8)
        off_plate(a, o)
        for i in range(5): restamp(a, o, (304 + 20 * i, 385, 324 + 20 * i, 413), str(i + 1), 3.6, 3.9, edge=2)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for n, bs in boxes().items():
        o = np.asarray(Image.open(os.path.join(TEX, n + ".png")).convert("RGB")).copy(); a = o.copy()
        for b in bs: tighten(a, o, b)
        labels(n, a, o)
        if n == "T_P1_RepairPanel_02": power_label(a)
        if n == "T_P1_NavConsole_01":
            nav_keys(a, o); Image.fromarray(move_atlas(a, o).astype(np.uint8)).save(os.path.join(OUT, "T_P1_NavConsole_01_Move.png"))
        Image.fromarray(a.astype(np.uint8)).save(os.path.join(OUT, n + "_Text.png"))
