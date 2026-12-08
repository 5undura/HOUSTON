"""HOUSTON 시작 화면 키 아트 (Blender 안에서 실행, 2026-12-09).
장면: 우주에 떠 있는 고장 난 탐사선 HX-21(오른쪽 위), 화면 아래를 채우는 죽어 가는 지구(갈색 대륙·먼지 구름·녹색 대기 테두리), 주변 잔해.
로고(가운데 위)와 역할 카드(가운데 아래) 자리를 비워 둔 구도. EEVEE로 렌더 → PSX 후처리는 build_title_ui.py.
결과: ArtSource/Common/_build/keyart_raw.png (1920x1080)
"""
import bpy, math, os, random

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "_build")
os.makedirs(OUT, exist_ok=True)
R = math.radians

sc = bpy.data.scenes.get("HOUSTON_keyart") or bpy.data.scenes.new("HOUSTON_keyart")
for o in list(sc.objects):
    bpy.data.objects.remove(o, do_unlink=True)
win = bpy.context.window_manager.windows[0] if bpy.context.window_manager.windows else None
if win: win.scene = sc
rnd = random.Random(2071)


def link(o):
    sc.collection.objects.link(o)
    return o


def mat(name, build):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    build(nt, out)
    return m


def principled(nt, out, color, rough=0.6, metal=0.0, emit=None, emit_strength=0.0):
    b = nt.nodes.new("ShaderNodeBsdfPrincipled")
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = emit_strength
    nt.links.new(b.outputs[0], out.inputs[0])
    return b


