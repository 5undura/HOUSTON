"""HOUSTON P2 2·3순위 소품 (2026-11-29). Blender 안에서 실행 (houston_lib.py 옆).
- 종이 11장: 텍스처는 build_p2_papers.py 가 Assets/_Project/Textures/P2 에 먼저 만들어 둠
    세로 A4: P2_Clue_PowerRule/MedRecord/Quarantine/PersonalNote_01
    가로 A4: P2_Clue_ShipPlan_01, P2_Clue_VesselPlan_HX01/03/04/07/09/12_01
  바닥에 눕힌 얇은 판, 글자 위쪽 = +Y(먼 쪽). 원점 = 종이 가운데 바닥
- P2_ConsoleLever_01: 업링크 레버 (콘솔 날개용). 자식 Handle 의 원점 = 경첩 → X축으로 돌려 올림/내림
FBX·텍스처는 Assets 로 바로 내보냄. 정면 = Blender -Y (= Unity 로컬 +Z)."""
import bpy, os, sys, math, importlib
import numpy as np

TOOLS = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, TOOLS)
import houston_lib as H
importlib.reload(H)

ASSETS = os.path.normpath(os.path.join(TOOLS, "../../../Assets/_Project"))
MOD = os.path.join(ASSETS, "Models", "P2"); TEX = os.path.join(ASSETS, "Textures", "P2")
PRE = os.path.join(os.path.dirname(TOOLS), "_build", "_preview_extras")
os.makedirs(PRE, exist_ok=True)

HEADLESS = len(bpy.context.window_manager.windows) == 0      # blender -b 로 돌릴 때
win = None if HEADLESS else bpy.context.window_manager.windows[0]
sc = bpy.data.scenes.get("HOUSTON_extras") or bpy.data.scenes.new("HOUSTON_extras")
if HEADLESS:
    def _export(bpy_, win_, scene, objs, path):
        for x in scene.objects: x.select_set(x in objs)
        with bpy.context.temp_override(scene=scene, active_object=objs[0], selected_objects=objs):
            bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'},
                                     global_scale=1.0, apply_scale_options='FBX_SCALE_ALL',
                                     axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                                     mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False)
    H.export_fbx = _export
else:
    win.scene = sc
for o in list(sc.objects):
    bpy.data.objects.remove(o, do_unlink=True)

GROUPS = {}; REPORT = []
OLIVE = (92, 100, 78); DARK = (44, 46, 46); BLACK = (24, 24, 26); RUST = (122, 72, 44); LABEL = (206, 200, 178)


def finish(name, objs, meshes):
    H.export_fbx(bpy, win, sc, objs, os.path.join(MOD, name + ".fbx"))
    GROUPS[name] = objs
    REPORT.append({"name": name, "tris": sum(mm.tris() for mm in meshes) if meshes else 12,
                   "dims": [round(x, 3) for x in objs[0].dimensions], "parts": len(objs)})


PORTRAIT = ["PowerRule", "MedRecord", "Quarantine", "PersonalNote"]
LANDSCAPE = ["ShipPlan"] + ["VesselPlan_HX%s" % n for n in ("01", "03", "04", "07", "09", "12")]
LANDSCAPE += ["VesselPlans_A", "VesselPlans_B", "VesselPlans_C"]   # 12/8: 2척씩 3장 (선반에 나란히)


def papers():
    for key in PORTRAIT + LANDSCAPE:
        N = "P2_Clue_%s_01" % key
        path = os.path.join(TEX, "T_" + N + ".png")
        img = bpy.data.images.get("T_" + N)
        if img: bpy.data.images.remove(img)
        img = bpy.data.images.load(path); img.name = "T_" + N
        mat = H.make_material(bpy, "M_" + N, img)
        w, d = (0.21, 0.297) if key in PORTRAIT else (0.297, 0.21)
        th = 0.0008
        V = [(-w/2, -d/2, th), (w/2, -d/2, th), (w/2, d/2, th), (-w/2, d/2, th),
             (-w/2, -d/2, 0), (w/2, -d/2, 0), (w/2, d/2, 0), (-w/2, d/2, 0)]
        F = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
        UV = [[(0, 0), (1, 0), (1, 1), (0, 1)]] + [[(0.02, 0.02)] * 4] * 5
        old = bpy.data.objects.get(N)
        if old: bpy.data.objects.remove(old, do_unlink=True)
        me = bpy.data.meshes.new(N); me.from_pydata(V, [], F); me.update()
        uvl = me.uv_layers.new(name="UVMap")
        uvl.data.foreach_set("uv", [c for f in UV for p in f for c in p])
        me.materials.append(mat)
        o = bpy.data.objects.new(N, me); sc.collection.objects.link(o)
        finish(N, [o], None)


