using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// SEQ 01 구역 입력을 위쪽 항법 화면(Screen_Coord)에서 한다.
    /// - 항법 패널에 진입하면 키보드와 3D 키패드로 구역을 입력할 수 있다.
    /// - 숫자는 좌표 입력에만 사용하며 시점은 우클릭으로 해제한다.
    /// - 실제 입력칸은 원래의 SectorInput(P1LocationConfirm)을 그대로 쓰고 화면에서만 숨긴다.
    /// - 한글 입력 상태에서 쳐도 영문으로 바꾼다 (ㅊ → C).
    /// 씬 파일은 그대로 두고 실행 중에만 붙는다.
    /// </summary>
    public sealed class P1NavInput : MonoBehaviour, IPointerDownHandler
    {
        static readonly Color Bright = new Color(0.62f, 1f, 0.7f), Dim = new Color(0.3f, 0.62f, 0.38f);
        const int MaxLength = 6;

        P1LocationConfirm confirm;
        TMP_InputField field;
        TMP_Text feedback, title, value;
        Image[] frame;
        GameObject overlay;
        P1PressFeedback press;
        HoustonPauseMenu menu;
        P1BasicControls controls;
        bool want, wasFocused, wasOperating;
        int claimFrame = -1, imeFrames;
        float lastFocus = -10f;

        /// <summary>구역을 입력하는 중인지 (ESC가 메뉴 대신 입력을 끝내도록).</summary>
        public bool Typing => Time.unscaledTime - lastFocus < 0.2f;

        // ---------- 자동 부착 ----------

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
            var confirm = FindAnyObjectByType<P1LocationConfirm>();
            if (!confirm || FindAnyObjectByType<P1NavInput>()) return;
            var field = Field<TMP_InputField>(confirm, "sectorInput");
            var canvas = confirm.transform.Find("Screen_Coord/_Canvas") as RectTransform;
            if (!field || !canvas) return;   // 구성이 다르면 원래 입력칸을 그대로 쓴다

            var go = new GameObject("NavInput", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvas, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = Color.clear;   // 화면 전체가 클릭 영역
            var nav = go.AddComponent<P1NavInput>();
            nav.confirm = confirm; nav.field = field;
            nav.Build();
        }

        static T Field<T>(object o, string name) where T : class =>
            o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(o) as T;

        // ---------- 만들기 ----------

        void Build()
        {
            controls = FindAnyObjectByType<P1BasicControls>();
            feedback = Field<TMP_Text>(confirm, "feedbackText");

            field.onFocusSelectAll = false;
            field.restoreOriginalTextOnEscape = false;
            field.characterLimit = 0;   // 길이는 Clean에서 자른다
            field.onValueChanged.AddListener(Clean);
            field.onSubmit.AddListener(_ => Submitted());

            // 아래쪽 입력칸은 숨기기만 한다
            var lower = confirm.transform.Find("Screen_NavInput");
            if (lower)
            {
                var group = field.GetComponentInParent<Canvas>().gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f; group.blocksRaycasts = false;
                var mesh = lower.GetComponent<Renderer>(); if (mesh) mesh.enabled = false;
            }

            // 아래 안내 줄(FeedbackText) 위쪽 영역에 입력 화면
            overlay = Panel(transform, "Box", new Vector2(0.03f, 0.35f), new Vector2(0.97f, 0.96f), new Color(0.02f, 0.06f, 0.035f, 1f)).gameObject;
            title = Label(overlay.transform, "Title", new Vector2(0.04f, 0.62f), new Vector2(0.96f, 0.95f), 44f);
            value = Label(overlay.transform, "Value", new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.64f), 92f);
            const float w = 0.016f, h = 0.04f;
            frame = new[]
            {
                Panel(overlay.transform, "Top", new Vector2(0, 1 - h), Vector2.one, Dim),
                Panel(overlay.transform, "Bottom", Vector2.zero, new Vector2(1, h), Dim),
                Panel(overlay.transform, "Left", Vector2.zero, new Vector2(w, 1), Dim),
                Panel(overlay.transform, "Right", new Vector2(1 - w, 0), Vector2.one, Dim),
            };

            BuildSectorKeys();
            // 확인은 씬에 연결된 Submit을 한 번만 호출하고 그 뒤에 결과를 처리한다.
            for (int i = 0; i <= 9; i++) { string d = i.ToString(); Key("NavKey_" + d, () => Type(d)); }
            Key("NavKey_Clear", () => { field.text = ""; Claim(); });
            var enter = confirm.transform.Find("NavKey_Enter");
            var enterButton = enter ? enter.GetComponent<P1WorldButton>() : null;
            if (enterButton) Field<UnityEvent>(enterButton, "onPressed")?.AddListener(Submitted);
        }

        void BuildSectorKeys()
        {
            var root = confirm.transform;
            var one = root.Find("NavKey_1");
            var two = root.Find("NavKey_2");
            var five = root.Find("NavKey_5");
            if (!one || !two || !five || !one.GetComponent<MeshRenderer>()) return;
            root.gameObject.AddComponent<P1NavDeck>().Assemble(one, two, five);
            foreach (char sector in P1NavDeck.Sectors)
            {
                string letter = sector.ToString();
                Key("NavKey_" + letter, () => Type(letter));
            }
        }

        // 일시정지 메뉴는 P1Polish가 나중에 만들 수도 있어서 생긴 뒤에 연결한다
        void HookMenu()
        {
            menu = FindAnyObjectByType<HoustonPauseMenu>();
            if (!menu) return;
            var before = menu.CanOpen;
            menu.CanOpen = () => !Typing && (before == null || before());
        }

        static Image Panel(Transform parent, string name, Vector2 min, Vector2 max, Color c)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
            var i = g.GetComponent<Image>(); i.color = c; i.raycastTarget = false;
            return i;
        }

        TMP_Text Label(Transform parent, string name, Vector2 min, Vector2 max, float size)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
            var t = g.GetComponent<TextMeshProUGUI>();
            if (feedback) t.font = feedback.font;
            t.enableAutoSizing = true; t.fontSizeMin = 12f; t.fontSizeMax = size;
            t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
            return t;
        }

        void Key(string name, UnityAction action)
        {
            var t = confirm.transform.Find(name);
            if (!t || t.GetComponent<P1WorldButton>()) return;
            if (!t.GetComponent<Collider>()) t.gameObject.AddComponent<BoxCollider>();
            var ev = Field<UnityEvent>(t.gameObject.AddComponent<P1WorldButton>(), "onPressed");
            if (ev == null) return;
            ev.AddListener(() => PressFeel(t));
            ev.AddListener(() => { if (!confirm.HasConfirmedPosition) action(); });
        }

        static readonly MethodInfo PressMethod = typeof(P1PressFeedback).GetMethod("Press", BindingFlags.NonPublic | BindingFlags.Instance);
        void PressFeel(Transform t)
        {
            if (!press) press = FindAnyObjectByType<P1PressFeedback>();
            if (press && PressMethod != null) PressMethod.Invoke(press, new object[] { t });
        }

        // ---------- 입력 ----------

        public void OnPointerDown(PointerEventData e)
        {
            if (confirm.HasConfirmedPosition) return;
            P2.P2Sfx.Play(P2.P2Sfx.Kind.Click, 0.6f);
            Claim();
        }

        void Claim() { want = true; claimFrame = Time.frameCount; }

        void Type(string s)
        {
            field.text += s;
            if (field.isFocused) field.MoveTextEnd(false);
            Claim();
        }

        void Clean(string raw)
        {
            if (confirm.HasConfirmedPosition) return;
            var sb = new StringBuilder();
            foreach (char c0 in raw)
            {
                char c = char.ToUpperInvariant(FromHangul(c0));
                if (c == '_' || c == '–' || c == '−') c = '-';
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-') sb.Append(c);
            }
            string s = Regex.Replace(sb.ToString(), @"^([A-Z])(\d)", "$1-$2");   // C2 → C-2 (키패드에는 하이픈이 없다)
            if (s.Length > MaxLength) s = s.Substring(0, MaxLength);
            if (s != raw)
            {
                field.SetTextWithoutNotify(s);
                if (field.isFocused) field.MoveTextEnd(false);
            }
            if (field.isFocused) P2.P2Sfx.Play(P2.P2Sfx.Kind.Key, 0.6f);
        }

        // 두벌식 자판에서 같은 자리의 영문 글자
        static char FromHangul(char c)
        {
            const string ko = "ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔㅁㄴㅇㄹㅎㅗㅓㅏㅣㅋㅌㅊㅍㅠㅜㅡㅃㅉㄸㄲㅆㅒㅖ";
            const string en = "QWERTYUIOPASDFGHJKLZXCVBNMQWERTOP";
            int i = ko.IndexOf(c);
            return i >= 0 ? en[i] : c;
        }

        void Submitted()
        {
            if (confirm.HasConfirmedPosition) { want = false; return; }
            // 틀린 구역이면 지우고 바로 다시 칠 수 있게. 사진이 먼저 필요한 경우는 친 글자를 남겨 둔다.
            if (feedback && feedback.text.StartsWith("SECTOR NOT VERIFIED"))
            {
                P2.P2Sfx.Play(P2.P2Sfx.Kind.Error, 0.7f);
                field.SetTextWithoutNotify("");
                Claim();
            }
            else if (field.text.Length == 0) Claim();
            else want = false;
        }

        void LateUpdate()
        {
            if (!confirm || !field) return;
            if (confirm.HasConfirmedPosition)
            {
                if (field.isFocused) field.DeactivateInputField();
                gameObject.SetActive(false);   // 확인 뒤에는 원래 좌표 화면
                return;
            }

            if (!menu) HookMenu();
            bool operating = controls && controls.CanOperate(confirm.transform);
            if (operating && !wasOperating) Claim();
            wasOperating = operating;
            var mouse = Mouse.current; var kb = Keyboard.current;
            bool clickedAway = mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) && claimFrame != Time.frameCount;
            if ((controls && !operating) || clickedAway || (kb != null && kb.escapeKey.wasPressedThisFrame) || HoustonPauseMenu.Paused)
            {
                want = false;
                if (field.isFocused) field.DeactivateInputField();
            }
            if (want && !field.isFocused && Time.frameCount > claimFrame) field.ActivateInputField();

            bool focused = field.isFocused;
            if (focused && !wasFocused) { field.MoveTextEnd(false); imeFrames = 3; }
            if (focused && imeFrames > 0) { imeFrames--; kb?.SetIMEEnabled(false); }   // 한/영 상태와 상관없이 영문으로
            wasFocused = focused;
            if (focused) lastFocus = Time.unscaledTime;
            Draw(focused || want);
        }

        void Draw(bool on)
        {
            bool blink = Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f;
            Set(title, on ? "구역 입력  A-H + 1-8" : "클릭해서 구역 입력");
            string typed = field.text;
            Set(value, on ? typed + (blink ? "_" : " ") : typed.Length > 0 ? typed : "- - -");
            title.color = on ? Bright : Dim;
            value.color = on || typed.Length > 0 ? Bright : Dim;
            Color edge = on ? Color.Lerp(Dim, Bright, 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 5f)) : Dim * 0.7f;
            edge.a = 1f;
            foreach (var f in frame) f.color = edge;
        }

        static void Set(TMP_Text t, string s) { if (t.text != s) t.text = s; }
    }
}
