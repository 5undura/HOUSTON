"""E-07 비상 항로 단계용 입력 틀 (2026-12-20 플레이테스트: 탐사 코드 넣는 단계인데 틀에 ENTER PILOT COORDINATES가 남아 있었음).
UI_P2_Screen_NavInput_01.png의 같은 줄 글자 조각을 잘라 붙여 "ENTER SCAN CODES" / "CODE"로 바꾼다 (같은 도트 글씨 유지).
Run: python3 build_p2_nav_codes_frame.py"""
import os
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
UI = os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/UI/Screens"))
im = Image.open(os.path.join(UI, "UI_P2_Screen_NavInput_01.png")).convert("RGBA")
BG = (6, 39, 16, 255)

def glyphs(y0, y1, x0, x1, text):
    """한 줄을 빈 세로줄로 잘라 글자 조각 목록을 만들고 text 글자와 짝짓는다"""
    lit = lambda x: any(sum(im.getpixel((x, y))[:3]) > 300 for y in range(y0, y1))
    cols, run = [], None
    for x in range(x0, x1 + 1):
        if lit(x) and run is None: run = x
        if not lit(x) and run is not None: cols.append((run, x)); run = None
    letters = [c for c in text if c != " "]
    assert len(cols) == len(letters), (len(cols), len(letters))
    g = {}
    for ch, (a, b) in zip(letters, cols): g.setdefault(ch, im.crop((a, y0, b, y1)))
    return g

main = glyphs(88, 97, 176, 272, "ENTER PILOT COORDINATES")
label = glyphs(112, 121, 94, 117, "COORD")

def write(text, g, y0, y1, cx, color=None, gap=1, space=4):
    w = sum((g[c].width + gap) if c != " " else space for c in text) - gap
    x = cx - w // 2
    for c in text:
        if c == " ": x += space; continue
        piece = g[c]
        if color:
            piece = piece.copy(); px = piece.load()
            for i in range(piece.width):
                for j in range(piece.height):
                    if sum(px[i, j][:3]) > 300: px[i, j] = color
        im.paste(piece, (x, y0)); x += piece.width + gap

def clear(x0, y0, x1, y1):
    """줄마다 그 줄의 중간값 색으로 지운다 (주사선 무늬 유지)"""
    px = im.load()
    for y in range(y0, y1):
        row = sorted(px[x, y] for x in range(x0 - 20, x1 + 20) if sum(px[x, y][:3]) < 120)
        c = row[len(row) // 2]
        for x in range(x0, x1): px[x, y] = c
clear(176, 88, 273, 97); clear(94, 112, 118, 121)
write("ENTER SCAN CODES", main, 88, 97, 224)
write("CODE", {**label, "E": main["E"]}, 112, 121, 105, color=(55, 210, 110, 255))
im.save(os.path.join(UI, "UI_P2_Screen_NavInput_02.png"))
print("saved")
