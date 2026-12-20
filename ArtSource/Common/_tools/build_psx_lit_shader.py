"""HOUSTON: URP Lit을 복사해서 PS1식 정점 떨림 + 텍스처 일그러짐(어파인)만 더한 셰이더를 만든다.

URP를 업데이트하면 이 스크립트를 다시 돌리면 된다 (원본 Lit을 그대로 따라감).
  python3 ArtSource/Common/_tools/build_psx_lit_shader.py

출력: Assets/_Project/Shaders/Common/PSXLit/
  PSX_Lit.shader            "HOUSTON/PSX Lit" (속성 이름이 Lit과 같아서 재질 셰이더만 바꾸면 값 유지)
  PSXCommon.hlsl            정점 스냅 함수, 전역 값 _PSX_Vertex (PSXRendererFeature가 넣음)
  PSXLitForwardPass.hlsl    ForwardLit: 스냅 + 어파인 UV
  PSXDepthOnlyPass.hlsl     깊이: 같은 스냅 (안 맞으면 깊이가 어긋남)
  PSXLitDepthNormalsPass.hlsl
"""
import glob
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "../../.."))
cands = glob.glob(os.path.join(ROOT, "Library/PackageCache/com.unity.render-pipelines.universal@*/Shaders/Lit.shader"))
if not cands:
    sys.exit("URP 패키지를 못 찾음 (Unity로 프로젝트를 한 번 열어야 함)")
SRC = os.path.dirname(cands[0])
OUT = os.path.join(ROOT, "Assets/_Project/Shaders/Common/PSXLit")
os.makedirs(OUT, exist_ok=True)
PKG = "Packages/com.unity.render-pipelines.universal/Shaders/"


def read(name):
    with open(os.path.join(SRC, name), encoding="utf-8") as f:
        return f.read()


def write(name, text):
    with open(os.path.join(OUT, name), "w", encoding="utf-8") as f:
        f.write(text)


def must_sub(pattern, repl, text, count=1):
    new, n = re.subn(pattern, repl, text, count=count)
    if n == 0:
        sys.exit("패턴을 못 찾음: " + pattern)
    return new


HEADER = "// 자동 생성: ArtSource/Common/_tools/build_psx_lit_shader.py (URP Lit 복사본). 직접 고치지 말 것\n"

common = HEADER + r"""#ifndef HOUSTON_PSX_COMMON_INCLUDED
#define HOUSTON_PSX_COMMON_INCLUDED

// x: 스냅 격자 가로, y: 세로, z: 어파인 세기 0..1, w: 켜기
float4 _PSX_Vertex;

// 클립 공간 정점을 저해상도 화면 격자에 맞춘다 (PS1은 정점 좌표가 정수 픽셀)
float4 PSXSnap(float4 positionCS)
{
#if defined(HOUSTON_NO_SNAP)
    return positionCS;   // 2026-12-20 벽·바닥·데칼·종이: 겹친 면이 따로 떨려 깜빡이던 것 막기
#endif
    if (_PSX_Vertex.w < 0.5 || positionCS.w <= 0.0001) return positionCS;
    float2 half_grid = _PSX_Vertex.xy * 0.5;
    float2 ndc = positionCS.xy / positionCS.w;
    ndc = floor(ndc * half_grid + 0.5) / half_grid;
    positionCS.xy = ndc * positionCS.w;
    return positionCS;
}

float PSXAffineAmount() { return _PSX_Vertex.w < 0.5 ? 0.0 : _PSX_Vertex.z; }

#endif
"""
write("PSXCommon.hlsl", common)

# --- ForwardLit -------------------------------------------------------------
fwd = read("LitForwardPass.hlsl")
fwd = fwd.replace('#include "LitInput.hlsl"', '#include "' + PKG + 'LitInput.hlsl"\n#include "PSXCommon.hlsl"')
fwd = must_sub(r"(\n    float4 positionCS\s*: SV_POSITION;)",
               r"\n    noperspective float2 uvAffine   : TEXCOORD11; // 화면에서 직선 보간 = PS1 텍스처 일그러짐\1", fwd)
fwd = must_sub(r"(\n    output\.positionCS = vertexInput\.positionCS;)",
               r"\n    output.positionCS = PSXSnap(vertexInput.positionCS);\n    output.uvAffine = output.uv;", fwd)
fwd = must_sub(r"(void LitPassFragment\([\s\S]*?UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX\(input\);)",
               r"\1\n\n#ifndef HOUSTON_NO_AFFINE\n    input.uv = lerp(input.uv, input.uvAffine, PSXAffineAmount());\n#endif", fwd)
