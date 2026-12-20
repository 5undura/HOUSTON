"""항로 화면 지도 두 장 (2026-12-20 노션 확정안 v3.0: 10×10 = A~J × 1~10, 장애물 33칸).
장애물은 P1 코드(P1MissionState.Navigation.cs)에서 읽어 와서 두 쪽 지도가 어긋나지 않는다.
UI_P2_Screen_AsteroidChart_01 = B-2 입력 뒤 (출발·행성 A) / UI_P2_Screen_StarMap_01 = 이탈 뒤·비상 귀환 (지구·행성 A·B)
Run: python3 build_p2_nav_map_v3.py [outdir]"""
import math, os, re, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from build_p2_screens import C, _header, GREEN, CYAN, AMBER, RED, WHITE, BLUE
ROOT = os.path.normpath(os.path.join(HERE, "../../.."))
P1 = os.path.join(ROOT, "Assets/_Project/Scripts/P1/AYeon/P1MissionState.Navigation.cs")
UI = os.path.join(ROOT, "Assets/_Project/UI/Screens")

# P2NavScreen.cs의 MapX/MapY/MapCell과 같은 값
OX, OY, CS, N = 30, 14, 20, 10
PX = 240   # 오른쪽 칸


def obstacles():
    src = open(P1, encoding="utf-8").read().split("Obstacles = new")[1].split("};")[0]
    o = {(int(a), int(b)) for a, b in re.findall(r"\((\d+),\s*(\d+)\)", src)}
    assert len(o) == 33, len(o)
    return o


def corner(sector):
    c, r = ord(sector[0]) - 64, int(sector[2:])
    return OX + (c - 1) * CS, OY + (N - r) * CS


def grid(s):
    for i in range(N + 1):
        s.line(OX + i * CS, OY, OX + i * CS, OY + N * CS, (34, 70, 52))
        s.line(OX, OY + i * CS, OX + N * CS, OY + i * CS, (34, 70, 52))
    for i in range(N):
        s.text(OX + i * CS + 7, OY + N * CS + 4, chr(65 + i), GREEN, 2)
        t = str(N - i); s.text(OX - 5 - s.tw(t, 2), OY + i * CS + 5, t, GREEN, 2)


def blocked(s, rock):
    for c, r in obstacles():
        x, y = corner("%s-%d" % (chr(64 + c), r))
        s.rect(x + 2, y + 2, x + CS - 1, y + CS - 1, (20, 62, 34))
        if rock:
            for yy in range(y + 3, y + CS - 2):
                for xx in range(x + 3, x + CS - 2):
                    dx, dy = xx - x - 10, yy - y - 10
                    if math.hypot(dx, dy) < 6 + 1.6 * math.sin(3 * math.atan2(dy, dx) + c * 2 + r): s.px(xx, yy, (120, 135, 95))
        else:
            for k in (0, 1):
                s.line(x + 5 + k, y + 5, x + 15 + k, y + 15, (90, 160, 100)); s.line(x + 5 + k, y + 15, x + 15 + k, y + 5, (90, 160, 100))


def mark(s, sector, letter, col, square=False):
    x, y = corner(sector)
    for yy in range(y + 1, y + CS):
        for xx in range(x + 1, x + CS):
            if square or math.hypot(xx - x - 10, yy - y - 10) <= 9: s.px(xx, yy, col)
    s.text(x + 7, y + 5, letter, (4, 8, 6), 2)


def panel(s, rows):
    s.frame(PX, 14, 445, 228, (40, 90, 60))
    for k, (key, t) in enumerate(rows):
        s.text(PX + 6, 19 + k * 14, key, WHITE, 2); s.text(PX + 22, 19 + k * 14, t, GREEN, 2)
    s.text(PX + 6, 77, "A-J WEST > EAST   1-10 SOUTH > NORTH", (70, 170, 95))
    s.text(PX + 6, 85, "1 SECTOR = 100     X 100 = B   Y 100 = 2", (70, 170, 95))
    s.line(PX, 94, 444, 94, (40, 90, 60))   # 아래는 코드가 채울 칸


def build(out=UI):
    s = C(448, 232, (8, 12, 12)); _header(s, "ASTEROID BELT CHART", "SURVEY 2071")
    grid(s); blocked(s, True); mark(s, "B-2", "S", GREEN, True); mark(s, "C-6", "A", WHITE)
    panel(s, [("*", "ASTEROID"), ("S", "START  B-2"), ("A", "PLANET A  C-6")])
    s.crt(scan=0.86, vign=0.2); s.save(os.path.join(out, "UI_P2_Screen_AsteroidChart_01.png"))

    s = C(448, 232, (8, 12, 12)); _header(s, "DEEP SPACE MAP", "SURVEY 2071")
    grid(s); blocked(s, False)
    mark(s, "A-1", "E", WHITE); mark(s, "C-6", "A", WHITE); mark(s, "H-7", "B", WHITE)
    panel(s, [("X", "NO ENTRY"), ("E", "EARTH     A-1"), ("A", "KE-442    C-6"), ("B", "KE-447    H-7")])
    s.crt(scan=0.86, vign=0.2); s.save(os.path.join(out, "UI_P2_Screen_StarMap_01.png"))


if __name__ == "__main__":
    build(sys.argv[1] if len(sys.argv) > 1 else UI)
    print("saved nav maps")
