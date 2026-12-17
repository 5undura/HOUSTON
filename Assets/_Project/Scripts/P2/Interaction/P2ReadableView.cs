using UnityEngine;

namespace Houston.P2
{
    /// <summary>
    /// 종이·도면·매뉴얼·현황판·화이트보드: E → 카메라가 정면으로 다가가 크게 보기.
    /// Paper: 바닥·선반에 눕힌 종이 (면 방향 = transform.up, 글자 위쪽 = -transform.forward. Blender 종이 규칙)
    /// Wall: 벽에 건 판 (면 방향 = transform.forward, 위쪽 = 월드 위)
    /// </summary>
    public sealed class P2ReadableView : P2Focusable
    {
        public enum Facing { Paper, Wall }

        public Facing facing = Facing.Paper;
        [Tooltip("0이면 크기에 맞춰 자동")] public float distance = 0f;
        [Tooltip("월드 기준 보정 (예: 화이트보드는 판 높이로)")] public Vector3 centerOffset;
        public string prompt = "읽기";
        Renderer rend;

        public override string Prompt => prompt;
        public override float FocusFov => 50f;

        void Awake() { rend = GetComponentInChildren<Renderer>(); }

        // 2026-12-12 플레이 테스트: 매뉴얼·의료 기록·도면 작은 글씨가 PSX 화면(세로 240줄)에서 뭉개져 못 읽음
        // → 종이를 크게 보는 동안만 PSX 해상도를 올리고 디더를 줄인다 (나가면 원래대로)
        protected override void OnFocusChanged(bool focused) => ReadFocus.Set(focused);

        internal static class ReadFocus
        {
            static UnityEngine.Rendering.Volume vol;
            static UnityEngine.Rendering.VolumeProfile profile;
            static float target, weight;
            static bool hooked;

            public static void Set(bool on)
            {
                if (!vol)
                {
                    var go = new GameObject("P2_ReadFocusVolume");
                    vol = go.AddComponent<UnityEngine.Rendering.Volume>();
                    vol.isGlobal = true; vol.priority = 1000f; vol.weight = 0f; weight = 0f;
                    profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                    var psx = profile.Add<PSXVolume>(true);
                    psx.on.overrideState = false; psx.pixelate.overrideState = false;   // 켜고 끄는 건 원래 볼륨 그대로
                    psx.verticalResolution.value = 600; psx.dither.value = 0.15f;
                    psx.colorBits.value = 7; psx.affine.value = 0f;
                    psx.fog.overrideState = false; psx.fogColor.overrideState = false; psx.fogStart.overrideState = false;
                    psx.fogEnd.overrideState = false; psx.fogMax.overrideState = false;
                    psx.vertexJitter.overrideState = false; psx.jitterResolution.overrideState = false;
                    vol.sharedProfile = profile;
                }
                target = on ? 1f : 0f;
                if (!hooked) { hooked = true; UnityEngine.Application.onBeforeRender += Tick; }
            }

            static void Tick()
            {
                if (!vol) { UnityEngine.Application.onBeforeRender -= Tick; hooked = false; return; }
                weight = Mathf.MoveTowards(weight, target, Time.unscaledDeltaTime * 3f);
                vol.weight = weight;
            }
        }

        public override void GetFocusPose(out Vector3 position, out Quaternion rotation)
        {
            if (!rend) rend = GetComponentInChildren<Renderer>();
            var b = rend ? rend.bounds : new Bounds(transform.position, Vector3.one * 0.3f);
            Vector3 normal, up;
            if (facing == Facing.Paper) { normal = transform.up; up = -transform.forward; }
            else { normal = transform.forward; up = Vector3.up; }
            // 2026-12-12 플레이 테스트: 메모·사진·명찰처럼 다른 방향으로 만든 종이는 벽·천장을 비췄음
            // → 메시에서 가장 얇은 축을 면 방향으로 쓰고, 보는 사람 쪽 면을 고른다
            if (TryMeshNormal(out var meshNormal))
            {
                normal = meshNormal;
                var cam = Camera.main;
                if (cam && Vector3.Dot(cam.transform.position - b.center, normal) < 0f) normal = -normal;
                if (Mathf.Abs(Vector3.Dot(normal, Vector3.up)) < 0.7f) up = Vector3.up;          // 벽에 붙은 것
                else
                {
                    // 눕혀 둔 것: 원래 글자 위쪽 방향을 면에 투영, 너무 기울면 보는 사람 방향 기준
                    var u = Vector3.ProjectOnPlane(up, normal);
                    if (u.sqrMagnitude < 0.01f && cam) u = Vector3.ProjectOnPlane(cam.transform.forward, normal);
                    up = u.sqrMagnitude > 0.0001f ? u.normalized : Vector3.forward;
                }
            }
            float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
            float d = distance > 0f ? distance : Mathf.Max(0.16f, size * 0.5f / Mathf.Tan(FocusFov * 0.5f * Mathf.Deg2Rad) * 0.95f);
            position = b.center + centerOffset + normal * d;
            rotation = Quaternion.LookRotation(-normal, up);
        }

        bool TryMeshNormal(out Vector3 normal)
        {
            normal = Vector3.zero;
            var mf = rend ? rend.GetComponent<MeshFilter>() : null;
            if (!mf || !mf.sharedMesh) return false;
            var t = rend.transform;
            var e = Vector3.Scale(mf.sharedMesh.bounds.size, t.lossyScale);
            e = new Vector3(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z));
            int thin = e.x < e.y ? (e.x < e.z ? 0 : 2) : (e.y < e.z ? 1 : 2);
            float other = Mathf.Min(e[(thin + 1) % 3], e[(thin + 2) % 3]);
            if (e[thin] > other * 0.25f) return false;   // 얇은 판이 아니면 원래 규칙대로
            var n = Vector3.zero; n[thin] = 1f;
            normal = t.TransformDirection(n).normalized;
            return true;
        }
    }
}
