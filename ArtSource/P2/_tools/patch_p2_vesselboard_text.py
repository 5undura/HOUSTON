"""현황판 글씨 (T_P2_VesselBoard_01 face 칸 (0,0)-(384,320)만 다시 그림, UV·모델 그대로).
2026-12-20: 글꼴을 긁은 손글씨(동해독도)로, 지워진 듯 거칠게. 값은 그대로 (SECTOR = 마지막 기록, 현재 위치 아님).
Run: python3 patch_p2_vesselboard_text.py [in.png] [out.png]   여러 번 돌려도 같은 결과"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw
import clue_fonts as C
HERE = os.path.dirname(os.path.abspath(__file__))
src = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P2/T_P2_VesselBoard_01.png"))
out = sys.argv[2] if len(sys.argv) > 2 else src
VESSELS = [("HX-01", "ARGO", "2041", "D-6", "LOST"), ("HX-03", "KESTREL", "2061", "B-5", "?"),
           ("HX-04", "MARLOW", "2051", "A-2", "LOST"), ("HX-07", "TALOS", "2051", "F-3", "LOST"),
           ("HX-09", "ORPHEUS", "2061", "C-7", "?"), ("HX-12", "WREN", "2031", "A-4", "?")]
CHALK = (232, 234, 218); DIM = (158, 166, 152); RED = (228, 70, 56); AMBER = (240, 176, 62); GREEN = (126, 224, 146)
full = Image.open(src).convert("RGBA")
rng = np.random.default_rng(12)
a = np.zeros((320, 384, 3), np.float32); a[:] = (28, 33, 31); a += rng.normal(0, 2.5, (320, 384, 1))
for _ in range(16):                                        # 손으로 문질러 지운 가로 자국
    y, x, w = rng.integers(60, 270), rng.integers(0, 300), rng.integers(50, 160); a[y:y + rng.integers(3, 9), x:x + w] += rng.uniform(3, 8)
im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)); d = C.WornDraw(im)
d.rectangle([0, 0, 383, 30], fill=(54, 62, 56))
d.text((9, 4), "UNRETURNED VESSELS", font=C.hand(27), fill=CHALK); d.text((322, 5), "B2-07", font=C.hand(23), fill=DIM)
cols = (24, 104, 208, 264, 326)
for x, h in zip(cols, ("ID", "NAME", "LOST", "SECTOR", "ST")): d.text((x, 34), h, font=C.hand(21), fill=DIM)
d.line([(6, 56), (377, 56)], fill=(96, 106, 98), width=2)
for i, (vid, name, year, sec, st) in enumerate(VESSELS):
    y = 60 + i * 36
    d.ellipse([8, y + 10, 18, y + 20], fill=(12, 14, 14))
    d.text((cols[0], y), vid, font=C.code(28), fill=CHALK); d.text((cols[1], y), name, font=C.hand(34), fill=CHALK)
    d.text((cols[2], y + 4), year, font=C.code(22), fill=CHALK); d.text((cols[3] + 4, y + 4), sec, font=C.code(22), fill=CHALK)
    d.text((cols[4], y - 2 if st == "?" else y + 4), st, font=C.hand(42 if st == "?" else 28), fill=AMBER if st == "?" else RED)
    if i < 5: d.line([(6, y + 35), (377, y + 35)], fill=(56, 64, 58), width=1)
# 우리 기체 모델 = HOUSTON (터미널 "기체 모델 입력" 답)
d.rectangle([0, 278, 383, 319], fill=(42, 56, 46)); d.line([(0, 278), (383, 278)], fill=(90, 120, 96), width=2)
d.text((9, 280), "운항 중", font=C.hand(23), fill=CHALK); d.text((9, 298), "우리 조종실 · 기체 모델", font=C.hand(21), fill=DIM)
d.text((196, 279), "HOUSTON", font=C.hand(46), fill=GREEN)
full.paste(im.convert("RGBA"), (0, 0)); full.save(out); print("saved", out)
