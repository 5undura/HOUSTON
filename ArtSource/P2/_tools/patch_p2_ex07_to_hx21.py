"""소품 텍스처에 남은 옛 탐사선 이름 EX-07 → HX-21 (P1 탐사선 이름, 2026-12-09).
블렌더 없이 PNG만 고친다: 글자 자리를 옆(같은 줄) 종이 무늬로 덮고 같은 3x5 픽셀 글꼴로 다시 쓴다.
build_p2_clues.py도 같은 글자로 바꿔 두었으니 다음에 다시 구울 때도 HX-21로 나온다."""
import os, sys
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import houston_lib as H
H.FONT.update({'?': "110001010000010"})
TEX = os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P2"))


def portrait():
    return (H.Atlas(128).cell("sheet", 0, 0, 90, 128).cell("edge", 96, 0, 128, 32)
            .cell("back", 96, 32, 128, 64).cell("misc", 96, 64, 128, 96).cell("misc2", 96, 96, 128, 128))


def landscape():
    return (H.Atlas(128).cell("sheet", 0, 0, 128, 90).cell("edge", 0, 96, 32, 128)
            .cell("back", 32, 96, 64, 128).cell("misc", 64, 96, 128, 128))


def patch(fname, atlas, cell, fx, fy, prefix, old, new, color, src="right"):
    path = os.path.join(TEX, fname)
    im = np.asarray(Image.open(path).convert("RGBA")).copy()
    x0, y0, x1, y1 = atlas.cells[cell]
    x = x0 + int(fx * (x1 - x0)) + len(prefix) * 4; y = y0 + int(fy * (y1 - y0))
    w = len(old) * 4
    if src == "right":
        im[y:y + 5, x:x + w] = im[y:y + 5, x + 32:x + 32 + w]
    else:   # 바로 아래 줄들의 평균색
        im[y:y + 5, x:x + w, :3] = np.median(im[y + 6:y + 8, x:x + w, :3].reshape(-1, 3), axis=0)
    a = H.Atlas(128); a.A = im.astype(float); a.cells = {"all": (0, 0, 128, 128)}
    a.text("all", x / 128, y / 128, new, color)
    Image.fromarray(np.clip(a.A, 0, 255).astype(np.uint8), "RGBA").save(path)
    print(fname, prefix + old, "->", prefix + new)


GREY = (120, 118, 112); INK = (40, 46, 90); LN = (200, 214, 230)
patch("T_P2_CrewManifest_01.png", portrait(), "sheet", 0.07, 0.13, "VESSEL ", "EX-07", "HX-21", GREY)
patch("T_P2_MedicalRecord_01.png", portrait(), "sheet", 0.07, 0.14, "ID ", "EX-07", "HX-21", GREY)
patch("T_P2_Blueprint_01.png", landscape(), "sheet", 0.04, 0.05, "", "EX-07", "HX-21", LN)
sp = H.Atlas(128).grid(["sticky_y", "sticky_p", "sticky_b", "memo", "photo1", "photo2", "badge", "clip", "edge_w", "back_w"], 4)
patch("T_P2_Papers_01.png", sp, "sticky_p", 0.15, 0.25, "", "EX07?", "HX21?", INK, src="below")
