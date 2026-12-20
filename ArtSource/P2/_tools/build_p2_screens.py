"""HOUSTON P2 monitor screen graphics (PSX/CRT style). Run: python3 build_p2_screens.py <outdir>"""
import sys, os, math
import numpy as np
from PIL import Image

F = {
 'A':"010101111101101",'B':"110101110101110",'C':"011100100100011",'D':"110101101101110",'E':"111100110100111",
 'F':"111100110100100",'G':"011100101101011",'H':"101101111101101",'I':"111010010010111",'J':"001001001101010",
 'K':"101101110101101",'L':"100100100100111",'M':"101111111101101",'N':"110101101101101",'O':"111101101101111",
 'P':"110101110100100",'Q':"010101101110011",'R':"110101110101101",'S':"011100010001110",'T':"111010010010010",
 'U':"101101101101111",'V':"101101101101010",'W':"101101111111101",'X':"101101010101101",'Y':"101101010010010",
 'Z':"111001010100111",'0':"010101101101010",'1':"010110010010111",'2':"110001010100111",'3':"110001010001110",
 '4':"101101111001001",'5':"111100110001110",'6':"011100111101111",'7':"111001010010010",'8':"111101111101111",
 '9':"111101111001110",'-':"000000111000000",'.':"000000000000010",' ':"000000000000000",'+':"000010111010000",
 '!':"010010010000010",'%':"101001010100101",'/':"001001010100100",':':"000010000010000",'>':"100010001010100",
 '<':"001010100010001",'_':"000000000000111",'?':"110001010000010",'#':"101111101111101",'=':"000111000111000",
 '[':"110100100100110",']':"011001001001011",'(':"010100100100010",')':"010001001001010",'*':"000101010101000",
}


THEME = os.environ.get("HOUSTON_SCREEN_THEME", "mono")


