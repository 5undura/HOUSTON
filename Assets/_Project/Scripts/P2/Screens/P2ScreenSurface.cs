using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

namespace Houston.P2
{
    /// <summary>
    /// 벽 CRT 같은 화면 메시에 실시간 UI를 입힌다.
    /// 씬 밖(아래쪽 먼 곳)에 전용 카메라 + Canvas를 만들어 RenderTexture에 그리고, 그 텍스처를 화면 재질에 넣는다.
    /// 좌표는 화면 틀 그림(UI_P2_Screen_*) 기준 픽셀 × scale 로 적는다 (왼쪽 위가 0,0).
    /// </summary>
    public abstract class P2ScreenSurface : P2Focusable
    {
        [Tooltip("화면을 입힐 렌더러 (CRT의 Screen 메시). 비우면 같은 오브젝트의 렌더러")]
        public Renderer target;
        [Tooltip("화면 틀 그림 크기 (UI_P2_Screen_* 원본 픽셀)")]
        public Vector2Int frameSize = new Vector2Int(320, 236);
        [Tooltip("틀 대비 렌더 배율. 2면 640x472로 그려 글씨가 덜 뭉개진다")]
        public int scale = 2;
        [Tooltip("포커스할 때 카메라가 화면 앞에 설 거리 (m)")]
        public float focusDistance = 1.3f;
        public P2ScreenData data;

        public static readonly Color Green = new Color(0.55f, 1f, 0.62f);
        public static readonly Color Dim = new Color(0.25f, 0.55f, 0.32f);
        public static readonly Color Amber = new Color(1f, 0.72f, 0.3f);
        public static readonly Color Red = new Color(1f, 0.35f, 0.3f);
        public static readonly Color White = new Color(0.88f, 0.95f, 0.9f);

        static int s_count;
        protected RectTransform Root;
        protected Font UIFont;
        Font pixelFont;
        RenderTexture rt;
        Material mat;
        float flickerSeed;
        RawImage rollBar;
        static Texture2D s_rollTex;

        public override string Prompt => "화면 사용";
        // 2026-12-17: 모니터 글자도 PSX 240줄에서 뭉개짐 → 종이처럼 보는 동안만 해상도 올림
        protected override bool SharpenWhenFocused => true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCount() { s_count = 0; }

        protected virtual void Awake()
        {
            if (!target) target = GetComponent<Renderer>();
            // 2026-12-18 텍스처 통일: 모든 P2 화면을 터미널과 같은 픽셀 폰트로 (없으면 기본 글꼴)
            pixelFont = Resources.Load<Font>("P1/Fonts/GalmuriMono11");
            UIFont = pixelFont ? pixelFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildSurface();
            BuildContent();
            BuildRollBar();
        }

        // 2026-12-20 사용자: 가운데 모니터가 처음엔 멈춘 그림처럼 보임 → 모든 CRT에 위에서 아래로 천천히 지나가는 밝은 띠
        void BuildRollBar()
        {
            if (!s_rollTex)
            {
                s_rollTex = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "P2_CRTRoll" };
                for (int i = 0; i < 32; i++) { float k = Mathf.Sin(i / 31f * Mathf.PI); s_rollTex.SetPixel(0, i, new Color(1f, 1f, 1f, k * k)); }
                s_rollTex.Apply();
            }
            rollBar = AddImage(s_rollTex, 0, -60, frameSize.x, 48);
            rollBar.color = new Color(0.6f, 1f, 0.7f, 0.07f);
        }

