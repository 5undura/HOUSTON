"""현황판 글씨 다시 쓰기 (2026-12-20 사용자: "WREN 이름 써져 있는 단서 어디 갔냐" → 판은 있는데 3x5 글씨가 흐려 안 읽힘).
T_P2_VesselBoard_01.png의 face 칸(0,0)-(384,320)만 Galmuri 도트 글씨로 다시 그린다. UV·모델은 그대로.
Run: python3 patch_p2_vesselboard_text.py [in.png] [out.png]"""
import os, sys
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__))
GAL = os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Resources/P1/Fonts/GalmuriMono11.ttf"))
src = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P2/T_P2_VesselBoard_01.png"))
out = sys.argv[2] if len(sys.argv) > 2 else src
VESSELS = [("HX-01", "ARGO", "2041", "D-6", "LOST"), ("HX-03", "KESTREL", "2061", "B-5", "?"),
           ("HX-04", "MARLOW", "2051", "A-2", "LOST"), ("HX-07", "TALOS", "2051", "F-3", "LOST"),
           ("HX-09", "ORPHEUS", "2061", "C-7", "?"), ("HX-12", "WREN", "2031", "A-4", "?")]   # build_p2_puzzle.py와 같은 값
BOARD = (30, 36, 34); CHALK = (226, 230, 214); DIM = (130, 140, 128); RED = (226, 84, 70); AMBER = (238, 178, 70)
im = Image.open(src).convert("RGBA"); d = ImageDraw.Draw(im); d.fontmode = "1"
f12, f24 = ImageFont.truetype(GAL, 12), ImageFont.truetype(GAL, 24)
d.rectangle([0, 0, 383, 319], fill=BOARD + (255,))
d.rectangle([0, 0, 383, 30], fill=(56, 64, 58, 255))
d.text((10, 8), "UNRETURNED VESSELS", font=f12, fill=CHALK); d.text((322, 8), "B2-07", font=f12, fill=DIM)
cols = (28, 100, 200, 262, 334)
for x, h in zip(cols, ("ID", "NAME", "LOST", "SECTOR", "ST")): d.text((x, 38), h, font=f12, fill=DIM)
d.line([(6, 56), (377, 56)], fill=(90, 100, 92), width=2)
for i, (vid, name, year, sec, st) in enumerate(VESSELS):
    y = 62 + i * 36
    d.ellipse([8, y + 8, 18, y + 18], fill=(14, 16, 16))
    d.text((cols[0], y + 2), vid, font=f24, fill=CHALK)
    d.text((cols[1], y + 2), name, font=f24 if len(name) <= 7 else f12, fill=CHALK)
    d.text((cols[2], y + 6), year, font=f12, fill=CHALK); d.text((cols[3], y + 6), sec, font=f12, fill=CHALK)
    d.text((cols[4], y + (0 if st == "?" else 6)), st, font=f24 if st == "?" else f12, fill=AMBER if st == "?" else RED)
    if i < len(VESSELS) - 1: d.line([(6, y + 33), (377, y + 33)], fill=(54, 62, 56), width=1)
# 2026-12-20 사용자: 우리 조종실(P1 기체)이 HOUSTON이라는 걸 여기서 알게 → 터미널 "기체 모델 입력" 답
GREEN = (120, 220, 140)
d.rectangle([0, 278, 383, 319], fill=(44, 58, 48, 255))
d.line([(0, 278), (383, 278)], fill=(90, 120, 96), width=2)
d.text((10, 286), "운항 중", font=f12, fill=CHALK); d.text((10, 301), "우리 조종실 · 기체 모델", font=f12, fill=DIM)
d.text((206, 288), "HOUSTON", font=f24, fill=GREEN)
im.save(out)
print("saved", out)
# 주의: 원본 face 칸을 덮어쓰므로 여러 번 돌려도 같은 결과
