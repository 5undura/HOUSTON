"""개인 메모 첫 줄이 종이 오른쪽 밖으로 잘림 (2026-12-20 확인: "안 일0") → 두 줄로 나누고 아래 줄을 한 칸 내린다.
T_P2_Clue_PersonalNote_01.png를 직접 고친다 (같은 Galmuri 도트 글씨·잉크색). 문구는 그대로.
Run: python3 patch_p2_personalnote_wrap.py"""
import os
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__))
P = os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P2/T_P2_Clue_PersonalNote_01.png"))
GAL = os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Resources/P1/Fonts/GalmuriMono11.ttf"))
INK = (54, 57, 103)
im = Image.open(P).convert("RGB")
blank = im.crop((66, 81, 512, 114))                     # 글자 없는 줄 칸 (괘선 사이)
row = lambda y0: (66, y0)
line4 = im.crop((66, 149, 512, 182))                    # "이제 관제실엔 나 혼자다."
im.paste(line4, row(183))                               # 빈 줄로 한 칸 내림
im.paste(blank, row(115)); im.paste(blank, row(149))
d = ImageDraw.Draw(im); d.fontmode = "1"
f = ImageFont.truetype(GAL, 23)
for t, top in (("오늘 마지막으로 남은 정비사도", 118), ("안 일어났다.", 152)):
    b = f.getbbox(t); d.text((77 - b[0], top - b[1]), t, font=f, fill=INK)
im.save(P)
print("saved", P)
