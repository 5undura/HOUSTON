// 자동 생성: ArtSource/Common/_tools/build_psx_lit_shader.py (URP Lit 복사본). 직접 고치지 말 것
#ifndef HOUSTON_PSX_COMMON_INCLUDED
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
