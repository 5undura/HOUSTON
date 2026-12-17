"""HOUSTON 종이 단서 도트 화풍 (2026-12-18 텍스처 통일 리뷰).
기존 생성 스크립트(build_p2_papers / build_p2_manuals / build_p2_manual_e07)는 그대로 두고, 실행 전에 PIL을 바꿔 끼워
 - 글자: 맥 산돌고딕(안티에일리어싱) → 게임 화면과 같은 GalmuriMono11 픽셀 폰트, 크기는 12px 정수배, 계단 그대로(AA 없음)
 - 회전한 도장·글줄: 이웃 픽셀 회전(번짐 없음), 샤픈 필터 없음
 - 저장할 때: 종이·잉크 색을 24색 이하로 줄인다(그라디언트는 디더 계단으로)
내용(문구·값·배치)은 원래 스크립트 그대로라 퍼즐은 바뀌지 않는다.
Run: python3 build_p2_papers_pixel.py [outdir]"""
import os
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
GALMURI = os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Resources/P1/Fonts/GalmuriMono11.ttf"))
COLORS = 24

_truetype = ImageFont.truetype
_draw = ImageDraw.Draw
_rotate = Image.Image.rotate
_filter = Image.Image.filter
_save = Image.Image.save


def snap(size):
    # 12px 설계 폰트 → 12 / 24 / 36 / 48만 쓴다 (비정수 배율이면 획 굵기가 들쭉날쭉)
    return 12 if size <= 20 else 24 if size <= 34 else 36 if size <= 44 else 48


def reduce_colors(im):
    """종이 바탕은 적은 색으로 줄이되, 면적이 작은 도장 빨강 같은 색이 묻히지 않게 따로 뽑아 팔레트에 더한다."""
    import numpy as np
    base = im.quantize(COLORS - 6, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE)
    pal = np.array(base.getpalette()[:(COLORS - 6) * 3]).reshape(-1, 3)
    a = np.asarray(im).reshape(-1, 3).astype(int)
    far = a[np.min(((a[:, None, :] - pal[None, :, :]) ** 2).sum(-1), axis=1) > 30 ** 2]
    if len(far) > 20:
        extra = Image.fromarray(far.reshape(-1, 1, 3).astype(np.uint8)).quantize(6, method=Image.Quantize.MEDIANCUT)
        pal = np.vstack([pal, np.array(extra.getpalette()[:18]).reshape(-1, 3)])
    p = Image.new("P", (1, 1)); p.putpalette([int(v) for v in pal.flatten()] + [0] * (768 - pal.size))
    return im.quantize(palette=p, dither=Image.Dither.FLOYDSTEINBERG).convert("RGB")


def install():
    ImageFont.truetype = lambda font=None, size=10, index=0, *a, **k: _truetype(GALMURI, snap(size))

    def draw(im, mode=None):
        d = _draw(im, mode)
        d.fontmode = "1"          # 글자 안티에일리어싱 끔
        return d
    ImageDraw.Draw = draw
    Image.Image.rotate = lambda self, angle, resample=0, expand=0, *a, **k: _rotate(self, angle, Image.NEAREST, expand, *a, **k)
    Image.Image.filter = lambda self, f: self if isinstance(f, ImageFilter.UnsharpMask) else _filter(self, f)

    def save(self, fp, *a, **k):
        if isinstance(fp, str) and os.path.basename(fp).startswith("T_P2_Clue_"):
            return _save(reduce_colors(self.convert("RGB")), fp, *a, **k)
        return _save(self, fp, *a, **k)
    Image.Image.save = save