write("PSXLitForwardPass.hlsl", HEADER + fwd)

# --- DepthOnly / DepthNormals ----------------------------------------------
dep = read("DepthOnlyPass.hlsl")
dep = dep.replace('#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"',
                  '#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"\n#include "PSXCommon.hlsl"')
dep = must_sub(r"output\.positionCS = TransformObjectToHClip\(input\.position\.xyz\);",
               "output.positionCS = PSXSnap(TransformObjectToHClip(input.position.xyz));", dep)
write("PSXDepthOnlyPass.hlsl", HEADER + dep)

dn = read("LitDepthNormalsPass.hlsl")
dn = dn.replace('#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"',
                '#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"\n#include "PSXCommon.hlsl"')
dn = must_sub(r"output\.positionCS = TransformObjectToHClip\(input\.positionOS\.xyz\);",
              "output.positionCS = PSXSnap(TransformObjectToHClip(input.positionOS.xyz));", dn)
write("PSXLitDepthNormalsPass.hlsl", HEADER + dn)

# --- Shader -----------------------------------------------------------------
sh = read("Lit.shader")
sh = must_sub(r'Shader "Universal Render Pipeline/Lit"', 'Shader "HOUSTON/PSX Lit"', sh)
sh = sh.replace('#include "' + PKG + 'LitForwardPass.hlsl"', '#include "PSXLitForwardPass.hlsl"')
sh = sh.replace('#include "' + PKG + 'DepthOnlyPass.hlsl"', '#include "PSXDepthOnlyPass.hlsl"')
sh = sh.replace('#include "' + PKG + 'LitDepthNormalsPass.hlsl"', '#include "PSXLitDepthNormalsPass.hlsl"')
# 재질마다 어파인 끄기 (글자·바닥·벽처럼 크거나 읽어야 하는 면). 정점 스냅은 그대로
sh = must_sub(r'(_WorkflowMode\("WorkflowMode", Float\) = 1\.0)',
              r'\1\n        [Toggle(HOUSTON_NO_AFFINE)] _PSXNoAffine("PSX: No Affine", Float) = 0', sh)
sh = must_sub(r"(#pragma fragment LitPassFragment)",
              r"\1\n            #pragma shader_feature_local_fragment _ HOUSTON_NO_AFFINE", sh)
# 2026-12-12 벽에 딱 붙은 포스터·데칼·종이가 깜빡이는 것(z-fighting) 막기: 재질별 깊이 당김 (음수 = 카메라 쪽으로)
# 그림자 패스는 빼고, 깊이 미리 그리기(DepthOnly/DepthNormals)와 본 패스에 같은 값을 줘야 사라지지 않는다
sh = must_sub(r'(\[Toggle\(HOUSTON_NO_AFFINE\)\] _PSXNoAffine\("PSX: No Affine", Float\) = 0)',
              r'\1\n        _PSXDepthBias("PSX: Depth Bias (decals on walls)", Float) = 0', sh)
for pass_name in ("ForwardLit", "GBuffer", "DepthOnly", "DepthNormals"):
    i = sh.index('Name "' + pass_name + '"'); j = sh.index("Cull[_Cull]", i)
    sh = sh[:j] + "Cull[_Cull]\n            Offset [_PSXDepthBias], [_PSXDepthBias]" + sh[j + len("Cull[_Cull]"):]
# 2026-12-20 재질별 정점 스냅 끄기: 벽에 붙은 데칼·종이와 벽이 서로 다르게 떨려 깜빡였음
sh = must_sub(r'(_PSXDepthBias\("PSX: Depth Bias \(decals on walls\)", Float\) = 0)',
              r'\1\n        [Toggle(HOUSTON_NO_SNAP)] _PSXNoSnap("PSX: No Vertex Snap", Float) = 0', sh)
sh = must_sub(r"(#pragma vertex (LitPassVertex|DepthOnlyVertex|DepthNormalsVertex))",
              r"\1\n            #pragma shader_feature_local_vertex _ HOUSTON_NO_SNAP", sh, count=0)
for f in ("PSXLitForwardPass", "PSXDepthOnlyPass", "PSXLitDepthNormalsPass"):
    if f + ".hlsl" not in sh:
        sys.exit("셰이더에 include 교체 실패: " + f)
write("PSX_Lit.shader", HEADER + sh)
print("OK ->", OUT, "(URP", os.path.basename(os.path.dirname(SRC)), ")")
