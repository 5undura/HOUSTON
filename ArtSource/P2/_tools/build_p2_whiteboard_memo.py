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

# ② 12/8 퍼즐로 꼬기: 정답 대신 간접 힌트만. 각도 ↔ 시계 (SEQ04: 터미널은 각도로만 알려 줌)
cx0, cy0, R0 = 92, 140, 62
d.ellipse([cx0 - R0, cy0 - R0, cx0 + R0, cy0 + R0], outline=BLACK, width=3)
for h in range(12):
    a = math.radians(h * 30)
    x1, y1 = cx0 + R0 * math.sin(a), cy0 - R0 * math.cos(a)
    x2, y2 = cx0 + (R0 - 9) * math.sin(a), cy0 - (R0 - 9) * math.cos(a)
    line([(x1, y1), (x2, y2)], BLACK, 3 if h % 3 == 0 else 2)
pen(cx0 - 8, cy0 - R0 - 26, "0", RED, 4)                  # 12시 = 0
d.arc([cx0 - R0 + 14, cy0 - R0 + 14, cx0 + R0 - 14, cy0 + R0 - 14], -90, -30, fill=BLUE, width=3)   # 시계 방향 화살표
line([(cx0 + 27, cy0 - 44), (cx0 + 36, cy0 - 40), (cx0 + 30, cy0 - 31)], BLUE, 3)
pen(cx0 + 22, cy0 - 62, "+30", BLUE, 3)
pen(16, 222, "1 HR = 30", BLUE, 4)
d.ellipse([16 + 9 * 16 + 2, 218, 16 + 9 * 16 + 10, 226], outline=BLUE, width=2)   # 도(°) 표시
# ③ 터미널·배선 메모 (방법만, 답 없음)
x0 = 262
pen(x0, 14, "TERMINAL", BLACK, 5)
line([(x0, 42), (x0 + 196, 40)], BLACK, 2)
pen(x0, 54, "ID + NAME", BLACK, 4)
pen(x0, 80, "NOT ID ONLY !!", RED, 4)
pen(x0, 116, "WIRING:", BLACK, 4)
pen(x0, 142, "ASK WHERE EACH", GREEN, 4)
pen(x0, 166, "WIRE IS NOW", GREEN, 4)
d.rectangle([x0 - 8, 4, W - 8, 192], outline=(150, 152, 150), width=1)
# ④ 현재 연도 (예전 ①) — 작게
pen(16, 252, "NOW 2071", (90, 92, 100), 3)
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
import sys as _s; _out = _s.argv[1] if len(_s.argv) > 1 else "."
im.save(__import__("os").path.join(_out, "T_P2_WhiteboardMemo_01.png"))
# 미리보기 확대
im.resize((W * 2, H * 2), Image.NEAREST).save(__import__("os").path.join(_out, "preview.png"))
