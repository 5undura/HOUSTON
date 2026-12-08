"""HOUSTON P1 외부 카메라 관측 사진 v02 (2026-12-08, 노션 "게임엔진 퍼즐 요소 정리" SEQ01 기준)
정답 잔해 = HX-12 WREN: 주황 띠 1줄, 직사각 태양 패널 2장, 접시 안테나 (P2 현황판·선반 도면과 같은 특징)
노션 요청: 지금보다 더 저화질·노이즈. → 160x90으로 그린 뒤 2배 확대(320x180, v01과 같은 크기) + 노이즈·줄무늬·색 번짐
선체 번호는 "HX-" 까지만 보이고 뒤는 긁혀 있음 → 외형 특징으로 식별해야 함 (HX-01 ARGO도 직사각 2장+접시지만 띠 없음)
Run: python3 build_p1_wreck_photo.py  → Assets/_Project/Textures/P1/T_P1_WreckObservation_02.png
"""
import os, math
import numpy as np
from PIL import Image, ImageDraw

W, H = 160, 90
rng = np.random.default_rng(1207)
SPACE = (8, 12, 20); HULL = (122, 130, 136); HULL_D = (70, 76, 82); EDGE = (170, 178, 182)
PANEL = (40, 64, 104); PANEL_L = (90, 120, 160); ORANGE = (224, 128, 40); TEXT = (110, 160, 190)

im = Image.new("RGB", (W, H), SPACE)
d = ImageDraw.Draw(im)
for _ in range(60):                                     # 별
    x, y = int(rng.integers(0, W)), int(rng.integers(0, H)); v = int(rng.integers(60, 200))
    d.point((x, y), fill=(v, v, min(255, v + 20)))

ang = math.radians(-14)                                 # 기울어진 선체
cx, cy = 80, 50
def rot(x, y):
    return (cx + x * math.cos(ang) - y * math.sin(ang), cy + x * math.sin(ang) + y * math.cos(ang))
def poly(pts, fill=None, outline=None):
    d.polygon([rot(x, y) for x, y in pts], fill=fill, outline=outline)

# 직사각 태양 패널 2장 (위 1장 온전, 아래 1장 반쯤 뜯김)
poly([(-30, -9), (-6, -9), (-6, -40), (-30, -40)], PANEL, PANEL_L)
for k in range(1, 4):
    a, b = rot(-30, -9 - k * 8), rot(-6, -9 - k * 8); d.line([a, b], fill=PANEL_L)
d.line([rot(-18, -9), rot(-18, -40)], fill=PANEL_L)
poly([(-30, 9), (-6, 9), (-6, 24), (-14, 31), (-24, 26), (-30, 33)], PANEL, PANEL_L)   # 찢긴 가장자리
d.line([rot(-18, 9), rot(-18, 28)], fill=PANEL_L)

# 선체 (캡슐형) + 엔진 + 기수
poly([(-58, -9), (44, -9), (54, -4), (54, 4), (44, 9), (-58, 9)], HULL, EDGE)
poly([(-58, 6), (44, 6), (48, 9), (-58, 9)], HULL_D)                                    # 아래 그림자
poly([(-68, -6), (-58, -6), (-58, 6), (-68, 6)], HULL_D, EDGE)                          # 엔진
poly([(54, -4), (66, 0), (54, 4)], HULL_D, EDGE)                                        # 기수
poly([(6, -9), (12, -9), (12, 9), (6, 9)], ORANGE)                                      # 주황 띠 1줄
# 깨진 구멍
poly([(22, -3), (30, -6), (34, 1), (26, 5)], (20, 20, 24))

# 접시 안테나 (위쪽 뒤편)
bx, by = rot(30, -9); tx, ty = rot(30, -22)
d.line([(bx, by), (tx, ty)], fill=EDGE)
d.arc([tx - 7, ty - 8, tx + 7, ty + 4], 190, 350, fill=EDGE, width=2)

# 선체 번호: "HX-" 까지만, 뒤는 긁힘
nx, ny = rot(-44, -5)
d.text((nx, ny - 1), "HX-", fill=(46, 50, 56))
for k in range(5):
    x0, y0 = rot(-31 + k * 1.5, -5); d.line([(x0, y0), (x0 + 3, y0 + 7)], fill=(150, 156, 160))

# 파편 몇 개
for _ in range(7):
    x, y = rng.uniform(10, 150), rng.uniform(10, 80); s = rng.uniform(1, 3)
    d.polygon([(x, y), (x + s, y + 1), (x + 1, y + s)], fill=(90, 96, 100))

# ── 저화질 처리: 노이즈, 가로 줄무늬, 색 번짐, 어두운 가장자리
a = np.asarray(im).astype(float)
a += rng.normal(0, 14, (H, W, 1)) + rng.normal(0, 6, (H, W, 3))
a[::2] *= 0.82
for y in rng.integers(0, H, 5):                                                         # 신호 끊김 줄
    a[y, :] = a[y, :] * 0.4 + rng.uniform(40, 90)
a[:, :, 0] = np.roll(a[:, :, 0], 1, axis=1)                                            # 색 번짐
yy, xx = np.mgrid[0:H, 0:W]
a *= (1 - 0.45 * np.clip(((xx - W / 2) / (W / 2)) ** 2 + ((yy - H / 2) / (H / 2)) ** 2, 0, 1.3) / 1.3)[..., None]
a = np.floor(np.clip(a, 0, 255) / 16) * 16
im = Image.fromarray(a.astype(np.uint8)).resize((W * 2, H * 2), Image.NEAREST)
d = ImageDraw.Draw(im)
d.text((8, 6), "OPTICAL  /  02", fill=TEXT)                                              # v01과 같은 위치의 표시
d.text((206, 162), "NO TRANSPONDER", fill=TEXT)
d.text((8, 162), "SIGNAL 23%", fill=(170, 120, 70))

here = os.path.dirname(os.path.abspath(__file__))
out = os.path.normpath(os.path.join(here, "../../../Assets/_Project/Textures/P1/T_P1_WreckObservation_02.png"))
im.convert("RGBA").save(out)
print("saved", out)
