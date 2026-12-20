"""HOUSTON P2 단서 v3 (2026-12-20, 노션 확정안 v3.0 SEQ02·04 기준). 도트 화풍(pixel_style) 그대로.
Run: python3 build_p2_clues_v3.py [outdir] [--whiteboard]   (기본: Assets/_Project/Textures/P2, --whiteboard = 화이트보드만)
- T_P2_Clue_Manual_R3_01      항법 회로 복구 (정답): 정비 인증 3 / 전선표 파랑3 노랑1 빨강2 주황5 / 고장 퓨즈만 / 확인 코드 만드는 법
- T_P2_Clue_Manual_R1_01·R5   같은 양식의 다른 회로 (속임용)
- T_P2_Clue_Manual_SX_01      SX6543 정전 복구 절차 (스위치 → 노브 → 전력 → 정상화 → 복구 코드 → REBOOT)
- T_P2_Clue_PowerRule_01      PR-20 전력 운용 수칙 (v3 다섯 조건)
- T_P2_WhiteboardMemo_01      화이트보드: 게임 스토리 흐름 6줄 + 의자 화면 안내 (사용자 12/20: 근무 순서 말고 스토리)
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
    # 2026-12-20 사용자: 펜은 너무 동글동글해 무섭지 않음 → 각지고 거친 붓으로
    for idx in (0, 1):
        try:
            fnt = pixel_style._truetype(PEN, size, index=idx)   # install()이 truetype을 도트 폰트로 바꿔 놓아 원본 함수로
            if "Brush" in " ".join(fnt.getname()): return fnt
        except Exception: pass
    return pixel_style._truetype(PEN, size)


def whiteboard_guide():
    """화이트보드 = 게임 스토리 흐름 (조종사 찾기 → 돕기 → 새 행성 → 귀환). 2026-12-20 사용자: 마커 손글씨, 멀리서도 읽히게."""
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
        noise = rng.uniform(0.80, 1.0, al.shape).astype(np.float32)
        al = al * noise
        dry = rng.uniform(0, 1, al.shape) < 0.10          # 마른 마커: 획 안에 듬성듬성 빈 점
        al[dry] *= 0.35
        im = Image.new("RGBA", layer.size, color + (0,)); im.putalpha(Image.fromarray(np.clip(al, 0, 255).astype(np.uint8)))
        return im

    def write(x, y, text, size, color, tilt=None, shake=0.0):
        fnt = _pen(size)
        l, t, r, b = fnt.getbbox(text)
        lay = Image.new("RGBA", (int(r - l + 40 + size * shake * len(text) * 0.3), int(b - t + 40 + size * shake * 1.2)), (0, 0, 0, 0))
        d = pixel_style._draw(lay)
        cx = 20
        sw = 2 if size >= 70 else 1   # 2026-12-20 외곽선이 두꺼우면(3) 붓 글씨 각이 뭉개져 동글해지고, 1이면 멀리서 사라짐 → 큰 글씨 2
        for ch in text:   # 글자마다 위아래 조금씩 (손글씨 흔들림). shake: 손이 떨려 글자마다 튐
            if shake > 0 and ch != " ":
                cs = max(10, int(size * (1 + rng.normal(0, 0.12 * shake))))
                g = Image.new("RGBA", (cs * 2, cs * 2), (0, 0, 0, 0))
                pixel_style._draw(g).text((cs * 0.4, cs * 0.3), ch, font=_pen(cs), fill=(0, 0, 0, 255), stroke_width=sw, stroke_fill=(0, 0, 0, 255))
                g = pixel_style._rotate(g, rng.normal(0, 9 * shake), resample=Image.BICUBIC)
                lay.alpha_composite(g, (int(max(0, cx - cs * 0.4)), int(max(0, 20 - t - cs * 0.3 + rng.normal(0, size * 0.09 * shake) + size * shake * 0.5))))
                cx += cs * 0.62 * (fnt.getlength(ch) / max(1, size * 0.62)) + rng.normal(0, 2 * shake)
                continue
            d.text((cx, 20 - t + rng.normal(0, size * 0.03)), ch, font=fnt, fill=(0, 0, 0, 255), stroke_width=sw, stroke_fill=(0, 0, 0, 255))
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
        stroke([(cx + r * 1.15 * np.cos(t) + rng.normal(0, 1.2), cy + r * np.sin(t) + rng.normal(0, 1.2)) for t in th], color, 4)

    # 2026-12-20 사용자: 근무 순서 말고 게임 스토리 흐름. 멀리서도 읽히게 줄 수 적게, 글자 크게.
    # 근거: 핸드오프 문서 세계관·INTRO·SEQ01~07·ENDING 01 (claude_houston.md 33~82행). 정답 숫자·코드는 안 적음.
    # 2026-12-20 2차 사용자: "절박해 보이지 않음, 공포게임인데" → 혼자 남은 사람이 급하게 쓰고 지우고 다시 쓴 판.
    #   덜 지운 예전 글씨, 손바닥으로 문댄 자국, 갈수록 흐트러지는 글씨, 몇 번이나 그은 밑줄·동그라미, 날짜 세는 막대.
    #   개인 메모(T_P2_Clue_PersonalNote_01 "마지막으로 남은 정비사도 안 일어났다")와 맞춰 "남은 사람: 나".
    ghost = Image.new("RGBA", board.size, (0, 0, 0, 0))
    def ghost_write(x, y, text, size, tilt):
        fnt = _pen(size); lay = Image.new("RGBA", (int(fnt.getlength(text)) + 60, size * 2), (0, 0, 0, 0))
        pixel_style._draw(lay).text((20, 10), text, font=fnt, fill=(0, 0, 0, 255), stroke_width=2, stroke_fill=(0, 0, 0, 255))
        lay = pixel_style._rotate(lay, tilt, resample=Image.BICUBIC, expand=True); ghost.alpha_composite(lay, (int(x), int(y)))
    for k, t_ in enumerate(("교대 06:00", "정비 B-2 확인", "식량 배급 3/일", "통신 재시도", "보고서 제출", "응답 없음", "응답 없음")):
        ghost_write(rng.uniform(60, 760), 40 + k * 92 + rng.uniform(-20, 20), t_, int(rng.uniform(50, 80)), rng.normal(0, 4))
    ga = np.array(ghost.split()[-1]).astype(np.float32) * 0.13
    for _ in range(5):   # 손바닥으로 문대 지운 결: 가로로 길게 더 흐리게
        cy, h_ = rng.uniform(0, H), rng.uniform(40, 90)
        ga[np.abs(yy - cy) < h_] *= rng.uniform(0.3, 0.7)
    board.alpha_composite(Image.merge("RGBA", [Image.new("L", board.size, v) for v in (70, 74, 84)] + [Image.fromarray(np.clip(ga, 0, 255).astype(np.uint8))]))
    smear = np.zeros((H, W), np.float32)   # 지운 자국 위 회색 번짐 + 구석 손때
    for _ in range(9):
        cx, cy, rw, rh = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(80, 240), rng.uniform(14, 40)
        smear[(((xx - cx) / rw) ** 2 + ((yy - cy) / rh) ** 2) < 1] += rng.uniform(10, 22)
    smear += np.clip(1 - np.minimum.reduce([xx, yy, W - xx, H - yy]) / 70.0, 0, 1) * 40
    board.alpha_composite(Image.merge("RGBA", [Image.new("L", board.size, v) for v in (60, 58, 54)] + [Image.fromarray(np.clip(smear, 0, 255).astype(np.uint8))]))
    hand = np.zeros((H, W), np.float32); hx, hy = 905, 250   # 젖은 손으로 짚고 끌어내린 자국 (오른쪽 상자 옆)
    for drag in range(0, 70, 6):
        m = (((xx - hx) / 46) ** 2 + ((yy - hy - drag) / 56) ** 2) < 1
        for fx, fy, fr in ((-38, -70, 11), (-14, -88, 12), (10, -90, 12), (33, -76, 11), (58, -28, 10)):
            m |= (((xx - hx - fx) / fr) ** 2 + ((yy - hy - drag - fy) / (fr * 2.6)) ** 2) < 1
        hand[m] += 7
    hand *= rng.uniform(0.6, 1.0, hand.shape).astype(np.float32)
    board.alpha_composite(Image.merge("RGBA", [Image.new("L", board.size, v) for v in (58, 50, 46)] + [Image.fromarray(np.clip(hand, 0, 110).astype(np.uint8))]))

    # 제목: 빨강, 세 번 그은 밑줄
    write(30, 2, "지구엔 시간이 없다", 100, RED_, tilt=-2.2)
    for k in range(3):
        stroke([(28 + k * 6, 108 + k * 7), (310, 104 + k * 9 + rng.normal(0, 2)), (600 - k * 40, 112 + k * 6)], RED_, 5 - k)
    story = [("HOUSTON 신호 찾기", BLACK),     # SEQ01: 끊겼던 P1 신호, 잔해로 위치 특정
             ("조종사 살리기", BLACK),         # SEQ02·04·07: 회로 수리·정전·전력 복구
             ("항로 다시 잡기", BLUE),         # SEQ03·05: 항로 분석, 경로 이탈 → 수정
             ("행성 A · B 조사", BLUE),        # SEQ04~06: 두 미조사 행성 탐사
             ("살 수 있는 별 찾기", RED_),      # 한 줄 기획: 새 거주 가능 행성
             ("둘 다 살아서 귀환", BLACK)]      # ENDING 01: 귀환, 인류에게 희망
    y = 132
    for i, (line, c) in enumerate(story):
        mess = 0.4 + i / 4.0                        # 아래로 갈수록 급하게: 더 기울고 들쭉날쭉
        write(38, y + 22, str(i + 1), 64, RED_, tilt=rng.normal(0, 4))
        circle(52, y + 48, 28, RED_)
        lx, ly_, ls, lt = 96 + rng.normal(0, 6) * mess, y + rng.normal(0, 4) * mess, int(84 - 4 * mess + rng.normal(0, 3)), rng.normal(0, 1.2) + (2.8 if i % 2 else -2.4) * mess
        write(lx, ly_ - 10 * mess, line, ls, c, tilt=lt, shake=0.22 + 0.18 * mess)   # 손 떨림 (읽히는 한도)
        y += 90
    # 5번(목표): 동그라미 여러 번 + 밑줄 두 번
    w5 = _pen(84).getlength(story[4][0]); y5 = 132 + 4 * 90
    for k in range(3):
        th = np.linspace(0.1 + k, 2 * np.pi + 0.9 + k, 34)
        stroke([(96 + w5 / 2 + (w5 / 2 + 26 + k * 6) * np.cos(t) + rng.normal(0, 2), y5 + 44 + (52 + k * 5) * np.sin(t) + rng.normal(0, 2)) for t in th], RED_, 4)
    write(124 + w5, y5 - 6, "!!", 80, RED_, tilt=6)
    # 6번 옆: 작게 덧붙인 말
    write(540, 132 + 5 * 90 - 6, "제발", 52, RED_, tilt=-9, shake=0.5)
    # 위 오른쪽: 썼다가 거칠게 그어 버린 말
    write(668, 18, "구조 온다", 64, BLACK, tilt=-3)
    for k in range(7):
        stroke([(660 + rng.normal(0, 4), 46 + k * 7 + rng.normal(0, 3)), (900 + rng.normal(0, 8), 30 + k * 8 + rng.normal(0, 3))], BLACK, 4)
    write(910, 32, "안 와", 56, RED_, tilt=8)
    # 빨간 마커가 흘러내린 자국 (제목·5번 동그라미 아래)
    for (dx, dy, ln) in ((96, 78, 30), (262, 82, 22), (447, 76, 34), (590, 556, 26)):
        lay = Image.new("RGBA", board.size, (0, 0, 0, 0)); dd = pixel_style._draw(lay)
        dd.line([(dx, dy), (dx + 1, dy + ln)], fill=(0, 0, 0, 255), width=4)
        dd.ellipse([dx - 4, dy + ln - 3, dx + 5, dy + ln + 7], fill=(0, 0, 0, 255))   # 맺힌 방울
        board.alpha_composite(ink(lay, RED_))
    # 오른쪽: 의자 화면 세 개 (손으로 그린 상자)
    x0 = 668
    stroke([(x0 - 16, 136), (W - 22, 132), (W - 18, 444), (x0 - 12, 450), (x0 - 16, 136)], (90, 92, 100), 4)
    write(x0, 136, "의자에 앉아", 74, BLACK, tilt=-2)
    for k, (pos, name, c) in enumerate((("왼", "터미널", GREEN), ("가운데", "항로", BLUE), ("오른", "생체", RED_))):
        ry = 224 + k * 74
        write(x0 + 2, ry, pos, 64, BLACK)
        write(x0 + 2 + _pen(64).getlength(pos) + 18, ry - 2, name, 70, c)
    # 날짜 세는 막대: 셀 수 없을 만큼, 묶음이 갈수록 엉망
    for g in range(11):
        tx, ty = 676 + (g % 5) * 68 + rng.normal(0, 4), 460 + (g // 5) * 46 + rng.normal(0, 3)
        for k in range(5 if g < 10 else 3):
            if k < 4: stroke([(tx + k * 11, ty + rng.normal(0, 3)), (tx + k * 11 + rng.normal(0, 3 + g * 0.4), ty + 36)], BLACK, 3)
            else: stroke([(tx - 6, ty + 30), (tx + 46, ty + 6 + rng.normal(0, 3))], BLACK, 3)
    # 같은 말을 계속 씀 — 아래로 갈수록 작아지고 기울어짐
    for k in range(4):
        write(700 + k * 9, 576 + k * 26, "잠들지 마", int(42 - k * 5), RED_ if k % 2 == 0 else BLACK, tilt=-3 + k * 3, shake=0.4 + k * 0.15)
    write(850, 594, "남은 사람:", 34, BLACK, tilt=-6, shake=0.5)
    write(880, 618, "나", 64, RED_, tilt=4, shake=0.3)
    # 가장자리 세로 글씨 / 거꾸로 쓴 글씨
    edge = Image.new("RGBA", (700, 90), (0, 0, 0, 0)); pixel_style._draw(edge).text((10, 8), "목소리가 들린다 목소리가 들린다", font=_pen(44), fill=(0, 0, 0, 255), stroke_width=2, stroke_fill=(0, 0, 0, 255))
    edge = pixel_style._rotate(edge, 90, expand=True); board.alpha_composite(ink(edge, (110, 110, 118)), (W - 64, -6))
    # 마구 긁은 낙서 덩어리 (지우려다 덮어버린 자리)
    for (sx, sy) in ((600, 120),):
        pts = [(sx, sy)]
        for k in range(26): pts.append((sx + rng.uniform(-34, 34), sy + rng.uniform(-18, 18)))
        stroke(pts, BLACK, 3)
    # 같은 질문, 작게, 여기저기
    for (qx, qy, qt) in ((540, 318, "몇 일째?"), (440, 236, "응답해"), (470, 410, "왜 나만")):
        write(qx, qy, qt, 40, (70, 72, 82), tilt=rng.normal(0, 10), shake=0.6)
    return board.convert("RGB")


if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    out = args[0] if args else os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P2"))
    if "--whiteboard" in sys.argv:   # 화이트보드만 다시 그림 (다른 단서 그림은 그대로)
        pixel_style._save(whiteboard_guide(), os.path.join(out, "T_P2_WhiteboardMemo_01.png")); print("saved whiteboard to", out); sys.exit()
    for k, code in enumerate(("R3", "R1", "R5")):
        manual(code, 50 + k).save(os.path.join(out, f"T_P2_Clue_Manual_{code}_01.png"))
    sx6543().save(os.path.join(out, "T_P2_Clue_Manual_SX_01.png"))
    power_rule().save(os.path.join(out, "T_P2_Clue_PowerRule_01.png"))
    pixel_style._save(whiteboard_guide(), os.path.join(out, "T_P2_WhiteboardMemo_01.png"))   # 손글씨라 24색 줄이기 안 함
    print("saved to", out)
