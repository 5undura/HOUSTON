using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// P1 일시정지 메뉴(ESC)를 채운다: 화면 밝기, 화면 흔들림 줄이기, 처음부터, 조작 방법. 글자는 조종실 모니터와 같은 폰트로 맞춘다.
    /// 메뉴 자체는 공용 HoustonPauseMenu가 만들고, 여기서는 P1 씬에서만 그 화면에 덧붙인다 (P2 메뉴는 그대로).
    /// 밝기는 볼륨 프로필 파일을 건드리지 않고, 실행 중에만 우선순위가 높은 볼륨을 하나 얹어 바꾼다.
    /// </summary>
    public sealed class P1PauseOptions : MonoBehaviour
    {
        const string BrightnessKey = "houston.p1.brightness";
        const float Darkest = -1f, Brightest = 1.5f;   // 노출 단계(EV). 0 = 원래 밝기

        static readonly string[,] Help =
        {
            { "마우스", "둘러보기" },
            { "E / 좌클릭", "패널 고정" },
            { "우클릭", "시점 고정 해제" },
            { "클릭", "버튼 누르기, 노브 돌리기, 전선 고르기" },
            { "길게 / 끌기", "SCAN 정밀 탐사 / 전력 슬라이더 조절" },
            { "ESC", "메뉴 열기 / 닫기" },
        };

        HoustonPauseMenu menu;
        ColorAdjustments color;
        float baseExposure;
        bool built;
        TextMeshProUGUI restartLabel;
        bool restartArmed;

        static float Brightness
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(BrightnessKey, 0f), Darkest, Brightest);
            set => PlayerPrefs.SetFloat(BrightnessKey, value);
        }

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
            if (!controls || controls.GetComponent<P1PauseOptions>()) return;
            controls.gameObject.AddComponent<P1PauseOptions>();
        }

        void Start()
        {
            HoustonPauseMenu.PausedChanged += OnPaused;
            MakeVolume();
        }

        void OnDestroy() => HoustonPauseMenu.PausedChanged -= OnPaused;

        void OnPaused(bool paused) { if (!paused) ArmRestart(false); }

        void Update()
        {
            if (built) return;
            if (!menu) menu = FindAnyObjectByType<HoustonPauseMenu>();
            var canvas = menu ? menu.transform.Find("Pause_UI") : null;   // 공용 메뉴가 Start에서 만든다
            if (!canvas) return;
            built = true;
            Build(canvas);
        }

        // ---------- 밝기 ----------

        void MakeVolume()
        {
            float top = float.NegativeInfinity, highest = 0f;
            int layer = 0;
            foreach (var v in FindObjectsByType<Volume>())
            {
                highest = Mathf.Max(highest, v.priority);
                if (v.sharedProfile && v.priority > top && v.sharedProfile.TryGet<ColorAdjustments>(out var c) && c.postExposure.overrideState)
                { top = v.priority; baseExposure = c.postExposure.value; layer = v.gameObject.layer; }
            }
            var go = new GameObject("P1_Brightness") { layer = layer };
            SceneManager.MoveGameObjectToScene(go, gameObject.scene);   // P1 씬과 함께 사라지게
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = highest + 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "P1_Brightness";
            color = profile.Add<ColorAdjustments>();
            color.postExposure.Override(baseExposure + Brightness);
            volume.sharedProfile = profile;
        }

        void SetBrightness(float v)
        {
            if (Mathf.Abs(v) < 0.08f) v = 0f;   // 가운데(원래 밝기)에 잘 걸리게
            Brightness = v;
            if (color) color.postExposure.Override(baseExposure + v);
        }

        // ---------- 화면 ----------

        void Build(Transform c)
        {
            // 공용 메뉴의 글자(그림)를 폰트 글자로 바꾸고 자리를 다시 잡는다
            Place(c, "Panel", new Vector2(0f, 0f), new Vector2(760f, 640f));
            var back = HoustonUI.Rect(c, "PanelBack", Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-376f, -316f), new Vector2(376f, 316f));
            back.gameObject.AddComponent<Image>().color = new Color(0.01f, 0.035f, 0.02f, 0.88f);   // 뒤 모니터 글자가 비쳐 겹치지 않게
            var frame = c.Find("Panel");
            if (frame) back.SetSiblingIndex(frame.GetSiblingIndex());
            Place(c, "Title", new Vector2(0f, 262f), new Vector2(600f, 60f));
            Retext(c.Find("Title"), "일시정지", 40f, TextAlignmentOptions.Center);

            var volume = c.Find("Slider_볼륨");
            Place(c, "Slider_볼륨", new Vector2(-30f, 194f), new Vector2(520f, 36f));
            Retext(volume, "볼륨", 22f, TextAlignmentOptions.MidlineLeft);
            Value(volume, v => Mathf.RoundToInt(v * 100f) + "%");

            var bright = HoustonUI.Slider(c, "밝기", new Vector2(-30f, 146f), Darkest, Brightest, Brightness, SetBrightness).transform.parent;
            Retext(bright, "화면 밝기", 22f, TextAlignmentOptions.MidlineLeft);
            Value(bright, v => Mathf.Abs(v) < 0.08f ? "기본" : (v > 0f ? "+" : "-") + Mathf.RoundToInt(Mathf.Abs(v) * 10f));

            var mouse = HoustonUI.Slider(c, "마우스 감도", new Vector2(-30f, 98f), 0.25f, 2.5f,
                HoustonSettings.MouseScale, v => HoustonSettings.MouseScale = v).transform.parent;
            Retext(mouse, "마우스 감도", 22f, TextAlignmentOptions.MidlineLeft);
            Value(mouse, v => Mathf.RoundToInt(v * 100f) + "%");

            var motion = HoustonUI.Toggle(c, "흔들림", new Vector2(-30f, 50f), HoustonSettings.ReduceMotion, v => HoustonSettings.ReduceMotion = v).transform;
            Retext(motion, "화면 흔들림 줄이기", 22f, TextAlignmentOptions.MidlineLeft);

            var size = new Vector2(270f, 50f);
            Retext(Place(c, "Button_계속하기", new Vector2(-145f, -8f), size), "계속하기", 22f, TextAlignmentOptions.Center);
            var restart = HoustonUI.Button(c, "처음부터", new Vector2(145f, -8f), size, 22, Restart).transform;
            restartLabel = Retext(restart, "처음부터", 22f, TextAlignmentOptions.Center);
            Retext(Place(c, "Button_시작 화면으로", new Vector2(-145f, -68f), size), "시작 화면으로", 22f, TextAlignmentOptions.Center);
            Retext(Place(c, "Button_종료", new Vector2(145f, -68f), size), "종료", 22f, TextAlignmentOptions.Center);

            // 조작 방법
            var line = HoustonUI.Rect(c, "HelpLine", Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-320f, -110f), new Vector2(320f, -108f));
            var li = line.gameObject.AddComponent<Image>(); li.color = HoustonUI.PhosphorDim; li.raycastTarget = false;
            Text(Row(c, "HelpTitle", -132f, -320f, 320f), "조작 방법", 22f, TextAlignmentOptions.Center, HoustonUI.Phosphor);
            var controls = GetComponent<P1BasicControls>();
            for (int i = 0; i < Help.GetLength(0); i++)
            {
                float y = -164f - i * 26f;
                string key = Help[i, 0];
                if (controls && key == "마우스") key = controls.LookBinding;
                if (controls && key == "우클릭") key = controls.ReleaseBinding;
                Text(Row(c, "HelpKey", y, -290f, -150f), key, 20f, TextAlignmentOptions.MidlineLeft, HoustonUI.Phosphor);
                Text(Row(c, "HelpText", y, -135f, 340f), Help[i, 1], 20f, TextAlignmentOptions.MidlineLeft, new Color(0.62f, 1f, 0.7f, 0.8f));
            }
        }

        // 실수로 눌러 진행이 날아가지 않게 두 번 눌러야 한다
        void Restart()
        {
            if (!restartArmed) { ArmRestart(true); return; }
            string scene = gameObject.scene.name;
            menu.SetPaused(false);
            SceneManager.LoadScene(scene);
        }

        void ArmRestart(bool on)
        {
            restartArmed = on;
            if (restartLabel) restartLabel.text = on ? "한 번 더 누르면 처음부터" : "처음부터";
            if (restartLabel) restartLabel.fontSize = on ? 19f : 22f;
        }

        static Transform Place(Transform c, string name, Vector2 pos, Vector2 size)
        {
            var r = c.Find(name) as RectTransform;
            if (!r) return null;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        static RectTransform Row(Transform c, string name, float y, float left, float right) =>
            HoustonUI.Rect(c, name, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(left, y - 15f), new Vector2(right, y + 15f));

        // 원래 글자(그림 또는 기본 폰트)를 숨기고 같은 자리에 폰트 글자를 쓴다
        static TextMeshProUGUI Retext(Transform row, string text, float size, TextAlignmentOptions align)
        {
            if (!row) return null;
            foreach (var n in new[] { "Label", "Text" })
            {
                var old = row.Find(n);
                if (old) old.gameObject.SetActive(false);
            }
            return Text(row, text, size, align, HoustonUI.Phosphor);
        }

        static void Value(Transform row, System.Func<float, string> show)
        {
            var slider = row ? row.GetComponentInChildren<Slider>(true) : null;
            if (!slider) return;
            var r = HoustonUI.Rect(row, "Value", new Vector2(1f, 0f), Vector2.one, new Vector2(22f, 0f), new Vector2(92f, 0f));
            var t = Text(r, show(slider.value), 20f, TextAlignmentOptions.MidlineLeft, HoustonUI.Phosphor);
            slider.onValueChanged.AddListener(v => t.text = show(v));
        }

        static TextMeshProUGUI Text(Transform parent, string text, float size, TextAlignmentOptions align, Color c)
        {
            var t = new GameObject("KoreanText", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            t.transform.SetParent(parent, false);
            var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var font = P1KoreanScreens.KoreanFont();
            if (font) t.font = font;
            t.text = text; t.fontSize = size; t.color = c; t.alignment = align;
            t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }
    }
}
