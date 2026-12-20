using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace Houston.Ending
{
    public enum EndingKind { P1, P2, Credits }

    [DisallowMultipleComponent]
    public sealed class HoustonEndingController : MonoBehaviour
    {
        [Header("Scene")]
        public EndingKind endingKind;
        public string creditsSceneName = "Ending_Credits";
        public string mainMenuSceneName = "";
        [Header("Appearance")]
        [Tooltip("Import a Korean-capable TTF/OTF such as Galmuri and assign it here.")]
        public Font koreanFont;
        [Tooltip("Optional. The bundled OrbitLogo is used when this is empty.")]
        public Sprite titleLogo;
        [Header("Optional images")]
        [Tooltip("Optional image beneath the P1 search field.")]
        public Sprite p1SearchImage;
        [Tooltip("Optional supporting image beside the P1 mission report.")]
        public Sprite p1MissionImage;
        [Tooltip("Optional supporting image beside the P1 control-room report.")]
        public Sprite p1ControlImage;
        [Tooltip("Optional additional artwork in the scrolling credits.")]
        public Sprite creditsImage;
        [Header("Input sound")]
        [Tooltip("Optional override. The bundled TerminalClick is used when empty.")]
        public AudioClip enterClick;
        [Range(0,1)] public float clickVolume = .55f;
        public bool disableClickSound;
        [Header("Background sound")]
        [Tooltip("Optional override; bundled terminal air/electronic hum plays when empty.")]
        public AudioClip terminalAmbience;
        [Tooltip("Optional override; bundled shortwave noise plays during P2 transmission when empty.")]
        public AudioClip radioAmbience;
        [Range(0,1)] public float terminalAmbienceVolume = .20f;
        [Range(0,1)] public float radioAmbienceVolume = .16f;
        public bool disableBackgroundSound;
        public Color terminalGreen = new Color32(128, 169, 140, 255);
        public Color bodyColor = new Color32(212, 225, 214, 255);

        [Header("P1 records")]
        public string searchTerm = "HX-12 WREN";
        public string archiveName = "인류 항해 기록 보관소";
        [TextArea(3, 10)] public string missionReport =
            "2071년, HX-12 WREN은 인류의 새로운 거주지를 찾기 위한 탐사 임무를 성공적으로 완수하였다.\n\n해당 항해를 통해 확보된 자료를 바탕으로 인류는 지구를 벗어나 새로운 행성으로의 이주를 시작할 수 있었다.\n\nHX-12 WREN의 항해는 인류 존속의 전환점으로 기록된다.";
        [TextArea(3, 10)] public string controlReport =
            "임무 종료 이후, 지구 관제실 소속 인원 전원이 원인불명의 감염병으로 사망한 것으로 확인되었다.\n\n이들은 감염이 진행되는 상황에서도 관제 업무를 지속하였으며, 마지막 순간까지 HX-12 WREN의 항해를 지원하였다.\n\n오늘날 인류가 새로운 터전에서 삶을 이어갈 수 있는 것은 그들의 헌신과 희생이 있었기 때문이다.";
        public string memorialLine = "우리는 그들이 지켜낸 미래를 살아가고 있다.";

        [Header("P2 transmission")]
        [TextArea(1, 3)] public string[] transmission = {
            "여기는 휴스턴.",
            "항해 성공을 확인했습니다.",
            "덕분에 우리는 내일을 이야기할 수 있게 되었습니다.",
            "비록 제가 그 내일을 볼 수는 없겠지만.",
            "수고하셨습니다.",
            "— 교신 종료 —"
        };
        [Min(.1f)] public float lineFadeSeconds = 1.1f;
        [Min(.1f)] public float lineHoldSeconds = 2.4f;
        [Min(0)] public float lineGapSeconds = .6f;
        [Min(0)] public float finalSilenceSeconds = 2f;
        public AudioClip p2BreathingLoop;
        public AudioClip radioConnect;
        public AudioClip radioDisconnect;
        [Range(0, 1)] public float breathingVolume = .25f;

        [Header("Shared credits")]
        public string confirmationQuestion = "두 사람의 임무가 모두 끝났습니까?";
        public string confirmationButton = "예, 모두 끝났습니다.";
        [Header("Before credits")]
        [TextArea(2,4)] public string preCreditsMessage = "우리의 게임이 두 분에게\n좋은 기억으로 남기를 바랍니다.";
        [Min(.1f)] public float preCreditsHoldSeconds = 4.5f;
        [Header("Academic credits")]
        public string courseCredit = "중앙대학교 게임엔진I 03분반";
        public string projectCredit = "2026 기말 프로젝트";
        public string teamName = "TEAM HOUSTON";
        public string[] teamMembers = { "이아연", "윤정훈", "장우진", "최원우", "하지운" };
        [TextArea(2, 5)] public string thanks = "HOUSTON, SIGNING OFF.";
        public bool disableEndingMusic;
        public AudioClip endingMusic;
        [Range(0,1)] public float musicVolume = .65f;
        [Min(.1f)] public float logoSeconds = 4f;
        [Min(20)] public float creditsPixelsPerSecond = 68f;
        [Min(.1f)] public float screenFadeSeconds = 1.2f;

        Canvas canvas;
        RectTransform content;
        CanvasGroup group;
        Font activeFont;
        AudioSource audioSource, effectsSource, ambienceSource;
        Text cursorText;
        int p1Page;
        bool ready, busy, menuReady, creditsFinished;
        Sprite generatedLogo;
        AudioClip activeClick;
        float nextInputTime;

        void Awake()
        {
            Time.timeScale = 1;
            AudioListener.pause = false;
            // Existing scenes may have serialized the previous academic header.
            if (string.IsNullOrWhiteSpace(courseCredit) ||
                courseCredit == "중앙대학교 게임엔진 01분반" ||
                courseCredit == "중앙대학교 게임엔진 1분반" ||
                courseCredit == "중앙대학교 게임엔진I 01분반")
                courseCredit = "중앙대학교 게임엔진I 03분반";
            // Preserve custom text; migrate the exact old built-in farewell in existing scenes.
            if (thanks == "함께해 주셔서 감사합니다." ||
                thanks == "함께 해주셔서 감사합니다." ||
                thanks == "Thank you for playing." ||
                string.IsNullOrWhiteSpace(thanks))
                thanks = "HOUSTON, SIGNING OFF.";
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = endingKind == EndingKind.Credits;
            activeFont = ResolveFont();
            activeClick = enterClick != null ? enterClick : Resources.Load<AudioClip>("HoustonEnding/TerminalClick");
            EnsureCameraAndListener();
            BuildCanvas();
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0;
            effectsSource = gameObject.AddComponent<AudioSource>();
            effectsSource.playOnAwake = false;
            effectsSource.spatialBlend = 0;
            ambienceSource = gameObject.AddComponent<AudioSource>();
            ambienceSource.playOnAwake = false;
            ambienceSource.spatialBlend = 0;
        }

        IEnumerator Start()
        {
            // Ignore the Enter used by the terminal in the previous scene.
            yield return new WaitForSecondsRealtime(.35f);
            if (endingKind == EndingKind.P1)
            {
                ShowP1(0);
                StartAmbience(terminalAmbience, "TerminalAmbience", terminalAmbienceVolume);
                yield return Fade(group, 0, 1, screenFadeSeconds);
                ready = true;
            }
            else if (endingKind == EndingKind.P2) yield return P2Sequence();
            else { ShowConfirmation(); yield return Fade(group, 0, 1, screenFadeSeconds); ready = true; }
        }

        void Update()
        {
            if (cursorText != null)
                cursorText.text = searchTerm + (Mathf.FloorToInt(Time.unscaledTime * 2) % 2 == 0 ? "_" : " ");
            // The final screen is deliberately mouse-only: no hidden Enter shortcut.
            if (endingKind == EndingKind.Credits && creditsFinished) return;
            if (!EnterPressed() || !ready || busy || Time.unscaledTime < nextInputTime) return;
            nextInputTime = Time.unscaledTime + .18f;
            if (endingKind == EndingKind.P1)
            {
                PlayClick();
                if (p1Page < 2) ShowP1(p1Page + 1);
                else StartCoroutine(GoToCredits());
            }
            else if (endingKind == EndingKind.Credits)
            {
                BeginCredits();
            }
        }

        AudioClip DefaultAudio(AudioClip custom, string resourceName)
        {
            return custom != null ? custom : Resources.Load<AudioClip>("HoustonEnding/" + resourceName);
        }

        void StartAmbience(AudioClip custom, string resourceName, float volume)
        {
            if (disableBackgroundSound) return;
            var clip = DefaultAudio(custom, resourceName);
            if (clip == null) return;
            ambienceSource.clip = clip;
            ambienceSource.loop = true;
            ambienceSource.volume = 0;
            ambienceSource.Play();
            StartCoroutine(FadeAudio(ambienceSource,volume,.65f));
        }

        void PlayRadio(AudioClip custom,string resourceName)
        {
            // This does not affect the click or the music setting.
            if (disableBackgroundSound) return;
            var clip = DefaultAudio(custom,resourceName);
            if (clip != null) effectsSource.PlayOneShot(clip,.48f);
        }

        void PlayClick()
        {
            if (!disableClickSound && activeClick != null && effectsSource != null)
                effectsSource.PlayOneShot(activeClick, clickVolume);
        }

        Sprite ResolveTitleLogo()
        {
            if (titleLogo != null) return titleLogo;
            var bundled = Resources.Load<Sprite>("HoustonEnding/OrbitLogo");
            if (bundled != null) return bundled;
            if (generatedLogo != null) return generatedLogo;
            var texture = Resources.Load<Texture2D>("HoustonEnding/OrbitLogo");
            if (texture != null)
                generatedLogo = Sprite.Create(texture, new Rect(0,0,texture.width,texture.height), new Vector2(.5f,.5f));
            return generatedLogo;
        }

        void OnDestroy()
        {
            if (generatedLogo != null) Destroy(generatedLogo);
        }

        static bool EnterPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) return true;
#endif
            return false;
        }

        Font ResolveFont()
        {
            if (koreanFont != null) return koreanFont;
            // Works in the Editor and standalone if a Korean OS font exists.
            string[] candidates = { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR", "Arial Unicode MS" };
            var installed = Font.GetOSInstalledFontNames();
            foreach (string candidate in candidates)
            {
                foreach (string name in installed)
                {
                    if (!string.Equals(candidate, name, System.StringComparison.OrdinalIgnoreCase)) continue;
                    var result = Font.CreateDynamicFontFromOSFont(name, 36);
                    if (result != null) return result;
                }
            }
            Debug.LogWarning("[HOUSTON Ending] Assign an imported Korean TTF/OTF to Korean Font; the default font may not display Korean.", this);
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        void EnsureCameraAndListener()
        {
            // Generated scenes contain no gameplay camera. Provide a black
            // camera target and an audio listener for the optional sound clips.
            var camera = FindFirstObjectByType<Camera>();
            if (camera == null)
            {
                var cameraObject = new GameObject("Ending Camera", typeof(Camera));
                cameraObject.transform.SetParent(transform, false);
                camera = cameraObject.GetComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 0;
                camera.allowHDR = false;
                camera.allowMSAA = false;
            }
            if (FindFirstObjectByType<AudioListener>() == null)
                camera.gameObject.AddComponent<AudioListener>();
        }

        void BuildCanvas()
        {
            var root = new GameObject("Ending Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            // Expand preserves the whole 1920x1080 layout on other aspect ratios.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var background = Panel(root.transform, "Black Background", Color.black);
            Stretch(background, Vector2.zero, Vector2.one);
            content = Rect(root.transform, "Content");
            content.anchorMin = content.anchorMax = new Vector2(.5f, .5f);
            content.sizeDelta = new Vector2(1920,1080);
            content.anchoredPosition = Vector2.zero;
            group = content.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            group.interactable = true;
            group.blocksRaycasts = true;
            if (endingKind == EndingKind.Credits && FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("Ending EventSystem", typeof(EventSystem));
                es.transform.SetParent(transform, false);
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<InputSystemUIInputModule>();
                // InputSystemUIInputModule assigns default actions when added at runtime.
#elif ENABLE_LEGACY_INPUT_MANAGER
                es.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = go.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.localScale = Vector3.one;
            return r;
        }

        static void Stretch(RectTransform r, Vector2 min, Vector2 max)
        {
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            // Coordinates from upper left of the 1920x1080 layout.
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w,h);
        }

        RectTransform Panel(Transform parent, string name, Color color)
        {
            var r = Rect(parent,name);
            var image = r.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return r;
        }

        Text Label(Transform parent, string name, string value, float x, float y, float w, float h, int size, Color color, TextAnchor alignment = TextAnchor.UpperLeft, bool fit = false)
        {
            var r = Rect(parent,name);
            Place(r,x,y,w,h);
            var t = r.gameObject.AddComponent<Text>();
            t.font = activeFont;
            t.text = value;
            t.fontSize = size;
            t.color = color;
            t.alignment = alignment;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.lineSpacing = 1.18f;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.resizeTextForBestFit = fit;
            t.resizeTextMinSize = Mathf.Min(size, 19);
            t.resizeTextMaxSize = size;
            return t;
        }

        void Clear()
        {
            cursorText = null;
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        void Artwork(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
        {
            if (sprite == null) return;
            var r = Rect(parent,name);
            Place(r,x,y,w,h);
            var image = r.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        void CenteredTitleLogo(Sprite sprite)
        {
            // Anchor the logo to the actual centre of the canvas layout.
            var r = Rect(content,"HOUSTON logo");
            r.anchorMin = r.anchorMax = new Vector2(.5f,.5f);
            r.pivot = new Vector2(.5f,.5f);
            r.anchoredPosition = Vector2.zero;
            float ratio = sprite.rect.width / Mathf.Max(1f,sprite.rect.height);
            float w = Mathf.Min(1220f,420f * ratio);
            float h = w / Mathf.Max(.001f,ratio);
            r.sizeDelta = new Vector2(w,h);
            // Bundled logo's visible alpha bounds: x=54..1987 in a 2048px
            // texture, exactly three source pixels left of the texture centre.
            // Centre the visible lettering, not the asymmetric transparent margins.
            if ((sprite.name == "OrbitLogo" || sprite == generatedLogo) &&
                Mathf.Approximately(sprite.rect.width,2048f) &&
                Mathf.Approximately(sprite.rect.height,243f))
                r.anchoredPosition = new Vector2(w * 3f / 2048f,0f);
            var image = r.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        void Line(float x, float y, float w)
        {
            Place(Panel(content,"Separator",new Color32(86,123,96,255)), x,y,w,2);
        }

        void Header(string left, string right = "")
        {
            Label(content,"Header",left,330,185,1000,48,30,terminalGreen);
            Label(content,"Header Status",right,1250,189,340,44,24,terminalGreen,TextAnchor.UpperRight);
            Line(330,242,1260);
        }

        void Footer(string left, string right)
        {
            Label(content,"Page",left,330,920,220,50,26,terminalGreen);
            Label(content,"Input",right,1090,920,500,50,26,terminalGreen,TextAnchor.UpperRight);
        }

        void ShowP1(int page)
        {
            Clear();
            p1Page = page;
            if (page == 0)
            {
                Header(archiveName);
                Label(content,"Search Label","항해 기록 검색",330,356,1260,50,28,terminalGreen);
                Place(Panel(content,"Search outline",terminalGreen),330,420,1260,95);
                Place(Panel(content,"Search background",Color.black),332,422,1256,91);
                cursorText = Label(content,"Search query",searchTerm+"_",360,420,1050,95,40,bodyColor,TextAnchor.MiddleLeft);
                Label(content,"Prompt","ENTER",1360,420,200,95,26,terminalGreen,TextAnchor.MiddleRight);
                Artwork(content,"Search illustration",p1SearchImage,590,550,740,310);
                Footer("","ENTER   검색");
            }
            else if (page == 1)
            {
                Header(searchTerm+"  항해 기록","검색 결과 1건");
                Label(content,"Title",searchTerm,330,276,1260,67,44,bodyColor);
                Label(content,"Subtitle","인류 거주 가능 행성 탐사 임무",330,350,1260,46,29,terminalGreen);
                Label(content,"Status","임무 결과       성공\n탐사 데이터     확보 완료\n이주 적합성     확인 완료",330,414,1260,136,32,bodyColor);
                Line(330,565,1260);
                float reportWidth = p1MissionImage == null ? 1260 : 830;
                Label(content,"Mission report",missionReport,330,594,reportWidth,302,32,bodyColor,TextAnchor.UpperLeft,true);
                Artwork(content,"Mission illustration",p1MissionImage,1200,594,390,282);
                Footer("1 / 2","ENTER   다음");
            }
            else
            {
                Header(searchTerm+"  관련 기록");
                Label(content,"Title","지구 관제실 최종 보고",330,280,1260,70,42,bodyColor);
                float reportWidth = p1ControlImage == null ? 1260 : 830;
                Label(content,"Control report",controlReport,330,383,reportWidth,410,34,bodyColor,TextAnchor.UpperLeft,true);
                Artwork(content,"Control-room illustration",p1ControlImage,1200,383,390,380);
                Label(content,"Memorial",memorialLine,330,825,1260,75,32,terminalGreen,TextAnchor.UpperLeft,true);
                Footer("2 / 2","ENTER   기록 종료");
            }
        }

        IEnumerator P2Sequence()
        {
            ready = false;
            group.alpha = 1;
            if (p2BreathingLoop != null)
            {
                audioSource.clip = p2BreathingLoop;
                audioSource.volume = breathingVolume;
                audioSource.loop = true;
                audioSource.Play();
            }
            StartAmbience(radioAmbience, "RadioAmbience", radioAmbienceVolume);
            PlayRadio(radioConnect,"RadioConnect");
            yield return new WaitForSecondsRealtime(.7f);
            for (int i=0; i<transmission.Length; i++)
            {
                Clear();
                bool last = i == transmission.Length - 1;
                var t = Label(content,"Transmission",transmission[i],260,380,1400,320,last ? 28 : 40,last ? terminalGreen : bodyColor,TextAnchor.MiddleCenter,true);
                var cg = t.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0;
                if (last)
                {
                    PlayRadio(radioDisconnect,"RadioDisconnect");
                    StartCoroutine(FadeAudio(audioSource,0,lineFadeSeconds));
                    StartCoroutine(FadeAudio(ambienceSource,0,lineFadeSeconds));
                }
                yield return Fade(cg,0,1,lineFadeSeconds);
                float readTime = Mathf.Max(lineHoldSeconds, transmission[i].Length * .068f);
                yield return new WaitForSecondsRealtime(readTime);
                yield return Fade(cg,1,0,lineFadeSeconds);
                yield return new WaitForSecondsRealtime(lineGapSeconds);
            }
            audioSource.Stop();
            ambienceSource.Stop();
            Clear();
            yield return new WaitForSecondsRealtime(finalSilenceSeconds);
            yield return GoToCredits();
        }

        void ShowConfirmation()
        {
            Clear();
            Label(content,"Question",confirmationQuestion,260,376,1400,110,42,bodyColor,TextAnchor.MiddleCenter,true);
            MakeButton(confirmationButton,710,548,500,84,BeginCredits);
            Label(content,"Hint","상대 플레이어와 확인한 후 진행해 주세요.   ENTER",330,664,1260,80,26,terminalGreen,TextAnchor.UpperCenter);
        }

        Button MakeButton(string title, float x, float y, float w, float h, UnityEngine.Events.UnityAction callback)
        {
            var border = Panel(content,"Button outline",terminalGreen);
            Place(border,x,y,w,h);
            var r = Panel(border,"Button surface",new Color32(4,9,6,255));
            Place(r,2,2,w-4,h-4);
            var image = r.GetComponent<Image>(); image.raycastTarget = true;
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            var colors = button.colors;
            colors.normalColor = new Color32(4,9,6,255);
            colors.highlightedColor = new Color32(30,50,36,255);
            colors.pressedColor = new Color32(55,86,65,255);
            button.colors = colors;
            button.onClick.AddListener(callback);
            Label(r,"Button text",title,12,0,w-28,h-4,32,bodyColor,TextAnchor.MiddleCenter,true);
            return button;
        }

        void BeginCredits()
        {
            if (!ready || busy || menuReady || creditsFinished) return;
            PlayClick();
            busy = true;
            ready = false;
            Cursor.visible = false;
            StartCoroutine(CreditsSequence());
        }

        IEnumerator CreditsSequence()
        {
            yield return Fade(group,1,0,screenFadeSeconds);
            Clear();
            // This is the developers' message to the two players, not an in-world line.
            var message = string.IsNullOrWhiteSpace(preCreditsMessage)
                ? "우리의 게임이 두 분에게\n좋은 기억으로 남기를 바랍니다." : preCreditsMessage;
            Label(content,"Message to players",message,280,380,1360,320,40,bodyColor,TextAnchor.MiddleCenter,true);
            yield return Fade(group,0,1,screenFadeSeconds);
            yield return new WaitForSecondsRealtime(Mathf.Max(.1f,preCreditsHoldSeconds));
            yield return Fade(group,1,0,screenFadeSeconds);
            Clear();
            yield return new WaitForSecondsRealtime(.45f);

            var music = DefaultAudio(endingMusic,"CreditsAmbient");
            if (!disableEndingMusic && music != null)
            {
                audioSource.Stop(); audioSource.clip = music; audioSource.loop = false;
                audioSource.volume = 0; audioSource.Play();
                StartCoroutine(FadeAudio(audioSource,musicVolume,2));
            }
            var resolvedLogo = ResolveTitleLogo();
            if (resolvedLogo != null)
                CenteredTitleLogo(resolvedLogo);
            else Label(content,"HOUSTON title","H O U S T O N",280,410,1360,260,86,bodyColor,TextAnchor.MiddleCenter,true);
            yield return Fade(group,0,1,screenFadeSeconds);
            yield return new WaitForSecondsRealtime(logoSeconds);
            yield return Fade(group,1,0,screenFadeSeconds);
            Clear();
            group.alpha = 1;
            // A clipped viewport lets the credits scroll from below to above the screen.
            var viewport = Rect(content,"Credits viewport");
            Stretch(viewport,Vector2.zero,Vector2.one);
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = Rect(viewport,"Scrolling credits");
            float artworkSpace = creditsImage == null ? 0 : 360;
            // The HOUSTON logo has already appeared before the scroll.
            // Keep the academic credit compact, then introduce the team.
            float height = 680 + teamMembers.Length * 92 + artworkSpace;
            Place(scroll,0,1080,1920,height);
            Label(scroll,"Course",string.IsNullOrWhiteSpace(courseCredit) ? "중앙대학교 게임엔진I 03분반" : courseCredit,300,0,1320,56,30,terminalGreen,TextAnchor.MiddleCenter,true);
            Label(scroll,"Project",string.IsNullOrWhiteSpace(projectCredit) ? "2026 기말 프로젝트" : projectCredit,300,58,1320,52,27,bodyColor,TextAnchor.MiddleCenter,true);
            Label(scroll,"Developed by","DEVELOPED BY",300,167,1320,70,28,terminalGreen,TextAnchor.MiddleCenter);
            Label(scroll,"Team",teamName,300,250,1320,100,52,bodyColor,TextAnchor.MiddleCenter,true);
            for (int i=0;i<teamMembers.Length;i++)
                Label(scroll,"Member "+i,teamMembers[i],300,410+i*92,1320,82,40,bodyColor,TextAnchor.MiddleCenter,true);
            Artwork(scroll,"Credits illustration",creditsImage,590,460+teamMembers.Length*92,740,320);
            // The single final farewell is displayed after the scroll.
            float y = -1080;
            while (y < height + 100)
            {
                y = Mathf.Min(height+100,y+Mathf.Max(20,creditsPixelsPerSecond)*Time.unscaledDeltaTime);
                scroll.anchoredPosition = new Vector2(0,y);
                yield return null;
            }
            Clear();
            StartCoroutine(FadeAudio(audioSource,0,3f));
            creditsFinished = true;
            Label(content,"Final sign-off",thanks,300,370,1320,100,44,bodyColor,TextAnchor.MiddleCenter,true);
            menuReady = !string.IsNullOrWhiteSpace(mainMenuSceneName) &&
                        Application.CanStreamedLevelBeLoaded(mainMenuSceneName);
            var returnButton = MakeButton("처음으로",555,550,380,84,ReturnToMenu);
            returnButton.interactable = menuReady;
            if (!menuReady)
            {
                var label = returnButton.GetComponentInChildren<Text>();
                if (label != null) label.color = new Color32(103,121,108,255);
                Debug.LogWarning("[HOUSTON Ending] Set Main Menu Scene Name and enable that scene in the active build list to use 처음으로.",this);
            }
            MakeButton("끝내기",985,550,380,84,QuitGame);
            Cursor.visible = true;
            yield return Fade(group,0,1,screenFadeSeconds);
            ready = true;
            busy = false;
        }

        void ReturnToMenu()
        {
            if (!menuReady || busy || !ready || string.IsNullOrWhiteSpace(mainMenuSceneName)) return;
            if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                Debug.LogError("[HOUSTON Ending] Menu scene not in active scene list: "+mainMenuSceneName,this);
                return;
            }
            PlayClick();
            busy = true;
            StartCoroutine(LoadAfterFade(mainMenuSceneName));
        }

        void QuitGame()
        {
            if (!creditsFinished || !ready || busy) return;
            PlayClick();
            busy = true;
            ready = false;
            Cursor.visible = false;
            StartCoroutine(QuitAfterFade());
        }

        IEnumerator QuitAfterFade()
        {
            StartCoroutine(FadeAudio(audioSource,0,screenFadeSeconds));
            yield return Fade(group,group.alpha,0,screenFadeSeconds);
#if UNITY_EDITOR
            // Testing Quit in Play Mode stops Play Mode instead of closing Unity.
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        IEnumerator GoToCredits()
        {
            busy = true; ready = false;
            yield return LoadAfterFade(creditsSceneName);
        }

        IEnumerator LoadAfterFade(string target)
        {
            if (!Application.CanStreamedLevelBeLoaded(target))
            {
                Debug.LogError("[HOUSTON Ending] Scene not in active scene list: "+target,this);
                busy = false; ready = true; yield break;
            }
            StartCoroutine(FadeAudio(audioSource,0,screenFadeSeconds));
            StartCoroutine(FadeAudio(ambienceSource,0,screenFadeSeconds));
            yield return Fade(group,group.alpha,0,screenFadeSeconds);
            SceneManager.LoadScene(target);
        }

        static IEnumerator Fade(CanvasGroup cg,float from,float to,float duration)
        {
            cg.alpha = from;
            float time=0;
            duration=Mathf.Max(.01f,duration);
            while(time<duration)
            {
                time += Time.unscaledDeltaTime;
                cg.alpha = Mathf.Lerp(from,to,Mathf.Clamp01(time/duration));
                yield return null;
            }
            cg.alpha = to;
        }

        static IEnumerator FadeAudio(AudioSource source,float to,float duration)
        {
            float from=source.volume, time=0;
            duration=Mathf.Max(.01f,duration);
            while(time<duration)
            {
                time += Time.unscaledDeltaTime;
                source.volume=Mathf.Lerp(from,to,Mathf.Clamp01(time/duration));
                yield return null;
            }
            source.volume=to;
        }
    }
}
