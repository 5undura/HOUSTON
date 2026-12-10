using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston
{
    /// <summary>
    /// 시작 화면 (Boot 씬): 블렌더 키 아트 배경(천천히 다가옴) + HOUSTON 로고 + 역할 카드 두 장(P1 조종사 / P2 관제사) + 안내 + 종료.
    /// 숫자 1·2 키로도 고른다. 그래픽은 Resources/HoustonUISkin (build_keyart.py · build_title_ui.py).
    /// </summary>
    public sealed class HoustonBoot : MonoBehaviour
    {
        public string p1Scene = "P1_Cockpit";
        public string p2Scene = "P2_ControlRoom";

        RectTransform bg; CanvasGroup group, logoGroup, cardsGroup;
        Image logo;
        bool leaving;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Time.timeScale = 1f;
            HoustonUI.EnsureEventSystem();
            HoustonSettings.Apply();
            var skin = HoustonUISkin.Load();
            var c = HoustonUI.Canvas("Boot_UI", 10).transform;
            c.GetComponent<CanvasScaler>().matchWidthOrHeight = 1f; // 화면 비율이 달라도 로고·카드가 겹치지 않게 높이 기준
            group = c.gameObject.AddComponent<CanvasGroup>();
            HoustonUI.Fill(c, Color.black);

            // 배경 (화면을 꽉 채우게, 16:9 기준)
            var raw = new GameObject("KeyArt", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)).GetComponent<RawImage>();
            raw.transform.SetParent(c, false); raw.texture = skin ? skin.keyArt : null; raw.raycastTarget = false;
            var fit = raw.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
            bg = raw.rectTransform;
            // 아래쪽을 어둡게 (카드 글씨가 잘 보이게)
            var shade = new GameObject("Shade", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            shade.transform.SetParent(c, false); shade.texture = Gradient(); shade.raycastTarget = false;
            var sr = shade.rectTransform; sr.anchorMin = Vector2.zero; sr.anchorMax = new Vector2(1, 0.6f); sr.offsetMin = sr.offsetMax = Vector2.zero;

            // 로고
            var lr = HoustonUI.Rect(c, "Logo", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-440, -290), new Vector2(440, -60));
            logoGroup = lr.gameObject.AddComponent<CanvasGroup>(); logoGroup.alpha = 0;
            logo = lr.gameObject.AddComponent<Image>(); logo.sprite = skin ? skin.logo : null; logo.preserveAspect = true; logo.raycastTarget = false;

            // 역할 카드
            var cr = HoustonUI.Rect(c, "Cards", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-560, 100), new Vector2(560, 380));
            cardsGroup = cr.gameObject.AddComponent<CanvasGroup>(); cardsGroup.alpha = 0;
            Card(cr, new Vector2(-210, 0), skin ? skin.cardP1 : null, skin ? skin.cardP1Hover : null, () => Go(p1Scene));
            Card(cr, new Vector2(210, 0), skin ? skin.cardP2 : null, skin ? skin.cardP2Hover : null, () => Go(p2Scene));

            var nr = HoustonUI.Rect(c, "Note", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-400, 70), new Vector2(400, 96));
            HoustonUI.LabelOrImage(nr, "두 사람은 서로의 화면을 보지 말고, 목소리로만 소통하세요.", "Note", 16, HoustonUI.PhosphorDim, TextAnchor.MiddleCenter, 22).transform.SetParent(nr, false);
            var qb = HoustonUI.Button(c, "종료", Vector2.zero, new Vector2(130, 44), 18, Quit, "Quit");
            var qr = (RectTransform)qb.transform; qr.anchorMin = qr.anchorMax = new Vector2(1, 0); qr.anchoredPosition = new Vector2(-90, 40);

            StartCoroutine(Intro());
        }

        static Texture2D Gradient()
        {
            var t = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) t.SetPixel(0, y, new Color(0, 0, 0, Mathf.Lerp(0.85f, 0f, y / 63f)));
            t.Apply(); return t;
        }

        void Card(RectTransform parent, Vector2 pos, Sprite normal, Sprite hover, UnityEngine.Events.UnityAction onClick)
        {
            var r = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<RectTransform>();
            r.SetParent(parent, false); r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = new Vector2(400, 300);
            var img = r.GetComponent<Image>(); img.sprite = normal; img.preserveAspect = true;
            var b = r.GetComponent<Button>(); b.transition = Selectable.Transition.SpriteSwap;
            var ss = b.spriteState; ss.highlightedSprite = hover; ss.pressedSprite = hover; ss.selectedSprite = hover; b.spriteState = ss;
            b.onClick.AddListener(onClick);
            r.gameObject.AddComponent<HoverGrow>();
        }

        IEnumerator Intro()
        {
            P2.P2Sfx.Play(P2.P2Sfx.Kind.Focus, 0.6f);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 1.6f) { logoGroup.alpha = Flicker(t); yield return null; }
            logoGroup.alpha = 1f;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.8f) { cardsGroup.alpha = t; yield return null; }
            cardsGroup.alpha = 1f;
        }

        static float Flicker(float t) => Mathf.Clamp01(t * 1.3f) * (t < 0.6f && Mathf.Repeat(t * 23f, 1f) < 0.25f ? 0.35f : 1f);

        void Update()
        {
            if (bg) { float k = 1.02f + 0.04f * Mathf.Sin(Time.unscaledTime * 0.05f); bg.localScale = new Vector3(k, k, 1); }
            if (logo && logoGroup.alpha >= 1f && Random.value < 0.004f) StartCoroutine(Glitch());
            var kb = Keyboard.current;
            if (kb != null && !leaving)
            {
                if (kb.digit1Key.wasPressedThisFrame) Go(p1Scene);
                else if (kb.digit2Key.wasPressedThisFrame) Go(p2Scene);
            }
        }

        IEnumerator Glitch()
        {
            var r = logo.rectTransform; var p = r.anchoredPosition;
            logoGroup.alpha = 0.55f; r.anchoredPosition = p + new Vector2(Random.Range(-6f, 6f), 0);
            yield return new WaitForSecondsRealtime(0.06f);
            logoGroup.alpha = 1f; r.anchoredPosition = p;
        }

        void Go(string scene)
        {
            if (leaving) return;
            leaving = true;
            StartCoroutine(FadeAndLoad(scene));
        }

        IEnumerator FadeAndLoad(string scene)
        {
            for (float a = 1f; a > 0f; a -= Time.unscaledDeltaTime / 0.9f) { group.alpha = a; yield return null; }
            SceneManager.LoadScene(scene);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
