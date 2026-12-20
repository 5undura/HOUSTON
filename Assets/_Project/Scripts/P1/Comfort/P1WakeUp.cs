using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// 게임 시작 연출 시험판: 충돌 뒤 정신을 잃었던 조종사가 깨어난다.
    /// 검은 화면 → 바닥에 옆으로 쓰러진 채 눈을 가늘게 떴다 감았다 → 몇 초 뒤 몸을 일으켜 비틀거리다 → 원래 앉은 시점으로 올라오며 화면이 밝아진다.
    /// 깨어나는 동안에는 조작을 잠시 막고, 숨이 가빠진다. Test_Wonwoo_Horror 씬에만 있는 P1HullDamage가 실행 중에 붙인다.
    /// 카메라는 P1ShipFloat처럼 매 프레임 마지막에만 옮기고 다음 프레임 맨 처음에 되돌려서, 다른 스크립트의 시점 계산은 건드리지 않는다.
    /// 시작 문구(HoustonIntro)나 제목 화면이 떠 있으면 그것이 끝난 뒤에 시작한다. F4로 다시 볼 수 있다.
    /// </summary>
    [DefaultExecutionOrder(32004)]   // P1ShipFloat(32003) 뒤
    public sealed class P1WakeUp : MonoBehaviour
    {
        // 시간표 (초)
        const float OpenAt = 1.2f;        // 처음 눈을 뜨기 시작
        const float RiseAt = 4.6f;        // 몸을 일으키기 시작
        const float KneelEnd = 5.9f;      // 반쯤 일어남 (잠깐 비틀)
        const float StandAt = 6.5f;       // 다시 일어나기 시작
        const float SeatEnd = 8.1f;       // 원래 시점
        const float Total = 9.2f;         // 화면 가장자리 어둠까지 다 걷힘
        const float HeadAboveFloor = .2f;

        public bool Active => started && !finished;

        P1HullDamage hull;
        P1BasicControls controls;
        bool controlsWereOn, started, finished, startledAgain, sawIntro;

        // 임무 문서(매뉴얼 종이): 아연님이 넣은 그림을 시작 문구 뒤, 깨어나기 전에 한 번 보여 준다 (원래 HoustonIntro에 있던 것과 같은 모습)
        const string BriefingPath = "P1/Briefing/HOUSTON_MissionBriefing";
        const float PaperAspect = 1086f / 1448f;
        bool briefingShown, briefingOpen;
        Canvas briefingCanvas;
        Sprite briefingSprite;
        HoustonPauseMenu briefingMenu;
        System.Func<bool> menuBefore;
        CursorLockMode cursorLock0; bool cursorVisible0;
        internal bool BriefingOpen => briefingOpen;

        // 시작 문구(HoustonIntro, 팀원 코드)는 읽기만 한다: 글이 끝나 검은 화면이 걷히기 시작하면 바로 깨어나기를 시작한다
        static readonly System.Reflection.FieldInfo IntroLeaving = typeof(HoustonIntro).GetField("leaving", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        static readonly System.Reflection.FieldInfo IntroLeft = typeof(HoustonIntro).GetField("left", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        static readonly System.Reflection.FieldInfo IntroBriefing = typeof(HoustonIntro).GetField("briefingTexture", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        const float IntroDark = 1.8f;   // 시작 문구가 글을 지운 뒤 검은 화면을 유지하는 시간 (HoustonIntro.DarkSeconds)
        float t;
        float floorY = float.NaN;
        float seed;

        // 화면 덮개: 전체 검정 + 눈꺼풀처럼 위아래가 어두운 테
        Canvas canvas;
        RawImage black, lids;
        internal float BlackAlpha => black && black.enabled ? black.color.a : 0f;
        internal float LidAlpha => lids && lids.enabled ? lids.color.a : 0f;
        internal Texture2D LidTexture => lids ? lids.texture as Texture2D : null;

        // 카메라
        Camera cam;
        bool moved;
        Vector3 savedPos, shownPos; Quaternion savedRot, shownRot;

        void Awake()
        {
            hull = GetComponent<P1HullDamage>();
            if (!GetComponent<P1WakeUpRestore>()) gameObject.AddComponent<P1WakeUpRestore>();
            seed = Random.Range(0f, 100f);
            BuildOverlay();
            SetCover(1f, 1f);   // 씬이 뜨자마자 검은 화면 (첫 프레임에 조종실이 번쩍 보이지 않게)
        }

        void BuildOverlay()
        {
            var go = new GameObject("WakeUp_Cover", typeof(Canvas));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 175;   // 조작 안내(5)·제목 화면(150) 위, 시작 문구(180)·임무 문서(190)·일시정지(200) 아래
            black = Image(go.transform, "Black", Texture2D.whiteTexture);

            // 눈꺼풀: 위아래가 진하고 가운데 가로로 긴 틈만 밝다
            const int W = 64, H = 64;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = (x + .5f) / W * 2 - 1, dy = (y + .5f) / H * 2 - 1;
                    float r = Mathf.Sqrt(dx * dx * .55f + dy * dy * 1.6f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, 1.05f, r));
                    px[y * W + x] = new Color32(0, 0, 0, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply(false);
            lids = Image(go.transform, "Lids", tex);
        }

        static RawImage Image(Transform parent, string name, Texture tex)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<RawImage>();
            img.texture = tex; img.raycastTarget = false;
            return img;
        }

        void SetCover(float blackA, float lidA)
        {
            black.color = new Color(0f, 0f, 0f, blackA); black.enabled = blackA > .002f;
            lids.color = new Color(1f, 1f, 1f, lidA); lids.enabled = lidA > .002f;
        }

        /// <summary>처음부터 다시 (F4)</summary>
        internal void Replay()
        {
            if (Active) Finish();
            finished = false; started = false; startledAgain = false; t = 0f; floorY = float.NaN;
            SetCover(1f, 1f);
        }

        void Begin()
        {
            started = true; t = 0f;
            controls = FindAnyObjectByType<P1BasicControls>();
            controlsWereOn |= controls && controls.enabled;   // 임무 문서가 이미 꺼 두었으면 그 기록을 이어받는다
            if (controls) controls.enabled = false;   // 깨어나는 동안 둘러보기·클릭을 막는다 (제목 화면도 같은 방법을 쓴다)
            if (hull) hull.Startle();                  // 숨이 가빠진다
            Debug.Log("[HOUSTON P1] 깨어나기 연출 시작");
        }

        void Finish()
        {
            finished = true;
            SetCover(0f, 0f);
            if (controls && (controlsWereOn || !FindAnyObjectByType<P1TitleCard>())) controls.enabled = true;
            Debug.Log("[HOUSTON P1] 깨어나기 연출 끝");
        }

        void Update()
        {
            if (P1HullDamage.TestToolsOn && Keyboard.current != null && Keyboard.current.f4Key.wasPressedThisFrame) { Replay(); Debug.Log("[HOUSTON P1] F4: 깨어나기 연출 다시"); }
            if (finished) return;
            if (!started)
            {
                // 시작 문구가 있으면 그 뒤를 검게 덮어 두었다가, 문구의 검은 화면이 걷히기 시작할 때 바로 깨어난다 (중간에 서 있는 화면이 보이지 않게)
                var intro = FindAnyObjectByType<HoustonIntro>();
                if (intro)
                {
                    sawIntro = true;
                    SetCover(1f, 1f);
                    if (!IntroFading(intro)) return;
                }
                else if (!sawIntro && FindAnyObjectByType<P1TitleCard>()) { SetCover(0f, 0f); return; }   // 제목 화면만 있을 때는 그것이 보이게 비켜 둔다
                if (sawIntro && !briefingShown) { SetCover(1f, 1f); OpenBriefing(); }   // 시작 문구 뒤 검은 화면 위에 임무 문서
                if (briefingOpen)
                {
                    SetCover(1f, 1f);
                    var kb = Keyboard.current;
                    if (kb != null && kb.escapeKey.wasPressedThisFrame) CloseBriefing();
                    if (briefingOpen) return;
                }
                Begin();
            }
            if (controls && controls.enabled) { controls.enabled = false; controlsWereOn = true; }   // 제목 화면이 도중에 조작을 다시 켜도 깨어나는 동안은 막는다
            if (!HoustonPauseMenu.Paused) t += Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (hull && !startledAgain && t > 3.5f) { startledAgain = true; hull.Startle(); }   // 일어날 때까지 숨이 계속 가쁘다
            SetCover(BlackCurve(t), LidCurve(t));
            if (t >= Total) Finish();
        }

        void OpenBriefing()
        {
            briefingShown = true;
            var tex = Resources.Load<Texture2D>(BriefingPath);
            if (!tex) return;
            briefingOpen = true;
            controls = FindAnyObjectByType<P1BasicControls>();
            if (controls && controls.enabled) { controls.enabled = false; controlsWereOn = true; }
            cursorLock0 = Cursor.lockState; cursorVisible0 = Cursor.visible;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            briefingMenu = FindAnyObjectByType<HoustonPauseMenu>();
            if (briefingMenu) { menuBefore = briefingMenu.CanOpen; briefingMenu.CanOpen = () => false; }   // 문서가 떠 있는 동안 ESC는 문서 닫기

            HoustonUI.EnsureEventSystem();
            briefingCanvas = HoustonUI.Canvas("P1_MissionBriefing_UI", 190, transform);   // 시작 문구(180) 위, 일시정지(200) 아래
            var root = briefingCanvas.transform;
            HoustonUI.Fill(root, new Color(0f, 0f, 0f, 0.88f));
            var go = new GameObject("MissionBriefingImage", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            briefingSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(.5f, .5f));
            var img = go.GetComponent<Image>(); img.sprite = briefingSprite; img.raycastTarget = false;
            // 원본 그림은 1086x1448 세로 종이인데 가져오기 설정 때문에 1024x1024로 눌려 들어온다. 원래 비율로 되돌려 보여 준다
            var fit = go.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = tex.width == tex.height ? PaperAspect : (float)tex.width / tex.height;
            HoustonUI.Button(root, "\uBB38\uC11C \uB2EB\uAE30  [X]", new Vector2(470f, -300f), new Vector2(220f, 58f), 20, CloseBriefing);
            Debug.Log("[HOUSTON P1] 임무 문서 열림");
        }

        internal void CloseBriefing()
        {
            if (!briefingOpen) return;
            briefingOpen = false;
            if (briefingCanvas) Destroy(briefingCanvas.gameObject);
            if (briefingSprite) Destroy(briefingSprite);
            if (briefingMenu) briefingMenu.CanOpen = menuBefore;
            Cursor.lockState = cursorLock0; Cursor.visible = cursorVisible0;
            Debug.Log("[HOUSTON P1] 임무 문서 닫힘");
        }

        void OnDestroy()
        {
            if (briefingOpen) CloseBriefing();
        }

        static bool IntroFading(HoustonIntro intro)
        {
            if (IntroLeaving == null || IntroLeft == null) return false;   // 읽을 수 없으면 문구가 사라질 때까지 기다린다
            if (IntroBriefing != null && IntroBriefing.GetValue(intro) != null) return false;   // 임무 문서를 띄우는 판이면 문서를 닫고 문구가 사라질 때까지 검게 기다린다
            return (bool)IntroLeaving.GetValue(intro) && (float)IntroLeft.GetValue(intro) >= IntroDark;
        }

        // 눈을 가늘게 떴다(1.2~2.4) 다시 감기고(2.6~3.0) 좀 더 크게 뜬다(3.2~4.2). 일어나면서 완전히 밝아진다
        static float BlackCurve(float t)
        {
            if (t < OpenAt) return 1f;
            if (t < 2.4f) return Mathf.Lerp(1f, .5f, Smooth(OpenAt, 2.4f, t));
            if (t < 2.6f) return .5f;
            if (t < 3.0f) return Mathf.Lerp(.5f, .92f, Smooth(2.6f, 3.0f, t));
            if (t < 3.2f) return .92f;
            if (t < 4.2f) return Mathf.Lerp(.92f, .3f, Smooth(3.2f, 4.2f, t));
            if (t < RiseAt) return .3f;
            return Mathf.Lerp(.3f, 0f, Smooth(RiseAt, StandAt, t));
        }

        static float LidCurve(float t)
        {
            if (t < 4.2f) return 1f;
            return Mathf.Lerp(1f, 0f, Smooth(SeatEnd - .8f, Total, t));
        }

        static float Smooth(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        // 쓰러진 정도: 1 = 바닥에 옆으로 누움, 0 = 원래 앉은 시점
        static float LieCurve(float t)
        {
            if (t < RiseAt) return 1f;
            if (t < KneelEnd) return Mathf.Lerp(1f, .45f, EaseOut(Mathf.InverseLerp(RiseAt, KneelEnd, t)));
            if (t < StandAt) return .45f;
            return Mathf.Lerp(.45f, 0f, Smooth(StandAt, SeatEnd, t));
        }

        static float EaseOut(float u) => 1f - (1f - u) * (1f - u);

        void LateUpdate()
        {
            Restore();
            if (!started || finished) return;
            if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
            if (!cam) return;
            var tr = cam.transform;
            savedPos = tr.position; savedRot = tr.rotation;

            if (float.IsNaN(floorY))
            {
                // 발밑 바닥 높이 (못 찾으면 앉은 눈높이에서 1.2m 아래)
                floorY = savedPos.y - 1.2f;
                if (Physics.Raycast(savedPos, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) && hit.distance > .5f)
                    floorY = hit.point.y;
            }

            float lie = LieCurve(t);
            float drop = Mathf.Clamp(savedPos.y - floorY - HeadAboveFloor, .5f, 1.4f);
            float lieH = Mathf.Pow(lie, .8f);                     // 높이는 각도보다 조금 늦게 따라 올라온다
            bool calm = HoustonSettings.ReduceMotion;

            // 쓰러진 자세: 머리를 바닥에 대고 옆으로 누워 패널 아래쪽을 올려다본다
            var tilt = new Vector3(-12f, 10f, 80f) * lie;
            // 누워 있는 동안 숨에 맞춰 살짝, 반쯤 일어났을 때는 어지러워 크게 비틀
            float q = Time.time + seed;
            float wob = (Mathf.PerlinNoise(q * .7f, 3f) - .5f) * 2f;
            float dizzy = t > RiseAt ? Mathf.Sin(Mathf.InverseLerp(RiseAt, SeatEnd, t) * Mathf.PI) : 0f;
            tilt += new Vector3(Mathf.Sin(q * 1.6f) * 1.2f, wob * 1.5f, (Mathf.PerlinNoise(3f, q * .9f) - .5f) * 3f) * lie;
            tilt += new Vector3(Mathf.Sin(q * 2.1f) * 3f, Mathf.Sin(q * 1.3f) * 4f, Mathf.Sin(q * 1.7f + 1f) * 7f) * dizzy;
            if (calm) tilt *= .5f;

            var offset = Vector3.down * drop * lieH + tr.right * .25f * lie + Vector3.up * Mathf.Sin(q * 1.6f) * .01f * lie;
            tr.SetPositionAndRotation(savedPos + offset, savedRot * Quaternion.Euler(tilt));
            tr.GetPositionAndRotation(out shownPos, out shownRot);
            moved = true;
        }

        // 다음 프레임 맨 처음: 그 사이 다른 코드가 카메라를 옮기지 않았을 때만 원래대로
        internal void Restore()
        {
            if (!moved) return;
            moved = false;
            if (!cam) return;
            var tr = cam.transform;
            tr.GetPositionAndRotation(out var p, out var q);
            if ((p - shownPos).sqrMagnitude < 1e-8f && Quaternion.Angle(q, shownRot) < .01f) tr.SetPositionAndRotation(savedPos, savedRot);
        }

        void OnDisable()
        {
            Restore();
            if (Active) Finish();
        }
    }

    /// <summary>P1WakeUp이 옮긴 카메라를 다른 스크립트보다 먼저 되돌린다 (P1ShipFloatRestore보다도 먼저).</summary>
    [DefaultExecutionOrder(-32001)]
    public sealed class P1WakeUpRestore : MonoBehaviour
    {
        P1WakeUp w;
        void Update() { if (!w) w = GetComponent<P1WakeUp>(); if (w) w.Restore(); }
    }
}
