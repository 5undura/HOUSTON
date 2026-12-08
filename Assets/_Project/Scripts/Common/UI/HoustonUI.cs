using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Houston
{
    /// <summary>메뉴 UI를 코드로 만드는 도우미. 녹색 CRT 톤으로 통일 (P2 HUD와 같은 색).</summary>
    public static class HoustonUI
    {
        public static readonly Color Phosphor = new Color(0.62f, 1f, 0.7f, 1f);
        public static readonly Color PhosphorDim = new Color(0.62f, 1f, 0.7f, 0.55f);
        public static readonly Color Panel = new Color(0.02f, 0.06f, 0.04f, 0.88f);
        static Font font;
        public static Font Font => font ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static void EnsureEventSystem()
        {
            if (EventSystem.current) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));   // 씬마다 하나 (다음 씬으로 안 넘어감)
        }

        public static Canvas Canvas(string name, int order, Transform parent = null)
        {
            var c = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            if (parent) c.transform.SetParent(parent, false);
            c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var s = c.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1280, 720); s.matchWidthOrHeight = 0.5f;
            return c;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offMin, Vector2 offMax)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = anchorMin; r.anchorMax = anchorMax; r.offsetMin = offMin; r.offsetMax = offMax;
            return r;
        }

        public static Image Fill(Transform parent, Color c)
        {
            var r = Rect(parent, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = true;
            return i;
        }

        public static Text Label(Transform parent, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter)
        {
            var t = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent, false);
            t.font = Font; t.fontSize = size; t.color = c; t.alignment = a; t.text = s; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        /// <summary>글씨 그림(스킨 labelKey)이 있으면 그림으로, 없으면 글자로.</summary>
        public static Graphic LabelOrImage(Transform parent, string text, string labelKey, int fontSize, Color color, TextAnchor align, float height)
        {
            var skin = HoustonUISkin.Load();
            var sp = skin ? skin.GetLabel(labelKey) : null;
            if (!sp) return Label(parent, text, fontSize, color, align);
            var img = new GameObject("Label", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false); img.sprite = sp; img.raycastTarget = false; img.preserveAspect = true;
            var r = img.rectTransform;
            float w = height * sp.rect.width / sp.rect.height;
            var pivotX = align == TextAnchor.MiddleLeft ? 0f : 0.5f;
            r.anchorMin = r.anchorMax = new Vector2(pivotX, 0.5f); r.pivot = new Vector2(pivotX, 0.5f);
            r.sizeDelta = new Vector2(w, height); r.anchoredPosition = Vector2.zero;
            return img;
        }

        /// <summary>테두리 버튼 (스킨의 9분할 테두리, 마우스를 올리면 밝은 테두리로 바뀜).</summary>
        public static Button Button(Transform parent, string text, Vector2 pos, Vector2 size, int fontSize, UnityEngine.Events.UnityAction onClick, string labelKey = null)
        {
            var skin = HoustonUISkin.Load();
            var r = new GameObject("Button_" + text, typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = size;
            var img = r.GetComponent<Image>();
            var b = r.GetComponent<Button>();
            if (skin && skin.buttonFrame)
            {
                img.sprite = skin.buttonFrame; img.type = Image.Type.Sliced; img.color = Color.white;
                b.transition = Selectable.Transition.SpriteSwap;
                var ss = b.spriteState; ss.highlightedSprite = skin.buttonFrameHover; ss.pressedSprite = skin.buttonFrameHover; ss.selectedSprite = skin.buttonFrame; b.spriteState = ss;
            }
            else
            {
                img.color = new Color(0.03f, 0.1f, 0.06f, 0.9f);
                var o = r.gameObject.AddComponent<Outline>(); o.effectColor = PhosphorDim; o.effectDistance = new Vector2(2, 2);
            }
            LabelOrImage(r, text, labelKey, fontSize, Phosphor, TextAnchor.MiddleCenter, size.y * 0.62f);
            if (onClick != null) b.onClick.AddListener(onClick);
            b.onClick.AddListener(() => Houston.P2.P2Sfx.Play(Houston.P2.P2Sfx.Kind.Enter, 0.5f));
            return b;
        }

        public static Slider Slider(Transform parent, string label, Vector2 pos, float min, float max, float value, UnityEngine.Events.UnityAction<float> onChange, string labelKey = null)
        {
            var row = new GameObject("Slider_" + label, typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(parent, false); row.anchorMin = row.anchorMax = new Vector2(0.5f, 0.5f); row.anchoredPosition = pos; row.sizeDelta = new Vector2(520, 36);
            var lab = LabelOrImage(row, label, labelKey, 20, Phosphor, TextAnchor.MiddleLeft, 24); if (lab is Text lt) lt.rectTransform.offsetMax = new Vector2(-300, 0);
            var track = Rect(row, "Track", new Vector2(0.45f, 0.4f), new Vector2(1f, 0.6f), Vector2.zero, Vector2.zero);
            track.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.25f, 0.15f, 1f);
            var fillArea = Rect(track, "FillArea", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var fill = Rect(fillArea, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); fill.gameObject.AddComponent<Image>().color = PhosphorDim;
            var handleArea = Rect(track, "HandleArea", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var handle = Rect(handleArea, "Handle", new Vector2(0, 0), new Vector2(0, 1), new Vector2(-8, -10), new Vector2(8, 10));
            handle.gameObject.AddComponent<Image>().color = Phosphor;
            var s = track.gameObject.AddComponent<Slider>();
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = handle.GetComponent<Image>();
            s.minValue = min; s.maxValue = max; s.value = value;
            if (onChange != null) s.onValueChanged.AddListener(onChange);
            return s;
        }

        public static Toggle Toggle(Transform parent, string label, Vector2 pos, bool value, UnityEngine.Events.UnityAction<bool> onChange, string labelKey = null)
        {
            var row = new GameObject("Toggle_" + label, typeof(RectTransform), typeof(Toggle)).GetComponent<RectTransform>();
            row.SetParent(parent, false); row.anchorMin = row.anchorMax = new Vector2(0.5f, 0.5f); row.anchoredPosition = pos; row.sizeDelta = new Vector2(520, 36);
            var lab = LabelOrImage(row, label, labelKey, 20, Phosphor, TextAnchor.MiddleLeft, 24); if (lab is Text lt) lt.rectTransform.offsetMax = new Vector2(-60, 0);
            var box = Rect(row, "Box", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-34, -14), new Vector2(-6, 14));
            var bi = box.gameObject.AddComponent<Image>(); bi.color = new Color(0.03f, 0.1f, 0.06f, 1f);
            var o = box.gameObject.AddComponent<Outline>(); o.effectColor = PhosphorDim; o.effectDistance = new Vector2(2, 2);
            var check = Rect(box, "Check", Vector2.zero, Vector2.one, new Vector2(6, 6), new Vector2(-6, -6));
            var ci = check.gameObject.AddComponent<Image>(); ci.color = Phosphor;
            var t = row.GetComponent<Toggle>(); t.targetGraphic = bi; t.graphic = ci; t.isOn = value;
            if (onChange != null) t.onValueChanged.AddListener(onChange);
            return t;
        }
    }
}
