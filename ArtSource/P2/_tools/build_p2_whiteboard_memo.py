import math, random
import numpy as np
from PIL import Image, ImageDraw
F = {
 'A':"010101111101101",'B':"110101110101110",'C':"011100100100011",'D':"110101101101110",'E':"111100110100111",
 'F':"111100110100100",'G':"011100101101011",'H':"101101111101101",'I':"111010010010111",'J':"001001001101010",
 'K':"101101110101101",'L':"100100100100111",'M':"101111111101101",'N':"110101101101101",'O':"111101101101111",
 'P':"110101110100100",'Q':"010101101110011",'R':"110101110101101",'S':"011100010001110",'T':"111010010010010",
 'U':"101101101101111",'V':"101101101101010",'W':"101101111111101",'X':"101101010101101",'Y':"101101010010010",
 'Z':"111001010100111",'0':"010101101101010",'1':"010110010010111",'2':"110001010100111",'3':"110001010001110",
 '4':"101101111001001",'5':"111100110001110",'6':"011100111101111",'7':"111001010010010",'8':"111101111101111",
 '9':"111101111001110",'-':"000000111000000",'.':"000000000000010",' ':"000000000000000",'+':"000010111010000",
 '!':"010010010000010",'%':"101001010100101",'/':"001001010100100",':':"000010000010000",'>':"100010001010100",
 '<':"001010100010001",'_':"000000000000111",'?':"110001010000010",'#':"101111101111101",'=':"000111000111000",
 "'":"010010000000000",',':"000000000010100",'(':"010100100100010",')':"010001001001010",
}
W, H = 512, 344
rng = random.Random(7)
im = Image.new("RGB", (W, H), (236, 238, 232))
d = ImageDraw.Draw(im)
a = np.array(im).astype(float)
# 지워진 흔적 (회색 얼룩)
for _ in range(9):
    x, y = rng.randint(20, W - 120), rng.randint(20, H - 40)
    w, h = rng.randint(50, 140), rng.randint(10, 30)
    yy, xx = np.mgrid[0:H, 0:W]
    m = (((xx - x - w / 2) / (w / 2)) ** 2 + ((yy - y - h / 2) / (h / 2)) ** 2) < 1
    a[m] -= rng.uniform(6, 14)
im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)); d = ImageDraw.Draw(im)

BLACK = (34, 36, 44); BLUE = (40, 70, 160); RED = (176, 40, 36); GREEN = (40, 120, 60)

def pen(x, y, t, c, s=4, slant=0.12, wob=0.8):
    """3x5 픽셀 글꼴을 마커 손글씨처럼: 글자마다 약간 흔들고 기울임"""
    for ch in t.upper():
        g = F.get(ch, F[' '])
        oy = rng.uniform(-wob, wob); ox = rng.uniform(-wob, wob)
        for i, b in enumerate(g):
            if b == '1':
                gx = x + (i % 3) * s + ox + (4 - i // 3) * s * slant
                gy = y + (i // 3) * s + oy
                d.rectangle([gx, gy, gx + s - 0.6, gy + s - 0.6], fill=c)
        x += 4 * s + rng.uniform(-0.5, 0.8)
    return x

def line(pts, c, w=3):
    d.line(pts, fill=c, width=w)

# ① 현재 연도 (동그라미)
pen(16, 14, "NOW: 2071", RED, 5)
d.ellipse([8, 6, 210, 52], outline=RED, width=3)
# ② 표류 보정
pen(16, 66, "DRIFT FIX:", BLACK, 4)
pen(16, 92, "EVERY 10 YRS", BLACK, 4)
pen(16, 118, "-> EAST +1 COL", BLUE, 4)
# 열 화살표 그림 A B C
for i, L in enumerate("ABC"):
    pen(24 + i * 44, 150, L, BLACK, 5)
line([(36, 182), (64, 182)], BLUE, 3); line([(58, 176), (66, 182), (58, 188)], BLUE, 3)
line([(80, 182), (108, 182)], BLUE, 3); line([(102, 176), (110, 182), (102, 188)], BLUE, 3)
pen(130, 176, "10Y", BLUE, 3)
# ③ 거주 기준
x0 = 262
pen(x0, 14, "HABITABLE?", BLACK, 5)
line([(x0, 42), (x0 + 196, 40)], BLACK, 2)
pen(x0, 54, "G 0.7-1.3", BLACK, 4)
pen(x0, 80, "T -30 TO +40C", BLACK, 4)
pen(x0, 106, "P 0.5-2.0 ATM", BLACK, 4)
pen(x0, 134, "OK: 3=A  2=B", GREEN, 4)
pen(x0, 160, "    1=C  0=D", GREEN, 4)
d.rectangle([x0 - 8, 4, W - 8, 188], outline=(150, 152, 150), width=1)
# ④ 분사 보정
pen(16, 218, "NO RESUPPLY (C/D)", RED, 4)
pen(16, 244, "-> BURN +2 SEC", RED, 5)
line([(14, 274), (300, 272)], RED, 2)
# ⑤ 낙서·개인 메모
pen(330, 214, "MEDS 08:00", BLUE, 3)
pen(330, 232, "MEDS 20:00", BLUE, 3)
line([(326, 238), (430, 240)], BLUE, 2)          # 하나 지움
pen(330, 260, "KEEP HIM", BLACK, 3)
pen(330, 278, "TALKING", BLACK, 3)
pen(16, 300, "CALL HIM EVERY 6H", (90, 92, 100), 3)
# 작은 우주선 낙서
cx, cy = 460, 300
d.polygon([(cx - 22, cy + 8), (cx + 18, cy), (cx - 22, cy - 8)], outline=BLACK)
line([(cx - 10, cy - 4), (cx - 18, cy - 18)], BLACK, 2); line([(cx - 10, cy + 4), (cx - 18, cy + 18)], BLACK, 2)
for k in range(6):
    d.point((cx + 30 + k * 4, cy + rng.randint(-2, 2)), fill=BLACK)
im.save("T_P2_WhiteboardMemo_01.png")
# 미리보기 확대
im.resize((W * 2, H * 2), Image.NEAREST).save("preview.png")
