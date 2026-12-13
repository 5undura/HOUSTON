using UnityEngine;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// P2 화면 UI: 조준점, 조작 안내([E] 읽기 등), 화면 아래 안내, 잠깐 뜨는 메시지, 시작 타이틀·조작 설명·엔딩 화면.
    /// 녹색 CRT 톤으로 통일. 플레이어 오브젝트에 하나.
    /// </summary>
    public sealed class P2Hud : MonoBehaviour
    {
        public static P2Hud Instance { get; private set; }
        public static readonly Color Phosphor = new Color(0.62f, 1f, 0.7f, 1f);

        Font font;
        RectTransform root;
        Image dot, keyBox; Text keyText, promptText, flashText, statusText;
        // 조작 키 안내: 화면 오른쪽 아래 작은 키캡 + 한 단어 (호러 게임식 최소 표시)
        RectTransform keysRow; CanvasGroup keysGroup; string keysShown = "";
        readonly System.Collections.Generic.List<GameObject> keyItems = new System.Collections.Generic.List<GameObject>();
        static readonly Color Soft = new Color(0.86f, 0.93f, 0.88f, 1f);
        CanvasGroup promptGroup, flashGroup, screenGroup;
        Image screenBg, titleImage; RawImage screenArt; Text titleText, subText, bodyText;
        float flashUntil;

        void Awake()
        {
            Instance = this;
            // 2026-12-13 사용자: 기본 폰트가 이상함 → 프로젝트의 한글 픽셀 폰트(Galmuri, PSX 톤)
            font = Resources.Load<Font>("P1/Fonts/GalmuriMono11");
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = new GameObject("P2_HUD", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            canvas.transform.SetParent(transform, false);
            var sc = canvas.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1280, 720); sc.matchWidthOrHeight = 0.5f;
            root = (RectTransform)canvas.transform;

            dot = Img(root, new Color(1, 1, 1, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(4, 4), Vector2.zero);

            var pg = new GameObject("Prompt", typeof(RectTransform), typeof(CanvasGroup)); pg.transform.SetParent(root, false);
            promptGroup = pg.GetComponent<CanvasGroup>(); promptGroup.alpha = 0;
            var pr = (RectTransform)pg.transform; pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f); pr.anchoredPosition = new Vector2(0, -44); pr.sizeDelta = new Vector2(400, 28);
            keyBox = Keycap(pr, "E", out keyText); keyBox.rectTransform.anchorMin = keyBox.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); keyBox.rectTransform.anchoredPosition = new Vector2(-6, 0);
            promptText = Txt(pr, "", 18, new Color(Soft.r, Soft.g, Soft.b, 0.92f), TextAnchor.MiddleLeft);
            var ptr = promptText.rectTransform; ptr.anchorMin = new Vector2(0.5f, 0); ptr.anchorMax = new Vector2(1, 1); ptr.offsetMin = new Vector2(10, 0); ptr.offsetMax = Vector2.zero;

            var kg = new GameObject("Keys", typeof(RectTransform), typeof(CanvasGroup), typeof(HorizontalLayoutGroup)); kg.transform.SetParent(root, false);
            keysGroup = kg.GetComponent<CanvasGroup>(); keysGroup.alpha = 0;
            keysRow = (RectTransform)kg.transform; keysRow.anchorMin = keysRow.anchorMax = keysRow.pivot = new Vector2(1, 0); keysRow.anchoredPosition = new Vector2(-30, 26); keysRow.sizeDelta = new Vector2(700, 28);
            var hl = kg.GetComponent<HorizontalLayoutGroup>(); hl.childAlignment = TextAnchor.LowerRight; hl.spacing = 18; hl.childControlWidth = hl.childControlHeight = false; hl.childForceExpandWidth = hl.childForceExpandHeight = false;

            statusText = Txt(root, "", 17, new Color(1f, 0.45f, 0.4f, 0f), TextAnchor.LowerLeft);
            var st = statusText.rectTransform; st.anchorMin = st.anchorMax = st.pivot = Vector2.zero; st.anchoredPosition = new Vector2(30, 26); st.sizeDelta = new Vector2(300, 28);

            var fg = new GameObject("Flash", typeof(RectTransform), typeof(CanvasGroup)); fg.transform.SetParent(root, false);
            flashGroup = fg.GetComponent<CanvasGroup>(); flashGroup.alpha = 0;
            var fr = (RectTransform)fg.transform; fr.anchorMin = new Vector2(0, 0.16f); fr.anchorMax = new Vector2(1, 0.2f); fr.offsetMin = fr.offsetMax = Vector2.zero;
            flashText = Txt(fr, "", 18, new Color(Soft.r, Soft.g, Soft.b, 0.85f), TextAnchor.MiddleCenter);

            var sg = new GameObject("Screen", typeof(RectTransform), typeof(CanvasGroup)); sg.transform.SetParent(root, false);
            screenGroup = sg.GetComponent<CanvasGroup>(); screenGroup.alpha = 0; screenGroup.blocksRaycasts = false;
            var sr = (RectTransform)sg.transform; sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one; sr.offsetMin = sr.offsetMax = Vector2.zero;
            screenBg = Img(sr, Color.black, Vector2.zero, Vector2.zero, Vector2.zero);
            var bgr = screenBg.rectTransform; bgr.anchorMin = Vector2.zero; bgr.anchorMax = Vector2.one; bgr.offsetMin = bgr.offsetMax = Vector2.zero;
            // 배경 키 아트(어둡게) + 제목 이미지 (Resources/HoustonUISkin)
            screenArt = new GameObject("Art", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)).GetComponent<RawImage>();
            screenArt.transform.SetParent(sr, false); screenArt.raycastTarget = false;
            var fit = screenArt.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
            screenArt.enabled = false;
            titleImage = Img(sr, Color.white, Vector2.zero, Vector2.zero, Vector2.zero); titleImage.preserveAspect = true; titleImage.enabled = false;
            Band(titleImage.rectTransform, 0.42f, 0.8f); titleImage.rectTransform.offsetMin = new Vector2(120, 0); titleImage.rectTransform.offsetMax = new Vector2(-120, 0);
            titleText = Txt(sr, "", 96, Phosphor, TextAnchor.MiddleCenter); Band(titleText.rectTransform, 0.52f, 0.72f);
            subText = Txt(sr, "", 22, new Color(0.7f, 0.85f, 0.75f), TextAnchor.MiddleCenter); Band(subText.rectTransform, 0.44f, 0.52f);
            bodyText = Txt(sr, "", 20, new Color(Phosphor.r, Phosphor.g, Phosphor.b, 0.85f), TextAnchor.MiddleCenter); Band(bodyText.rectTransform, 0.18f, 0.36f);
        }

        static void Band(RectTransform r, float y0, float y1) { r.anchorMin = new Vector2(0, y0); r.anchorMax = new Vector2(1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }

        Image Img(RectTransform parent, Color c, Vector2 anchor, Vector2 size, Vector2 pos)
        {
            var i = new GameObject("Img", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            i.transform.SetParent(parent, false); i.color = c; i.raycastTarget = false;
            var r = i.rectTransform; r.anchorMin = r.anchorMax = anchor; r.sizeDelta = size; r.anchoredPosition = pos;
            return i;
        }

        Text Txt(RectTransform parent, string s, int size, Color c, TextAnchor a)
        {
            var t = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent, false); t.font = font; t.fontSize = size; t.color = c; t.alignment = a; t.text = s;
            t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        // 키캡: 어두운 바탕 + 얇은 테두리, 글자 하나 크기에 맞춘 작은 상자
        Image Keycap(RectTransform parent, string key, out Text label)
        {
            float w = Mathf.Max(26, 11 * key.Length + 12);
            var box = Img(parent, new Color(Soft.r, Soft.g, Soft.b, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(w, 26), Vector2.zero);   // 테두리 1px
            var fill = Img(box.rectTransform, new Color(0.03f, 0.05f, 0.04f, 0.85f), Vector2.zero, Vector2.zero, Vector2.zero);
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one; fill.rectTransform.offsetMin = Vector2.one; fill.rectTransform.offsetMax = -Vector2.one;
            label = Txt(box.rectTransform, key, 15, Soft, TextAnchor.MiddleCenter);
            Object.Destroy(label.GetComponent<Shadow>());
            return box;
        }

        // ---- 인터랙터가 매 프레임 부름
        public void SetPrompt(string key, string label)
        {
            bool on = !string.IsNullOrEmpty(label);
            promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, on ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            if (on)
            {
                keyText.text = key; promptText.text = label;
                keyBox.rectTransform.sizeDelta = new Vector2(Mathf.Max(26, 11 * key.Length + 12), 26);
                keyBox.rectTransform.anchoredPosition = new Vector2(-keyBox.rectTransform.sizeDelta.x * 0.5f + 4, 0);
            }
            dot.color = new Color(on ? Phosphor.r : 1f, on ? Phosphor.g : 1f, on ? Phosphor.b : 1f, on ? 0.95f : 0.5f);
            dot.rectTransform.sizeDelta = on ? new Vector2(7, 7) : new Vector2(4, 4);
        }

        public void SetCrosshair(bool visible) { dot.enabled = visible; }
        /// <summary>조작 키 안내. 형식 "ESC 나가기|ENTER 입력" (키 한 단어 + 동사 하나). 빈 문자열이면 사라짐.</summary>
        public void SetHint(string s)
        {
            s ??= "";
            if (s.Length > 0 && s != keysShown)
            {
                foreach (var g in keyItems) Destroy(g);
                keyItems.Clear();
                foreach (var part in s.Split('|'))
                {
                    var t = part.Trim(); if (t.Length == 0) continue;
                    int sp = t.IndexOf(' ');
                    string k = sp > 0 ? t.Substring(0, sp) : t, l = sp > 0 ? t.Substring(sp + 1).Trim() : "";
                    var item = new GameObject("Key", typeof(RectTransform)); item.transform.SetParent(keysRow, false);
                    var ir = (RectTransform)item.transform;
                    var cap = Keycap(ir, k, out _); float cw = cap.rectTransform.sizeDelta.x;
                    cap.rectTransform.anchorMin = cap.rectTransform.anchorMax = new Vector2(0, 0.5f); cap.rectTransform.anchoredPosition = new Vector2(cw * 0.5f, 0);
                    var lt = Txt(ir, l, 17, new Color(Soft.r, Soft.g, Soft.b, 0.8f), TextAnchor.MiddleLeft);
                    lt.rectTransform.offsetMin = new Vector2(cw + 8, 0);
                    ir.sizeDelta = new Vector2(cw + 8 + lt.preferredWidth, 28);
                    keyItems.Add(item);
                }
            }
            if (s.Length > 0) keysShown = s;
            keysTarget = s.Length > 0 ? 1f : 0f;
        }
        float keysTarget;

        /// <summary>상태 표시 (왼쪽 아래 작은 붉은 글자, 천천히 깜빡임). 예: "무전 불가". 빈 문자열이면 사라짐.</summary>
        public void SetStatus(string s) { statusText.text = s ?? ""; }

        public void Flash(string message, float seconds = 2.5f) { flashText.text = message; flashUntil = Time.unscaledTime + seconds; }

        void Update()
        {
            flashGroup.alpha = Mathf.MoveTowards(flashGroup.alpha, Time.unscaledTime < flashUntil ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            keysGroup.alpha = Mathf.MoveTowards(keysGroup.alpha, keysTarget, Time.unscaledDeltaTime * 4f);
            var c = statusText.color; c.a = statusText.text.Length > 0 ? 0.55f + 0.35f * Mathf.Sin(Time.unscaledTime * 2.4f) : 0f; statusText.color = c;
        }

        // ---- 전체 화면 (타이틀, 엔딩)
        public void ShowCard(string title, string sub, string body, float bgAlpha = 1f)
        {
            var skin = HoustonUISkin.Load();
            Sprite art = null;
            bool pilotLost = title == "PILOT SIGNAL LOST";
            bool ending = title == "SIGNAL LOST" || title == "CONTROL SIGNAL LOST" || pilotLost;
            if (skin) art = title == "HOUSTON" ? skin.logo : pilotLost ? skin.GetLabel("End_ShipLost") : ending ? skin.GetLabel("End_SignalLost") : null;
            titleImage.enabled = art; titleImage.sprite = art;
            titleText.text = art ? "" : title;
            subText.text = art && ending ? "" : art ? System.Text.RegularExpressions.Regex.Replace(sub, @"^0명 탑승 중\s*·\s*", "") : sub;   // 로고·엔딩 이미지에 이미 들어 있는 글은 빼기
            Band(subText.rectTransform, art ? 0.34f : 0.44f, art ? 0.41f : 0.52f);
            bodyText.text = body;
            screenArt.enabled = skin && skin.keyArt;
            if (screenArt.enabled) { screenArt.texture = skin.keyArt; screenArt.color = ending ? new Color(0.45f, 0.16f, 0.14f) : new Color(0.55f, 0.6f, 0.58f); }
            screenBg.color = new Color(0, 0, 0, screenArt.enabled ? bgAlpha * 0.35f : bgAlpha);
            screenGroup.alpha = 1f;
        }

        public void SetCardAlpha(float a) { screenGroup.alpha = a; }
        public float CardAlpha => screenGroup.alpha;
    }
}
