"""HOUSTON P2 비상 귀환 매뉴얼 E-07 (노션 확정안 SEQ07·08, 2026-12-13).
Run: python3 build_p2_manual_e07.py <outdir>  → T_P2_Clue_Manual_E07_01.png (512×724)
터미널 ERROR SX3852 → "EMERGENCY PROCEDURE: E-07" → 이 종이를 찾아 읽고 내비에 두 행성 탐사 식별 코드를 넣는다."""
import sys, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from build_p2_manuals import FONT, FONTB, KR, KRB, INK, RED, PAPER, wrap

STEPS = [
    "귀환 연료가 최저치 아래면 직접 귀환을 시도하지 않는다 (오류 SX3852).",
    "두 행성의 중력을 차례로 이용해 속도를 얻는다 (중력 도움 비행).",
    "항로 내비게이션에 앞서 탐사한 두 행성의 탐사 식별 코드를 모두 입력한다.",
    "출력된 경유지를 반드시 순서대로 통과하도록 조종사를 안내한다.",
    "마지막 경유지에 도착하면 조종사가 REBOOT 하여 귀환 코드를 받는다.",
    "관리자 터미널에 RETURN <귀환 코드>를 입력해 승인한 뒤 업링크 레버로 귀환 신호를 보낸다.",
]


def page(seed=57):
    W, H = 512, 724
    rng = np.random.default_rng(seed)
    a = np.zeros((H, W, 3)); a[:] = PAPER
    a += rng.normal(0, 4, (H, W, 1))
    yy, xx = np.mgrid[0:H, 0:W]
    a -= (((xx - W / 2) / W) ** 2 + ((yy - H / 2) / H) ** 2)[..., None] * 60
    for _ in range(3):
        cx, cy, r = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(30, 90)
        a -= (np.exp(-((xx - cx) ** 2 + (yy - cy) ** 2) / (2 * r * r)) * rng.uniform(8, 18))[..., None] * np.array([0.6, 0.8, 1.2])
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)); d = ImageDraw.Draw(im)
    f_s = ImageFont.truetype(FONT, 15, index=KR); f_m = ImageFont.truetype(FONT, 18, index=KR)
    f_b = ImageFont.truetype(FONTB, 24, index=KRB); f_big = ImageFont.truetype(FONTB, 64, index=KRB)
    d.text((32, 26), "B-07 비상 운항 매뉴얼", font=f_s, fill=INK)
    d.text((32, 46), "M-E07", font=f_b, fill=INK)
    bw = d.textlength("E-07", font=f_big)
    d.rectangle([W - 44 - bw, 44, W - 26, 124], outline=RED, width=3)
    d.text((W - 35 - bw, 42), "E-07", font=f_big, fill=RED)
    d.text((32, 88), "비상 귀환 절차", font=f_b, fill=INK)
    d.text((32, 120), "EMERGENCY RETURN PROCEDURE", font=f_s, fill=(90, 86, 84))
    d.line([(30, 148), (W - 30, 148)], fill=INK, width=2)
    y = 164
    for i, st in enumerate(STEPS):
        d.text((32, y), f"{i + 1}.", font=f_m, fill=RED if i in (2, 3) else INK)
        for ln in wrap(d, st, f_m, W - 96):
            d.text((60, y), ln, font=f_m, fill=INK); y += 25
        y += 9
    y += 4
    d.rectangle([30, y, W - 30, y + 74], outline=RED, width=2)
    d.text((44, y + 8), "경고", font=f_b, fill=RED)
    d.text((44, y + 40), "경유 순서를 바꾸거나 위험 구역에 3회 진입하면 기체를 잃는다.", font=f_s, fill=INK)
    d.line([(30, H - 92), (W - 30, H - 92)], fill=(120, 116, 110), width=1)
    d.text((32, H - 82), "연료 경보 시 즉시 관제 확인. 임의 항로 계산 금지.", font=f_s, fill=INK)
    d.text((32, H - 58), "2066 개정  ·  관제 B-07 보관용", font=f_s, fill=(90, 86, 84))
    st = Image.new("RGBA", (190, 60), (0, 0, 0, 0)); sd = ImageDraw.Draw(st)
    sd.rectangle([2, 2, 187, 57], outline=RED + (200,), width=3); sd.text((14, 12), "EMERGENCY ONLY", font=f_s, fill=RED + (200,))
    sd.text((14, 32), "비상시에만 개봉", font=f_s, fill=RED + (200,))
    st = st.rotate(rng.uniform(-12, -6), expand=True, resample=Image.BICUBIC)
    im.paste(st, (W - 236, H - 130), st)
    return im.filter(ImageFilter.UnsharpMask(1, 60, 2))


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out, exist_ok=True)
    page().save(os.path.join(out, "T_P2_Clue_Manual_E07_01.png"))
