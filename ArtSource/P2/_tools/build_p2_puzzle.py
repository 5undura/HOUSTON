"""HOUSTON P2 퍼즐 장치 소품 (2026-11-29). Blender 안에서 실행 (houston_lib.py 옆).
- P2_VesselBoard_01 : 미귀환 탐사선 현황판 (벽걸이, 상태등 7개는 Lamp_1..7 자식 → 코드에서 색 바꿈)
- P2_CoordKeypad_01 : 좌표 입력 키패드 (콘솔 위, 키마다 Key_* 자식 → 레이캐스트로 누름)
정면 = Blender -Y (= Unity 로컬 +Z). 벽걸이는 뒷면 y=0."""
import bpy, os, sys, math, importlib
import numpy as np

TOOLS = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(os.path.dirname(TOOLS), "_build")
sys.path.insert(0, TOOLS)
import houston_lib as H
importlib.reload(H)
H.FONT.setdefault('?', "110001010000010")

MOD = os.path.join(OUT, "Models", "P2"); TEX = os.path.join(OUT, "Textures", "P2"); PRE = os.path.join(OUT, "_preview_puzzle")
for d in (MOD, TEX, PRE):
    os.makedirs(d, exist_ok=True)

win = bpy.context.window_manager.windows[0]
sc = bpy.data.scenes.get("HOUSTON_puzzle") or bpy.data.scenes.new("HOUSTON_puzzle")
win.scene = sc
for o in list(sc.objects):
    bpy.data.objects.remove(o, do_unlink=True)

R = math.radians
GROUPS = {}; REPORT = []
CREAM = (196, 184, 148); MINT = (118, 162, 142); OLIVE = (92, 100, 78); METAL = (104, 106, 102)
DARK = (44, 46, 46); BLACK = (24, 24, 26); RUST = (122, 72, 44); BRASS = (176, 140, 70)
LABEL = (206, 200, 178); BOARD = (30, 36, 34); CHALK = (200, 206, 190); DIMC = (120, 132, 120)
RED = (184, 50, 42); AMBER = (220, 150, 40); GREEN = (90, 210, 110)


def mat_from(atlas, name):
    img = atlas.to_image(bpy, "T_" + name, os.path.join(TEX, "T_" + name + ".png"))
    return H.make_material(bpy, "M_" + name, img)


def finish(name, objs, meshes):
    H.export_fbx(bpy, win, sc, objs, os.path.join(MOD, name + ".fbx"))
    GROUPS[name] = objs
    REPORT.append({"name": name, "tris": sum(mm.tris() for mm in meshes),
                   "dims": [round(x, 2) for x in objs[0].dimensions], "parts": len(objs)})


def chips(A, name, n=10, seed=1, color=RUST):
    rng = np.random.default_rng(seed)
    for _ in range(n):
        fx, fy = rng.random(), rng.random()
        w, h = 0.02 + rng.random() * 0.05, 0.02 + rng.random() * 0.04
        A.rect(name, fx, fy, min(1, fx + w), min(1, fy + h), color, amp=8, seed=int(rng.integers(0, 99)))


def quad(m, pts, role, uv=((0, 0), (1, 0), (1, 1), (0, 1))):
    b = len(m.V); m.V += list(pts); m.face([b, b + 1, b + 2, b + 3], role, list(uv))


# 탐사선 데이터 = 구현설계 문서 SEQ01 표 (값 확정 12/2 전 임시본). 실종 연도·최종 수신 구역만 판에 있고 모양은 터미널 db에 있음
VESSELS = [("HX-01", "ARGO", "2041", "D-6", "LOST"), ("HX-03", "KESTREL", "2061", "B-5", "?"),
           ("HX-04", "MARLOW", "2051", "A-2", "LOST"), ("HX-07", "TALOS", "2051", "F-3", "LOST"),
           ("HX-09", "ORPHEUS", "2061", "C-7", "?"), ("HX-12", "WREN", "2031", "A-4", "?")]   # 12/8 노션 정답 HX-12 WREN. "?"는 3척에 나눠 정답이 미리 안 보이게