        void BuildSurface()
        {
            var size = frameSize * scale;
            // 2026-12-20 밉 추가: 멀리서 화면 글자가 자글거리던 것 (가까이선 Point 그대로)
            rt = new RenderTexture(size.x, size.y, 16) { filterMode = FilterMode.Point, useMipMap = true, autoGenerateMips = true, name = "RT_" + name };
            var holder = new GameObject("ScreenUI_" + name);
            holder.transform.position = new Vector3(0f, -5000f - 50f * s_count++, 0f);

            var cam = new GameObject("ScreenCamera").AddComponent<Camera>();
            cam.transform.SetParent(holder.transform, false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 1 << 5;                 // UI 레이어만
            cam.orthographic = true;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 10f;
            cam.targetTexture = rt;
            var ad = cam.GetUniversalAdditionalCameraData();
            ad.renderPostProcessing = false;
            ad.renderShadows = false;
            ad.volumeLayerMask = 0;                   // PSX 볼륨이 이 카메라엔 안 걸리게

            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.gameObject.layer = 5;
            canvas.transform.SetParent(holder.transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = frameSize;
            scaler.matchWidthOrHeight = 0.5f;
            Root = (RectTransform)canvas.transform;

            if (target)
            {
                var m = mat = target.material;        // 실행 중에만 쓰는 복사본
                m.SetTexture("_BaseMap", rt);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", rt);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", rt);
                m.SetColor("_EmissionColor", Color.white * 0.85f);
            }
        }

        protected abstract void BuildContent();

        // 2026-12-18 리뷰: P1 화면은 살아 있게 깜빡이는데 P2 CRT는 정지 → 같은 식(Perlin 0.94~1.0, 7Hz)
        protected virtual void LateUpdate()
        {
            if (!mat) return;
            if (flickerSeed == 0f) flickerSeed = Random.value * 100f;
            float k = 0.94f + 0.06f * Mathf.PerlinNoise(Time.unscaledTime * 7f, flickerSeed);
            mat.SetColor("_EmissionColor", Color.white * (0.85f * k));
            if (rollBar)
            {
                float t = Mathf.Repeat(Time.unscaledTime / 6.5f + flickerSeed, 1f);
                rollBar.rectTransform.anchoredPosition = new Vector2(0f, -Mathf.Lerp(-48f, frameSize.y, t));
                rollBar.transform.SetAsLastSibling();
            }
        }

        // 2026-12-18 리뷰: 한/영이 한글이면 글자가 조용히 안 들어갔음 → 문자 대신 물리 키 위치로 읽는다 (A-Z, 0-9, -, 스페이스)
        static readonly System.Text.StringBuilder typed = new System.Text.StringBuilder();
        protected static string TypedKeys(Keyboard kb)
        {
            typed.Length = 0;
            if (kb == null) return "";
            for (var k = Key.A; k <= Key.Z; k++) if (kb[k].wasPressedThisFrame) typed.Append((char)('A' + (k - Key.A)));
            for (var k = Key.Digit1; k <= Key.Digit0; k++) if (kb[k].wasPressedThisFrame) typed.Append(k == Key.Digit0 ? '0' : (char)('1' + (k - Key.Digit1)));
            for (var k = Key.Numpad0; k <= Key.Numpad9; k++) if (kb[k].wasPressedThisFrame) typed.Append((char)('0' + (k - Key.Numpad0)));
            if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) typed.Append('-');
            if (kb.spaceKey.wasPressedThisFrame) typed.Append(' ');
            return typed.Length == 0 ? "" : typed.ToString();
        }

        /// <summary>카메라가 설 자리: 화면 가운데에서 앞(+Z)으로 focusDistance</summary>
        public override void GetFocusPose(out Vector3 position, out Quaternion rotation)
        {
            var b = target ? target.bounds : new Bounds(transform.position, Vector3.zero);
            var forward = transform.forward;
            position = b.center + forward * focusDistance;
            rotation = Quaternion.LookRotation(-forward, Vector3.up);
        }

        // ---- UI 도우미 (틀 픽셀 좌표, 왼쪽 위 기준)
        protected static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        protected RawImage AddImage(Texture tex, float x, float y, float w, float h)
        {
            var img = new GameObject("Image", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            img.gameObject.layer = 5;
            img.transform.SetParent(Root, false);
            img.texture = tex;
            img.raycastTarget = false;
            Place(img.rectTransform, x, y, w, h);
            return img;
        }

        protected RawImage AddBackground(Texture tex) => AddImage(tex, 0, 0, frameSize.x, frameSize.y);

        protected Text AddText(string text, float x, float y, float w, float h, int size, Color color,
                               TextAnchor align = TextAnchor.UpperLeft)
        {
            var t = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.gameObject.layer = 5;
            t.transform.SetParent(Root, false);
            t.font = UIFont;
            // 픽셀 폰트는 12px 설계라, 렌더 배율(2)에서 글자 크기 6 = 정확히 1배, 12 = 2배. 그 사이 크기는 획이 뭉개진다
            if (UIFont && UIFont == pixelFont) size = size <= 5 ? 6 : 12 * Mathf.Max(1, Mathf.RoundToInt(size / 12f));   // 7~9로 적은 글자도 12 (6은 멀리서 안 읽힘)
            t.fontSize = size;   // 12/18 픽셀 폰트 교체 때 빠져서 모든 글자가 기본 14로 커져 칸을 넘쳤음 (2026-12-20)
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = h < size * 1.4f ? VerticalWrapMode.Overflow : VerticalWrapMode.Truncate;   // 한 줄짜리 칸이 줄 높이보다 작으면 잘려 안 보였음
            t.supportRichText = true;
            t.raycastTarget = false;
            t.text = text;
            Place(t.rectTransform, x, y, w, h);
            return t;
        }

        protected virtual void OnDestroy()
        {
            if (rt) { rt.Release(); Destroy(rt); }
            if (mat) Destroy(mat);
        }
    }
}
