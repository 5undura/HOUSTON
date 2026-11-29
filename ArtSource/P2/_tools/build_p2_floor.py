"""HOUSTON P2 벙커 바닥 텍스처 (T_P2_Floor_04, 2026-11-29)
Blender 없이 numpy + PIL 로 바로 실행:  python3 build_p2_floor.py
- 512px = 4m x 4m (바닥판 1m x 1m 16장). 가장자리가 이어지게(타일링) 만든다.
- 판마다 명암 차이, 이음매 홈 + 모서리 밝은 턱, 리벳, 이음매에 낀 때, 얼룩·물자국·녹, 긁힘, 발자국 길 마모.
- 결과: Assets/_Project/Textures/P2/T_P2_Floor_04.png
"""
import os
import numpy as np
from PIL import Image

N = 512          # 픽셀
PLATES = 4       # 한 변의 판 개수 (4m)
P = N // PLATES  # 판 하나 128px
rng = np.random.default_rng(2217)

yy, xx = np.mgrid[0:N, 0:N].astype(float)


def vnoise(cells, seed, octaves=4, gain=0.5):
    """가장자리가 이어지는 value noise (0~1)."""
    out = np.zeros((N, N)); amp = 1.0; tot = 0.0
    r = np.random.default_rng(seed)
    for o in range(octaves):
        c = cells * (2 ** o)
        g = r.random((c, c))
        fx = xx / N * c; fy = yy / N * c
        x0 = np.floor(fx).astype(int); y0 = np.floor(fy).astype(int)
        tx = fx - x0; ty = fy - y0
        tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty)
        x1 = (x0 + 1) % c; y1 = (y0 + 1) % c; x0 %= c; y0 %= c
        v = (g[y0, x0] * (1 - tx) + g[y0, x1] * tx) * (1 - ty) + (g[y1, x0] * (1 - tx) + g[y1, x1] * tx) * ty
        out += v * amp; tot += amp; amp *= gain
    return out / tot


def wrapdist(ax, ay, bx, by):
    dx = np.abs(ax - bx); dx = np.minimum(dx, N - dx)
    dy = np.abs(ay - by); dy = np.minimum(dy, N - dy)
    return np.sqrt(dx * dx + dy * dy)


# ── 바탕: 차가운 회색 콘크리트/강판 (벽의 청록 톤과 어울리게 살짝 녹색기)
base = np.array([92, 96, 92], float)
L = np.ones((N, N))

