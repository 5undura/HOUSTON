"""HOUSTON P2 종이 단서 2차 (2026-11-29, 구현설계 노션 개정판 값 = 확정값).
Run: python3 build_p2_papers.py [outdir]   (기본: Assets/_Project/Textures/P2)
- T_P2_Clue_PowerRule_01      부하 조정 수칙 (SEQ07)                  512x724 세로
- T_P2_Clue_MedRecord_01      의료 기록 (질병 스토리)                  512x724
- T_P2_Clue_Quarantine_01     격리 공지 (질병 스토리)                  512x724
- T_P2_Clue_PersonalNote_01   개인 메모 (P1과의 관계)                  512x724
- T_P2_Clue_ShipPlan_01       P1 탐사선 도면 + 수리 패널 R-1/R-3/R-5 위치 (SEQ02 힌트)  724x512 가로
- T_P2_Clue_VesselPlan_HX01.. 미귀환 탐사선 외형 도면 6장 (SEQ01, 노션 "과거 기록은 종이")  724x512 가로
"""
import sys, os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

FONT = "/System/Library/Fonts/AppleSDGothicNeo.ttc"
REG, MED, BOLD = 0, 2, 6
INK = (38, 36, 40); RED = (150, 40, 36); PAPER = (222, 216, 196); GREY = (96, 92, 88)
BP = (34, 62, 104); BPL = (196, 214, 232); BPD = (120, 150, 190)       # 청사진

# 구현설계 SEQ01 표 (띠, 패널, 안테나)
VESSELS = [("HX-01", "ARGO", 0, None, "rect", 2, "dish"), ("HX-03", "KESTREL", 1, "orange", "tri", 3, "ring"),
           ("HX-04", "MARLOW", 2, "orange", "tri", 3, "ring"), ("HX-07", "TALOS", 1, "blue", "rect", 4, "ring"),
           ("HX-09", "ORPHEUS", 0, None, "rect", 2, "ring"), ("HX-12", "WREN", 1, "orange", "rect", 2, "dish")]


def f(size, w=REG): return ImageFont.truetype(FONT, size, index=w)


def paper(W, H, seed, base=PAPER, stains=3):
    rng = np.random.default_rng(seed)
    a = np.zeros((H, W, 3)); a[:] = base
    a += rng.normal(0, 4, (H, W, 1))
    yy, xx = np.mgrid[0:H, 0:W]
    a -= (((xx - W / 2) / W) ** 2 + ((yy - H / 2) / H) ** 2)[..., None] * 60
    for _ in range(stains):
        cx, cy, r = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(30, 90)
        a -= (np.exp(-((xx - cx) ** 2 + (yy - cy) ** 2) / (2 * r * r)) * rng.uniform(8, 18))[..., None] * np.array([0.6, 0.8, 1.2])
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), rng


def wrap(d, text, font, width):
    out, line = [], ""
    for ch in text:
        if d.textlength(line + ch, font=font) > width and line:
            cut = line.rfind(" ")
            if cut > 0: out.append(line[:cut]); line = line[cut + 1:] + ch
            else: out.append(line); line = ch
        else: line += ch
    if line: out.append(line)
    return out


def para(d, x, y, text, font, width, fill=INK, lh=26):
    for ln in wrap(d, text, font, width):
        d.text((x, y), ln, font=font, fill=fill); y += lh
    return y


def stamp(im, rng, l1, l2, pos):
    st = Image.new("RGBA", (200, 60), (0, 0, 0, 0)); sd = ImageDraw.Draw(st)
    sd.rectangle([2, 2, 197, 57], outline=RED + (200,), width=3)
    sd.text((14, 10), l1, font=f(15, BOLD), fill=RED + (200,)); sd.text((14, 32), l2, font=f(15), fill=RED + (200,))
    st = st.rotate(rng.uniform(-12, -5), expand=True, resample=Image.BICUBIC)
    im.paste(st, pos, st)


def finish(im): return im.filter(ImageFilter.UnsharpMask(1, 60, 2))