STCOL = {"LOST": RED, "?": AMBER}


# ================================================================ 1. 미귀환 탐사선 현황판
def vessel_board():
    N = "P2_VesselBoard_01"
    A = H.Atlas(512)   # 2026-11-29: 가까이서 읽히게 512 + 글자 2배
    A.cell("face", 0, 0, 384, 320).cell("frame", 384, 0, 512, 128).cell("plate", 384, 128, 512, 192)
    A.cell("lamp", 384, 192, 448, 256).cell("rim", 448, 192, 512, 256).cell("back", 384, 256, 512, 320)
    A.default_sw = "plastic"
    A.fill("face", BOARD, amp=4, grime=0.25, seed=31)
    A.rect("face", 0, 0, 1, 0.1, (64, 72, 66), amp=3)
    A.text("face", 0.03, 0.025, "UNRETURNED VESSELS", CHALK, scale=2)
    A.text("face", 0.80, 0.025, "B2-07", DIMC, scale=2)
    cols = (0.12, 0.30, 0.56, 0.70, 0.86)
    for x, h in zip(cols, ("ID", "NAME", "LOST", "SECTOR", "ST")):
        A.text("face", x, 0.13, h, DIMC, scale=2)
    A.rect("face", 0.02, 0.18, 0.98, 0.185, (70, 80, 72), amp=2)
    for i, (vid, name, year, sec, st) in enumerate(VESSELS):
        fy = 0.225 + i * 0.128
        A.circle("face", 0.05, fy + 0.02, 0.022, (14, 16, 16))
        A.text("face", 0.12, fy, vid, CHALK, scale=2)
        A.text("face", 0.30, fy, name, CHALK, scale=2)
        A.text("face", 0.56, fy, year, CHALK, scale=2)
        A.text("face", 0.70, fy, sec, CHALK, scale=2)
        if st == "?":   # 손글씨 물음표 (분필, 크게)
            A.text("face", 0.87, fy - 0.02, "?", AMBER, scale=4)
        else:
            A.text("face", 0.86, fy, st, STCOL[st], scale=2)
        if i < len(VESSELS) - 1:
            A.rect("face", 0.02, fy + 0.095, 0.98, fy + 0.098, (46, 54, 50), amp=2)
    A.fill("frame", CREAM, amp=6, grime=0.35, seed=32).bevel("frame", 14, 18); chips(A, "frame", 12, 6)
    A.fill("plate", BRASS, amp=8, grime=0.15, seed=33).frame("plate", 0, 0, 1, 1, (110, 86, 40))
    A.text("plate", 0.1, 0.35, "STATUS", (60, 44, 20), scale=2)
    A.fill("lamp", (235, 235, 225), amp=2, grime=0, seed=34)
    A.fill("rim", METAL, amp=5, grime=0.2, seed=35)
    A.fill("back", DARK, amp=4, grime=0.2, seed=36)
    mat = mat_from(A, N)
    W, H0, H1 = 0.80, 0.0, 0.92        # 가로 1.6m, 세로 0.92m
    D, F = 0.05, 0.035                 # 몸통 깊이, 테두리 폭
    m = H.Mesh()
    m.box(-W, W, -D, 0, H0, H1, "back", {"back": None})
    quad(m, [(-W + F, -D - 0.001, H0 + F), (W - F, -D - 0.001, H0 + F), (W - F, -D - 0.001, H1 - F), (-W + F, -D - 0.001, H1 - F)], "face")
    for (x0, x1, z0, z1) in ((-W, W, H1 - F, H1), (-W, W, H0, H0 + F), (-W, -W + F, H0, H1), (W - F, W, H0, H1)):
        m.box(x0, x1, -D - 0.02, -D + 0.005, z0, z1, "frame")
    m.box(-0.22, 0.22, -D - 0.03, -D - 0.01, H1, H1 + 0.08, "plate")          # 위 명판
    m.box(-0.22, 0.22, -D - 0.03, -D - 0.01, H1 + 0.08, H1 + 0.085, "rim")
    body = H.build_object(bpy, sc, N, m, A, mat)
    objs, meshes = [body], [m]
    fw, fh = 2 * W - 2 * F, (H1 - F) - (H0 + F)
    for i in range(len(VESSELS)):
        fy = 0.225 + i * 0.128 + 0.02
        x = -W + F + 0.05 * fw; z = (H1 - F) - fy * fh
        lm = H.Mesh(); s = len(lm.V)
        lm.cyl(0, 0, 0, 0.018, 0.022, "rim", cap="rim", seg=8)
        lm.cyl(0, 0, 0.018, 0.03, 0.016, "lamp", cap="lamp", seg=8)
        lm.xform(H.mul(H.trans(x, -D - 0.001, z), H.rot_x(R(90))), s)
        lo = H.build_object(bpy, sc, "Lamp_%d" % (i + 1), lm, A, mat, parent=body, pivot=(x, -D, z))
        objs.append(lo); meshes.append(lm)
    finish(N, objs, meshes)