class C:
    def __init__(s, w, h, bg):
        s.w, s.h = w, h
        s.a = np.zeros((h, w, 3), float); s.a[:] = bg

    def px(s, x, y, c):
        if 0 <= x < s.w and 0 <= y < s.h: s.a[y, x] = c

    def rect(s, x0, y0, x1, y1, c):
        s.a[max(0, y0):max(0, y1), max(0, x0):max(0, x1)] = c

    def frame(s, x0, y0, x1, y1, c):
        s.rect(x0, y0, x1, y0 + 1, c); s.rect(x0, y1 - 1, x1, y1, c)
        s.rect(x0, y0, x0 + 1, y1, c); s.rect(x1 - 1, y0, x1, y1, c)

    def line(s, x0, y0, x1, y1, c, dash=0):
        n = max(abs(x1 - x0), abs(y1 - y0), 1)
        for i in range(n + 1):
            if dash and (i // dash) % 2: continue
            s.px(round(x0 + (x1 - x0) * i / n), round(y0 + (y1 - y0) * i / n), c)

    def text(s, x, y, t, c, sc=1):
        for ch in t.upper():
            g = F.get(ch, F[' '])
            for i, b in enumerate(g):
                if b == '1': s.rect(x + (i % 3) * sc, y + (i // 3) * sc, x + (i % 3) * sc + sc, y + (i // 3) * sc + sc, c)
            x += 4 * sc
        return x

    def tw(s, t, sc=1): return len(t) * 4 * sc - sc

    def tag(s, x, y, t, c, sc=1):  # inverse highlight: bright block, dark text
        s.rect(x - 2, y - 2, x + s.tw(t, sc) + 2, y + 5 * sc + 2, c)
        return s.text(x, y, t, (4, 8, 6), sc)

    def circle(s, cx, cy, r, c):
        for k in range(int(r * 8)):
            a = 2 * math.pi * k / int(r * 8)
            s.px(round(cx + r * math.cos(a)), round(cy + r * math.sin(a)), c)

    def crt(s, scan=0.82, vign=0.35, glow=True):
        a = s.a.copy()
        if glow:  # cheap phosphor bloom
            b = a.copy()
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                b += np.roll(np.roll(a, dx, 1), dy, 0) * 0.18
            a = np.maximum(a, b * 0.85)
        a[1::2] *= scan
        yy, xx = np.mgrid[0:s.h, 0:s.w]
        d = ((xx - s.w / 2) / (s.w / 2)) ** 2 + ((yy - s.h / 2) / (s.h / 2)) ** 2
        a *= (1 - vign * np.clip(d, 0, 1.4) / 1.4)[..., None]
        bay = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 15 - 0.5
        a += (bay[yy % 4, xx % 4] * 6)[..., None]
        s.a = np.clip(a, 0, 255)

    def save(s, path):
        a = s.a
        if THEME == "mono":  # single-phosphor green: brightness = max channel
            v = a.max(axis=2)
            v = np.clip((v - 4) * 1.08, 0, 255)
            a = np.stack([v * 0.16, v, v * 0.42], axis=2) + np.stack([np.clip(v - 200, 0, 55) * 2.2] * 3, axis=2) * np.array([1, 0, 1])
        Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), 'RGB').save(path)


GREEN = (90, 235, 120); DGREEN = (30, 90, 45); CYAN = (90, 220, 220); AMBER = (240, 170, 50)
RED = (235, 70, 55); WHITE = (220, 230, 225); BLUE = (80, 140, 230); DIM = (40, 70, 90)


def admin_terminal(out):
    s = C(160, 120, (6, 16, 9))
    s.rect(0, 0, 160, 9, DGREEN); s.text(3, 2, "HOUSTON CTRL", GREEN); s.text(160 - s.tw("B2-07") - 3, 2, "B2-07", GREEN)
    y = 13
    for t, c in (("> LOGIN: ADMIN", GREEN), ("> ACCESS GRANTED", GREEN), ("> SEARCH DEBRIS DB", GREEN)):
        s.text(3, y, t, c); y += 7
    s.frame(2, y + 1, 158, y + 55, DGREEN)
    s.text(5, y + 4, "SECTOR", CYAN); s.text(40, y + 4, "FEATURE", CYAN); s.text(120, y + 4, "SIZE", CYAN)
    s.line(4, y + 10, 155, y + 10, DGREEN)
    rows = [("A-1", "HULL PLATE", "L"), ("A-4", "SOLAR WING", "M"), ("B-3", "RED MARK", "S"), ("C-2", "ANTENNA X3", "M"),
            ("D-5", "FUEL TANK", "L"), ("E-2", "NO DATA", "--")]
    for i, (a, b, m) in enumerate(rows):
        yy = y + 13 + i * 7
        if i == 2: s.rect(3, yy - 1, 157, yy + 6, DGREEN)
        s.text(5, yy, a, GREEN); s.text(40, yy, b, GREEN); s.text(122, yy, m, GREEN)
    y += 59
    s.text(3, y, "> CONN EX-07: SIGNAL WEAK", AMBER); y += 7
    x = s.text(3, y, "> ", GREEN); s.rect(x, y, x + 3, y + 5, GREEN)
    s.crt(); s.save(os.path.join(out, "UI_P2_AdminTerminal_01.png"))


def health_status(out):
    s = C(160, 120, (4, 10, 14))
    s.text(3, 3, "HEALTH STATUS", CYAN); s.tag(160 - s.tw("CREW 00") - 4, 3, "CREW 00", RED)
    s.line(2, 10, 157, 10, DIM)
    gx0, gy0, gx1, gy1 = 3, 14, 157, 54
    for x in range(gx0, gx1, 8): s.line(x, gy0, x, gy1, (14, 34, 30))
    for y in range(gy0, gy1, 8): s.line(gx0, y, gx1, y, (14, 34, 30))
    base = 38; pts = []
    for x in range(gx0, gx1):
        p = (x - gx0) % 34
        v = {8: -2, 9: -4, 10: -2, 13: 3, 14: -18, 15: 10, 16: 2, 22: -3, 23: -5, 24: -3}.get(p, 0)
        pts.append((x, base + v))
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]): s.line(x0, y0, x1, y1, GREEN)
    s.rect(gx1 - 12, gy0, gx1, gy1, (4, 10, 14))
    s.text(3, 60, "HR", GREEN); s.text(3, 68, "112", GREEN, 2); s.text(30, 74, "BPM", DGREEN)
    s.text(58, 60, "SPO2", CYAN); s.text(58, 68, "84%", CYAN, 2)
    s.text(110, 60, "O2 TANK", AMBER); s.text(110, 68, "31%", AMBER, 2)
    s.frame(110, 82, 157, 88, AMBER); s.rect(111, 83, 111 + int(45 * 0.31), 87, AMBER)
    s.text(3, 92, "BIO ID:", WHITE); s.tag(36, 92, "NO MATCH", RED)
    s.rect(0, 104, 160, 116, RED); s.text(80 - s.tw("WARNING: O2 LOW") // 2, 107, "WARNING: O2 LOW", (4, 8, 6))
    s.crt(); s.save(os.path.join(out, "UI_P2_HealthStatus_01.png"))


def nav_map(out):
    s = C(256, 144, (6, 12, 30))
    rng = np.random.default_rng(3)
    for _ in range(90): s.px(int(rng.integers(0, 256)), int(rng.integers(0, 144)), (70, 90, 130) if rng.random() > .2 else (180, 190, 220))
    mx, my, cs = 18, 14, 24
    for i in range(6):
        s.line(mx + i * cs, my, mx + i * cs, my + 5 * cs, (30, 60, 110), dash=2)
        s.line(mx, my + i * cs, mx + 5 * cs, my + i * cs, (30, 60, 110), dash=2)
    for i, L in enumerate("ABCDE"): s.text(mx + i * cs + cs // 2 - 1, my - 8, L, BLUE)
    for j in range(5): s.text(mx - 7, my + j * cs + cs // 2 - 2, str(j + 1), BLUE)
    debris = [(0, 0, 'x'), (3, 0, 'x'), (1, 2, 'o'), (2, 1, 'x'), (2, 1, 'x'), (4, 4, 'o'), (1, 4, 'x'), (3, 3, 'x')]
    for k, (cx, cy, kind) in enumerate(debris):
        x = mx + cx * cs + 6 + (k * 5) % 12; y = my + cy * cs + 6 + (k * 7) % 12
        if kind == 'x': s.line(x - 2, y - 2, x + 2, y + 2, AMBER); s.line(x - 2, y + 2, x + 2, y - 2, AMBER)
        else: s.circle(x, y, 2.5, AMBER)
    hx, hy = mx + 5 * cs + 22, my + 2 * cs
    s.line(mx + 5 * cs + 4, hy + 4, mx + 5 * cs - 30, hy + 4, CYAN, dash=3)
    s.text(mx + 5 * cs - 36, hy + 1, "?", RED)
    s.rect(mx + 5 * cs + 2, hy + 2, mx + 5 * cs + 6, hy + 6, CYAN); s.text(mx + 5 * cs - 10, hy + 9, "HQ", CYAN)
    px0 = 150
    s.frame(px0, 8, 250, 136, (30, 60, 110))
    s.text(px0 + 4, 12, "DEEP NAV", WHITE); s.line(px0 + 2, 19, 248, 19, (30, 60, 110))
    info = [("TARGET", "EX-07", RED), ("SECTOR", "?-?", AMBER), ("DIST", "4.2 AU", CYAN), ("HEAD", "217", CYAN), ("SIGNAL", "WEAK", AMBER)]
    for i, (k, v, c) in enumerate(info):
        s.text(px0 + 4, 24 + i * 10, k, BLUE); (s.tag(px0 + 46, 24 + i * 10, v, c) if k == "TARGET" else s.text(px0 + 44, 24 + i * 10, v, c))
    s.text(px0 + 4, 80, "INPUT COORD", WHITE); s.frame(px0 + 4, 88, 246, 100, CYAN)
    x = s.text(px0 + 8, 91, "_-_", CYAN)
    s.text(px0 + 4, 108, "X  DEBRIS", AMBER); s.rect(px0 + 5, 117, px0 + 8, 120, CYAN); s.text(px0 + 16, 116, "HQ", CYAN); s.text(px0 + 4, 124, "? UNKNOWN", RED)
    s.crt(scan=0.86, vign=0.3); s.save(os.path.join(out, "UI_P2_NavMap_01.png"))


def status_board(out):
    s = C(256, 144, (10, 12, 18))
    s.rect(0, 0, 256, 13, (40, 44, 58)); s.text(4, 4, "UNRETURNED VESSELS", WHITE); s.text(256 - s.tw("B2-07") - 4, 4, "B2-07", (150, 160, 180))
    cols = (6, 46, 118, 150)
    for x, h in zip(cols, ("ID", "LAST CONTACT", "CREW", "STATUS")): s.text(x, 18, h, (130, 150, 190))
    s.line(4, 25, 252, 25, (60, 70, 90))
    rows = [("EX-01", "2081.03.14", "4", "LOST", RED), ("EX-02", "2082.11.02", "3", "LOST", RED), ("EX-03", "2084.06.21", "4", "NO SIGNAL", AMBER),
            ("EX-04", "2085.01.09", "2", "LOST", RED), ("EX-05", "2086.08.30", "3", "NO SIGNAL", AMBER), ("EX-06", "2087.04.17", "4", "LOST", RED),
            ("EX-07", "2088.12.03", "0", "ACTIVE?", (255, 200, 80))]
    for i, (a, b, c, st, col) in enumerate(rows):
        y = 30 + i * 15
        if a == "EX-07": s.rect(3, y - 3, 253, y + 9, (60, 44, 16))
        s.text(6, y, a, WHITE); s.text(46, y, b, (170, 180, 200)); (s.tag(122, y, c, RED) if c == "0" else s.text(122, y, c, (170, 180, 200)))
        s.rect(150, y - 2, 150 + s.tw(st) + 6, y + 7, tuple(v * 0.35 for v in col)); s.text(153, y, st, col)
        if i < 6: s.line(4, y + 11, 252, y + 11, (30, 34, 46))
    s.crt(scan=0.86, vign=0.28); s.save(os.path.join(out, "UI_P2_StatusBoard_01.png"))


# ======================================================================
# 2026-11-29 구현설계(HOUSTON_퍼즐_상호작용_구현설계.md 5-2 ①) 화면 틀.
# 바뀌는 글자·수치는 코드(uGUI → RenderTexture)가 그리므로 배경·틀·격자·아이콘만 그린다.
# 크기는 Screen 메시 비율: S·W CRT 1.35 → 320×236, SW CRT 1.93 → 448×232, 콘솔 3.0 → 240×80
FR = (40, 120, 60)      # 틀 선
HD = (20, 60, 32)       # 머리줄 배경


def _header(s, title, right=""):
    s.rect(0, 0, s.w, 11, HD); s.text(4, 3, title, GREEN)
    if right: s.text(s.w - s.tw(right) - 4, 3, right, DGREEN)


def terminal_bg(out):
    s = C(320, 236, (5, 14, 8))
    _header(s, "ADMIN TERMINAL B-07", "HOUSTON CTRL")
    s.frame(2, 14, 318, 220, DGREEN)                     # 출력 영역 (비움)
    for y in range(18, 218, 8): s.line(4, y, 315, y, (8, 22, 12))
    s.rect(2, 222, 318, 234, (10, 30, 16)); x = s.text(5, 225, "> ", GREEN); s.rect(x, 225, x + 3, 230, GREEN)
    s.crt(); s.save(os.path.join(out, "UI_P2_Screen_Terminal_01.png"))


def uplink_frame(out):
    s = C(240, 80, (5, 14, 8))
    s.text(4, 3, "UPLINK", GREEN); s.text(240 - s.tw("B-07") - 4, 3, "B-07", DGREEN)
    for x0, x1, t in ((3, 80, "UPLINK KEY"), (84, 130, "SEQ"), (134, 237, "OBJECTIVE")):
        s.frame(x0, 12, x1, 77, FR); s.rect(x0 + 1, 13, x1 - 1, 21, HD); s.text(x0 + 3, 15, t, GREEN)
    s.crt(); s.save(os.path.join(out, "UI_P2_Screen_Uplink_01.png"))


def vital_frame(out):
    s = C(320, 236, (4, 10, 14))
    _header(s, "VITAL MONITOR", "OP-2217")   # 2026-12-19 사용자: 조종사 대신 P2 자신의 생체 신호
    # 노션 기획: P2 체력은 보이지 않음 → 체력 막대 대신 우주선 시스템 상태 3칸 (SEQ04 POWER LOST 표시용, 글자는 코드)
    s.text(6, 18, "SHIP SYSTEMS", CYAN)
    for k, t in enumerate(("POWER", "NAV", "COMM")):
        x0 = 6 + k * 103; s.frame(x0, 27, x0 + 99, 46, CYAN); s.text(x0 + 3, 30, t, DIM)
    s.text(6, 52, "OPERATOR BIOSIGNAL", GREEN)
    gx0, gy0, gx1, gy1 = 6, 61, 314, 171                 # 파형 자리
    for x in range(gx0, gx1, 11): s.line(x, gy0, x, gy1, (12, 30, 28))
    for y in range(gy0, gy1, 11): s.line(gx0, y, gx1, y, (12, 30, 28))
    s.frame(gx0, gy0, gx1, gy1, DGREEN)
    s.text(6, 180, "MISSION ELAPSED", AMBER); s.frame(6, 189, 160, 207, AMBER)
    s.text(170, 180, "LINK", CYAN); s.frame(170, 189, 314, 207, CYAN)
    s.rect(0, 216, 320, 236, (14, 24, 30)); s.text(6, 223, "B-07 MEDICAL LINK", DIM)
    s.crt(); s.save(os.path.join(out, "UI_P2_Screen_Vital_01.png"))
    for name, flat in (("UI_P2_Wave_Normal_01", False), ("UI_P2_Wave_Flat_01", True)):   # 파형 2종 (투명 배경 아님, 검정 = 가산 합성용)
        w = C(308, 110, (0, 0, 0)); base = 60; pts = []
        for x in range(308):
            p = x % 44
            v = 0 if flat else {10: -3, 11: -5, 12: -3, 17: 4, 18: -30, 19: 16, 20: 3, 28: -4, 29: -7, 30: -4}.get(p, 0)
            pts.append((x, base + v))
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]): w.line(x0, y0, x1, y1, RED if flat else GREEN)
        w.crt(scan=0.9, vign=0.0); w.save(os.path.join(out, name + ".png"))


GRID8 = "ABCDEFGH"


def _grid8(s, ox, oy, cs, col=(30, 60, 110), lab=BLUE):
    """8×8: 열 A~H 서→동, 행 1~8 남→북 (1이 맨 아래)"""
    for i in range(9):
        s.line(ox + i * cs, oy, ox + i * cs, oy + 8 * cs, col, dash=2)
        s.line(ox, oy + i * cs, ox + 8 * cs, oy + i * cs, col, dash=2)
    for i, L in enumerate(GRID8): s.text(ox + i * cs + cs // 2 - 1, oy + 8 * cs + 3, L, lab)
    for j in range(8): s.text(ox - 7, oy + (7 - j) * cs + cs // 2 - 2, str(j + 1), lab)


def _cell(ox, oy, cs, col_letter_or_x, row):
    cx = GRID8.index(col_letter_or_x) if isinstance(col_letter_or_x, str) else col_letter_or_x - 1
    return ox + cx * cs + cs // 2, oy + (8 - row) * cs + cs // 2


def starmap(out):
    s = C(448, 232, (6, 12, 30))
    rng = np.random.default_rng(5)
    for _ in range(140): s.px(int(rng.integers(0, 448)), int(rng.integers(0, 232)), (60, 80, 120) if rng.random() > .2 else (170, 180, 215))
    _header(s, "DEEP SPACE MAP  SECTOR GRID", "SURVEY 2071")
    ox, oy, cs = 40, 20, 24
    _grid8(s, ox, oy, cs)
    # 2026-12-13 노션 확정안: 전체 항로 장애물 20칸 (P1과 같은 배치) + D-4↔E-4 사이 통로 파손
    for c in BIG_OBSTACLES:
        x, y = _cell(ox, oy, cs, c[0], int(c[1:]))
        s.rect(x - cs // 2 + 2, y - cs // 2 + 2, x + cs // 2 - 2, y + cs // 2 - 2, (46, 22, 22))
        s.line(x - 6, y - 6, x + 6, y + 6, RED); s.line(x - 6, y + 6, x + 6, y - 6, RED)
    dx0, dy0 = _cell(ox, oy, cs, "D", 4)
    wx = dx0 + cs // 2
    for k in range(-cs // 2 + 2, cs // 2 - 1, 2): s.px(wx, dy0 + k, RED); s.px(wx + 1, dy0 + k, RED)
    s.text(wx - 14, dy0 + cs // 2 + 1, "BROKEN", RED)
    # 고정 표식
    ex, ey = _cell(ox, oy, cs, "B", 1); s.circle(ex, ey, 4, CYAN); s.circle(ex, ey, 2, CYAN); s.text(ex + 6, ey - 2, "EARTH", CYAN)
    ax, ay = _cell(ox, oy, cs, "E", 4); s.circle(ax, ay, 4, AMBER); s.text(ax + 6, ay - 2, "KE-442", AMBER)
    bx, by = _cell(ox, oy, cs, "F", 5); s.circle(bx, by, 5, (200, 120, 220)); s.text(bx + 7, by - 2, "KE-447", (200, 120, 220))
    # 방위 눈금 (0°=북, 시계 방향) — 격자 둘레
    cx, cy = ox + 4 * cs, oy + 4 * cs; R0 = 4 * cs + 8
    for a in range(0, 360, 45):
        r = math.radians(a); x = cx + R0 * math.sin(r); y = cy - R0 * math.cos(r)
        t = str(a); s.text(int(x - s.tw(t) / 2), int(y - 2), t, (90, 110, 160))
    # 범례 패널 (오른쪽)
    px0 = 262
    s.frame(px0, 16, 444, 228, (30, 60, 110)); s.text(px0 + 4, 20, "LEGEND", WHITE); s.line(px0 + 2, 27, 442, 27, (30, 60, 110))
    s.text(px0 + 6, 34, "COL A-H : WEST > EAST", BLUE); s.text(px0 + 6, 44, "ROW 1-8 : SOUTH > NORTH", BLUE)
    s.text(px0 + 6, 54, "BEARING 0 = NORTH, CW", BLUE)
    for k, (t, c) in enumerate((("O  PLANET", AMBER), ("X  NO ENTRY", RED), ("|  BROKEN PASSAGE", RED), ("*  PLAN POINT", CYAN))):
        s.text(px0 + 6, 70 + k * 10, t, c)
    s.frame(px0 + 4, 118, 440, 224, (30, 60, 110)); s.text(px0 + 8, 122, "DATA", WHITE)   # 코드가 채울 칸
    s.crt(scan=0.86, vign=0.3); s.save(os.path.join(out, "UI_P2_Screen_StarMap_01.png"))
    # 따로 쓰는 아이콘 12×12
    for name, draw in (("Ship", lambda c: (c.line(6, 1, 6, 10, GREEN), c.line(2, 6, 10, 6, GREEN), c.line(3, 9, 9, 9, GREEN))),
                       ("Debris", lambda c: (c.line(2, 2, 9, 9, RED), c.line(2, 9, 9, 2, RED))),
                       ("Plan", lambda c: (c.circle(6, 6, 4, CYAN), c.px(6, 6, CYAN))),
                       ("Warn", lambda c: (c.line(6, 1, 1, 10, RED), c.line(6, 1, 11, 10, RED), c.line(1, 10, 11, 10, RED),
                                           c.line(6, 4, 6, 7, RED), c.px(6, 9, RED)))):
        c = C(12, 12, (0, 0, 0)); draw(c); c.save(os.path.join(out, "UI_P2_Icon_%s_01.png" % name))


# 2026-12-13 노션 확정안 SEQ03 소행성대 내부 지도 (P1과 같은 18칸, y=8이 위). 예전 22칸·'궤도 불안정' 표시는 폐기
BELT_OBSTACLES = {(3, 1), (1, 2), (3, 2), (4, 2), (5, 3), (1, 4), (2, 4), (6, 4), (2, 5), (4, 5), (6, 5), (7, 5), (3, 6), (8, 6),
                  (4, 7), (6, 7), (5, 8), (7, 8)}
BELT_MAP = ["".join("S" if (x, y) == (1, 1) else "G" if (x, y) == (8, 8) else "#" if (x, y) in BELT_OBSTACLES else "."
                    for x in range(1, 9)) for y in range(8, 0, -1)]
UNSTABLE = []
BIG_OBSTACLES = ["E1", "D2", "E2", "F2", "B3", "F3", "G3", "A4", "G4", "A5", "B5", "D5", "H5", "B6", "H6", "C7", "D7", "E7", "F7", "G7"]


def asteroid_chart(out):
    s = C(448, 232, (8, 10, 14))
    _header(s, "ASTEROID BELT  CHART", "SURVEY 2051")
    ox, oy, cs = 30, 16, 25
    for j, row in enumerate(BELT_MAP):            # j=0 → y=8
        y = 8 - j
        for i, ch in enumerate(row):
            x = i + 1; cx, cy = ox + i * cs, oy + j * cs
            s.frame(cx, cy, cx + cs + 1, cy + cs + 1, (34, 40, 52))
            if ch == "#":
                c = (150, 120, 90)
                for k in range(26):
                    a = 2 * math.pi * k / 26; rr = 8 + 2 * math.sin(k * 2.7 + x + y)
                    s.line(cx + cs // 2, cy + cs // 2, round(cx + cs / 2 + rr * math.cos(a)), round(cy + cs / 2 + rr * math.sin(a)), c)
                if (x, y) in UNSTABLE:
                    s.frame(cx + 2, cy + 2, cx + cs - 1, cy + cs - 1, AMBER); s.px(cx + cs - 4, cy + 3, AMBER)
            elif ch in "SG":
                s.rect(cx + 6, cy + 6, cx + cs - 5, cy + cs - 5, GREEN if ch == "S" else CYAN)
                s.text(cx + cs // 2 - 1, cy + cs // 2 - 2, ch, (4, 8, 6))
    for i in range(8): s.text(ox + i * cs + cs // 2 - 1, oy + 8 * cs + 4, str(i + 1), BLUE)
    for j in range(8): s.text(ox - 8, oy + j * cs + cs // 2 - 2, str(8 - j), BLUE)
    px0 = 240
    s.frame(px0, 16, 444, 228, (40, 50, 70)); s.text(px0 + 4, 20, "LEGEND", WHITE); s.line(px0 + 2, 27, 442, 27, (40, 50, 70))
    s.text(px0 + 6, 34, "X 1-8 WEST > EAST", BLUE); s.text(px0 + 6, 44, "Y 1-8 SOUTH > NORTH", BLUE)
    s.text(px0 + 6, 60, "O  ASTEROID", (150, 120, 90))
    s.text(px0 + 6, 74, "S  START (1,1)", GREEN); s.text(px0 + 6, 84, "G  EXIT (8,8) > E-4", CYAN)
    s.text(px0 + 6, 100, "NO ENTRY ON ASTEROID", RED); s.text(px0 + 6, 110, "ONE CELL PER MOVE", BLUE)
    s.frame(px0 + 4, 136, 440, 224, (40, 50, 70)); s.text(px0 + 8, 140, "ROUTE LOG", WHITE)    # 코드가 채울 칸
    s.crt(scan=0.86, vign=0.28); s.save(os.path.join(out, "UI_P2_Screen_AsteroidChart_01.png"))


# ── 2순위 화면 (2026-11-29, 구현설계 노션 개정판 값 = 확정값으로 사용)
LOADS = ("LIFE", "NAV", "COMM", "ENG")
RULES = ("TOTAL = 20 EXACTLY", "LIFE >= 6  (1 CREW)", "ENG  = 6  (BURN ACTIVE)", "COMM >= 3 (KEEP LINK)", "NAV >= COMM + 2")


def power_model(out):
    """SEQ07 전력 모델 (SW CRT 448x232). 막대 높이·현재 값은 코드가 그림. 조건 5줄은 확정값이라 그려 둠"""
    s = C(448, 232, (10, 10, 6))
    _header(s, "POWER BUS MODEL", "B-07 ENG")
    ox, oy, bw, gap, hh = 28, 30, 34, 18, 170       # 막대 4개, 눈금 0~10 (1칸 17px)
    for v in range(11):
        y = oy + hh - v * 17; s.line(ox - 4, y, ox + 4 * (bw + gap), y, (40, 36, 16), dash=2); s.text(ox - 14, y - 2, str(v), DIM)
    for k, t in enumerate(LOADS):
        x = ox + 6 + k * (bw + gap); s.frame(x, oy, x + bw, oy + hh + 1, AMBER); s.text(x + bw // 2 - s.tw(t) // 2, oy + hh + 6, t, AMBER)
    s.text(ox + 4 * (bw + gap) - 60, 18, "LOAD 0-10", DIM)
    px0 = 240
    s.frame(px0, 16, 444, 228, (70, 60, 20))
    s.text(px0 + 4, 20, "BUS CAPACITY", WHITE); s.tag(px0 + 4 + s.tw("BUS CAPACITY ") + 4, 20, "20", AMBER)
    s.line(px0 + 2, 28, 442, 28, (70, 60, 20))
    s.text(px0 + 4, 34, "CONSTRAINTS", AMBER)
    for k, t in enumerate(RULES): s.text(px0 + 8, 46 + k * 11, t, WHITE)
    s.text(px0 + 4, 108, "SEE LOAD RULE SHEET", RED); s.text(px0 + 4, 118, "BEFORE ADJUSTING.", RED)
    s.frame(px0 + 4, 132, 440, 224, (70, 60, 20)); s.text(px0 + 8, 136, "TOTAL / STATUS", WHITE)   # 코드가 채울 칸
    s.crt(scan=0.86, vign=0.28); s.save(os.path.join(out, "UI_P2_Screen_PowerModel_01.png"))


PLANETS = ("KE-442B", "KE-447C", "KE-447D", "KE-451A", "KE-460E")
SURVEY = (("KE-442B", "0.72G", "-38C", "0.30ATM"),      # 행성 A (SEQ04) → 거주 등급 C
          ("KE-447C", "2.10G", "12C", "2.40ATM"),       # 행성 B 기본 정답 (SEQ06) → C, 질량 III
          ("KE-447D", "1.24G", "-12C", "1.10ATM"))      # 행성 B 다른 후보 → A, 질량 II


def planet_info(out):
    """SEQ06 행성 정보 (SW CRT 448x232). 왼쪽 목록, 오른쪽 상세(썸네일 64 + 수치 4줄, 값은 코드)"""
    s = C(448, 232, (6, 8, 16))
    _header(s, "PLANET DATABASE", "KE SYSTEMS")
    s.frame(4, 16, 150, 228, (40, 60, 110)); s.text(8, 20, "INDEX", WHITE); s.line(6, 27, 148, 27, (40, 60, 110))
    for k, t in enumerate(PLANETS):
        y = 34 + k * 18; s.frame(8, y, 146, y + 14, (30, 44, 80)); s.text(12, y + 5, t, BLUE)
    s.text(8, 132, "SELECT: PLANET <ID>", DIM)
    s.frame(156, 16, 444, 228, (40, 60, 110)); s.text(160, 20, "DETAIL", WHITE); s.line(158, 27, 442, 27, (40, 60, 110))
    s.frame(162, 34, 230, 102, (60, 90, 150))         # 썸네일 64x64 자리 (안쪽 163..229)
    # 12/1: P1_Demo.asset 시연 측정값(이아연 님 P1 README)과 같은 값. 바뀌면 SURVEY 표만 고치고 다시 뽑기
    cols = ((240, "ID"), (296, "GRAV"), (334, "TEMP"), (372, "PRES"))
    for x, t in cols: s.text(x, 37, t, BLUE)
    s.line(238, 45, 440, 45, (40, 60, 110))
    for k, row in enumerate(SURVEY):
        y = 49 + k * 17; s.frame(238, y - 3, 440, y + 9, (30, 44, 80))
        for (x, _), v in zip(cols, row): s.text(x, y, v, WHITE if x == 240 else GREEN)
    s.text(162, 110, "APPEARANCE", BLUE); s.frame(162, 118, 440, 150, (30, 44, 80))
    s.text(162, 158, "HABITABILITY: SEE WHITEBOARD", AMBER)
    s.frame(162, 168, 440, 224, (30, 44, 80)); s.text(166, 172, "NOTES", DIM)
    s.crt(scan=0.86, vign=0.3); s.save(os.path.join(out, "UI_P2_Screen_PlanetInfo_01.png"))
    # 썸네일 64x64 (컬러 유지: mono 테마를 잠깐 끔)
    global THEME
    keep = THEME; THEME = "color"
    rng = np.random.default_rng(11)
    def planet(name, base, band, moons=0, ring=False, crater=False, ice=False):
        c = C(64, 64, (2, 3, 8))
        for _ in range(30): c.px(int(rng.integers(0, 64)), int(rng.integers(0, 64)), (90, 90, 110))
        yy, xx = np.mgrid[0:64, 0:64]; r = 22; cx = cy = 32
        d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2); m = d < r
        lit = np.clip(1.15 - ((xx - cx + 9) ** 2 + (yy - cy + 9) ** 2) / (2.2 * r * r), 0.25, 1.15)
        col = np.array(base, float)[None, None, :] * lit[..., None]
        if band:
            bands = (np.sin((yy - cy) / 3.0 + np.sin(xx / 7.0)) > 0.4)[..., None]
            col = np.where(bands, col * 0.78 + np.array(band) * 0.22 * lit[..., None], col)
        if crater:
            for _ in range(7):
                kx, ky, kr = rng.integers(16, 48), rng.integers(16, 48), rng.integers(2, 5)
                col = np.where((((xx - kx) ** 2 + (yy - ky) ** 2) < kr * kr)[..., None], col * 0.72, col)
        if ice:
            col = np.where(((np.sin(xx * 0.9 + yy * 0.4) > 0.85) & m)[..., None], col * 0.82, col)
        c.a = np.where(m[..., None], col, c.a)
        if ring:
            for t in range(400):
                a = 2 * math.pi * t / 400
                for rr in (31, 30, 28):
                    x = cx + rr * math.cos(a); y = cy + rr * 0.32 * math.sin(a)
                    if math.sin(a) < 0 and (x - cx) ** 2 + (y - cy) ** 2 < r * r: continue
                    c.px(round(x), round(y), (150, 170, 160))
        for k in range(moons):
            mx, my = (54, 12) if k == 0 else (8, 50)
            c.circle(mx, my, 2, (180, 175, 165)); c.px(mx, my, (180, 175, 165))
        c.crt(scan=0.9, vign=0.15, glow=False); c.save(os.path.join(out, "UI_P2_Planet_%s_01.png" % name))
    planet("KE442b", (150, 80, 50), (110, 60, 40), moons=2, crater=True)
    for n in ("KE447c", "KE447d"):                      # 사진으로는 구분 불가 → 같은 그림
        rng = np.random.default_rng(23); planet(n, (70, 150, 140), (40, 110, 110), moons=2, ring=True)
    planet("KE451a", (120, 120, 118), None, crater=True)
    planet("KE460e", (205, 215, 225), None, moons=1, ice=True)
    THEME = keep


SLING = (("II", "0.5-1.5G", ("900/8", "1400/11", "2000/15")),
         ("III", "1.5-3.0G", ("2400/12", "3200/18", "4100/25")),
         ("IV", ">3.0G", ("5200/20", "6800/27", "8500/34")))


def orbit(out):
    """SEQ06 중력 도움 궤도 (SW CRT 448x232). 그림 + 표 3x3 (확정값)"""
    s = C(448, 232, (6, 8, 16))
    _header(s, "GRAVITY ASSIST  CALC", "RETURN PLAN")
    cx, cy = 96, 128
    s.circle(cx, cy, 26, (200, 120, 220)); s.circle(cx, cy, 25, (200, 120, 220)); s.text(cx - 12, cy - 2, "B", (200, 120, 220))
    for r in (40, 54): s.circle(cx, cy, r, (40, 40, 80))
    pts = []
    for k in range(60):                                  # 들어와서 휘어 나가는 궤도
        t = -1.6 + 3.2 * k / 59
        x = cx + 46 * math.cos(t) * (1 + 0.9 * abs(t) ** 1.6); y = cy + 46 * math.sin(t) * (1 + 0.5 * abs(t))
        pts.append((round(x), round(y)))
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]): s.line(x0, y0, x1, y1, CYAN, dash=3)
    px, py = pts[30]; s.circle(px, py, 3, AMBER); s.text(px + 6, py - 2, "PERIAPSIS", AMBER)
    bx, by = pts[34]; s.rect(bx - 1, by - 1, bx + 2, by + 2, RED); s.text(bx + 6, by + 2, "BURN", RED)
    s.text(8, 212, "ALT KM / BURN SEC", DIM)
    tx = 200
    s.frame(tx, 16, 444, 228, (40, 60, 110)); s.text(tx + 4, 20, "SLINGSHOT TABLE", WHITE); s.line(tx + 2, 27, 442, 27, (40, 60, 110))
    cols = ("<10", "10-14", ">14")
    s.text(tx + 6, 34, "MASS", BLUE); s.text(tx + 6, 42, "CLASS", BLUE); s.text(tx + 92, 32, "APPROACH KM/S", BLUE)
    for i, t in enumerate(cols): s.text(tx + 70 + i * 58, 44, t, BLUE)
    for j, (cls, g, vals) in enumerate(SLING):
        y = 56 + j * 22; s.line(tx + 4, y - 3, 440, y - 3, (30, 44, 80))
        s.text(tx + 6, y + 2, cls, WHITE); s.text(tx + 6, y + 10, g, DIM)
        for i, v in enumerate(vals): s.text(tx + 70 + i * 58, y + 5, v, GREEN)
    s.text(tx + 6, 128, "NO RESUPPLY (C/D): BURN +2 SEC", AMBER)
    s.text(tx + 6, 140, "BEARING: READ ON STAR MAP", BLUE)
    s.frame(tx + 4, 152, 440, 224, (30, 44, 80)); s.text(tx + 8, 156, "PLOT INPUT", WHITE)       # 코드가 채울 칸
    s.crt(scan=0.86, vign=0.3); s.save(os.path.join(out, "UI_P2_Screen_Orbit_01.png"))


# ── 12/8 노션 "게임엔진 퍼즐 요소 정리" 기준 항로 내비게이션 (SW CRT 448x232). 좌표 체계·값은 노션에 아직 없어 칸만 그림
def nav_input(out):
    """SEQ03: 첫 화면은 좌표 입력만 요구. 입력하면 코드가 경로·목적지 좌표 화면으로 바꿈"""
    s = C(448, 232, (6, 12, 30))
    rng = np.random.default_rng(9)
    for _ in range(90): s.px(int(rng.integers(0, 448)), int(rng.integers(0, 232)), (50, 70, 110))
    _header(s, "NAV ROUTE PLANNER", "B-07")
    s.frame(64, 50, 384, 186, (60, 90, 150)); s.frame(66, 52, 382, 184, (30, 44, 80))
    s.text(224 - s.tw("ROUTE OFFLINE", 2) // 2, 64, "ROUTE OFFLINE", AMBER, 2)
    s.text(224 - s.tw("ENTER PILOT COORDINATES") // 2, 90, "ENTER PILOT COORDINATES", WHITE)
    s.text(96, 114, "COORD", BLUE); s.frame(132, 108, 352, 126, CYAN)          # 입력칸 (코드가 글자 채움)
    x = s.text(138, 114, "> ", CYAN); s.rect(x, 113, x + 3, 119, CYAN)
    s.frame(176, 144, 272, 164, GREEN); s.text(224 - s.tw("ENTER") // 2, 151, "ENTER", GREEN)
    s.text(8, 220, "AWAITING PILOT POSITION...", DIM)
    s.crt(scan=0.86, vign=0.3); s.save(os.path.join(out, "UI_P2_Screen_NavInput_01.png"))


def nav_alert(out):
    """SEQ05: 경고 → 클릭하면 충돌 예정 메시지 → 경로 새로고침 버튼"""
    s = C(448, 232, (20, 6, 6))
    _header(s, "NAV ROUTE PLANNER", "ALERT")
    s.rect(0, 12, 448, 40, (120, 20, 16))
    for x in range(0, 448, 24): s.line(x, 12, x + 12, 40, (170, 40, 30))          # 경고 띠
    s.text(224 - s.tw("WARNING", 3) // 2, 19, "WARNING", WHITE, 3)
    cx, cy = 74, 104                                                               # 큰 경고 삼각형
    for t in range(3): s.line(cx, cy - 34 + t, cx - 38 + t, cy + 30 - t, RED); s.line(cx, cy - 34 + t, cx + 38 - t, cy + 30 - t, RED); s.line(cx - 38, cy + 30 - t, cx + 38, cy + 30 - t, RED)
    s.rect(cx - 2, cy - 14, cx + 2, cy + 12, RED); s.rect(cx - 2, cy + 17, cx + 2, cy + 22, RED)
    s.text(136, 64, "COLLISION PREDICTED", RED, 2)
    s.text(136, 84, "OBSTACLE ON CURRENT ROUTE.", WHITE)
    s.text(136, 96, "PILOT MUST CHANGE COURSE.", WHITE)
    s.frame(136, 112, 436, 152, (90, 40, 34)); s.text(140, 116, "DETAIL", DIM)    # 코드가 채울 칸
    s.frame(150, 168, 300, 198, AMBER); s.frame(152, 170, 298, 196, AMBER)         # 경로 새로고침 버튼
    s.text(225 - s.tw("REFRESH ROUTE", 2) // 2, 178, "REFRESH ROUTE", AMBER, 2)
    s.text(8, 220, "CLICK TO RECALCULATE", DIM)
    s.crt(scan=0.86, vign=0.3); s.save(os.path.join(out, "UI_P2_Screen_NavAlert_01.png"))


# ── 12/8 벽 CRT 대기 화면 (플레이 테스트: 예전 가짜 화면 EX-07·O2 LOW가 오답을 유도 → 교체). 코드가 붙기 전 기본 그림
def terminal_idle(out):
    s = C(320, 236, (5, 14, 8))
    _header(s, "ADMIN TERMINAL B-07", "HOUSTON CTRL")
    s.frame(2, 14, 318, 220, DGREEN)
    for y in range(18, 218, 8): s.line(4, y, 315, y, (8, 22, 12))
    lines = (("B-07 ADMIN TERMINAL  READY", GREEN), ("UPLINK: SEARCHING...", DGREEN), ("", None),
             ("TYPE HELP FOR COMMANDS", WHITE))
    for k, (t, c) in enumerate(lines):
        if t: s.text(8, 22 + k * 10, t, c)
    s.rect(2, 222, 318, 234, (10, 30, 16)); x = s.text(5, 225, "> ", GREEN); s.rect(x, 225, x + 3, 230, GREEN)
    s.crt(); s.save(os.path.join(out, "UI_P2_Screen_TerminalIdle_01.png"))


def vital_idle(out):
    vital_frame(out)
    base = np.array(Image.open(os.path.join(out, "UI_P2_Screen_Vital_01.png"))).astype(float)
    wave = np.array(Image.open(os.path.join(out, "UI_P2_Wave_Normal_01.png"))).astype(float)
    base[61:61 + 110, 6:6 + 308] = np.maximum(base[61:61 + 110, 6:6 + 308], wave)
    Image.fromarray(np.clip(base, 0, 255).astype(np.uint8)).save(os.path.join(out, "UI_P2_Screen_VitalIdle_01.png"))


FRAMES = (terminal_bg, uplink_frame, vital_frame, starmap, asteroid_chart, power_model, planet_info, orbit, nav_input, nav_alert,
          terminal_idle, vital_idle)

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out, exist_ok=True)
    only_frames = len(sys.argv) > 2 and sys.argv[2] == "frames"
    for f in (FRAMES if only_frames else (admin_terminal, health_status, nav_map, status_board) + FRAMES): f(out)
    import build_p2_nav_map_v3; build_p2_nav_map_v3.build(out)   # 2026-12-20 v3.0: 지도 두 장은 10×10 새 그림이 덮는다
