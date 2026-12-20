using UnityEngine;
using UnityEngine.InputSystem;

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
        [Header("바인더 (비워 두면 낱장 종이)")]
        [Tooltip("넘겨 볼 페이지 그림. 열면 pageRenderer에 차례로 보여 준다")] public Texture[] pages;
        [Tooltip("열었을 때만 보이는 페이지 종이 (닫혀 있을 땐 숨김)")] public Renderer pageRenderer;
        [Tooltip("페이지마다 종이 모양 (가로 도면·서류철 등). 비우면 pageRenderer 모양 그대로")] public Mesh[] pageMeshes;
        [Tooltip("페이지 이름 (안내에 같이 표시, 예: R-3). 비워도 됨")] public string[] pageLabels;
        int page;
        Renderer rend;

        public override string Prompt => prompt;
        public override float FocusFov => 50f;
        // 2026-12-18: 종이 전체가 보이는 거리에선 본문 글자가 화면에서 9px 남짓이라 못 읽음 → 휠(또는 클릭)로 확대, 마우스로 둘러보기
        public override string FocusHint =>
            (IsBinder ? "←→ 넘기기 " + PageLabel + (page + 1) + "/" + pages.Length + "|" : "") +
            (zoomTarget > 0f ? "휠 축소|마우스 둘러보기|ESC 나가기" : "휠 확대|ESC 나가기");
        bool IsBinder => pageRenderer && pages != null && pages.Length > 0;
        string PageLabel => pageLabels != null && page < pageLabels.Length && !string.IsNullOrEmpty(pageLabels[page]) ? pageLabels[page] + "  " : "";
        const float ZoomIn = 0.42f;   // 확대하면 거리 42% (약 2.4배)
        float zoom, zoomTarget, focusAt;
        Vector2 pan;

        void Awake()
        {
            rend = IsBinder ? pageRenderer : GetComponentInChildren<Renderer>();
            if (IsBinder) pageRenderer.enabled = false;
        }

        // 플레이어 카메라 near 0.3이라 확대하면(약 0.14m) 종이가 잘려 사라졌음 (2026-12-20) → 읽는 동안만 가깝게
        static float savedNear = -1f;
        static void SetNearClip(bool reading)
        {
            var cam = Camera.main;
            if (!cam) return;
            if (reading) { if (savedNear < 0f) savedNear = cam.nearClipPlane; cam.nearClipPlane = Mathf.Min(savedNear, 0.03f); }
            else if (savedNear >= 0f) { cam.nearClipPlane = savedNear; savedNear = -1f; }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetNear() { savedNear = -1f; }

        // 2026-12-18 사용자 제안(발더스 게이트 3 책장): 매뉴얼을 바인더에 묶고, 열면 페이지를 A/D로 넘긴다
        void ShowPage()
        {
            page = Mathf.Clamp(page, 0, pages.Length - 1);
            if (pageMeshes != null && page < pageMeshes.Length && pageMeshes[page])
            {
                var mf = pageRenderer.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh != pageMeshes[page]) mf.sharedMesh = pageMeshes[page];
            }
            var m = pageRenderer.material;    // 실행 중 복사본
            m.SetTexture("_BaseMap", pages[page]);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", pages[page]);
        }

        // 2026-12-12 플레이 테스트: 매뉴얼·의료 기록·도면 작은 글씨가 PSX 화면(세로 240줄)에서 뭉개져 못 읽음
        // → 종이를 크게 보는 동안만 PSX 해상도를 올리고 디더를 줄인다 (나가면 원래대로)
        protected override void OnFocusChanged(bool focused)
        {
            ReadFocus.Set(focused);
            SetNearClip(focused);
            zoomTarget = 0f; pan = Vector2.zero; focusAt = Time.unscaledTime;
            if (IsBinder) { pageRenderer.enabled = focused; if (focused) { page = 0; ShowPage(); } }   // 2026-12-20 플레이테스트: 다시 열면 마지막 쪽(6/6)부터라 헷갈림 → 항상 1쪽
        }

        void Update()
        {
            if (Focused)
            {
                var kb = Keyboard.current;
                if (IsBinder && kb != null && Time.unscaledTime - focusAt > 0.25f)
                {
                    int dir = (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame ? 1 : 0) -
                              (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame ? 1 : 0);
                    int next = Mathf.Clamp(page + dir, 0, pages.Length - 1);
                    if (next != page) { page = next; ShowPage(); P2Sfx.Play(P2Sfx.Kind.Paper, 0.4f); }
                }
                var m = Mouse.current;
                if (m != null && Time.unscaledTime - focusAt > 0.25f)
                {
                    float wheel = m.scroll.ReadValue().y;
                    bool before = zoomTarget > 0f;
                    if (wheel > 0.01f) zoomTarget = 1f;
                    else if (wheel < -0.01f) zoomTarget = 0f;
                    if (m.leftButton.wasPressedThisFrame) zoomTarget = zoomTarget > 0f ? 0f : 1f;
                    if (zoomTarget > 0f != before) { P2Sfx.Play(P2Sfx.Kind.Paper, 0.35f); if (zoomTarget == 0f) pan = Vector2.zero; }
                    if (zoomTarget > 0f)
                    {
                        pan += m.delta.ReadValue() * 0.004f;
                        pan.x = Mathf.Clamp(pan.x, -1f, 1f); pan.y = Mathf.Clamp(pan.y, -1f, 1f);
                    }
                }
            }
            else zoomTarget = 0f;
            zoom = Mathf.MoveTowards(zoom, zoomTarget, Time.unscaledDeltaTime * 4f);
        }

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
                    psx.verticalResolution.value = 1080; psx.dither.value = 0.15f;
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
            var b = IsBinder ? MeshBounds(pageRenderer) : rend ? rend.bounds : new Bounds(transform.position, Vector3.one * 0.3f);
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
            float d = distance > 0f ? distance : Mathf.Max(0.16f, size * 0.5f / Mathf.Tan(FocusFov * 0.5f * Mathf.Deg2Rad) * 1.1f);   // 0.95면 세로 종이 위아래가 화면 밖으로 잘렸음 (2026-12-20 플레이테스트)
            rotation = Quaternion.LookRotation(-normal, up);
            float z = zoom * zoom * (3f - 2f * zoom);
            // 확대 중엔 화면에 보이는 만큼만 남기고 종이 끝까지 둘러볼 수 있게 (보이는 반폭 = 종이 반폭 × 확대 거리 비율)
            float half = size * 0.5f * (1f - ZoomIn);
            Vector3 offset = (rotation * Vector3.right * pan.x + rotation * Vector3.up * pan.y) * half * z;
            position = b.center + centerOffset + normal * d * Mathf.Lerp(1f, ZoomIn, z) + offset;
        }

        // 숨겨 둔(꺼진) 렌더러도 자리를 알 수 있게 메시 크기로 계산
        static Bounds MeshBounds(Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) return new Bounds(r.transform.position, Vector3.one * 0.3f);
            var lb = mf.sharedMesh.bounds; var t = r.transform;
            var b = new Bounds(t.TransformPoint(lb.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(t.TransformPoint(lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
            return b;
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
