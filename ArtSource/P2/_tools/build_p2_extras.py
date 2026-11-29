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


ERR = {}
ONLY = globals().get('ONLY')
for fn in (papers, lever):
    if ONLY and fn.__name__ not in ONLY:
        continue
    try:
        fn()
    except Exception:
        import traceback
        ERR[fn.__name__] = traceback.format_exc()[-1500:]
if not ERR and not HEADLESS:
    try:
        H.render_preview(bpy, win, sc, {k: v for k, v in GROUPS.items() if k in ("P2_ConsoleLever_01", "P2_Clue_ShipPlan_01", "P2_Clue_PowerRule_01")},
                         PRE, res=320, rot=(55, 0, -20))
    except Exception:
        import traceback
        ERR["preview"] = traceback.format_exc()[-1500:]
result = {"report": REPORT, "err": ERR}
if HEADLESS:
    import json; print("HOUSTON_RESULT", json.dumps(result, ensure_ascii=False))
