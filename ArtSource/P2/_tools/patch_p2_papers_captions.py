"""작은 종이 소품(T_P2_Papers_01, 512px): 쪽지 글씨·사진 설명을 손글씨(동해독도)로 (2026-12-20).
쪽지 문구(4-7-2 / HX21? / !!)와 사진 설명은 그대로. UV 그대로. Run: python3 patch_p2_papers_captions.py [in.png] [out.png]
입력은 글씨가 픽셀이던 이전 그림이어도, 이미 바꾼 그림이어도 된다."""
import os, sys
import numpy as np
from PIL import Image, ImageDraw
import clue_fonts as C
HERE = os.path.dirname(os.path.abspath(__file__))
P = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P2/T_P2_Papers_01.png"))
OUT = sys.argv[2] if len(sys.argv) > 2 else P
INK = (30, 32, 78)
im = Image.open(P).convert("RGBA")
if im.width == 128: im = im.resize((512, 512), Image.Resampling.NEAREST)
S = im.width // 4
for col, text, tilt in ((0, "4-7-2", 4), (1, "HX21?", -5), (2, "!!", 6)):
    x0 = col * S
    a = np.asarray(im).copy()
    a[24:60, x0 + 10:x0 + S - 10] = a[np.r_[np.arange(12, 24), np.arange(23, 11, -1), np.arange(12, 24)], x0 + 10:x0 + S - 10]   # 위쪽 종이결로 덮기
    im = Image.fromarray(a)
    f = C.hand(48); w = int(f.getlength(text)) + 20
    lay = Image.new("RGBA", (w, 70), (0, 0, 0, 0)); ImageDraw.ImageDraw(lay).text((10, 4), text, font=f, fill=INK + (255,))
    lay = lay.rotate(tilt, expand=True, resample=Image.Resampling.BICUBIC)
    im.alpha_composite(lay, (x0 + max(2, (S - lay.width) // 2 - 4), 2))
d = ImageDraw.ImageDraw(im)
for col, text in ((0, "출발 전날"), (1, "HX-21 발사")):
    x0, y0 = col * S, S
    band = (x0 + int(S * 0.1), y0 + int(S * 0.73), x0 + int(S * 0.9) - 1, y0 + int(S * 0.94))
    d.rectangle(band, fill=(222, 220, 212, 255))
    d.text((x0 + S // 2, (band[1] + band[3]) // 2), text, font=C.hand(27), fill=INK, anchor="mm")
im.save(OUT); print("saved", OUT)
