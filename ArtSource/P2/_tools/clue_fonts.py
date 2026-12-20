"""단서 글꼴 (2026-12-20 사용자: 동글동글한 폰트 말고 인터넷에서 새로 받아서).
종이 단서를 굽기 전에 install()을 부르면 기존 스크립트의 글자가 낡은 활자(송명)로 찍힌다: 잉크가 군데군데 빠지고 살짝 어긋남.
손글씨는 hand(size) = 동해독도. 글꼴에 없는 글자(· →)는 고운바탕 볼드로 대신 그린다."""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from fontTools.ttLib import TTFont
import pixel_style

HERE = os.path.dirname(os.path.abspath(__file__))
DIR = os.path.normpath(os.path.join(HERE, "../../Fonts"))
PRINT, HAND, CODE, FALL = (os.path.join(DIR, n + ".ttf") for n in
    ("SongMyung-Regular", "EastSeaDokdo-Regular", "Dokdo-Regular", "GowunBatang-Bold"))
_true, _Draw, _save = pixel_style._truetype, ImageDraw.ImageDraw, pixel_style._save
_cmap = {}


def has(path, ch):
    if path not in _cmap:
        t = TTFont(path); gs = t["glyf"]
        _cmap[path] = {c for c, g in t.getBestCmap().items() if c == 32 or gs[g].numberOfContours != 0}
    return ord(ch) in _cmap[path]


def printed(size): return _true(PRINT, round(size * 1.1))
def hand(size): return _true(HAND, size)
def code(size): return _true(CODE, size)      # 번호용: 동해독도의 1은 빗금처럼 보여서 독도로


def runs(text, font):
    out = []
    for ch in text:
        fb = not has(font.path, ch)
        if out and out[-1][1] == fb: out[-1][0] += ch
        else: out.append([ch, fb])
    return [(t, _true(FALL, round(font.size * 0.9)) if fb else font) for t, fb in out]


class WornDraw(_Draw):
    """글자만 낡은 인쇄로 찍는다. 선·도형은 그대로."""
    worn = True

    def textlength(self, text, font=None, **k): return sum(_Draw.textlength(self, t, font=f_) for t, f_ in runs(text, font))

    def text(self, xy, text, fill=None, font=None, **k):
        x, y = xy; w = int(self.textlength(text, font=font)) + 8; h = int(font.size * 1.5) + 8
        m = Image.new("L", (w, h), 0); md = _Draw(m); cx = 2; base = font.getmetrics()[0]
        for t, f_ in runs(text, font):
            md.text((cx, 2 + base), t, font=f_, fill=255, anchor="ls"); cx += md.textlength(t, font=f_)
        a = np.asarray(m).astype(np.float32)
        if self.worn and font.size < 44:                            # 작은 본문은 게임 화면에서 획이 끊겨 보여 굵게 (2026-12-20)
            a = np.maximum(a, np.maximum(np.roll(a, 1, 1), np.roll(a, 1, 0) * 0.45))
        if self.worn:
            rng = np.random.default_rng(int(x) * 7919 + int(y) * 104729 + len(text))
            low = np.asarray(Image.fromarray(rng.uniform(0, 255, (h // 5 + 2, w // 5 + 2)).astype(np.uint8)).resize((w, h), Image.BICUBIC)) / 255.0
            a *= np.clip(0.72 + low * 0.5, 0, 1)                    # 눌린 힘이 고르지 않은 활자
            a[rng.uniform(0, 1, a.shape) < 0.035] *= 0.35           # 잉크 빠진 점
        m = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
        col = tuple(fill) if fill is not None else (0, 0, 0)
        im = self._image
        if len(col) == 4:
            m = m.point(lambda v: v * col[3] // 255)
        if im.mode == "RGBA":
            lay = Image.new("RGBA", m.size, col[:3] + (0,)); lay.putalpha(m); im.alpha_composite(lay, (max(0, int(x) - 2), max(0, int(y) - 2)))
        else:
            im.paste(Image.new(im.mode, m.size, col[:3]), (int(x) - 2, int(y) - 2), m)


def install():
    ImageFont.truetype = lambda font=None, size=10, index=0, *a, **k: printed(size)
    ImageDraw.Draw = lambda im, mode=None: WornDraw(im, mode)

    def save(self, fp, *a, **k):
        if isinstance(fp, str) and os.path.basename(fp).startswith("T_P2_Clue_"):
            # 이 6장의 _01은 팀원이 Test_ControlRoom_Combined 종이에 맞춰 돌린 그림 → 건드리지 않고 _02로 저장 (메인 씬 바인더가 씀)
            for k in ("Manual_E07", "Manual_R1", "Manual_R3", "Manual_R5", "Manual_SX", "PowerRule"):
                fp = fp.replace("T_P2_Clue_" + k + "_01", "T_P2_Clue_" + k + "_02")
            return _save(pixel_style.reduce_colors(self.convert("RGB")), fp, *a, **k)
        return _save(self, fp, *a, **k)
    Image.Image.save = save
