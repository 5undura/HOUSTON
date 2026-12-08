using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston
{
    /// <summary>
    /// ESC 일시정지 메뉴 (P1·P2 공용): 계속하기 / 볼륨 / 마우스 감도 / 화면 흔들림 줄이기 / 시작 화면으로 / 종료.
    /// 씬마다 CanOpen으로 "지금 열어도 되는지"(예: P2가 화면을 보는 중이면 ESC는 화면 나가기)를 정한다.
    /// </summary>
    public sealed class HoustonPauseMenu : MonoBehaviour
    {
        public static bool Paused { get; private set; }
        public static event Action<bool> PausedChanged;

        public Func<bool> CanOpen = () => true;
        public bool showMouseAndMotion = true;
        public string bootScene = "Boot";

        CanvasGroup group;
        CursorLockMode prevLock; bool prevVisible;

        public static HoustonPauseMenu Ensure(GameObject host)
        {
            var m = host.GetComponent<HoustonPauseMenu>();
            return m ? m : host.AddComponent<HoustonPauseMenu>();
        }

        void Start()
        {
            HoustonUI.EnsureEventSystem();
            var c = HoustonUI.Canvas("Pause_UI", 200, transform).transform;
            group = c.gameObject.AddComponent<CanvasGroup>();
            HoustonUI.Fill(c, new Color(0f, 0f, 0f, 0.78f));
            var title = HoustonUI.Label(c, "일시정지", 44, HoustonUI.Phosphor);
            title.rectTransform.anchorMin = new Vector2(0, 0.78f); title.rectTransform.anchorMax = new Vector2(1, 0.9f);
            float y = 120;
            HoustonUI.Slider(c, "볼륨", new Vector2(0, y), 0f, 1f, HoustonSettings.Volume, v => HoustonSettings.Volume = v); y -= 50;
            if (showMouseAndMotion)
            {
                HoustonUI.Slider(c, "마우스 감도", new Vector2(0, y), 0.25f, 2.5f, HoustonSettings.MouseScale, v => HoustonSettings.MouseScale = v); y -= 50;
                HoustonUI.Toggle(c, "화면 흔들림 줄이기", new Vector2(0, y), HoustonSettings.ReduceMotion, v => HoustonSettings.ReduceMotion = v); y -= 50;
            }
            y -= 20;
            HoustonUI.Button(c, "계속하기", new Vector2(0, y), new Vector2(300, 50), 22, () => SetPaused(false)); y -= 64;
            HoustonUI.Button(c, "시작 화면으로", new Vector2(0, y), new Vector2(300, 50), 22, ToBoot); y -= 64;
            HoustonUI.Button(c, "종료", new Vector2(0, y), new Vector2(300, 50), 22, Quit);
            Show(false);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            if (Paused) SetPaused(false);
            else if (CanOpen == null || CanOpen()) SetPaused(true);
        }

        public void SetPaused(bool p)
        {
            if (Paused == p) return;
            Paused = p;
            if (p) { prevLock = Cursor.lockState; prevVisible = Cursor.visible; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            else { Cursor.lockState = prevLock; Cursor.visible = prevVisible; }
            Time.timeScale = p ? 0f : 1f;
            Show(p);
            PausedChanged?.Invoke(p);
        }

        void Show(bool on)
        {
            if (!group) return;
            group.alpha = on ? 1f : 0f; group.interactable = on; group.blocksRaycasts = on;
        }

        void ToBoot()
        {
            SetPaused(false);
            if (Application.CanStreamedLevelBeLoaded(bootScene)) SceneManager.LoadScene(bootScene);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnDestroy()
        {
            if (Paused) { Paused = false; Time.timeScale = 1f; }
        }
    }
}
