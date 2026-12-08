using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston
{
    /// <summary>
    /// 시작 화면 (Boot 씬): HOUSTON 타이틀 → P1 조종사 / P2 관제사 선택 → 해당 씬. 숫자 1·2 키도 된다.
    /// 기획서: 시작할 때 A/B 플레이어 선택, 두 사람은 서로 화면을 보면 안 된다.
    /// </summary>
    public sealed class HoustonBoot : MonoBehaviour
    {
        public string p1Scene = "P1_Cockpit";
        public string p2Scene = "P2_ControlRoom";
        RawImage stars; Texture2D starTex; Color32[] px; Vector2[] starPos; float[] starSpeed;
        CanvasGroup group; bool leaving;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Time.timeScale = 1f;
            HoustonUI.EnsureEventSystem();
            HoustonSettings.Apply();
            var c = HoustonUI.Canvas("Boot_UI", 10).transform;
            HoustonUI.Fill(c, Color.black);
            BuildStars(c);
            group = c.gameObject.AddComponent<CanvasGroup>();

            var title = HoustonUI.Label(c, "HOUSTON", 120, HoustonUI.Phosphor);
            Band(title.rectTransform, 0.62f, 0.82f);
            var sub = HoustonUI.Label(c, "0명 탑승 중", 26, new Color(0.75f, 0.9f, 0.8f));
            Band(sub.rectTransform, 0.55f, 0.61f);

            HoustonUI.Button(c, "P1   조종사  ·  우주선", new Vector2(-190, -40), new Vector2(340, 70), 24, () => Go(p1Scene));
            HoustonUI.Button(c, "P2   관제사  ·  지구 관제실", new Vector2(190, -40), new Vector2(340, 70), 24, () => Go(p2Scene));
            var note = HoustonUI.Label(c, "두 사람은 서로의 화면을 보지 말고, 말로만 소통하세요.", 18, HoustonUI.PhosphorDim);
            Band(note.rectTransform, 0.26f, 0.31f);
            HoustonUI.Button(c, "종료", new Vector2(0, -250), new Vector2(160, 44), 20, Quit);
            var ver = HoustonUI.Label(c, "게임엔진Ⅰ 03분반  ·  HOUSTON 팀", 14, new Color(0.5f, 0.7f, 0.55f, 0.6f), TextAnchor.LowerRight);
            ver.rectTransform.offsetMin = new Vector2(0, 16); ver.rectTransform.offsetMax = new Vector2(-20, 0);
        }

        static void Band(RectTransform r, float y0, float y1) { r.anchorMin = new Vector2(0, y0); r.anchorMax = new Vector2(1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }

        void BuildStars(Transform c)
        {
            starTex = new Texture2D(320, 180, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            px = new Color32[320 * 180];
            var rng = new System.Random(2071);
            starPos = new Vector2[120]; starSpeed = new float[120];
            for (int i = 0; i < starPos.Length; i++) { starPos[i] = new Vector2(rng.Next(320), rng.Next(180)); starSpeed[i] = 1f + (float)rng.NextDouble() * 6f; }
            stars = new GameObject("Stars", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            stars.transform.SetParent(c, false); stars.texture = starTex; stars.raycastTarget = false;
            var r = stars.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        void Update()
        {
            if (starTex)
            {
                System.Array.Clear(px, 0, px.Length);
                for (int i = 0; i < starPos.Length; i++)
                {
                    starPos[i].x -= starSpeed[i] * Time.unscaledDeltaTime;
                    if (starPos[i].x < 0) starPos[i].x += 320;
                    byte v = (byte)(60 + starSpeed[i] * 25);
                    px[(int)starPos[i].y * 320 + (int)starPos[i].x] = new Color32(v, v, (byte)Mathf.Min(255, v + 30), 255);
                }
                starTex.SetPixels32(px); starTex.Apply();
            }
            var kb = Keyboard.current;
            if (kb != null && !leaving)
            {
                if (kb.digit1Key.wasPressedThisFrame) Go(p1Scene);
                else if (kb.digit2Key.wasPressedThisFrame) Go(p2Scene);
            }
        }

        void Go(string scene)
        {
            if (leaving) return;
            leaving = true;
            StartCoroutine(FadeAndLoad(scene));
        }

        System.Collections.IEnumerator FadeAndLoad(string scene)
        {
            for (float a = 1f; a > 0f; a -= Time.unscaledDeltaTime / 0.8f) { group.alpha = a; yield return null; }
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