def lever():
    N = "P2_ConsoleLever_01"
    A = H.Atlas(128)
    A.cell("base", 0, 0, 64, 32).cell("top", 64, 0, 128, 32).cell("slot", 0, 32, 64, 48).cell("label", 64, 32, 128, 48)
    A.cell("arm", 0, 48, 32, 112).cell("knob", 32, 48, 64, 80).cell("haz", 64, 48, 128, 64).cell("dark", 64, 64, 128, 80)
    A.default_sw = "metal"
    A.fill("base", OLIVE, amp=5, grime=0.35, seed=61).bevel("base", 12, 16)
    A.fill("top", (70, 76, 62), amp=4, grime=0.3, seed=62)
    A.fill("slot", BLACK, amp=3, grime=0, seed=63)
    A.fill("label", LABEL, amp=3, grime=0.15, seed=64).text("label", 0.06, 0.22, "UPLINK", (40, 40, 40))
    A.fill("arm", (150, 152, 146), amp=4, grime=0.25, seed=65)
    A.fill("knob", (176, 44, 36), amp=4, grime=0.1, seed=66, sw="plastic")
    A.hazard("haz", 0, 0, 1, 1)
    A.fill("dark", DARK, amp=4, grime=0.2, seed=67)
    img = A.to_image(bpy, "T_" + N, os.path.join(TEX, "T_" + N + ".png"))
    mat = H.make_material(bpy, "M_" + N, img)
    # 받침: 14 x 22cm, 높이 4cm. 레버 홈은 앞뒤(Y)로 길게. 앞(-Y) = 내림, 뒤(+Y) = 올림
    m = H.Mesh()
    m.box(-0.07, 0.07, -0.11, 0.11, 0, 0.04, "base", {"top": "top", "bottom": None})
    m.box(-0.012, 0.012, -0.08, 0.08, 0.0401, 0.0405, "slot", {"bottom": None})
    m.box(-0.065, 0.065, -0.11, -0.085, 0.0402, 0.0406, "haz", {"bottom": None})                  # 앞쪽 경고 띠
    q = len(m.V); m.V += [(-0.05, -0.1101, 0.008), (0.05, -0.1101, 0.008), (0.05, -0.1101, 0.032), (-0.05, -0.1101, 0.032)]
    m.face([q, q + 1, q + 2, q + 3], "label")
    base = H.build_object(bpy, sc, N, m, A, mat)
    # 레버: 경첩 (0, 0, 0.04), 기본 = 올림 자세(뒤로 25° 기울어짐). Unity에서 X축 회전으로 내림
    h = H.Mesh()
    h.box(-0.009, 0.009, -0.009, 0.009, 0.0, 0.20, "arm")
    h.cyl(0, 0, 0.20, 0.25, 0.022, "knob", cap="knob", seg=8)
    h.box(-0.018, 0.018, -0.018, 0.018, -0.01, 0.012, "dark")                                      # 경첩 뭉치
    tilt = math.radians(25)
    for i in range(len(h.V)):
        x, y, z = h.V[i]
        h.V[i] = (x, y * math.cos(tilt) + z * math.sin(tilt), -y * math.sin(tilt) + z * math.cos(tilt))
    h.V = [(x, y, z + 0.04) for (x, y, z) in h.V]
    handle = H.build_object(bpy, sc, "Handle", h, A, mat, parent=base, pivot=(0, 0, 0.04))
    finish(N, [base, handle], [m, h])


