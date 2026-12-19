"""작은 종이 소품 그림(T_P2_Papers_01, 128px) 사진 두 장의 설명이 낙서라 안 읽힘 (2026-12-20 플레이테스트)
→ 그림을 4배(512px, 가장 가까운 픽셀)로 키우고 사진 아래 설명만 Galmuri 도트 글씨로 쓴다. UV는 그대로라 메시 수정 없음.
사진1: 두 사람이 선 사진 → "출발 전날" / 사진2: 발사대 → "HX-21 발사" (개인 메모의 HX-21과 같은 기체)
Run: python3 patch_p2_papers_captions.py   (원본 128px에서 다시 만들려면 build_p2_clues.py 먼저)"""
import os
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__))
P = os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P2/T_P2_Papers_01.png"))
GAL = os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Resources/P1/Fonts/GalmuriMono11.ttf"))
INK = (40, 44, 96)
im = Image.open(P).convert("RGBA")
if im.width == 128: im = im.resize((512, 512), Image.Resampling.NEAREST)
S = im.width // 4                                       # 한 칸 (4x4 격자)
d = ImageDraw.Draw(im); d.fontmode = "1"
f = ImageFont.truetype(GAL, 11)
for col, text in ((0, "출발 전날"), (1, "HX-21 발사")):
    x0, y0 = col * S, 1 * S                             # 둘째 줄 = photo1, photo2
    band = (x0 + int(S * 0.1), y0 + int(S * 0.73), x0 + int(S * 0.9) - 1, y0 + int(S * 0.94))
    paper = (222, 220, 212, 255)                       # 사진 아래 흰 여백 (build_p2_clues.py photo fill)
    d.rectangle(band, fill=paper)
    b = f.getbbox(text)
    d.text((x0 + S // 2 - (b[2] - b[0]) // 2 - b[0], band[1] + (band[3] - band[1] - (b[3] - b[1])) // 2 - b[1]), text, font=f, fill=INK)
im.save(P)
print("saved", P, im.size)