# ── 1. 부하 조정 수칙 (SEQ07)
def power_rule():
    W, H = 512, 724
    im, rng = paper(W, H, 71); d = ImageDraw.Draw(im)
    d.text((32, 26), "B-07 기관 운용 수칙", font=f(15), fill=INK)
    d.text((32, 46), "PR-20", font=f(26, BOLD), fill=INK)
    d.text((32, 92), "전력 버스 부하 조정 수칙", font=f(26, BOLD), fill=INK)
    d.text((32, 126), "POWER BUS LOAD ADJUSTMENT RULE", font=f(14), fill=GREY)
    d.line([(30, 152), (W - 30, 152)], fill=INK, width=2)
    y = 172
    rules = ["합계가 버스 용량(20)을 넘는 동안에는 어떤 장치의 부하도 올리지 않는다. 먼저 내려라.",
             "귀환 분사 중에는 엔진(ENG) 부하를 바꾸지 않는다.",
             "목표 배분은 관제 전력 모델 화면의 조건으로 계산한다.",
             "모든 조정이 끝나면 COMMIT, 관제와 초읽기를 맞춰 재시작한다.",
             "규칙 위반이 세 번 쌓이면 버스가 차단된다. 복구할 수 없다."]
    for i, t in enumerate(rules):
        d.text((32, y), f"{i + 1}.", font=f(19, MED), fill=RED if i in (0, 4) else INK)
        y = para(d, 60, y, t, f(19, MED), W - 96, RED if i in (0, 4) else INK, 28) + 12
    d.rectangle([30, y + 6, W - 30, y + 96], outline=INK, width=2)
    d.text((44, y + 16), "예) 현재 합계 24 → 높은 쪽부터 내려 20 이하로", font=f(16), fill=INK)
    d.text((44, y + 42), "    그다음에 낮은 쪽을 올린다.", font=f(16), fill=INK)
    d.text((44, y + 68), "    순서를 바꾸면 경고 1회.", font=f(16), fill=RED)
    d.line([(30, H - 92), (W - 30, H - 92)], fill=(120, 116, 110), width=1)
    d.text((32, H - 82), "기관 담당 서명 ______    2066 개정", font=f(15), fill=GREY)
    stamp(im, rng, "MANDATORY", "반드시 지킬 것", (W - 250, H - 175))
    return finish(im)


# ── 2. 의료 기록
def med_record():
    W, H = 512, 724
    im, rng = paper(W, H, 72, base=(214, 220, 214)); d = ImageDraw.Draw(im)
    d.text((32, 24), "B-07 의료 구역  진료 기록", font=f(15), fill=INK)
    d.text((32, 46), "MED-2217", font=f(26, BOLD), fill=INK)
    for k, (a, b) in enumerate((("대상", "관제사 OP-2217"), ("진단", "원인 불명 호흡기 질환 (B-07 유행형)"),
                                ("최초 증상", "2071. 03. 14"), ("격리 단계", "3단계 (관제동 봉쇄)"))):
        y = 96 + k * 30; d.text((32, y), a, font=f(17, BOLD), fill=INK); d.text((140, y), b, font=f(17), fill=INK)
    d.line([(30, 220), (W - 30, 220)], fill=INK, width=2)
    d.text((32, 232), "증상 경과", font=f(19, BOLD), fill=INK)
    log = [("03.14", "마른 기침, 미열"), ("03.29", "작업 중 숨 가쁨. 화면 앞에 오래 있으면 시야가 붉어짐"),
           ("04.09", "말을 길게 하기 어려움. 호흡 보조 캡슐 하루 3회"), ("04.21", "짧은 실신 1회 (콘솔 앞). 약 복용량 늘림"),
           ("05.02", "의료진 마지막 근무일. 이후 기록은 본인 작성")]
    y = 266
    for dt, t in log:
        d.text((32, y), dt, font=f(16, BOLD), fill=INK); y = para(d, 100, y, t, f(16), W - 136, INK, 23) + 8
    d.text((32, y + 8), "처방", font=f(19, BOLD), fill=INK)
    y = para(d, 32, y + 40, "무리하면 쓰러진다. 붉게 보이면 바로 작업을 멈추고 캡슐이나 침대에서 쉴 것. 약은 3병뿐. 아껴 쓸 것.", f(16), W - 64, RED, 24)
    d.text((300, H - 60), "의료관 ___ (서명 없음)", font=f(14), fill=GREY)
    stamp(im, rng, "CONFIDENTIAL", "의료 구역 외 열람 금지", (36, H - 150))
    return finish(im)


