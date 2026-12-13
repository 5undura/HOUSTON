using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// 3번 패널 위쪽, SYSTEM 이름표 옆의 큰 화면.
    /// 기획에서는 여기에 오류 코드(SX6543)가 뜨는데 모델에는 환풍구 그림만 있어서, 그 자리에 화면을 얹고
    /// 아래 작은 PC 화면과 같은 내용을 크게 보여 준다. 아래 화면과 퍼즐 코드는 읽기만 한다.
    /// </summary>
    [DefaultExecutionOrder(32001)]   // P1KoreanScreens(32000)가 한글로 바꾼 다음에 베낀다
    public sealed class P1SystemMonitor : MonoBehaviour
    {
        // 환풍구 그림의 살 부분 (세계 좌표, 미터). 둘레의 어두운 칸이 화면 테두리가 된다.
        static readonly Vector3 Center = new Vector3(0.21f, 1.80f, -1.474f);
        static readonly Vector2 Size = new Vector2(0.58f, 0.30f);

        TMP_Text source, text;
        Light glow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Attach();
        }

        static void OnLoaded(Scene s, LoadSceneMode m) => Attach();

        static void Attach()
        {
            var controls = FindAnyObjectByType<P1BasicControls>();
            if (!controls || controls.GetComponent<P1SystemMonitor>()) return;
            controls.gameObject.AddComponent<P1SystemMonitor>();
        }

        void LateUpdate()
        {
            if (!text)
            {
                // 아래 PC 화면은 P1WorldScreens가 나중에 만든다
                var screen = GameObject.Find("P1_SystemPC_01/Screen_Error/WorldScreen_Screen_Error/Text");
                source = screen ? screen.GetComponent<TMP_Text>() : null;
                if (!source || string.IsNullOrEmpty(source.text)) return;
                Build();
            }
            if (!source) return;
            if (text.font != source.font) { text.font = source.font; text.fontSharedMaterial = source.fontSharedMaterial; }
            if (text.text != source.text) text.text = source.text;
            if (text.color != source.color) { text.color = source.color; glow.color = source.color; }
        }

        void Build()
        {
            var facing = Quaternion.LookRotation(Vector3.back, Vector3.up);
            var root = new GameObject("SystemMonitor");
            root.transform.SetPositionAndRotation(Center, facing);

            var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "Back";
            Destroy(back.GetComponent<Collider>());
            back.transform.SetParent(root.transform, false);
            back.transform.localScale = new Vector3(Size.x, Size.y, 1f);
            var r = back.GetComponent<Renderer>();
            var dark = Resources.Load<Material>("P1/M_P1_ScreenDark_01");
            if (dark) r.sharedMaterial = dark;
            r.shadowCastingMode = ShadowCastingMode.Off;

            // 1px = 1mm
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            canvas.transform.SetParent(root.transform, false);
            canvas.transform.localPosition = new Vector3(0f, 0f, -0.003f);
            canvas.transform.localScale = Vector3.one * 0.001f;
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvas.transform).sizeDelta = Size * 1000f;

            Layer(canvas.transform, "Glass", Resources.Load<Texture2D>("P1/T_P1_ScreenGlass_01"));

            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)label.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(22f, 12f); rt.offsetMax = new Vector2(-22f, -12f);
            text = label.GetComponent<TextMeshProUGUI>();
            text.font = source.font; text.fontSharedMaterial = source.fontSharedMaterial;
            text.enableAutoSizing = true; text.fontSizeMax = Size.y * 1000f / 3.8f; text.fontSizeMin = text.fontSizeMax * 0.5f;
            text.alignment = TextAlignmentOptions.Left; text.textWrappingMode = TextWrappingModes.NoWrap; text.raycastTarget = false;

            var lines = Layer(canvas.transform, "Scanlines", Resources.Load<Texture2D>("P1/T_P1_Scanlines_01"));
            if (lines) lines.uvRect = new Rect(0, 0, Size.x * 1000f / 2.4f, Size.y * 1000f / 2.4f);

            var lamp = new GameObject("Glow");
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 0f, -0.1f);
            glow = lamp.AddComponent<Light>();
            glow.type = LightType.Point; glow.range = 0.6f; glow.intensity = 0.1f; glow.shadows = LightShadows.None; glow.color = source.color;
        }

        static RawImage Layer(Transform parent, string name, Texture2D tex)
        {
            if (!tex) return null;
            var g = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var i = g.GetComponent<RawImage>(); i.texture = tex; i.raycastTarget = false;
            return i;
        }
    }
}
