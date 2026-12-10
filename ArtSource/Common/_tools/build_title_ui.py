"""HOUSTON 시작 화면·메뉴 그래픽 (2026-12-09). Run: python3 build_title_ui.py
- UI_Title_KeyArt_01.png : 블렌더 키 아트(keyart_raw.png)에 PS1풍 후처리 (저해상도·5비트·디더·주사선·비네트)
- UI_Title_Logo_01.png   : HOUSTON 로고 (Futura Bold, 넓은 자간, 녹색 형광 번짐, 색 번짐) + 부제
- UI_Card_P1_01 / P2_01  : 역할 선택 카드 (게임 화면 캡처 + CRT 처리 + 글씨), 기본/선택(_Hover) 두 장씩
- UI_Frame_Button_01 / _Hover_01, UI_Frame_Panel_01 : 9분할 테두리 (Unity Sprite Border 지정)
시스템 글꼴은 이미지로만 쓴다 (게임 안 글자로 배포하지 않음).
"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "../../.."))
BUILD = os.path.join(os.path.dirname(HERE), "_build")
OUT = os.path.join(REPO, "Assets", "_Project", "UI", "Title")
CAP = sys.argv[1] if len(sys.argv) > 1 else BUILD          # 게임 화면 캡처 폴더 (cap_p1.png, cap_p2.png)
os.makedirs(OUT, exist_ok=True)

FUT = "/System/Library/Fonts/Supplemental/Futura.ttc"
DIN = "/System/Library/Fonts/Supplemental/DIN Condensed Bold.ttf"
KR = "/System/Library/Fonts/AppleSDGothicNeo.ttc"
PH = (156, 255, 178)           # 형광 녹색
PH_DIM = (90, 170, 110)
BAYER = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], float) / 15.0 - 0.5)


def psx(img, low=(640, 360), bits=5, dither=10, scan=0.84, vign=0.45, out_size=None):
    """PS1 느낌: 저해상도로 줄였다가 계단식 확대, 색 단계 줄이기 + 디더, 주사선, 비네트"""
    out_size = out_size or img.size
    a = np.asarray(img.convert("RGB").resize(low, Image.BILINEAR)).astype(float)
    h, w = a.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    a = a + BAYER[yy % 4, xx % 4][..., None] * dither
    step = 256 / (2 ** bits)
    a = np.floor(np.clip(a, 0, 255) / step) * step + step / 2
    d = ((xx - w / 2) / (w / 2)) ** 2 + ((yy - h / 2) / (h / 2)) ** 2
    a *= (1 - vign * np.clip(d, 0, 1.6) / 1.6)[..., None]
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).resize(out_size, Image.NEAREST)
    b = np.asarray(im).astype(float)
    b[1::3] *= scan                                         # 주사선 (확대 후 3줄마다)
    return Image.fromarray(np.clip(b, 0, 255).astype(np.uint8))


def glow_text(size, text, font, fill, spacing=0, glow=8, glow_alpha=0.65, split=2):
    """투명 배경 위 형광 글자: 번짐 + 좌우 색 번짐(빨강·파랑 살짝)"""
    W, H = size
    base = Image.new("L", (W, H), 0); d = ImageDraw.Draw(base)
    # 자간 직접 배치
    x = 0; widths = []
    for ch in text: widths.append(d.textlength(ch, font=font))
    total = sum(widths) + spacing * (len(text) - 1)
    x = (W - total) / 2
    bbox = d.textbbox((0, 0), "H", font=font)
    y = (H - (bbox[3] - bbox[1])) / 2 - bbox[1]
    for ch, wch in zip(text, widths):
        d.text((x, y), ch, font=font, fill=255); x += wch + spacing
    mask = np.asarray(base).astype(float) / 255
    blur = np.asarray(base.filter(ImageFilter.GaussianBlur(glow))).astype(float) / 255
    rgba = np.zeros((H, W, 4))
    col = np.array(fill, float)
    rgba[..., :3] = col
    alpha = np.clip(mask + blur * glow_alpha, 0, 1)
    rgba[..., 3] = alpha * 255
    # 색 번짐: 빨강 왼쪽, 파랑 오른쪽 (아주 약하게)
    red = np.roll(mask, -split, axis=1); blue = np.roll(mask, split, axis=1)
    rgba[..., 0] = np.clip(rgba[..., 0] + red * 60, 0, 255)
    rgba[..., 2] = np.clip(rgba[..., 2] + blue * 60, 0, 255)
    rgba[1::3, :, 3] *= 0.82                                # 주사선
    return Image.fromarray(rgba.astype(np.uint8), "RGBA")


def keyart():
    raw = Image.open(os.path.join(BUILD, "keyart_raw.png"))
    im = psx(raw, low=(640, 360), bits=5, dither=12, vign=0.5, out_size=(1920, 1080))
    im.save(os.path.join(OUT, "UI_Title_KeyArt_01.png"))


def logo():
    W, H = 1600, 420
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    t = glow_text((W, 250), "HOUSTON", ImageFont.truetype(FUT, 190, index=2), PH, spacing=46, glow=12)
    out.alpha_composite(t, (0, 0))
    d = ImageDraw.Draw(out)
    fk = ImageFont.truetype(KR, 44, index=6)
    sub = "0명 탑승 중"
    tw = d.textlength(sub, font=fk)
    y = 268
    d.line([(W / 2 - tw / 2 - 170, y + 30), (W / 2 - tw / 2 - 40, y + 30)], fill=PH_DIM + (255,), width=3)
    d.line([(W / 2 + tw / 2 + 40, y + 30), (W / 2 + tw / 2 + 170, y + 30)], fill=PH_DIM + (255,), width=3)
    d.text((W / 2 - tw / 2, y), sub, font=fk, fill=(215, 235, 220, 255))
    fd = ImageFont.truetype(DIN, 30)
    small = "B-07 MISSION CONTROL   ·   VESSEL HX-21   ·   UPLINK LOST 2071"
    sw = d.textlength(small, font=fd)
    d.text((W / 2 - sw / 2, 350), small, font=fd, fill=PH_DIM + (220,))
    out.save(os.path.join(OUT, "UI_Title_Logo_01.png"))


def frame(size, border, fill, line, corner=True, notch=10, name=""):
    W, H = size
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W - 1, H - 1], fill=fill)
    d.rectangle([2, 2, W - 3, H - 3], outline=line, width=2)
    if corner:   # 모서리 꺾쇠 (안쪽)
        L = border - 4
        for (x, y, sx, sy) in ((6, 6, 1, 1), (W - 7, 6, -1, 1), (6, H - 7, 1, -1), (W - 7, H - 7, -1, -1)):
            d.line([(x, y), (x + sx * L, y)], fill=line[:3] + (255,), width=4)
            d.line([(x, y), (x, y + sy * L)], fill=line[:3] + (255,), width=4)
    im.save(os.path.join(OUT, name))


def card(cap_path, title, role, desc, name, hover=False):
    W, H = 560, 420
    out = Image.new("RGBA", (W, H), (4, 12, 8, 235))
    if os.path.exists(cap_path):
        shot = Image.open(cap_path).convert("RGB")
        sw, sh = shot.size; tw, th = W - 32, 250
        s = max(tw / sw, th / sh); shot = shot.resize((int(sw * s), int(sh * s)))
        ox, oy = (shot.width - tw) // 2, (shot.height - th) // 2
        shot = shot.crop((ox, oy, ox + tw, oy + th))
        shot = psx(shot, low=(tw // 2, th // 2), bits=5, dither=10, vign=0.35)
        if not hover:
            shot = Image.blend(shot, Image.new("RGB", shot.size, (0, 0, 0)), 0.35)
        out.paste(shot, (16, 16))
    d = ImageDraw.Draw(out)
    line = PH + (255,) if hover else PH_DIM + (200,)
    d.rectangle([16, 16, W - 17, 266], outline=line, width=2)
    d.rectangle([2, 2, W - 3, H - 3], outline=line, width=3 if hover else 2)
    for (x, y, sx, sy) in ((8, 8, 1, 1), (W - 9, 8, -1, 1), (8, H - 9, 1, -1), (W - 9, H - 9, -1, -1)):
        d.line([(x, y), (x + sx * 26, y)], fill=PH + (255,), width=4); d.line([(x, y), (x, y + sy * 26)], fill=PH + (255,), width=4)
    # 역할 표시 띠
    d.rectangle([16, 230, 130, 266], fill=(4, 12, 8, 230))
    d.text((28, 232), role, font=ImageFont.truetype(DIN, 34), fill=PH + (255,))
    d.text((24, 282), title, font=ImageFont.truetype(KR, 40, index=6), fill=(230, 245, 235, 255))
    d.text((26, 340), desc, font=ImageFont.truetype(KR, 22, index=0), fill=(170, 210, 185, 255))
    if hover:
        d.text((W - 150, 378), "▶  선택", font=ImageFont.truetype(KR, 24, index=6), fill=PH + (255,))
    out.save(os.path.join(OUT, name))


LABELS = {   # 메뉴 글씨 (이미지). key → (글자, 크기, 굵게)
    "Continue": ("계속하기", 40, True), "ToTitle": ("시작 화면으로", 40, True), "Quit": ("종료", 40, True),
    "Volume": ("볼륨", 34, False), "Mouse": ("마우스 감도", 34, False), "Motion": ("화면 흔들림 줄이기", 34, False),
    "Paused": ("일시정지", 72, True), "Note": ("두 사람은 서로의 화면을 보지 말고, 목소리로만 소통하세요.", 30, False),
}


def labels():
    os.makedirs(os.path.join(OUT, "Labels"), exist_ok=True)
    for key, (text, size, bold) in LABELS.items():
        f = ImageFont.truetype(KR, size, index=6 if bold else 2)
        tmp = ImageDraw.Draw(Image.new("L", (10, 10)))
        b = tmp.textbbox((0, 0), text, font=f)
        W, H = b[2] - b[0] + 24, b[3] - b[1] + 24
        im = glow_text((W, H), text, f, PH if bold else (205, 235, 215), spacing=2 if bold else 0, glow=4, glow_alpha=0.35, split=1)
        im.save(os.path.join(OUT, "Labels", f"UI_Label_{key}_01.png"))


ENDINGS = {   # 엔딩 화면 제목 (이미지). key → (제목, 엔딩 번호, 한 줄, 색)
    "End_Return": ("EARTH RETURN", "ENDING 01", "중력 도움으로 궤도에 올라섰다. 지구로 돌아간다.", PH),
    "End_ShipLost": ("SHIP LOST", "ENDING 02", "귀환 분사 중 전력 과부하. 탐사선의 신호가 끊겼다.", (255, 120, 90)),
    "End_ControlLost": ("CONTROL LOST", "ENDING 03", "관제가 더 이상 응답하지 않는다. 우주에 홀로 남았다.", (255, 176, 80)),
    "End_SignalLost": ("SIGNAL LOST", "ENDING 03", "관제사가 의식을 잃었다. 조종사는 응답 없는 통신 속에 홀로 남는다.", (255, 120, 90)),
}


def endings():
    os.makedirs(os.path.join(OUT, "Labels"), exist_ok=True)
    for key, (title, num, line, col) in ENDINGS.items():
        W, H = 1600, 380
        out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(out)
        fd = ImageFont.truetype(DIN, 40)
        nw = d.textlength(num, font=fd)
        d.text((W / 2 - nw / 2, 6), num, font=fd, fill=tuple(int(c * 0.7) for c in col) + (230,))
        t = glow_text((W, 200), title, ImageFont.truetype(FUT, 128, index=2), col, spacing=26, glow=12)
        out.alpha_composite(t, (0, 50))
        fk = ImageFont.truetype(KR, 40, index=2)
        lw = d.textlength(line, font=fk)
        d.text((W / 2 - lw / 2, 290), line, font=fk, fill=(225, 230, 225, 235))
        out.save(os.path.join(OUT, "Labels", f"UI_Label_{key}_01.png"))


if __name__ == "__main__":
    keyart(); logo(); labels(); endings()
    frame((64, 64), 16, (4, 14, 9, 225), PH_DIM + (220,), name="UI_Frame_Button_01.png")
    frame((64, 64), 16, (10, 40, 22, 240), PH + (255,), name="UI_Frame_Button_Hover_01.png")
    frame((128, 128), 28, (2, 8, 5, 235), PH_DIM + (200,), name="UI_Frame_Panel_01.png")
    for hover in (False, True):
        suf = "_Hover" if hover else ""
        card(os.path.join(CAP, "cap_p1.png"), "조종사", "P1", "고장 난 탐사선 HX-21 안에서\n관제의 목소리만 믿고 살아 돌아온다.", f"UI_Card_P1{suf}_01.png", hover)
        card(os.path.join(CAP, "cap_p2.png"), "관제사", "P2", "지하 B-07 관제실에 홀로 남아\n기록을 뒤지며 조종사를 이끈다.", f"UI_Card_P2{suf}_01.png", hover)
    print("saved to", OUT)
