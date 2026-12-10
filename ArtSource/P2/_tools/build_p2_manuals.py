"""HOUSTON P2 수리 매뉴얼 종이 3장 (구현설계 SEQ02, 2026-11-29 임시본 — 값 확정 12/2 후 갱신).
Run: python3 build_p2_manuals.py <outdir>   → T_P2_Clue_Manual_R1/R3/R5_01.png (512×724, 크게 보기용 해상도)
R3이 정답 매뉴얼, R1·R5는 같은 양식에 조건만 바꾼 속임용."""
import sys, os, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

FONT = FONTB = "/System/Library/Fonts/AppleSDGothicNeo.ttc"   # 12/8 맥 폰트로 (예전: 리눅스 Noto CJK)
KR, KRB = 0, 6  # ttc 안의 Regular / Bold 인덱스

# 12/8 노션 SEQ02 기준 + 퍼즐로 꼬기: 매뉴얼엔 색이 아니라 "지금 꽂힌 단자 → 옮길 단자" 변환표만 있다.
# P2는 P1에게 현재 배선을 물어서 변환해야 한다. P1 수리판(P1_RepairPanel_02) 시작 배선 빨강→4, 파랑→1, 노랑→2, 주황 빠짐에
# R3 표를 적용하면 노션 정답(파랑 3·노랑 1·빨강 2·주황 5)이 된다. R1·R5는 같은 양식의 속임용.
STEPS = lambda color: [
    f"작업 전에 패널의 {color} 파워 버튼을 누른다.",
    "각 전선이 지금 꽂혀 있는 단자 번호를 확인한다. 전선 색이 아니라 지금 단자 번호가 기준이다.",
    "아래 표에 따라 전선을 옮겨 꽂는다. 단자에서 빠져 있는 전선은 '빠짐' 줄을 따른다."]
MANUALS = {
 "R3": ("조종 장치 회로 복구 절차", "FLIGHT CONTROL", STEPS("초록색")),
 "R1": ("생명 유지 회로 복구 절차", "LIFE SUPPORT", STEPS("빨간색")),
 "R5": ("통신 회로 복구 절차", "COMMUNICATION", STEPS("노란색")),
}
REMAP = {"R3": [("1번", "3번"), ("2번", "1번"), ("4번", "2번"), ("빠짐", "5번"), ("3번 · 5번", "그대로")],
         "R1": [("1번", "2번"), ("2번", "4번"), ("4번", "1번"), ("빠짐", "3번"), ("3번 · 5번", "그대로")],
         "R5": [("1번", "5번"), ("2번", "3번"), ("4번", "1번"), ("빠짐", "2번"), ("3번 · 5번", "그대로")]}
INK = (38, 36, 40); RED = (150, 40, 36); PAPER = (222, 216, 196)


def wrap(d, text, font, width):
    out, line = [], ""
    for ch in text:
        if d.textlength(line + ch, font=font) > width and line:
            cut = line.rfind(" ")
            if cut > 0: out.append(line[:cut]); line = line[cut + 1:] + ch
            else: out.append(line); line = ch
        else:
            line += ch
    if line: out.append(line)
    return out