# ================================================================ 2. 좌표 입력 키패드
KEYS = [["1", "2", "3", "A", "B"], ["4", "5", "6", "C", "D"], ["7", "8", "9", "E", "-"], ["CLR", "0", "ENT", None, None]]


def coord_keypad():
    N = "P2_CoordKeypad_01"
    A = H.Atlas(128)
    A.cell("keys", 0, 0, 128, 64).cell("body", 0, 64, 64, 96).cell("top", 64, 64, 128, 96)
    A.cell("side", 0, 96, 32, 128).cell("lcd", 32, 96, 96, 112).cell("label", 96, 96, 128, 112).cell("dark", 96, 112, 128, 128)
    A.default_sw = "plastic"
    A.fill("keys", (210, 204, 186), amp=3, grime=0.1, seed=41)
    kw, kh = 1 / 5, 1 / 4
    for r, row in enumerate(KEYS):
        for c, k in enumerate(row):
            if k is None: continue
            x0, y0 = c * kw, r * kh
            col = (196, 120, 60) if k in ("CLR",) else (110, 170, 120) if k == "ENT" else (150, 170, 190) if k.isalpha() else (210, 204, 186)
            span = 1
            A.rect("keys", x0 + 0.01, y0 + 0.02, x0 + kw * span - 0.01, y0 + kh - 0.02, col, amp=3)
            A.frame("keys", x0 + 0.005, y0 + 0.01, x0 + kw * span - 0.005, y0 + kh - 0.01, (70, 70, 64))
            tx = x0 + kw / 2 - (len(k) * 4 - 1) / 128 / 2
            A.text("keys", tx, y0 + kh / 2 - 2.5 / 64, k, (30, 30, 30))
    A.fill("body", OLIVE, amp=5, grime=0.3, seed=42).bevel("body", 12, 16); chips(A, "body", 8, 7)
    A.fill("top", (64, 70, 60), amp=4, grime=0.25, seed=43)
    A.fill("side", DARK, amp=4, grime=0.2, seed=44)
    A.fill("lcd", (20, 50, 26), amp=2, grime=0, seed=45).text("lcd", 0.08, 0.3, "COORD _-_", (90, 230, 130))
    A.fill("label", LABEL, amp=3, grime=0.1, seed=46).text("label", 0.12, 0.3, "NAV", (40, 40, 40))
    A.fill("dark", BLACK, amp=3, grime=0, seed=47)
    mat = mat_from(A, N)
    W, D0, D1, Hb = 0.17, -0.12, 0.10, 0.045     # 몸통 34×22cm, 높이 4.5cm
    m = H.Mesh()
    m.box(-W, W, D0, D1, 0, Hb, "body", {"top": "top", "bottom": None})
    m.box(-W + 0.01, W - 0.01, D1 - 0.06, D1, Hb, Hb + 0.07, "body")               # 뒤쪽 화면 받침
    quad(m, [(-W + 0.03, D1 - 0.061, Hb + 0.015), (W - 0.03, D1 - 0.061, Hb + 0.015),
             (W - 0.03, D1 - 0.061, Hb + 0.06), (-W + 0.03, D1 - 0.061, Hb + 0.06)], "lcd")
    quad(m, [(-0.05, D0 - 0.001, 0.012), (0.05, D0 - 0.001, 0.012), (0.05, D0 - 0.001, 0.035), (-0.05, D0 - 0.001, 0.035)], "label")
    body = H.build_object(bpy, sc, N, m, A, mat)
    objs, meshes = [body], [m]
    gx0, gx1, gy0, gy1 = -W + 0.02, W - 0.02, D0 + 0.015, D1 - 0.07            # 키 영역 (앞쪽이 -Y)
    cw, ch = (gx1 - gx0) / 5, (gy1 - gy0) / 4
    for r, row in enumerate(KEYS):
        for c, k in enumerate(row):
            if k is None: continue
            x0, x1 = gx0 + c * cw + 0.004, gx0 + (c + 1) * cw - 0.004
            y1 = gy1 - r * ch - 0.004; y0 = gy1 - (r + 1) * ch + 0.004            # 1행이 뒤쪽
            z0, z1 = Hb, Hb + 0.012
            km = H.Mesh()
            km.box(x0, x1, y0, y1, z0, z1, "side", {"top": None, "bottom": None})
            u0, u1 = c / 5, (c + 1) / 5; v1 = 1 - r / 4; v0 = 1 - (r + 1) / 4
            quad(km, [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], "keys", ((u0, v0), (u1, v0), (u1, v1), (u0, v1)))
            nm = "Key_" + {"-": "Dash"}.get(k, k)
            ko = H.build_object(bpy, sc, nm, km, A, mat, parent=body, pivot=((x0 + x1) / 2, (y0 + y1) / 2, z0))
            objs.append(ko); meshes.append(km)
    finish(N, objs, meshes)



