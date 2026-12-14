using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// 시작 화면(Boot)에서 P1을 고르면 조종실 앞에 제목 화면을 한 번 보여 주고, 클릭(Enter·Space)하면 시작한다.
    /// P2 제목 화면(P2GameFlow·P2Hud)과 같은 그림·배치로 맞췄다.
    /// 다시 하기나 에디터에서 P1 씬을 바로 실행할 때는 나오지 않는다. 씬 파일은 그대로 두고 실행 중에만 붙는다.
    /// </summary>
    public sealed class P1TitleCard : MonoBehaviour
    {
        const string Boot = "Boot";
        const float FadeSeconds = 1.6f;   // P2와 같은 빠르기

        static readonly FieldInfo HintTimer = typeof(P1WorldScreens).GetField("hintTimer", BindingFlags.NonPublic | BindingFlags.Instance);
        static string last = "";

        CanvasGroup group;
        HoustonPauseMenu menu;
        Func<bool> canOpen;
        P1WorldScreens screens;
        bool leaving;
        P1BasicControls controls;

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
            last = SceneManager.GetActiveScene().name;
        }

        static void OnLoaded(Scene s, LoadSceneMode m)
        {
            bool fromBoot = last == Boot;
            last = s.name;
            if (!fromBoot || !FindAnyObjectByType<P1BasicControls>()) return;
            var go = new GameObject("P1_TitleCard");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<P1TitleCard>();
        }

        void Awake()
        {
            controls = FindAnyObjectByType<P1BasicControls>();
            if (controls) controls.enabled = false;
            HoustonUI.EnsureEventSystem();
            var c = HoustonUI.Canvas("Title_UI", 150, transform).transform;   // 안내·엔딩 위, 일시정지(200) 아래
            group = c.gameObject.AddComponent<CanvasGroup>();
            HoustonUI.Fill(c, Color.black);   // 뒤에 있는 버튼이 눌리지 않게 클릭도 막는다
            var skin = HoustonUISkin.Load();
            if (skin && skin.keyArt)
            {
                var art = new GameObject("Art", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)).GetComponent<RawImage>();
                art.transform.SetParent(c, false); art.raycastTarget = false;
                art.texture = skin.keyArt; art.color = new Color(0.55f, 0.6f, 0.58f);
                var fit = art.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
            }
            var logo = Band(c, "Logo", 0.42f, 0.8f, 120f);
            if (skin && skin.logo)
            {
                var i = logo.gameObject.AddComponent<Image>();
                i.sprite = skin.logo; i.preserveAspect = true; i.raycastTarget = false;
            }
            else HoustonUI.Label(logo, "HOUSTON", 96, HoustonUI.Phosphor);
            HoustonUI.Label(Band(c, "Sub", 0.34f, 0.41f, 0f), "HOUSTON 조종실", 22, new Color(0.7f, 0.85f, 0.75f));
            HoustonUI.Label(Band(c, "Prompt", 0.18f, 0.36f, 0f), "클릭해서 시작", 20, HoustonUI.Phosphor);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        static RectTransform Band(Transform c, string name, float y0, float y1, float side) =>
            HoustonUI.Rect(c, name, new Vector2(0f, y0), new Vector2(1f, y1), new Vector2(side, 0f), new Vector2(-side, 0f));

        /// <summary>제목 화면을 걷고 시작한다. 텍스트 인트로(HoustonIntro)가 끝날 때도 부른다.</summary>
        public void Begin()
        {
            if (leaving) return;
            leaving = true;
            if (menu) menu.CanOpen = canOpen;
        }

        void Update()
        {
            // 제목 화면에서는 ESC 메뉴를 열지 않는다
            if (!menu && !leaving)
            {
                menu = FindAnyObjectByType<HoustonPauseMenu>();
                if (menu) { canOpen = menu.CanOpen; menu.CanOpen = () => false; }
            }
            if (!leaving)
            {
                // 조작 안내 줄이 제목 화면 뒤에서 먼저 사라지지 않게 시간을 붙잡아 둔다
                if (!screens) screens = FindAnyObjectByType<P1WorldScreens>();
                if (screens && HintTimer != null) HintTimer.SetValue(screens, 14f);

                var mouse = Mouse.current; var kb = Keyboard.current;
                if ((mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                    (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)))
                {
                    Houston.P2.P2Sfx.Play(Houston.P2.P2Sfx.Kind.Enter, 0.5f);
                    Begin();
                }
                return;
            }
            group.alpha -= Time.unscaledDeltaTime / FadeSeconds;
            if (group.alpha < 0.5f) group.blocksRaycasts = false;
            if (group.alpha <= 0f)
            {
                if (controls) controls.enabled = true;
                Destroy(gameObject);
            }
        }
    }
}
