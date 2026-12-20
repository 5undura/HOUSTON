using System;
using System.Collections;
using System.Reflection;
using System.Text;
using Houston.P1;
using Houston.P2;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston
{
    /// <summary>
    /// 시작 화면(Boot)에서 역할을 고른 뒤, 게임에 들어가기 전에 각자의 상황을 글로 보여 준다 (텍스트 컷신).
    /// 끝나면 제목 화면을 다시 거치지 않고, 검은 화면에서 눈을 뜨듯 바로 게임이 시작된다.
    /// 문구는 아래 Pilot·Control만 고치면 된다. 한 덩어리가 한 장면이고, 클릭하면 다음 장면으로 넘어간다.
    /// 다시 하기나 에디터에서 씬을 바로 실행할 때는 나오지 않는다. 씬 파일은 그대로 두고 실행 중에만 붙는다.
    /// </summary>
    [DefaultExecutionOrder(-1000)]   // 제목 화면(P1TitleCard·P2GameFlow)이 클릭을 먼저 받지 않게
    public sealed class HoustonIntro : MonoBehaviour
    {
        // 내용: 기획서 "INTRO - 오프닝 컷씬"의 P1·P2 줄거리. 이름과 날짜는 게임 안 문서(개인 메모·격리 공지)와 맞췄다
        const string PilotHeader = "HX-21  비행 기록";
        static readonly string[] Pilot =
        {
            "2071년.\n환경이 무너진 지구의 지상에는 아무도 살지 않는다.\n남은 사람들은 지하 시설에서 살아간다.",
            "사람이 살 수 있는 새로운 행성을 찾아야 했다.\n나는 탐사선 HX-21을 타고 지구를 떠났다.\n지구의 관제실에서는 휴스턴이 항해를 도왔다.",
            "항해 도중 HX-21에 이상이 생겼다.\n계기가 하나씩 꺼졌다.\n관제실과의 통신도 끊겼다.",
            "항로를 잡을 수 없었다.\n기체가 크게 흔들렸다.\n\n그때, 창밖에 무언가가 나타났다.",
            "정체를 알 수 없는 기체였다.\n피할 틈도 없이 충돌했다.",
            "머리를 세게 부딪쳤다.\n경고음이 점점 멀어진다.\n\n눈앞이 어두워진다.",
        };

        const string ControlHeader = "B-07  관제 일지";
        static readonly string[] Control =
        {
            "환경이 무너진 지구의 지상에는 아무도 살지 않는다.\n남은 사람들은 지하 시설에서 살아간다.\n\n새로운 행성을 찾아 탐사선 HX-21이 떠났다.",
            "그날 관제실은 연구원과 직원들로 가득했다.\n우리는 이곳에서 HX-21의 항해를 도왔다.",
            "얼마 지나지 않아 HX-21에 사고가 났다.\n신호가 끊겼다.\n몇 번을 불러도 대답이 없었다.",
            "시간이 흐르고, 원인을 알 수 없는 병이 퍼졌다.\n관제실 사람들도 하나둘 쓰러졌다.\n빈자리가 늘어 갔다.",
            "이제 관제실에는 나 혼자 남았다.\n며칠 전부터 숨이 차고, 눈앞이 자꾸 붉어진다.\n\n나에게 주어진 시간이 얼마 남지 않은 것 같다.",
            "2071년 5월.\n끊겼던 HX-21의 신호가 다시 잡혔다.\n통신을 연결한다.\n\n\"HX-21, 들리나. 여기는 휴스턴.\"",
        };

        const string Boot = "Boot";
        const float CharSeconds = 0.045f, LineSeconds = 0.45f, FadeSeconds = 1.8f;
        const float TextFadeSeconds = 0.6f, DarkSeconds = 1.8f;   // 뒤의 제목 화면이 걷히는 1.6초 동안 검은 화면을 유지

        // P2 제목 화면은 팀원 코드라 고치지 않고, "클릭해서 시작"과 같은 동작을 불러 쓴다. 없으면 제목 화면에서 클릭하면 된다
        static readonly MethodInfo P2Begin = typeof(P2GameFlow).GetMethod("Begin", BindingFlags.NonPublic | BindingFlags.Instance);

        static string last = "";

        string[] pages;
        string header;
        int page, shown;
        float wait, age, left, briefingDelayLeft;
        bool leaving, done, briefingPending, briefingOverlayVisible;
        CanvasGroup group, text;
        Text body, count;
        Texture2D briefingTexture;
        Canvas briefingCanvas;
        Sprite briefingSprite;
        Behaviour pilotControls;
        bool controlsWereEnabled, hadCursorState;
        CursorLockMode previousCursorLock;
        bool previousCursorVisible;
        Behaviour title;          // 인트로 동안 멈춰 둘 제목 화면
        HoustonPauseMenu menu;
        Func<bool> guard;
        readonly StringBuilder line = new StringBuilder();

        // 에디터는 플레이를 다시 켜도 static 값이 남는다. 지난번 기록 때문에 잘못 붙지 않게 지운다
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            last = "";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            var scene = SceneManager.GetActiveScene();
            last = scene.name;
            if (!Application.isBatchMode && IsP1BriefingScene(scene.name) && FindAnyObjectByType<P1BasicControls>())
                StartIntro(scene, true);
        }

        static void OnLoaded(Scene s, LoadSceneMode m)
        {
            bool fromBoot = last == Boot;
            last = s.name;
            if (Application.isBatchMode) return;
            bool pilot = FindAnyObjectByType<P1BasicControls>();
            bool control = FindAnyObjectByType<P2GameFlow>();
            if (!fromBoot && (!pilot || !IsP1BriefingScene(s.name))) return;
            if (!pilot && !control) return;
            StartIntro(s, pilot);
        }

        static bool IsP1BriefingScene(string name) => name == "P1_Cockpit" || name == "Test_AYeon";

        static void StartIntro(Scene scene, bool pilot)
        {
            if (FindAnyObjectByType<HoustonIntro>()) return;
            var go = new GameObject("HOUSTON_Intro");
            SceneManager.MoveGameObjectToScene(go, scene);
            var intro = go.AddComponent<HoustonIntro>();
            intro.pages = pilot ? Pilot : Control;
            intro.header = pilot ? PilotHeader : ControlHeader;
            if (pilot) intro.briefingTexture = Resources.Load<Texture2D>("P1/Briefing/HOUSTON_MissionBriefing");
            intro.Build();
        }

        void Build()
        {
            HoustonUI.EnsureEventSystem();
            var c = HoustonUI.Canvas("Intro_UI", 180, transform).transform;   // 제목 화면(P1 150, P2 100) 위, 일시정지(200) 아래
            group = c.gameObject.AddComponent<CanvasGroup>();
            HoustonUI.Fill(c, Color.black);
            c = HoustonUI.Rect(c, "Page", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            text = c.gameObject.AddComponent<CanvasGroup>();
            var font = Resources.Load<Font>("P1/Fonts/GalmuriMono11");

            Line(c, "Header", 0.74f, 0.80f, header, 20, HoustonUI.PhosphorDim, TextAnchor.LowerLeft, font);
            var rule = HoustonUI.Rect(c, "Rule", new Vector2(0.18f, 0.725f), new Vector2(0.82f, 0.725f), new Vector2(0f, -1f), new Vector2(0f, 1f));
            var image = rule.gameObject.AddComponent<Image>(); image.color = new Color(0.62f, 1f, 0.7f, 0.25f); image.raycastTarget = false;
            body = Line(c, "Body", 0.24f, 0.67f, "", 30, new Color(0.86f, 0.95f, 0.88f), TextAnchor.UpperLeft, font);
            body.lineSpacing = 1.5f;
            count = Line(c, "Count", 0.12f, 0.18f, "", 18, HoustonUI.PhosphorDim, TextAnchor.MiddleLeft, font);
            Line(c, "Keys", 0.12f, 0.18f, "클릭  다음      K  건너뛰기", 18, HoustonUI.PhosphorDim, TextAnchor.MiddleRight, font);
            Open(0);
        }

        void OpenBriefingOverlay()
        {
            if (!briefingTexture) return;
            briefingOverlayVisible = true;
            pilotControls = FindAnyObjectByType<P1BasicControls>();
            if (pilotControls)
            {
                controlsWereEnabled = pilotControls.enabled;
                pilotControls.enabled = false;
            }
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            hadCursorState = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            HoustonUI.EnsureEventSystem();
            briefingCanvas = HoustonUI.Canvas("P1_MissionBriefing_UI", 190);
            var root = briefingCanvas.transform;
            HoustonUI.Fill(root, new Color(0f, 0f, 0f, 0.88f));

            var imageObject = new GameObject("MissionBriefingImage", typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(root, false);
            var rect = imageObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            briefingSprite = Sprite.Create(briefingTexture, new Rect(0f, 0f, briefingTexture.width, briefingTexture.height), new Vector2(0.5f, 0.5f));
            var image = imageObject.GetComponent<Image>(); image.sprite = briefingSprite; image.preserveAspect = true; image.raycastTarget = false;

            HoustonUI.Button(root, "\uBB38\uC11C \uB2EB\uAE30  [X]", new Vector2(470f, -300f), new Vector2(220f, 58f), 20, CloseBriefingOverlay);
        }

        void CloseBriefingOverlay()
        {
            if (!briefingOverlayVisible) return;
            briefingOverlayVisible = false;
            if (briefingCanvas) Destroy(briefingCanvas.gameObject);
            if (briefingSprite) Destroy(briefingSprite);
            if (pilotControls) pilotControls.enabled = controlsWereEnabled;
            if (hadCursorState)
            {
                Cursor.lockState = previousCursorLock;
                Cursor.visible = previousCursorVisible;
            }
            done = true;
            Destroy(gameObject);
        }

        static Text Line(Transform c, string name, float y0, float y1, string s, int size, Color color, TextAnchor align, Font font)
        {
            var t = HoustonUI.Label(HoustonUI.Rect(c, name, new Vector2(0.18f, y0), new Vector2(0.82f, y1), Vector2.zero, Vector2.zero), s, size, color, align);
            if (font) t.font = font;
            t.raycastTarget = false;
            return t;
        }

        void Open(int i)
        {
            page = i; shown = 0; wait = 0.35f;
            count.text = (i + 1) + " / " + pages.Length;
            Draw();
        }

        void Draw()
        {
            // 아직 안 나온 글자는 투명하게 넣어 두어 줄이 밀리지 않게 한다
            string s = pages[page];
            line.Clear();
            line.Append(s, 0, shown);
            if (shown < s.Length) line.Append("<color=#00000000>").Append(s, shown, s.Length - shown).Append("</color>");
            body.text = line.ToString();
        }

        void Update()
        {
            if (done) return;
            HoldTitle();
            GuardMenu();
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // 씬을 막 불러온 첫 프레임에 건너뛰지 않게
            age += dt;
            if (leaving)
            {
                left += dt;
                text.alpha = 1f - left / TextFadeSeconds;
                group.alpha = 1f - (left - DarkSeconds) / FadeSeconds;
                if (left >= DarkSeconds + FadeSeconds)
                {
                    leaving = false;
                    group.alpha = 0f;
                    if (briefingTexture) { briefingPending = true; briefingDelayLeft = 0.65f; }
                    else { done = true; Destroy(gameObject); }
                }
                return;
            }

            if (briefingPending)
            {
                briefingDelayLeft -= dt;
                if (briefingDelayLeft <= 0f)
                {
                    briefingPending = false;
                    OpenBriefingOverlay();
                }
                return;
            }

            if (briefingOverlayVisible)
            {
                var overlayKeyboard = Keyboard.current;
                if (overlayKeyboard != null && overlayKeyboard.escapeKey.wasPressedThisFrame) CloseBriefingOverlay();
                return;
            }

            string s = pages[page];
            if (shown < s.Length && (wait -= dt) <= 0f)
            {
                char ch = s[shown++];
                wait = ch == '\n' ? LineSeconds : CharSeconds;
                if (ch > ' ' && shown % 2 == 0) P2Sfx.Play(P2Sfx.Kind.Key, 0.18f);
                Draw();
            }
            if (age < 0.4f) return;

            var mouse = Mouse.current; var kb = Keyboard.current;
            if (kb != null && kb.kKey.wasPressedThisFrame) { Leave(); return; }
            bool next = (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                        (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame));
            if (!next) return;
            if (shown < s.Length) { shown = s.Length; Draw(); }          // 첫 클릭: 남은 글자를 한꺼번에
            else if (page + 1 < pages.Length) Open(page + 1);            // 다음 클릭: 다음 장면
            else { P2Sfx.Play(P2Sfx.Kind.Enter, 0.4f); Leave(); }
        }

        /// <summary>뒤에 있는 제목 화면이 같은 클릭에 시작되지 않게 멈춰 둔다. 준비 작업(Start·Awake)은 이미 끝난 뒤다.</summary>
        void HoldTitle()
        {
            if (title) return;
            title = FindAnyObjectByType<P1TitleCard>();
            if (!title) title = FindAnyObjectByType<P2GameFlow>();
            if (title) title.enabled = false;
        }

        /// <summary>인트로 동안에는 ESC로 일시정지 메뉴가 열리지 않게 막는다 (건너뛰기는 K). 끝나면 원래 조건대로 열린다.</summary>
        void GuardMenu()
        {
            if (!menu) menu = FindAnyObjectByType<HoustonPauseMenu>();
            if (!menu || menu.CanOpen == guard && guard != null) return;
            var before = menu.CanOpen;
            menu.CanOpen = guard = () => done && (before == null || before());
        }

        /// <summary>검은 화면 뒤에서 게임을 시작시키고, 그다음 천천히 밝아진다.</summary>
        void Leave()
        {
            leaving = true;
            if (!title) return;
            title.enabled = true;
            if (title is P1TitleCard card) card.Begin();
            else if (title is P2GameFlow flow && P2Begin != null && P2Begin.Invoke(flow, null) is IEnumerator begin) flow.StartCoroutine(begin);
        }
    }
}