# ── 월드: 거의 검정 + 옅은 성운 + 별 (Voronoi 점)
world = bpy.data.worlds.get("HOUSTON_space") or bpy.data.worlds.new("HOUSTON_space")
sc.world = world
world.use_nodes = True
wt = world.node_tree
for n in list(wt.nodes): wt.nodes.remove(n)
wout = wt.nodes.new("ShaderNodeOutputWorld")
bg = wt.nodes.new("ShaderNodeBackground")
coord = wt.nodes.new("ShaderNodeTexCoord")
vor = wt.nodes.new("ShaderNodeTexVoronoi"); vor.inputs["Scale"].default_value = 420
vramp = wt.nodes.new("ShaderNodeValToRGB")
vramp.color_ramp.elements[0].position = 0.0; vramp.color_ramp.elements[0].color = (1, 1, 1, 1)
vramp.color_ramp.elements[1].position = 0.075; vramp.color_ramp.elements[1].color = (0, 0, 0, 1)
vramp.color_ramp.elements[0].color = (3, 3, 3.2, 1)
noise = wt.nodes.new("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value = 1.6; noise.inputs["Detail"].default_value = 6
nramp = wt.nodes.new("ShaderNodeValToRGB")
nramp.color_ramp.elements[0].position = 0.45; nramp.color_ramp.elements[0].color = (0.002, 0.003, 0.006, 1)
nramp.color_ramp.elements[1].position = 0.8; nramp.color_ramp.elements[1].color = (0.02, 0.05, 0.05, 1)
add = wt.nodes.new("ShaderNodeMix"); add.data_type = 'RGBA'; add.blend_type = 'ADD'; add.inputs[0].default_value = 1.0
wt.links.new(coord.outputs["Generated"], vor.inputs["Vector"])
wt.links.new(vor.outputs["Distance"], vramp.inputs[0])
wt.links.new(coord.outputs["Generated"], noise.inputs["Vector"])
wt.links.new(noise.outputs["Fac"], nramp.inputs[0])
wt.links.new(nramp.outputs[0], add.inputs[6])
wt.links.new(vramp.outputs[0], add.inputs[7])
wt.links.new(add.outputs[2], bg.inputs[0])
bg.inputs[1].default_value = 1.0
wt.links.new(bg.outputs[0], wout.inputs[0])

# ── 카메라
cam = link(bpy.data.objects.new("KeyCam", bpy.data.cameras.new("KeyCam")))
cam.location = (0, -14, 1.2); cam.rotation_euler = (R(88), 0, 0)
cam.data.lens = 40
sc.camera = cam

# ── 태양 (왼쪽 위, 따뜻한 빛) + 아주 약한 푸른 반사광
sun = link(bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN')))
sun.data.energy = 5.5; sun.data.color = (1.0, 0.86, 0.7); sun.rotation_euler = (R(60), R(-35), R(-40))
fill = link(bpy.data.objects.new("Fill", bpy.data.lights.new("Fill", 'SUN')))
fill.data.energy = 0.25; fill.data.color = (0.4, 0.7, 0.8); fill.rotation_euler = (R(110), R(40), R(150))

# ── 지구 (죽어 가는): 갈색·회색 대륙 + 먼지 구름, 아래쪽을 크게 채움
def earth_mat(nt, out):
    tc = nt.nodes.new("ShaderNodeTexCoord")
    n1 = nt.nodes.new("ShaderNodeTexNoise"); n1.inputs["Scale"].default_value = 3.2; n1.inputs["Detail"].default_value = 10; n1.inputs["Roughness"].default_value = 0.6
    r1 = nt.nodes.new("ShaderNodeValToRGB")
    e = r1.color_ramp.elements
    e[0].position = 0.46; e[0].color = (0.035, 0.045, 0.05, 1)     # 마른 바다
    e[1].position = 0.56; e[1].color = (0.22, 0.14, 0.08, 1)       # 갈색 대륙
    el = r1.color_ramp.elements.new(0.7); el.color = (0.32, 0.27, 0.2, 1)
    n2 = nt.nodes.new("ShaderNodeTexNoise"); n2.inputs["Scale"].default_value = 7; n2.inputs["Detail"].default_value = 8
    r2 = nt.nodes.new("ShaderNodeValToRGB")
    r2.color_ramp.elements[0].position = 0.55; r2.color_ramp.elements[0].color = (0, 0, 0, 1)
    r2.color_ramp.elements[1].position = 0.75; r2.color_ramp.elements[1].color = (1, 1, 1, 1)
    mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'
    mix.inputs[7].default_value = (0.55, 0.45, 0.33, 1)             # 먼지 구름
    b = nt.nodes.new("ShaderNodeBsdfPrincipled"); b.inputs["Roughness"].default_value = 0.9
    lw = nt.nodes.new("ShaderNodeLayerWeight"); lw.inputs["Blend"].default_value = 0.5
    rim = nt.nodes.new("ShaderNodeEmission"); rim.inputs["Color"].default_value = (0.3, 0.8, 0.6, 1)
    rr = nt.nodes.new("ShaderNodeValToRGB")                         # 테두리에만 대기 빛
    rr.color_ramp.elements[0].position = 0.72; rr.color_ramp.elements[0].color = (0, 0, 0, 1)
    rr.color_ramp.elements[1].position = 1.0; rr.color_ramp.elements[1].color = (1, 1, 1, 1)
    mr = nt.nodes.new("ShaderNodeMath"); mr.operation = 'MULTIPLY'; mr.inputs[1].default_value = 1.4
    addsh = nt.nodes.new("ShaderNodeAddShader")
    nt.links.new(tc.outputs["Object"], n1.inputs["Vector"]); nt.links.new(n1.outputs["Fac"], r1.inputs[0])
    nt.links.new(tc.outputs["Object"], n2.inputs["Vector"]); nt.links.new(n2.outputs["Fac"], r2.inputs[0])
    nt.links.new(r2.outputs[0], mix.inputs[0]); nt.links.new(r1.outputs[0], mix.inputs[6])
    nt.links.new(mix.outputs[2], b.inputs["Base Color"])
    nt.links.new(lw.outputs["Facing"], rr.inputs[0]); nt.links.new(rr.outputs[0], mr.inputs[0]); nt.links.new(mr.outputs[0], rim.inputs["Strength"])
    nt.links.new(b.outputs[0], addsh.inputs[0]); nt.links.new(rim.outputs[0], addsh.inputs[1])
    nt.links.new(addsh.outputs[0], out.inputs[0])

bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=9, location=(-3.5, 2, -10.6))
earth = bpy.context.active_object
if earth.users_collection and earth.name not in sc.collection.objects:
    for c in earth.users_collection: c.objects.unlink(earth)
    sc.collection.objects.link(earth)
earth.name = "Earth"; earth.rotation_euler = (R(20), R(10), R(40))
earth.data.materials.append(mat("M_KA_Earth", earth_mat))
for p in earth.data.polygons: p.use_smooth = True

# ── 탐사선 HX-21 (로우폴리): 캡슐 선체 + 기수 + 엔진 + 패널 2장(하나 꺾임) + 접시 + 붉은 표시등
hull_m = mat("M_KA_Hull", lambda nt, out: principled(nt, out, (0.36, 0.37, 0.38), 0.55, 0.6))
dark_m = mat("M_KA_Dark", lambda nt, out: principled(nt, out, (0.06, 0.06, 0.07), 0.7, 0.3))
panel_m = mat("M_KA_Panel", lambda nt, out: principled(nt, out, (0.05, 0.09, 0.2), 0.35, 0.5))
stripe_m = mat("M_KA_Stripe", lambda nt, out: principled(nt, out, (0.75, 0.3, 0.06), 0.6, 0.1))
lamp_m = mat("M_KA_Lamp", lambda nt, out: principled(nt, out, (1, 0.1, 0.05), 0.5, 0, (1, 0.08, 0.04), 30))

ship = link(bpy.data.objects.new("HX21", None))
ship.location = (5.6, 5.5, 1.2); ship.rotation_euler = (R(8), R(-22), R(14))

def add(prim, name, m, parent=ship, **kw):
    getattr(bpy.ops.mesh, prim)(**kw)
    o = bpy.context.active_object; o.name = name
    for c in list(o.users_collection): c.objects.unlink(o)
    sc.collection.objects.link(o)
    o.data.materials.append(m); o.parent = parent
    return o

h = add("primitive_cylinder_add", "Hull", hull_m, vertices=10, radius=0.42, depth=2.4, location=(0, 0, 0), rotation=(0, R(90), 0))
add("primitive_cone_add", "Nose", hull_m, vertices=10, radius1=0.42, radius2=0.08, depth=0.7, location=(1.55, 0, 0), rotation=(0, R(90), 0))
add("primitive_cylinder_add", "Engine", dark_m, vertices=10, radius=0.3, depth=0.5, location=(-1.42, 0, 0), rotation=(0, R(90), 0))
add("primitive_cylinder_add", "Stripe", stripe_m, vertices=10, radius=0.43, depth=0.16, location=(0.35, 0, 0), rotation=(0, R(90), 0))
p1 = add("primitive_cube_add", "PanelA", panel_m, size=1, location=(-0.3, 0, 1.25)); p1.scale = (0.7, 0.03, 1.5)
p2 = add("primitive_cube_add", "PanelB", panel_m, size=1, location=(-0.3, 0.25, -1.15)); p2.scale = (0.7, 0.03, 1.2); p2.rotation_euler = (R(35), R(14), R(-8))   # 꺾인 패널
add("primitive_cylinder_add", "Mast", dark_m, vertices=6, radius=0.03, depth=0.6, location=(0.9, 0, 0.7))
d = add("primitive_uv_sphere_add", "Dish", hull_m, segments=12, ring_count=6, radius=0.32, location=(0.9, 0, 1.05)); d.scale = (1, 1, 0.35)
add("primitive_uv_sphere_add", "Lamp", lamp_m, segments=8, ring_count=4, radius=0.05, location=(1.2, -0.36, 0.25))
bpy.ops.object.shade_flat()

# ── 잔해: 선체 주변에 작은 조각들
for i in range(28):
    loc = (5.6 + rnd.uniform(-4.0, 2.5), 5.5 + rnd.uniform(-3, 3), 1.2 + rnd.uniform(-1.8, 1.8))
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=rnd.uniform(0.04, 0.16), location=loc)
    o = bpy.context.active_object; o.name = f"Debris_{i}"
    for c in list(o.users_collection): c.objects.unlink(o)
    sc.collection.objects.link(o)
    o.scale = (rnd.uniform(0.6, 1.8), rnd.uniform(0.5, 1.4), rnd.uniform(0.3, 1.0)); o.rotation_euler = (rnd.random() * 6, rnd.random() * 6, rnd.random() * 6)
    o.data.materials.append(hull_m if i % 3 else dark_m)

# ── 렌더
r = sc.render
for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try: r.engine = eng; break
    except Exception: pass
r.resolution_x, r.resolution_y, r.resolution_percentage = 1920, 1080, 100
r.film_transparent = False
r.image_settings.file_format = 'PNG'
try: sc.view_settings.view_transform = 'AgX'
except Exception: pass
sc.view_settings.look = 'None'
r.filepath = os.path.join(OUT, "keyart_raw.png")
ctx = {"scene": sc}
if win: ctx["window"] = win
with bpy.context.temp_override(**ctx):
    bpy.ops.render.render(write_still=True)
result = {"out": r.filepath, "engine": r.engine}