# ================================================================ 3. 수리 매뉴얼 종이 3장 (텍스처는 build_p2_manuals.py)
def manuals():
    for code in ("R1", "R3", "R5"):
        N = "P2_Clue_Manual_%s_01" % code
        path = os.path.join(TEX, "T_" + N + ".png")
        img = bpy.data.images.get("T_" + N)
        if img: bpy.data.images.remove(img)
        img = bpy.data.images.load(path); img.name = "T_" + N
        mat = H.make_material(bpy, "M_" + N, img)
        w, d, th = 0.21, 0.297, 0.0008                   # A4, 바닥에 눕힘. 글자 위쪽 = +Y(먼 쪽)
        V = [(-w/2, -d/2, th), (w/2, -d/2, th), (w/2, d/2, th), (-w/2, d/2, th),
             (-w/2, -d/2, 0), (w/2, -d/2, 0), (w/2, d/2, 0), (-w/2, d/2, 0)]
        F = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
        UV = [[(0, 0), (1, 0), (1, 1), (0, 1)]] + [[(0.02, 0.02)] * 4] * 5   # 옆·뒤는 종이 가장자리 색
        old = bpy.data.objects.get(N)
        if old: bpy.data.objects.remove(old, do_unlink=True)
        me = bpy.data.meshes.new(N); me.from_pydata(V, [], F); me.update()
        uvl = me.uv_layers.new(name="UVMap")
        uvl.data.foreach_set("uv", [c for f in UV for p in f for c in p])
        me.materials.append(mat)
        o = bpy.data.objects.new(N, me); sc.collection.objects.link(o)
        H.export_fbx(bpy, win, sc, [o], os.path.join(MOD, N + ".fbx"))
        GROUPS[N] = [o]; REPORT.append({"name": N, "tris": 12, "dims": [round(x, 3) for x in o.dimensions], "parts": 1})

ERR = {}
ONLY = globals().get('ONLY')
for fn in (vessel_board, coord_keypad, manuals):
    if ONLY and fn.__name__ not in ONLY:
        continue
    try:
        fn()
    except Exception:
        import traceback
        ERR[fn.__name__] = traceback.format_exc()[-1500:]
if not ERR:
    try:
        H.render_preview(bpy, win, sc, GROUPS, PRE, res=320, rot=(55, 0, -20))
    except Exception:
        import traceback
        ERR["preview"] = traceback.format_exc()[-1500:]
result = {"report": REPORT, "err": ERR}