def page(code, title, eng, steps, seed):
    W, H = 512, 724
    rng = np.random.default_rng(seed)
    a = np.zeros((H, W, 3)); a[:] = PAPER
    a += rng.normal(0, 4, (H, W, 1))                         # 종이 결
    yy, xx = np.mgrid[0:H, 0:W]
    a -= (((xx - W / 2) / W) ** 2 + ((yy - H / 2) / H) ** 2)[..., None] * 60   # 가장자리 누렇게
    for _ in range(3):                                       # 얼룩
        cx, cy, r = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(30, 90)
        a -= (np.exp(-((xx - cx) ** 2 + (yy - cy) ** 2) / (2 * r * r)) * rng.uniform(8, 18))[..., None] * np.array([0.6, 0.8, 1.2])
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)); d = ImageDraw.Draw(im)
    f_s = ImageFont.truetype(FONT, 15, index=KR); f_m = ImageFont.truetype(FONT, 19, index=KR)
    f_b = ImageFont.truetype(FONTB, 24, index=KRB); f_big = ImageFont.truetype(FONTB, 64, index=KRB)
    # 머리줄
    d.text((32, 26), "B-07 정비 매뉴얼", font=f_s, fill=INK)
    d.text((32, 46), "M-" + code, font=f_b, fill=INK)
    d.text((W - 32 - d.textlength("PANEL", font=f_s), 24), "PANEL", font=f_s, fill=INK)
    bw = d.textlength(code[0] + "-" + code[1:], font=f_big)
    d.rectangle([W - 44 - bw, 44, W - 26, 124], outline=INK, width=3)
    d.text((W - 35 - bw, 42), code[0] + "-" + code[1:], font=f_big, fill=INK)
    d.text((32, 88), title, font=f_b, fill=INK)
    d.text((32, 120), eng + " REPAIR PROCEDURE", font=f_s, fill=(90, 86, 84))
    d.line([(30, 148), (W - 30, 148)], fill=INK, width=2)
    y = 166
    for i, st in enumerate(steps):
        d.text((32, y), f"{i + 1}.", font=f_m, fill=INK)
        for ln in wrap(d, st, f_m, W - 96):
            d.text((60, y), ln, font=f_m, fill=INK); y += 27
        y += 12
    # 단자 변환표
    y += 6
    d.text((32, y), "단자 변환표", font=f_b, fill=INK); y += 36
    rows = REMAP[code]
    d.rectangle([30, y, W - 30, y + 30 + len(rows) * 34], outline=INK, width=2)
    d.text((60, y + 6), "지금 꽂힌 단자", font=f_s, fill=(90, 86, 84)); d.text((320, y + 6), "옮길 단자", font=f_s, fill=(90, 86, 84))
    d.line([(30, y + 30), (W - 30, y + 30)], fill=INK, width=1)
    for k, (src, dst) in enumerate(rows):
        ry = y + 34 + k * 34
        d.text((60, ry), src, font=f_b, fill=INK); d.text((240, ry), "→", font=f_b, fill=INK); d.text((320, ry), dst, font=f_b, fill=INK)
        if k < len(rows) - 1: d.line([(40, ry + 31), (W - 40, ry + 31)], fill=(170, 164, 150), width=1)
    d.line([(30, H - 92), (W - 30, H - 92)], fill=(120, 116, 110), width=1)
    d.text((32, H - 82), "작업 순서를 바꾸지 말 것. 패널 번호를 먼저 확인할 것.", font=f_s, fill=INK)
    d.text((32, H - 58), "2049 개정  ·  관제 B-07 보관용", font=f_s, fill=(90, 86, 84))
    # 도장 (기울여 붙임)
    st = Image.new("RGBA", (190, 60), (0, 0, 0, 0)); sd = ImageDraw.Draw(st)
    sd.rectangle([2, 2, 187, 57], outline=RED + (200,), width=3); sd.text((14, 12), "CONTROLLED COPY", font=f_s, fill=RED + (200,))
    sd.text((14, 32), "관제실 외 반출 금지", font=f_s, fill=RED + (200,))
    st = st.rotate(rng.uniform(-12, -6), expand=True, resample=Image.BICUBIC)
    im.paste(st, (W - 236, H - 120), st)
    if code == "R3":   # 정답 매뉴얼은 많이 써서 접힌 자국
        d.line([(0, H // 2), (W, H // 2 + 3)], fill=(196, 190, 170), width=2)
    im = im.filter(ImageFilter.UnsharpMask(1, 60, 2))
    return im


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out, exist_ok=True)
    for k, (code, (title, eng, steps)) in enumerate(MANUALS.items()):
        page(code, title, eng, steps, 50 + k).save(os.path.join(out, f"T_P2_Clue_Manual_{code}_01.png"))
