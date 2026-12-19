"""HOUSTON P2 단서 v3 (2026-12-20, 노션 확정안 v3.0 SEQ02·04 기준). 도트 화풍(pixel_style) 그대로.
Run: python3 build_p2_clues_v3.py [outdir]   (기본: Assets/_Project/Textures/P2)
- T_P2_Clue_Manual_R3_01      항법 회로 복구 (정답): 정비 인증 3 / 전선표 파랑3 노랑1 빨강2 주황5 / 고장 퓨즈만 / 확인 코드 만드는 법
- T_P2_Clue_Manual_R1_01·R5   같은 양식의 다른 회로 (속임용)
- T_P2_Clue_Manual_SX_01      SX6543 정전 복구 절차 (스위치 → 노브 → 전력 → 정상화 → 복구 코드 → REBOOT)
- T_P2_Clue_PowerRule_01      PR-20 전력 운용 수칙 (v3 다섯 조건)
- T_P2_WhiteboardMemo_01      화이트보드: 관제 근무 순서 (게임 설명서, 사용자 12/20 요청으로 예전 메모 대체)
값은 노션 그대로. 숫자 정답(3125·6536)은 적지 않고 만드는 법만 적는다 (노션: P2가 읽어 주고 P1이 입력).
"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import pixel_style
pixel_style.install()
import numpy as np
from PIL import Image, ImageDraw, ImageFont
import build_p2_papers as P

INK, RED, GREY = P.INK, P.RED, P.GREY
f = P.f


def header(d, W, small, code, title, eng):
    d.text((32, 26), small, font=f(15), fill=INK)
    d.text((32, 46), code, font=f(26, 6), fill=INK)
    d.text((32, 92), title, font=f(26, 6), fill=INK)
    d.text((32, 126), eng, font=f(14), fill=GREY)
    d.line([(30, 152), (W - 30, 152)], fill=INK, width=2)


def footer(d, im, rng, W, H, note, stamp=None):
    d.line([(30, H - 92), (W - 30, H - 92)], fill=(120, 116, 110), width=1)
    d.text((32, H - 82), note, font=f(15), fill=INK)
    d.text((32, H - 58), "2049 개정  ·  관제 B-07 보관용", font=f(15), fill=GREY)
    if stamp: P.stamp(im, rng, stamp[0], stamp[1], (W - 250, H - 140))


# 노션 v3 SEQ02: R-3이 정답. R-1·R-5는 같은 양식 (번호·색만 다름)
MANUALS = {
    "R3": ("항법 회로 복구 절차", "NAV BUS", 3, "초록색", [("파랑", 3), ("노랑", 1), ("빨강", 2), ("주황", 5)]),
    "R1": ("생명 유지 회로 복구 절차", "LIFE SUPPORT", 1, "빨간색", [("파랑", 2), ("노랑", 4), ("빨강", 1), ("주황", 3)]),
    "R5": ("통신 회로 복구 절차", "COMMUNICATION", 5, "노란색", [("파랑", 5), ("노랑", 2), ("빨강", 3), ("주황", 1)]),
}
WIRE = {"파랑": (60, 90, 170), "노랑": (190, 150, 30), "빨강": (170, 40, 36), "주황": (200, 110, 40)}


def manual(code, seed):
    title, eng, auth, button, wires = MANUALS[code]
    W, H = 512, 724
    im, rng = P.paper(W, H, seed); d = ImageDraw.Draw(im)
    header(d, W, "B-07 정비 매뉴얼", "M-" + code, title, eng + " REPAIR PROCEDURE")
    big = f(64, 6); lab = code[0] + "-" + code[1:]
    bw = d.textlength(lab, font=big)
    d.rectangle([W - 44 - bw, 40, W - 26, 104], outline=INK, width=3); d.text((W - 35 - bw, 46), lab, font=big, fill=INK)
    y = 168
    d.text((32, y), "1.", font=f(19), fill=INK); d.text((60, y), "시스템 PC에 정비 인증 번호 입력", font=f(19), fill=INK)
    d.rectangle([380, y - 4, 476, y + 30], outline=RED, width=3); d.text((400, y + 2), f"{auth}", font=f(24, 6), fill=RED)
    y += 46
    d.text((32, y), "2.", font=f(19), fill=INK); d.text((60, y), f"수리판 {button} POWER 버튼", font=f(19), fill=INK)
    d.text((60, y + 24), "→ 저전력 정비 모드", font=f(19), fill=GREY)
    y += 62
    d.text((32, y), "3.", font=f(19), fill=INK); d.text((60, y), "전선 연결", font=f(19), fill=INK)
    y += 30
    d.rectangle([56, y, W - 40, y + 30 + 4 * 30], outline=INK, width=2)
    d.text((76, y + 6), "전선", font=f(15), fill=GREY); d.text((300, y + 6), "단자", font=f(15), fill=GREY)
    d.line([(56, y + 28), (W - 40, y + 28)], fill=INK, width=1)
    for k, (c, n) in enumerate(wires):
        ry = y + 34 + k * 30
        d.rectangle([76, ry + 4, 100, ry + 16], fill=WIRE[c]); d.text((112, ry), c, font=f(19), fill=INK)
        d.text((300, ry), f"{n}번", font=f(19, 6), fill=INK)
    y += 30 + 4 * 30 + 18
    d.text((32, y), "4.", font=f(19), fill=INK); d.text((60, y), "고장 표시가 뜬 퓨즈만 교체", font=f(19), fill=INK)
    d.text((60, y + 24), "정상 퓨즈는 빼지 말 것", font=f(19), fill=RED)
    y += 62
    d.text((32, y), "5.", font=f(19), fill=INK); d.text((60, y), "회로 확인 코드", font=f(19), fill=INK)
    d.text((60, y + 24), "파랑 노랑 빨강 주황 순서로", font=f(19), fill=GREY)
    d.text((60, y + 48), "단자 번호를 이어 쓴다", font=f(19), fill=GREY)
    footer(d, im, rng, W, H, "순서를 바꾸지 말 것.", ("CONTROLLED COPY", "관제실 외 반출 금지"))
    return im


def sx6543():
    W, H = 512, 724
    im, rng = P.paper(W, H, 63); d = ImageDraw.Draw(im)
    header(d, W, "B-07 비상 절차", "SX6543", "정전 복구 절차", "MAIN POWER CUTOFF  RECOVERY")
    steps = [("스위치", ["MAIN OFF → AUX ON → COMM ON"]),
             ("노브 1·2·3", ["각도는 관리자 터미널", "ERROR 조회 → 기체 모델 입력", "한 번 누를 때 30°"]),
             ("전력 재분배", ["PR-20 수칙대로 (합계 20)", "ENG는 MAIN OFF일 때만"]),
             ("전원 정상화", ["MAIN ON → AUX OFF → COMM ON"]),
             ("복구 코드", ["LIFE NAV COMM ENG 값을", "차례로 이어 4자리"]),
             ("REBOOT", [])]
    y = 170
    for i, (t, lines) in enumerate(steps):
        d.text((32, y), f"{i + 1}.", font=f(19), fill=RED if i == len(steps) - 1 else INK)
        d.text((60, y), t, font=f(19, 6), fill=RED if i == len(steps) - 1 else INK); y += 26
        for ln in lines: d.text((76, y), ln, font=f(15), fill=GREY if "→" not in ln else INK); y += 22
        y += 10
    footer(d, im, rng, W, H, "하나라도 틀리면 MAIN 복구가 거부된다.", ("MANDATORY", "반드시 지킬 것"))
    return im


def power_rule():
    W, H = 512, 724
    im, rng = P.paper(W, H, 71); d = ImageDraw.Draw(im)
    header(d, W, "B-07 기관 운용 수칙", "PR-20", "전력 운용 수칙", "POWER BUS OPERATING RULE")
    rules = [("합계는 정확히 20", True), ("LIFE 최소 6", False), ("NAV는 COMM보다 최소 2 높게", False),
             ("COMM 최소 3", False), ("ENG는 복구 완료 시 6", False), ("ENG 조정은 MAIN OFF일 때만", True)]
    y = 176
    for i, (t, red) in enumerate(rules):
        d.text((32, y), f"{i + 1}.", font=f(19), fill=RED if red else INK)
        d.text((60, y), t, font=f(24 if i == 0 else 19, 6 if i == 0 else 0), fill=RED if red else INK)
        y += 44
    y += 10
    d.rectangle([30, y, W - 30, y + 118], outline=INK, width=2)
    d.text((44, y + 10), "회로", font=f(15), fill=GREY)
    for k, n in enumerate(("LIFE", "NAV", "COMM", "ENG")): d.text((140 + k * 84, y + 10), n, font=f(15), fill=INK)
    d.line([(30, y + 32), (W - 30, y + 32)], fill=INK, width=1)
    d.text((44, y + 44), "지금", font=f(15), fill=GREY)
    d.text((44, y + 80), "목표", font=f(15), fill=GREY)
    for k in range(4):
        d.text((140 + k * 84, y + 44), "__", font=f(19), fill=(150, 146, 136))
        d.text((140 + k * 84, y + 80), "__", font=f(19), fill=(150, 146, 136))
    d.text((44, y + 126), "지금 값은 조종사에게 물을 것.", font=f(15), fill=INK)
    footer(d, im, rng, W, H, "기관 담당 서명 ______", ("MANDATORY", "반드시 지킬 것"))
    return im


PEN = "/System/Library/AssetsV2/com_apple_MobileAsset_Font8/1fb44cf128344a11e654a43ccd7a45a68026bf5d.asset/AssetData/NanumScript.ttc"


def _pen(size):
    # NanumScript.ttc: 0 = 나눔손글씨 붓, 1 = 나눔손글씨 펜
    for idx in (1, 0):
        try:
            fnt = pixel_style._truetype(PEN, size, index=idx)   # install()이 truetype을 도트 폰트로 바꿔 놓아 원본 함수로
            if "Pen" in " ".join(fnt.getname()): return fnt
        except Exception: pass
    return pixel_style._truetype(PEN, size)


def whiteboard_guide():
    """화이트보드 = 관제 근무 순서 (게임 설명서). 2026-12-20 사용자: 인쇄 글씨 말고 마커로 손으로 쓴 것처럼."""
    W, H = 1024, 688
    rng = np.random.default_rng(11)
    a = np.zeros((H, W, 3)); a[:] = (234, 236, 230)
    yy, xx = np.mgrid[0:H, 0:W]
    a -= ((xx / W - 0.5) ** 2 + (yy / H - 0.5) ** 2)[..., None] * 18          # 가장자리 살짝 어둡게
    for _ in range(14):   # 덜 지운 마커 자국 (흐린 회색 얼룩)
        cx, cy, rw, rh = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(60, 180), rng.uniform(10, 30)
        a[(((xx - cx) / rw) ** 2 + ((yy - cy) / rh) ** 2) < 1] -= rng.uniform(2, 5)
    board = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGBA")
    BLACK, BLUE, RED_, GREEN = (30, 32, 40), (34, 64, 168), (186, 36, 34), (30, 122, 56)

    def ink(layer, color):
        """마커 잉크: 획 안 농도가 고르지 않고 끝이 살짝 번진 느낌"""
        al = np.array(layer.split()[-1]).astype(np.float32)
        noise = rng.uniform(0.72, 1.0, al.shape).astype(np.float32)
        al = al * noise
        im = Image.new("RGBA", layer.size, color + (0,)); im.putalpha(Image.fromarray(np.clip(al, 0, 255).astype(np.uint8)))
        return im

    def write(x, y, text, size, color, tilt=None):
        fnt = _pen(size)
        l, t, r, b = fnt.getbbox(text)
        lay = Image.new("RGBA", (r - l + 40, b - t + 40), (0, 0, 0, 0))
        d = pixel_style._draw(lay)
        cx = 20
        for ch in text:   # 글자마다 위아래 조금씩 (손글씨 흔들림)
            d.text((cx, 20 - t + rng.normal(0, size * 0.03)), ch, font=fnt, fill=(0, 0, 0, 255), stroke_width=2, stroke_fill=(0, 0, 0, 255))   # 마커 굵기
            cx += fnt.getlength(ch) + rng.normal(0, 0.6)
        lay = pixel_style._rotate(lay, tilt if tilt is not None else rng.normal(0, 1.1), resample=Image.BICUBIC, expand=True)
        board.alpha_composite(ink(lay, color), (int(x - 20), int(y - 20)))

    def stroke(points, color, w=4):
        lay = Image.new("RGBA", board.size, (0, 0, 0, 0)); d = pixel_style._draw(lay)
        pts = []
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            n = max(2, int(np.hypot(x1 - x0, y1 - y0) / 12))
            for k in range(n):
                f = k / n
                pts.append((x0 + (x1 - x0) * f + rng.normal(0, 0.8), y0 + (y1 - y0) * f + rng.normal(0, 0.8)))
        pts.append(points[-1])
        d.line(pts, fill=(0, 0, 0, 255), width=w, joint="curve")
        board.alpha_composite(ink(lay, color))

    def arrow(x0, y0, x1, y1, color):
        stroke([(x0, y0), ((x0 + x1) / 2, (y0 + y1) / 2 + rng.normal(0, 2)), (x1, y1)], color, 3)
        ang = np.arctan2(y1 - y0, x1 - x0)
        for s_ in (2.6, -2.6):
            stroke([(x1, y1), (x1 + 13 * np.cos(ang + s_), y1 + 13 * np.sin(ang + s_))], color, 3)

    def circle(cx, cy, r, color):
        th = np.linspace(0.3, 2 * np.pi + 0.7, 26)   # 한 바퀴 넘게 그어 끝이 겹치게
        stroke([(cx + r * 1.15 * np.cos(t) + rng.normal(0, 1.2), cy + r * np.sin(t) + rng.normal(0, 1.2)) for t in th], color, 3)

    write(28, 6, "관제 근무 순서", 80, BLACK, tilt=-1.5)
    stroke([(30, 90), (220, 88), (430, 92)], BLACK, 4)
    steps = [("잔해 모양 듣기", "기록 도면", "이름 찾아 터미널"),
             ("매뉴얼 번호", "정비 바인더", "읽어 주기"),
             ("조종사 좌표", "항로 화면", "지도 보고 방향"),
             ("오류 코드", "터미널", "전력은 PR-20"),
             ("탐사 코드", "터미널", "다음 좌표는 항로"),
             ("연료 오류", "매뉴얼 E-07", "항로에 탐사 코드 2개"),
             ("귀환 코드", "터미널", "승인!")]
    y = 100
    for i, (a1, a2, a3) in enumerate(steps):
        write(30, y - 2, str(i + 1), 52, RED_, tilt=0)
        circle(42, y + 24, 21, RED_)
        x = 76
        write(x, y, a1, 50, BLACK); x += _pen(50).getlength(a1) + 12
        arrow(x, y + 28, x + 36, y + 28, BLACK); x += 48
        write(x, y, a2, 50, BLACK)
        write(96, y + 40, "→ " + a3, 44, BLUE)
        y += 80
    # 오른쪽: 의자 화면 세 개 (손으로 그린 상자)
    x0 = 612
    stroke([(x0 - 14, 22), (W - 26, 18), (W - 22, 312), (x0 - 10, 316), (x0 - 14, 22)], (110, 112, 118), 3)
    write(x0, 24, "의자에 앉아서!", 62, BLACK, tilt=-2)
    for k, (pos, name, what, c) in enumerate((("왼쪽", "터미널", "이름 · 코드", GREEN), ("가운데", "항로", "좌표", BLUE),
                                               ("오른쪽", "생체", "내 몸 상태", RED_))):
        ry = 100 + k * 72
        write(x0 + 4, ry, pos, 48, (80, 82, 92))
        write(x0 + 130, ry - 6, name, 56, c)
        write(x0 + 130, ry + 34, what, 42, BLACK)
    write(x0, 346, "약 08:00 · 20:00", 50, BLUE)
    write(x0, 406, "숨차면 의료 캡슐", 52, RED_)
    stroke([(x0, 458), (x0 + 300, 461)], RED_, 3)
    write(x0, 486, "계속 말 걸 것", 54, BLACK, tilt=2)
    write(x0 + 170, 606, "NOW 2071", 44, (90, 92, 100))
    return board.convert("RGB")


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P2"))
    for k, code in enumerate(("R3", "R1", "R5")):
        manual(code, 50 + k).save(os.path.join(out, f"T_P2_Clue_Manual_{code}_01.png"))
    sx6543().save(os.path.join(out, "T_P2_Clue_Manual_SX_01.png"))
    power_rule().save(os.path.join(out, "T_P2_Clue_PowerRule_01.png"))
    pixel_style._save(whiteboard_guide(), os.path.join(out, "T_P2_WhiteboardMemo_01.png"))   # 손글씨라 24색 줄이기 안 함
    print("saved to", out)
