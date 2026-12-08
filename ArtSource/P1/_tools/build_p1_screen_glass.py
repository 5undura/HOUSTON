"""P1 조종석 모니터 유리·주사선 텍스처 (2026-12-09).
화면이 '검은 판 + 선명한 글자'라 붙여 넣은 듯 보여서, 꺼진 CRT 유리(가장자리 어둡게, 비스듬한 반사, 잡티)와 주사선을 만든다.
Run: python3 build_p1_screen_glass.py  →  Assets/_Project/Resources/P1/T_P1_ScreenGlass_01.png, T_P1_Scanlines_01.png
"""
import os
import numpy as np
from PIL import Image

here = os.path.dirname(os.path.abspath(__file__))
out = os.path.normpath(os.path.join(here, "../../../Assets/_Project/Resources/P1"))
rng = np.random.default_rng(21)
S = 128
y, x = np.mgrid[0:S, 0:S] / (S - 1) * 2 - 1
r = np.sqrt((x * 0.92) ** 2 + (y * 1.0) ** 2)
vign = np.clip(1.15 - r ** 2.2 * 0.75, 0.25, 1)                  # 볼록 유리: 가운데 밝고 모서리 어둡다
refl = np.exp(-((x + y * 0.8 + 0.55) ** 2) / 0.02) * 0.35 * np.clip(1 - r, 0, 1)   # 비스듬한 반사 줄
base = np.array([0.05, 0.11, 0.075])                              # 꺼진 초록 형광면
rgb = base[None, None] * vign[..., None] + refl[..., None] * np.array([0.5, 0.6, 0.55])
rgb += rng.standard_normal((S, S, 1)) * 0.012
rgb[::2] *= 0.82                                                  # 유리에도 희미한 주사선
BAYER = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16 - 0.47)
a = rgb * 255 + BAYER[np.arange(S)[:, None] % 4, np.arange(S)[None] % 4][..., None] * 8
a = np.floor(np.clip(a, 0, 255) / 8) * 8 + 4
Image.fromarray(a.astype(np.uint8)).save(os.path.join(out, "T_P1_ScreenGlass_01.png"))

# 주사선: 4px 반복, 1줄 어둡게 (글자 위에 덮는다)
sl = np.zeros((4, 4, 4), np.uint8)
sl[0, :, 3] = 120; sl[1, :, 3] = 40
Image.fromarray(sl, "RGBA").save(os.path.join(out, "T_P1_Scanlines_01.png"))
print("ok")