MINT = (118, 162, 142); METAL = (104, 106, 102); BRASS = (176, 140, 70); CREAM = (196, 184, 148)


def _chips(A, name, n=8, seed=1):
    rng = np.random.default_rng(seed)
    for _ in range(n):
        fx, fy = rng.random(), rng.random()
        A.rect(name, fx, fy, min(1, fx + 0.02 + rng.random() * 0.04), min(1, fy + 0.02 + rng.random() * 0.03), RUST, amp=8)


def _dome(m, cx, cy, z0, r, h, role, seg=10, bands=4):
    """반구형 유리 돔 (아래가 열린 껍데기)"""
    for k in range(bands):
        a0, a1 = (math.pi / 2) * k / bands, (math.pi / 2) * (k + 1) / bands
        m.cyl(cx, cy, z0 + h * math.sin(a0), z0 + h * math.sin(a1), r * math.cos(a0), role,
              cap=role if k == bands - 1 else None, seg=seg, r1=max(r * math.cos(a1), 0.0), caps=(False, True))


def _cone(m, x, y, z, r, h, tilt, yaw, role, seg=5):
    """기울어진 잎 덩어리 (원뿔)"""
    s = len(m.V)
    m.cyl(0, 0, 0, h, r, role, cap=role, seg=seg, r1=0.0)
    m.xform(H.mul(H.trans(x, y, z), H.rot_z(yaw), H.rot_x(tilt)), s)