# ── 3. 격리 공지
def quarantine():
    W, H = 512, 724
    im, rng = paper(W, H, 73, base=(226, 214, 170)); d = ImageDraw.Draw(im)
    d.rectangle([20, 20, W - 20, 110], fill=(170, 40, 34))
    d.text((40, 30), "격 리  공 지", font=f(40, BOLD), fill=(240, 230, 210))
    d.text((44, 80), "QUARANTINE NOTICE  ·  SECTOR B-07", font=f(15, MED), fill=(240, 230, 210))
    y = 140
    for t in ["관제동 B-07은 오늘부로 전면 봉쇄된다.",
              "원인 불명의 호흡기 질환이 지하 거주구 전체로 번지고 있다. 감염자는 숨이 가빠지고, 시야가 붉어지며, 말을 잃고, 끝내 쓰러진다.",
              "증상이 있는 인원은 의료 구역의 호흡 보조 캡슐을 사용하고 외부로 나가지 말 것.",
              "탐사선 HX-21 관제는 마지막 한 명이 남을 때까지 유지한다.",
              "지상 구조대 도착 예정: 미정"]:
        y = para(d, 36, y, t, f(19, MED), W - 72, INK, 29) + 14
    d.line([(30, H - 120), (W - 30, H - 120)], fill=INK, width=2)
    d.text((36, H - 106), "2071. 04. 02   지하 거주구 방역 본부", font=f(16), fill=INK)
    # 찢어진 아래 귀퉁이 + 테이프
    d.polygon([(W - 120, H), (W, H - 70), (W, H)], fill=(30, 30, 30))
    d.rectangle([W // 2 - 50, 0, W // 2 + 50, 18], fill=(200, 196, 170))
    return finish(im)


# ── 4. 개인 메모 (손글씨 느낌: 기울임 + 흔들림)
def personal_note():
    W, H = 512, 724
    im, rng = paper(W, H, 74, base=(230, 224, 200), stains=4); d = ImageDraw.Draw(im)
    for y in range(80, H - 30, 34): d.line([(24, y), (W - 24, y)], fill=(170, 186, 200), width=1)
    d.line([(64, 0), (64, H)], fill=(200, 120, 120), width=1)
    import clue_fonts   # 손글씨 = 동해독도 (2026-12-20)
    lines = ["5월 9일", "", "오늘 마지막으로 남은 정비사도 안 일어났다.",
             "이제 관제실엔 나 혼자다.", "",
             "HX-21 신호는 석 달째 없다.", "그래도 콘솔은 끄지 않는다.",
             "너는 늘 늦게 대답했으니까.", "",
             "돌아오면 같이 라디오 고치자.", "약속했잖아.", "",
             "숨이 차서 말이 안 나오면", "적어서라도 알려 줄게.", "                              - 휴스턴"]
    y = 50
    for t in lines:
        if t:
            ln = Image.new("RGBA", (W, 40), (0, 0, 0, 0)); ld = ImageDraw.ImageDraw(ln)
            ld.text((0, 2), t, font=clue_fonts.hand(35), fill=(34, 36, 70, 245))
            ln = ln.rotate(rng.uniform(-1.6, 1.2), resample=Image.BICUBIC)
            im.paste(ln, (78 + int(rng.uniform(-3, 3)), y), ln)
        y += 34
    d.line([(80, 594), (340, 588)], fill=(40, 44, 96), width=2)          # 지운 줄
    return finish(im)


# ── 5. P1 탐사선 도면 + 수리 패널 위치
def blueprint_base(W, H, seed):
    rng = np.random.default_rng(seed)
    a = np.zeros((H, W, 3)); a[:] = BP; a += rng.normal(0, 5, (H, W, 1))
    yy, xx = np.mgrid[0:H, 0:W]
    a -= (((xx - W / 2) / W) ** 2 + ((yy - H / 2) / H) ** 2)[..., None] * 40
    g = ((xx % 24 == 0) | (yy % 24 == 0))
    a = np.where(g[..., None], a * 1.18, a)
    for _ in range(3):
        cx, cy, r = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(40, 100)
        a += (np.exp(-((xx - cx) ** 2 + (yy - cy) ** 2) / (2 * r * r)) * 30)[..., None] * np.array([0.9, 0.8, 0.5])
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), rng


def ship_plan():
    W, H = 724, 512
    im, rng = blueprint_base(W, H, 75); d = ImageDraw.Draw(im)
    d.text((24, 18), "HX-21 탐사선  내부 배치도", font=f(24, BOLD), fill=BPL)
    d.text((24, 50), "DECK PLAN  ·  REPAIR PANEL LOCATIONS", font=f(14), fill=BPD)
    # 선체 단면 (캡슐형)
    x0, y0, x1, y1 = 90, 140, 640, 380
    d.rounded_rectangle([x0, y0, x1, y1], radius=110, outline=BPL, width=3)
    d.line([(x0 + 150, y0), (x0 + 150, y1)], fill=BPD, width=2); d.line([(x1 - 160, y0), (x1 - 160, y1)], fill=BPD, width=2)
    d.text((x0 + 30, y0 + 105), "기관부", font=f(16), fill=BPD); d.text((x0 + 230, y0 + 20), "조종실 (4면)", font=f(16), fill=BPD)
    d.text((x1 - 135, y0 + 105), "통신부", font=f(16), fill=BPD)
    cx0, cy0, cx1, cy1 = x0 + 175, y0 + 50, x1 - 185, y1 - 40                      # 조종실 4면
    d.rectangle([cx0, cy0, cx1, cy1], outline=BPL, width=2)
    mx, my = (cx0 + cx1) // 2, (cy0 + cy1) // 2
    d.line([(cx0, cy0), (cx1, cy1)], fill=BPD); d.line([(cx1, cy0), (cx0, cy1)], fill=BPD)
    for t, (px, py) in (("1 조종", (mx - 22, cy0 + 8)), ("2 카메라", (cx1 - 64, my - 9)),
                        ("3 시스템PC", (mx - 38, cy1 - 26)), ("4 수리", (cx0 + 8, my - 9))):
        d.text((px, py), t, font=f(14), fill=BPD)
    for code, (px, py), lab in (("R-1", (x0 + 70, y1 - 60), "생명 유지"), ("R-3", (mx + 60, y1 + 0), "항법 버스"),
                                ("R-5", (x1 - 90, y0 + 50), "통신")):
        d.rectangle([px - 14, py - 10, px + 14, py + 10], outline=(240, 200, 120), width=3)
        if code == "R-3": py += 18   # 선체 선과 겹치지 않게
        d.text((px + 20, py - 12), code, font=f(18, BOLD), fill=(240, 200, 120))
        d.text((px + 20, py + 9), lab, font=f(13), fill=(240, 200, 120))
    d.line([(mx + 60, y1 + 10), (mx + 60, H - 70)], fill=(240, 200, 120), width=1)
    d.text((mx - 20, H - 66), "조종 장치 옆 하부 패널", font=f(14), fill=(240, 200, 120))
    d.text((24, H - 36), "B-07 기술부  ·  2049 / 사본", font=f(13), fill=BPD)
    return finish(im)


def vessel_plan(v, seed):
    sid, name, stripes, scol, ptype, pcount, ant = v
    W, H = 724, 512
    im, rng = blueprint_base(W, H, seed); d = ImageDraw.Draw(im)
    d.text((24, 18), f"{sid}", font=f(30, BOLD), fill=BPL)        # 12/8: 이름은 현황판에만 (터미널 입력에 이름이 필요 → 현황판으로 동선)
    d.text((24, 58), "외형 도면  ·  EXTERIOR PROFILE", font=f(14), fill=BPD)
    cx, cy = 330, 270
    d.rounded_rectangle([cx - 150, cy - 46, cx + 150, cy + 46], radius=40, outline=BPL, width=3)     # 선체
    d.polygon([(cx + 150, cy - 30), (cx + 200, cy), (cx + 150, cy + 30)], outline=BPL)              # 기수
    d.rectangle([cx - 180, cy - 24, cx - 150, cy + 24], outline=BPL, width=2)                        # 엔진
    for k in range(stripes):                                                                         # 띠
        sx = cx - 40 + k * 22
        d.rectangle([sx, cy - 46, sx + 10, cy + 46], fill=(220, 150, 80) if scol == "orange" else (120, 170, 240))
    for k in range(pcount):                                                                          # 태양 패널
        top = k % 2 == 0; off = (k // 2) * 70 - (35 if pcount > 2 else 0)
        px = cx - 60 + off; py0 = cy - 46 if top else cy + 46; dy = -1 if top else 1
        if ptype == "tri":
            d.polygon([(px - 30, py0), (px + 30, py0), (px, py0 + dy * 90)], outline=BPL)
            d.line([(px, py0), (px, py0 + dy * 70)], fill=BPD)
        else:
            d.rectangle([px - 28, min(py0, py0 + dy * 80), px + 28, max(py0, py0 + dy * 80)], outline=BPL, width=2)
            for g in range(1, 4): d.line([(px - 28, py0 + dy * g * 20), (px + 28, py0 + dy * g * 20)], fill=BPD)
    ax, ay = cx + 110, cy - 46                                                                       # 안테나
    d.line([(ax, ay), (ax, ay - 40)], fill=BPL, width=2)
    if ant == "dish": d.arc([ax - 26, ay - 70, ax + 26, ay - 30], 200, 340, fill=BPL, width=3)
    else: d.ellipse([ax - 16, ay - 72, ax + 16, ay - 40], outline=BPL, width=3)
    # 제원표
    tx = 560
    d.rectangle([tx - 10, 100, W - 20, 330], outline=BPD, width=1)
    rows = [("띠", f"{['없음', '1줄', '2줄'][stripes]}" + ("" if not scol else (" 주황" if scol == "orange" else " 파랑"))),
            ("패널", f"{'삼각' if ptype == 'tri' else '직사각'} {pcount}장"), ("안테나", "접시" if ant == "dish" else "고리")]
    for k, (a, b) in enumerate(rows):
        d.text((tx, 112 + k * 64), a, font=f(14), fill=BPD); d.text((tx, 132 + k * 64), b, font=f(20, BOLD), fill=BPL)
    d.text((24, H - 36), f"B-07 기록 보관  ·  {sid}", font=f(13), fill=BPD)
    return finish(im)


def draw_ship(d, cx, cy, sc, v):
    """선체 외형 (vessel_plan과 같은 그림, sc 배율)"""
    sid, name, stripes, scol, ptype, pcount, ant = v
    S = lambda a: int(round(a * sc))
    d.rounded_rectangle([cx - S(150), cy - S(46), cx + S(150), cy + S(46)], radius=S(40), outline=BPL, width=2)
    d.polygon([(cx + S(150), cy - S(30)), (cx + S(200), cy), (cx + S(150), cy + S(30))], outline=BPL)
    d.rectangle([cx - S(180), cy - S(24), cx - S(150), cy + S(24)], outline=BPL, width=2)
    for k in range(stripes):
        sx = cx - S(40) + k * S(22)
        d.rectangle([sx, cy - S(46), sx + S(10), cy + S(46)], fill=(220, 150, 80) if scol == "orange" else (120, 170, 240))
    for k in range(pcount):
        top = k % 2 == 0; off = (k // 2) * S(70) - (S(35) if pcount > 2 else 0)
        px = cx - S(60) + off; py0 = cy - S(46) if top else cy + S(46); dy = -1 if top else 1
        if ptype == "tri":
            d.polygon([(px - S(30), py0), (px + S(30), py0), (px, py0 + dy * S(90))], outline=BPL)
            d.line([(px, py0), (px, py0 + dy * S(70))], fill=BPD)
        else:
            d.rectangle([px - S(28), min(py0, py0 + dy * S(80)), px + S(28), max(py0, py0 + dy * S(80))], outline=BPL, width=2)
            for g in range(1, 4): d.line([(px - S(28), py0 + dy * g * S(20)), (px + S(28), py0 + dy * g * S(20))], fill=BPD)
    ax, ay = cx + S(110), cy - S(46)
    d.line([(ax, ay), (ax, ay - S(40))], fill=BPL, width=2)
    if ant == "dish": d.arc([ax - S(26), ay - S(70), ax + S(26), ay - S(30)], 200, 340, fill=BPL, width=2)
    else: d.ellipse([ax - S(16), ay - S(72), ax + S(16), ay - S(40)], outline=BPL, width=2)


def vessel_pair(pair, idx, seed):
    """12/8: 도면 6장 → 2척씩 3장 (선반 한 칸에 나란히 놓기 위해). ID만, 이름 없음, 메모 없음"""
    W, H = 724, 512
    im, rng = blueprint_base(W, H, seed); d = ImageDraw.Draw(im)
    d.text((24, 16), "미귀환 탐사선 외형 도면", font=f(22, BOLD), fill=BPL)
    d.text((24, 46), f"EXTERIOR PROFILES  ·  {idx} / 3", font=f(14), fill=BPD)
    for k, v in enumerate(pair):
        sid, name, stripes, scol, ptype, pcount, ant = v
        y0 = 78 + k * 210
        d.rectangle([20, y0, W - 20, y0 + 196], outline=BPD, width=1)
        d.text((36, y0 + 10), sid, font=f(30, BOLD), fill=BPL)
        draw_ship(d, 290, y0 + 108, 0.62, v)
        tx = 520
        rows = [("띠", f"{['없음', '1줄', '2줄'][stripes]}" + ("" if not scol else (" 주황" if scol == "orange" else " 파랑"))),
                ("패널", f"{'삼각' if ptype == 'tri' else '직사각'} {pcount}장"), ("안테나", "접시" if ant == "dish" else "고리")]
        for j, (a, b) in enumerate(rows):
            d.text((tx, y0 + 18 + j * 56), a, font=f(13), fill=BPD); d.text((tx, y0 + 36 + j * 56), b, font=f(19, BOLD), fill=BPL)
    d.text((24, H - 24), "B-07 기록 보관  ·  사본", font=f(13), fill=BPD)
    return finish(im)


PAIRS = (("A", VESSELS[0:2]), ("B", VESSELS[2:4]), ("C", VESSELS[4:6]))


if __name__ == "__main__":
    here = os.path.dirname(os.path.abspath(__file__))
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(here, "../../../Assets/_Project/Textures/P2"))
    os.makedirs(out, exist_ok=True)
    for n, fn in (("PowerRule", power_rule), ("MedRecord", med_record), ("Quarantine", quarantine),
                  ("PersonalNote", personal_note), ("ShipPlan", ship_plan)):
        fn().save(os.path.join(out, f"T_P2_Clue_{n}_01.png"))
    for k, v in enumerate(VESSELS):
        vessel_plan(v, 80 + k).save(os.path.join(out, f"T_P2_Clue_VesselPlan_{v[0].replace('-', '')}_01.png"))
    for k, (tag, pair) in enumerate(PAIRS):
        vessel_pair(pair, k + 1, 90 + k).save(os.path.join(out, f"T_P2_Clue_VesselPlans_{tag}_01.png"))
    print("saved to", out)