# 판마다 명암·색 차이
px = (xx // P).astype(int); py = (yy // P).astype(int)
plate_tone = rng.uniform(0.90, 1.05, (PLATES, PLATES))
plate_warm = rng.uniform(-6, 6, (PLATES, PLATES))
L *= plate_tone[py, px]
# 판 안에서 한쪽으로 기우는 명암 (판이 살짝 휜 느낌)
gdir = rng.uniform(0, 2 * np.pi, (PLATES, PLATES))
lx = (xx % P) / P - 0.5; ly = (yy % P) / P - 0.5
L *= 1 + 0.10 * (np.cos(gdir[py, px]) * lx + np.sin(gdir[py, px]) * ly)

# 큰 얼룩 명암 + 잔결
L *= 0.80 + 0.40 * vnoise(4, 1, 4)
L *= 0.92 + 0.16 * vnoise(32, 2, 3)

# ── 이음매: 홈(어둡게) + 위·왼쪽 모서리 밝은 턱
sx = xx % P; sy = yy % P
seam = (sx < 2) | (sy < 2)
lip = ((sx >= 2) & (sx < 4)) | ((sy >= 2) & (sy < 4))
shade = ((sx >= P - 2)) | ((sy >= P - 2))
L = np.where(seam, L * 0.38, L)
L = np.where(lip & ~seam, L * 1.16, L)
L = np.where(shade & ~seam, L * 0.82, L)

# 이음매 가까이에 낀 때 (홈에서 멀어질수록 옅어짐)
dseam = np.minimum(np.minimum(sx, P - sx), np.minimum(sy, P - sy))
seam_grime = np.clip(1 - dseam / 14.0, 0, 1) ** 2 * (0.5 + 0.5 * vnoise(16, 3, 3))
L *= 1 - 0.35 * seam_grime

# ── 리벳: 판 모서리 4곳
riv = np.zeros((N, N), bool); riv_hi = np.zeros((N, N), bool)
for cx in range(PLATES):
    for cy in range(PLATES):
        for ox, oy in ((9, 9), (P - 10, 9), (9, P - 10), (P - 10, P - 10)):
            X = cx * P + ox; Y = cy * P + oy
            d = wrapdist(xx, yy, X, Y)
            riv |= d < 3.2
            riv_hi |= (d < 2.0) & (xx - X < 0.5) & (yy - Y < 0.5)
L = np.where(riv, L * 0.70, L)
L = np.where(riv_hi, L * 1.25, L)

# ── 발자국 길 마모: 가운데를 가로지르는 밝고 매끈한 띠 (반복이 덜 보이게 굽힘)
wear_path = np.abs(((yy + 40 * np.sin(xx / N * 2 * np.pi)) % N) - N * 0.55)
wear = np.clip(1 - wear_path / 90.0, 0, 1) * (0.5 + 0.5 * vnoise(8, 4, 3))
L *= 1 + 0.10 * wear

rgb = base[None, None, :] * L[..., None]
rgb[..., 0] += plate_warm[py, px]

# ── 때: 넓은 어두운 얼룩 (갈색기)
dirt = np.clip((vnoise(6, 5, 5) - 0.45) * 3.0, 0, 1)
dirt_col = np.array([58, 52, 44], float)
rgb = rgb * (1 - 0.55 * dirt[..., None]) + dirt_col * (0.55 * dirt[..., None]) * 0.6

# 물자국 링 (마른 웅덩이 테두리)
for i in range(3):
    X, Y = rng.uniform(0, N, 2); R = rng.uniform(18, 40)
    d = wrapdist(xx, yy, X, Y) + 6 * (vnoise(16, 30 + i, 2) - 0.5)
    inside = np.clip(1 - d / R, 0, 1)
    ring = np.exp(-((d - R) / 4.0) ** 2) * (0.4 + 0.6 * vnoise(16, 40 + i, 2))
    rgb *= (1 - 0.08 * inside[..., None] - 0.09 * ring[..., None])

# 녹물 얼룩 (리벳·모서리 근처 몇 군데)
rust = np.zeros((N, N))
for i in range(10):
    cx, cy = rng.integers(0, PLATES, 2)
    X = cx * P + rng.choice([9, P - 10]); Y = cy * P + rng.choice([9, P - 10])
    ang = rng.uniform(0, 2 * np.pi)
    dx = xx - X; dy = yy - Y
    dx = (dx + N / 2) % N - N / 2; dy = (dy + N / 2) % N - N / 2
    u = dx * np.cos(ang) + dy * np.sin(ang); v = -dx * np.sin(ang) + dy * np.cos(ang)
    blob = np.exp(-(u / rng.uniform(14, 26)) ** 2 - (v / rng.uniform(5, 9)) ** 2)
    rust = np.maximum(rust, blob * (0.6 + 0.4 * vnoise(32, 50 + i, 2)))
rust_col = np.array([96, 62, 38], float)
rgb = rgb * (1 - 0.75 * rust[..., None]) + rust_col * 0.75 * rust[..., None]

# 기름 얼룩 (진하고 가장자리가 흐린 점 2개)
for i in range(2):
    X, Y = rng.uniform(0, N, 2)
    d = wrapdist(xx, yy, X, Y) + 8 * (vnoise(8, 70 + i, 3) - 0.5)
    oil = np.clip(1 - d / rng.uniform(20, 32), 0, 1) ** 0.7
    rgb *= (1 - 0.45 * oil[..., None])

# ── 긁힘: 짧은 밝은 선 + 어두운 선
img = rgb
for i in range(70):
    X, Y = rng.uniform(0, N, 2); ang = rng.normal(0.35, 0.5); ln = rng.uniform(8, 40)
    bright = rng.random() < 0.6
    for t in np.linspace(0, ln, int(ln * 1.5)):
        x = int(X + t * np.cos(ang)) % N; y = int(Y + t * np.sin(ang)) % N
        img[y, x] *= (1.22 if bright else 0.78)

# 먼지 알갱이
spk = rng.random((N, N))
img = np.where((spk < 0.012)[..., None], img * 0.72, img)
img = np.where((spk > 0.992)[..., None], img * 1.15, img)

# PS1 느낌: 4x4 Bayer 디더 + 채널당 5비트
BAY = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], float) / 15.0 - 0.5)
img = img + BAY[(yy % 4).astype(int), (xx % 4).astype(int)][..., None] * 6
img = np.clip(img, 0, 255)
img = np.floor(img / 8) * 8 + 4

here = os.path.dirname(os.path.abspath(__file__))
out = os.path.normpath(os.path.join(here, '../../../Assets/_Project/Textures/P2/T_P2_Floor_04.png'))
Image.fromarray(np.clip(img, 0, 255).astype(np.uint8), 'RGB').save(out)
print('saved', out)
