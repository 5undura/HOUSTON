"""약 선반 메모 (P2_Memo_01) — 볼펜 손글씨. 2026-12-20 플레이테스트: 예전엔 단서 묶음 그림 전체가 찌그러져 들어가 못 읽었음."""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
PEN = "/System/Library/AssetsV2/com_apple_MobileAsset_Font8/1fb44cf128344a11e654a43ccd7a45a68026bf5d.asset/AssetData/NanumScript.ttc"


def memo():
    W, H = 360, 508   # 종이 비율 0.105 x 0.148
    rng = np.random.default_rng(3)
    a = np.zeros((H, W, 3)); a[:] = (236, 230, 208)
    a += rng.normal(0, 3, (H, W, 1))
    yy, xx = np.mgrid[0:H, 0:W]
    a -= (((xx / W - 0.5) ** 2 + (yy / H - 0.5) ** 2) * 30)[..., None]
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGBA")
    d = ImageDraw.Draw(im)
    for y in range(96, H - 20, 38):   # 줄 노트
        d.line([(16, y), (W - 16, y)], fill=(150, 170, 200, 255), width=1)
    d.line([(52, 0), (52, H)], fill=(210, 120, 120, 255), width=2)
    pen = ImageFont.truetype(PEN, 44, index=1)
    INK, RED = (30, 44, 110), (170, 40, 40)

    def write(x, y, text, size=44, color=INK, tilt=0.0):
        fnt = ImageFont.truetype(PEN, size, index=1)
        l, t, r, b = fnt.getbbox(text)
        lay = Image.new("RGBA", (r - l + 30, b - t + 30), (0, 0, 0, 0)); dl = ImageDraw.Draw(lay)
        cx = 15
        for ch in text:
            dl.text((cx, 15 - t + rng.normal(0, 0.8)), ch, font=fnt, fill=color + (255,), stroke_width=1, stroke_fill=color + (255,))
            cx += fnt.getlength(ch)
        lay = lay.rotate(tilt + rng.normal(0, 0.6), resample=Image.BICUBIC, expand=True)
        im.alpha_composite(lay, (int(x - 15), int(y - 15)))

    write(62, 22, "약 먹는 시간", 54, RED, -2)
    write(62, 98, "아침 08:00", 46)
    write(62, 136, "저녁 20:00", 46)
    write(62, 212, "숨이 차거나", 44)
    write(62, 250, "화면이 붉어지면", 44)
    write(62, 288, "→ 의료 캡슐", 44, RED)
    write(62, 400, "오른쪽 화면 숫자", 40)
    write(62, 438, "자주 볼 것", 40, INK, 1.5)
    return im.convert("RGB")


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P2/T_P2_Memo_01.png"))
    memo().save(out); print("saved", out)
