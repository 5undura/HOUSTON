"""P1 시스템 PC 노브 다이얼판 (노션 SEQ04: 노브 300° → 180°). 눈금 12개, 위쪽(0°)만 굵게. 숫자 없음."""
import math, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
out = sys.argv[1] if len(sys.argv) > 1 else "Assets/_Project/Textures/P1/T_P1_SystemKnobDial_01.png"
S = 256
im = Image.new("RGB", (S, S), (38, 33, 29))
d = ImageDraw.Draw(im)
import random
random.seed(4)
for _ in range(2500):  # 먼지·긁힘
    x, y = random.randrange(S), random.randrange(S)
    c = random.randint(28, 60)
    d.point((x, y), fill=(c, c - 4, c - 8))
c = S / 2
d.ellipse([c - 112, c - 112, c + 112, c + 112], outline=(150, 140, 120), width=3)
for i in range(12):
    a = math.radians(i * 30)
    r0, r1, w = (78, 110, 7) if i == 0 else (88, 108, 3)
    col = (225, 205, 90) if i == 0 else (190, 180, 160)
    d.line([c + r0 * math.sin(a), c - r0 * math.cos(a), c + r1 * math.sin(a), c - r1 * math.cos(a)], fill=col, width=w)
f = ImageFont.truetype("/System/Library/Fonts/Supplemental/DIN Condensed Bold.ttf", 22)
d.text((c, c + 40), "SYS MAIN", font=f, fill=(190, 180, 160), anchor="mm")
im = im.filter(ImageFilter.GaussianBlur(0.4)).resize((128, 128), Image.NEAREST)
im.save(out)
print(out)
