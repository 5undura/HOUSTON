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
        Image dot, keyBox; Text keyText, promptText, hintText, flashText;
        CanvasGroup promptGroup, flashGroup, screenGroup;
        Image screenBg, titleImage; RawImage screenArt; Text titleText, subText, bodyText;
        float flashUntil;

        void Awake()
        {
            Instance = this;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = new GameObject("P2_HUD", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            canvas.transform.SetParent(transform, false);
            var sc = canvas.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1280, 720); sc.matchWidthOrHeight = 0.5f;
            root = (RectTransform)canvas.transform;

            dot = Img(root, new Color(1, 1, 1, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(4, 4), Vector2.zero);

            var pg = new GameObject("Prompt", typeof(RectTransform), typeof(CanvasGroup)); pg.transform.SetParent(root, false);
            promptGroup = pg.GetComponent<CanvasGroup>(); promptGroup.alpha = 0;
            var pr = (RectTransform)pg.transform; pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f); pr.anchoredPosition = new Vector2(0, -70); pr.sizeDelta = new Vector2(600, 40);
            keyBox = Img(pr, new Color(0, 0, 0, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(34, 34), new Vector2(-10, 0));
            Outline(keyBox.gameObject);
            keyText = Txt(keyBox.rectTransform, "E", 20, Phosphor, TextAnchor.MiddleCenter);
            promptText = Txt(pr, "", 20, Phosphor, TextAnchor.MiddleLeft);
            var ptr = promptText.rectTransform; ptr.anchorMin = new Vector2(0.5f, 0); ptr.anchorMax = new Vector2(1, 1); ptr.offsetMin = new Vector2(16, 0); ptr.offsetMax = Vector2.zero;
            keyBox.rectTransform.anchorMin = keyBox.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

            hintText = Txt(root, "", 17, new Color(Phosphor.r, Phosphor.g, Phosphor.b, 0.8f), TextAnchor.LowerLeft);
            var hr = hintText.rectTransform; hr.anchorMin = new Vector2(0, 0); hr.anchorMax = new Vector2(1, 0); hr.offsetMin = new Vector2(28, 22); hr.offsetMax = new Vector2(-28, 60);

            var fg = new GameObject("Flash", typeof(RectTransform), typeof(CanvasGroup)); fg.transform.SetParent(root, false);
            flashGroup = fg.GetComponent<CanvasGroup>(); flashGroup.alpha = 0;
            var fr = (RectTransform)fg.transform; fr.anchorMin = new Vector2(0, 0.25f); fr.anchorMax = new Vector2(1, 0.32f); fr.offsetMin = fr.offsetMax = Vector2.zero;
            flashText = Txt(fr, "", 22, new Color(1f, 0.92f, 0.85f), TextAnchor.MiddleCenter);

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

        static void Outline(GameObject g) { var o = g.AddComponent<Outline>(); o.effectColor = new Color(Phosphor.r, Phosphor.g, Phosphor.b, 0.7f); o.effectDistance = new Vector2(1.5f, 1.5f); }

        // ---- 인터랙터가 매 프레임 부름
        public void SetPrompt(string key, string label)
        {
            bool on = !string.IsNullOrEmpty(label);
            promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, on ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            if (on) { keyText.text = key; promptText.text = label; }
            dot.color = new Color(on ? Phosphor.r : 1f, on ? Phosphor.g : 1f, on ? Phosphor.b : 1f, on ? 0.95f : 0.5f);
            dot.rectTransform.sizeDelta = on ? new Vector2(7, 7) : new Vector2(4, 4);
        }

        public void SetCrosshair(bool visible) { dot.enabled = visible; }
        public void SetHint(string s) { hintText.text = s ?? ""; }

        public void Flash(string message, float seconds = 2.5f) { flashText.text = message; flashUntil = Time.unscaledTime + seconds; }

        void Update()
        {
            flashGroup.alpha = Mathf.MoveTowards(flashGroup.alpha, Time.unscaledTime < flashUntil ? 1f : 0f, Time.unscaledDeltaTime * 3f);
        }

        // ---- 전체 화면 (타이틀, 엔딩)
        public void ShowCard(string title, string sub, string body, float bgAlpha = 1f)
        {
            var skin = HoustonUISkin.Load();
            Sprite art = null;
            bool ending = title == "SIGNAL LOST";
            if (skin) art = title == "HOUSTON" ? skin.logo : ending ? skin.GetLabel("End_SignalLost") : null;
            titleImage.enabled = art; titleImage.sprite = art;
            titleText.text = art ? "" : title;
            subText.text = art && ending ? "" : art ? sub.Replace("0명 탑승 중 · ", "") : sub;   // 로고·엔딩 이미지에 이미 들어 있는 글은 빼기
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