def hydroponics():
    """레트로 퓨처 수경재배기 (room2 북쪽 벽, 침대 대신). 폭 1.8m, 깊이 0.6m.
    뒷면 y=0, 정면 -Y. 자식: Glass(유리 돔, Unity에서 반투명), GrowLamp(성장등 — 아랫면 발광, Unity에서 초록 점광원)"""
    N = "P2_Hydroponics_01"
    A = H.Atlas(128)
    A.cell("cab", 0, 0, 64, 32).cell("side", 64, 0, 96, 32).cell("plinth", 96, 0, 128, 16).cell("chrome", 96, 16, 128, 32)
    A.cell("gauge", 0, 32, 32, 64).cell("plate", 32, 32, 96, 48).cell("soil", 96, 32, 128, 48).cell("tray", 32, 48, 96, 64)
    A.cell("pipe", 96, 48, 128, 64).cell("leaf", 0, 64, 32, 96).cell("leaf2", 32, 64, 64, 96).cell("dead", 64, 64, 96, 96)
    A.cell("pot", 96, 64, 128, 80).cell("ring", 96, 80, 128, 96).cell("tank", 0, 96, 32, 128).cell("dark", 32, 96, 64, 128)
    A.cell("vent", 64, 96, 128, 128)
    A.default_sw = "metal"
    A.fill("cab", MINT, amp=6, grime=0.45, seed=201).bevel("cab", 14, 18); _chips(A, "cab", 12, 3)
    A.rect("cab", 0.0, 0.30, 1.0, 0.36, (196, 200, 196), amp=3)                     # 크롬 띠
    for fx in (0.08, 0.92):
        for fy in (0.12, 0.88): A.dot("cab", fx, fy, (70, 80, 74), 2)               # 리벳
    A.fill("side", (100, 140, 122), amp=5, grime=0.4, seed=202)
    A.fill("plinth", DARK, amp=4, grime=0.3, seed=203)
    A.fill("chrome", (200, 204, 200), amp=3, grime=0.1, seed=204, sw="metal")
    A.fill("gauge", CREAM, amp=2, grime=0, seed=205).circle("gauge", 0.5, 0.5, 0.46, (40, 40, 40), ring=0.06)
    A.rect("gauge", 0.48, 0.16, 0.53, 0.52, (184, 50, 42), amp=0); A.rect("gauge", 0.2, 0.62, 0.8, 0.66, (60, 140, 80), amp=0)
    A.fill("plate", (40, 46, 42), amp=2, grime=0, seed=206).frame("plate", 0, 0, 1, 1, BRASS)
    A.text("plate", 0.05, 0.3, "HYDRO-GARDEN B07", BRASS)
    A.fill("soil", (70, 50, 34), amp=10, grime=0, seed=207, sw=None)
    A.fill("tray", (64, 70, 64), amp=4, grime=0.5, seed=208).hlines("tray", 0.1, 0.9, 4, -18)
    A.fill("pipe", (170, 100, 60), amp=6, grime=0.4, seed=209)
    A.fill("leaf", (70, 140, 60), amp=14, grime=0, seed=210, sw=None).vlines("leaf", 0.1, 0.9, 5, -20)
    A.fill("leaf2", (110, 170, 70), amp=14, grime=0, seed=211, sw=None).vlines("leaf2", 0.1, 0.9, 4, -22)
    A.fill("dead", (120, 100, 60), amp=12, grime=0.3, seed=212, sw=None)
    A.fill("pot", (150, 84, 56), amp=6, grime=0.3, seed=213, sw=None)
    A.fill("ring", BRASS, amp=5, grime=0.2, seed=214)
    A.fill("tank", (90, 150, 170), amp=4, grime=0, seed=215, sw=None).hlines("tank", 0.0, 0.4, 3, 18)
    A.fill("dark", DARK, amp=4, grime=0.2, seed=216)
    A.fill("vent", (80, 90, 84), amp=4, grime=0.3, seed=217).hlines("vent", 0.1, 0.9, 3, -36, 0.1, 0.9)
    img = A.to_image(bpy, "T_" + N, os.path.join(TEX, "T_" + N + ".png"))
    mat = H.make_material(bpy, "M_" + N, img)

    W = 0.88; D = 0.56; Hc = 0.72
    m = H.Mesh()
    m.box(-W + 0.03, W - 0.03, -D + 0.04, 0.0, 0.0, 0.07, "plinth")                     # 받침
    # 둥근 앞모서리 캐비닛 (단면을 X로 밀어냄)
    prof = [(0.0, 0.07), (-D + 0.02, 0.07), (-D, 0.12), (-D, Hc - 0.10), (-D + 0.03, Hc - 0.03), (-D + 0.09, Hc), (0.0, Hc)]
    m.extrude_profile(prof, -W, W, "cab", cap="side", closed=True)
    m.box(-W - 0.005, W + 0.005, -D - 0.005, -D + 0.01, Hc - 0.30, Hc - 0.27, "chrome")  # 크롬 띠
    # 앞판: 게이지 3개, 이름판, 환기구
    def front_quad(x0, x1, z0, z1, role, y=-D - 0.006):
        b = len(m.V); m.V += [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)]
        m.face([b, b + 1, b + 2, b + 3], role, [(0, 0), (1, 0), (1, 1), (0, 1)])
    for x in (-0.55, 0.0, 0.55):
        front_quad(x - 0.085, x + 0.085, 0.405, 0.575, "chrome", y=-D - 0.004)        # 크롬 테두리
        front_quad(x - 0.07, x + 0.07, 0.42, 0.56, "gauge")
    front_quad(-0.30, 0.30, 0.30, 0.37, "plate")
    front_quad(-0.70, 0.70, 0.12, 0.24, "vent")
    # 윗판: 흙받이 트레이 + 돔 받침 링 + 화분
    m.box(-W + 0.04, W - 0.04, -D + 0.06, -0.04, Hc, Hc + 0.03, "tray")
    plants = [(-0.55, "leaf"), (0.0, "leaf2"), (0.55, "dead")]
    for x, kind in plants:
        cy = -D / 2 - 0.01
        m.cyl(x, cy, Hc + 0.03, Hc + 0.06, 0.25, "ring", cap="ring", seg=10)
        m.cyl(x, cy, Hc + 0.06, Hc + 0.18, 0.10, "pot", cap=None, seg=8, r1=0.12)
        m.cyl(x, cy, Hc + 0.17, Hc + 0.175, 0.115, "soil", cap="soil", seg=8)
        rng = np.random.default_rng(int((x + 1) * 100))
        if kind == "dead":                                                            # 시든 화분: 처진 잎 몇 개
            for k in range(4):
                _cone(m, x, cy, Hc + 0.17, 0.025, 0.16, math.radians(rng.uniform(60, 85)), rng.uniform(0, 6.28), "dead")
        else:
            n = 9 if kind == "leaf" else 6
            for k in range(n):
                hh = rng.uniform(0.18, 0.32) if kind == "leaf" else rng.uniform(0.10, 0.18)
                _cone(m, x + rng.uniform(-0.03, 0.03), cy + rng.uniform(-0.03, 0.03), Hc + 0.17,
                      rng.uniform(0.03, 0.05), hh, math.radians(rng.uniform(5, 40)), rng.uniform(0, 6.28), kind)
    # 옆 물탱크 + 구리 배관
    m.cyl(W - 0.12, -0.10, Hc + 0.03, Hc + 0.40, 0.08, "tank", cap="ring", seg=8)
    for x0, x1 in ((-0.55, W - 0.12),):
        m.box(x0, x1, -0.06, -0.03, Hc + 0.04, Hc + 0.07, "pipe")
    body = H.build_object(bpy, sc, N, m, A, mat)

    # 유리 돔 (따로 재질 → Unity에서 반투명)
    G = H.Atlas(16).cell("glass", 0, 0, 16, 16)
    G.fill("glass", (170, 210, 205), amp=2, grime=0, seed=230, sw=None)
    gimg = G.to_image(bpy, "T_" + N + "_Glass", os.path.join(TEX, "T_" + N + "_Glass.png"))
    gmat = H.make_material(bpy, "M_" + N + "_Glass", gimg)
    g = H.Mesh()
    for x, _ in plants:
        _dome(g, x, -D / 2 - 0.01, Hc + 0.06, 0.24, 0.38, "glass", seg=10, bands=4)
    glass = H.build_object(bpy, sc, "Glass", g, G, gmat, parent=body)

    # 성장등: 뒤 기둥 2개 + 가로 갓, 아랫면 발광 (따로 재질 → Unity에서 Emission)
    L = H.Atlas(32).cell("hood", 0, 0, 32, 16).cell("glow", 0, 16, 32, 32)
    L.fill("hood", (92, 100, 78), amp=5, grime=0.35, seed=240)
    L.fill("glow", (150, 255, 150), amp=2, grime=0, seed=241, sw=None)
    limg = L.to_image(bpy, "T_" + N + "_Lamp", os.path.join(TEX, "T_" + N + "_Lamp.png"))
    lmat = H.make_material(bpy, "M_" + N + "_Lamp", limg, emissive=True)
    l = H.Mesh()
    for x in (-W + 0.06, W - 0.06):
        l.box(x - 0.02, x + 0.02, -0.06, -0.02, Hc, Hc + 0.78, "hood")
    l.box(-W + 0.04, W - 0.04, -0.40, -0.02, Hc + 0.74, Hc + 0.80, "hood", {"bottom": "glow"})
    l.box(-W + 0.04, W - 0.04, -0.41, -0.38, Hc + 0.70, Hc + 0.80, "hood")           # 앞 가림판
    lamp = H.build_object(bpy, sc, "GrowLamp", l, L, lmat, parent=body)
    finish(N, [body, glass, lamp], [m, g, l])


ERR = {}
ONLY = globals().get('ONLY')
for fn in (papers, lever, hydroponics):
    if ONLY and fn.__name__ not in ONLY:
        continue
    try:
        fn()
    except Exception:
        import traceback
        ERR[fn.__name__] = traceback.format_exc()[-1500:]
if not ERR and not HEADLESS:
    try:
        H.render_preview(bpy, win, sc, {k: v for k, v in GROUPS.items() if k in ("P2_ConsoleLever_01", "P2_Clue_ShipPlan_01", "P2_Clue_PowerRule_01", "P2_Hydroponics_01")},
                         PRE, res=320, rot=(55, 0, -20))
    except Exception:
        import traceback
        ERR["preview"] = traceback.format_exc()[-1500:]
result = {"report": REPORT, "err": ERR}
if HEADLESS:
    import json; print("HOUSTON_RESULT", json.dumps(result, ensure_ascii=False))
