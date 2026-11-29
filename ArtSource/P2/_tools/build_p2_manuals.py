"""HOUSTON P2 수리 매뉴얼 종이 3장 (구현설계 SEQ02, 2026-11-29 임시본 — 값 확정 12/2 후 갱신).
Run: python3 build_p2_manuals.py <outdir>   → T_P2_Clue_Manual_R1/R3/R5_01.png (512×724, 크게 보기용 해상도)
R3이 정답 매뉴얼, R1·R5는 같은 양식에 조건만 바꾼 속임용."""
import sys, os, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

FONT = "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc"
FONTB = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"
KR = 1  # ttc 안의 KR 인덱스

MANUALS = {
 "R3": ("항법 버스 수리 절차", "NAV BUS", [
   "작업 전에 주 스위치(SW-MAIN)를 내린다.",
   "노란 전선이 끊어져 있으면 파란 전선을 자른다. 끊어져 있지 않으면 흰 전선을 자른다.",
   "검은 전선이 B 단자에 꽂혀 있으면 검은 전선을 자른다. 아니면 건너뛴다.",
   "노란 전선을, 빨간 전선이 꽂힌 단자의 다음 글자 단자에 연결한다.",
   "표시등이 주황이면 퓨즈 F2를, 빨강이면 F1을 교체한다.",
   "주 스위치를 올리고 시스템 PC에서 재시작한다."]),
 "R1": ("생명 유지 버스 수리 절차", "LIFE SUPPORT BUS", [
   "작업 전에 주 스위치(SW-MAIN)를 내린다.",
   "초록 전선이 끊어져 있으면 빨간 전선을 자른다. 끊어져 있지 않으면 노란 전선을 자른다.",
   "파란 전선이 C 단자에 꽂혀 있으면 파란 전선을 자른다. 아니면 건너뛴다.",
   "초록 전선을, 흰 전선이 꽂힌 단자의 앞 글자 단자에 연결한다.",
   "표시등이 빨강이면 퓨즈 F2를, 주황이면 F1을 교체한다.",
   "주 스위치를 올리고 산소 순환을 확인한 뒤 재시작한다."]),
 "R5": ("통신 버스 수리 절차", "COMM BUS", [
   "작업 전에 주 스위치(SW-MAIN)를 내린다.",
   "흰 전선이 끊어져 있으면 검은 전선을 자른다. 끊어져 있지 않으면 파란 전선을 자른다.",
   "빨간 전선이 A 단자에 꽂혀 있으면 빨간 전선을 자른다. 아니면 건너뛴다.",
   "흰 전선을, 노란 전선이 꽂힌 단자의 다음 글자 단자에 연결한다.",
   "표시등이 주황이면 퓨즈 F1을, 빨강이면 F2를 교체한다.",
   "주 스위치를 올리고 안테나를 정렬한 뒤 재시작한다."]),
}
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
    f_b = ImageFont.truetype(FONTB, 24, index=KR); f_big = ImageFont.truetype(FONTB, 64, index=KR)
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
    d.line([(30, H - 92), (W - 30, H - 92)], fill=(120, 116, 110), width=1)
    d.text((32, H - 82), "작업 순서를 바꾸지 말 것. 패널 번호를 먼저 확인할 것.", font=f_s, fill=INK)
    d.text((32, H - 58), "2049 개정  ·  관제 B-07 보관용", font=f_s, fill=(90, 86, 84))
    # 도장 (기울여 붙임)
    st = Image.new("RGBA", (190, 60), (0, 0, 0, 0)); sd = ImageDraw.Draw(st)
    sd.rectangle([2, 2, 187, 57], outline=RED + (200,), width=3); sd.text((14, 12), "CONTROLLED COPY", font=f_s, fill=RED + (200,))
    sd.text((14, 32), "관제실 외 반출 금지", font=f_s, fill=RED + (200,))
    st = st.rotate(rng.uniform(-12, -6), expand=True, resample=Image.BICUBIC)
    im.paste(st, (W - 250, H - 170), st)
    if code == "R3":   # 정답 매뉴얼은 많이 써서 접힌 자국
        d.line([(0, H // 2), (W, H // 2 + 3)], fill=(196, 190, 170), width=2)
    im = im.filter(ImageFilter.UnsharpMask(1, 60, 2))
    return im


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out, exist_ok=True)
    for k, (code, (title, eng, steps)) in enumerate(MANUALS.items()):
        page(code, title, eng, steps, 50 + k).save(os.path.join(out, f"T_P2_Clue_Manual_{code}_01.png"))
