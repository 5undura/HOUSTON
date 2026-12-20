using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// 엔딩 화면이 뜬 뒤 돌아갈 길을 준다: 비상 귀환부터 다시 / 처음부터 / 시작 화면으로.
    /// 엔딩 화면 자체는 P1WorldScreens가 그리고, 여기서는 그 위에 버튼만 얹는다.
    /// Test_AYeon에서는 충돌한 구간에 따라 재시작 지점을 표시한다.
    /// </summary>
    public sealed class P1EndingMenu : MonoBehaviour
    {
        const float Delay = 2.5f;   // 엔딩 글자가 다 나온 다음

        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        static readonly FieldInfo ShownEnding = typeof(P1WorldScreens).GetField("shownEnding", Hidden);
        static readonly FieldInfo Loads = typeof(P1MissionState).GetField("loads", Hidden);

        P1Mission mission;
        CanvasGroup group;
        GameObject retry;
        P1Stage last;
        readonly int[] startLoads = new int[4];
        float since;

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
            var mission = FindAnyObjectByType<P1Mission>();
            if (!mission || !FindAnyObjectByType<P1BasicControls>() || mission.GetComponent<P1EndingMenu>()) return;
            mission.gameObject.AddComponent<P1EndingMenu>().mission = mission;
        }

        void Update()
        {
            var s = mission ? mission.State : null;
            if (s == null) return;
            if (s.Ending == P1Ending.None)
            {
                // 귀환이 시작될 때의 부하를 기억해 두었다가 다시 할 때 쓴다
                if (s.Stage == P1Stage.Emergency && last != P1Stage.Emergency) for (int i = 0; i < 4; i++) startLoads[i] = s.Slider(i);
                last = s.Stage;
                since = 0f;
                if (group && group.gameObject.activeSelf) group.gameObject.SetActive(false);
                return;
            }
            if (s.Ending == P1Ending.Returned)
            {
                var home = GetComponent<P1Homecoming>();
                if (!home || !home.EndingComplete) return;
            }
            since += Time.deltaTime;
            if (since < Delay) return;
            if (!group) Build();
            if (!group.gameObject.activeSelf)
            {
                group.alpha = 0f;
                if (s.AYeon)
                    retry.transform.Find("Label").GetComponent<TMP_Text>().text =
                        s.CanRetryImpact ? s.ImpactRetryLabel : "비상 귀환부터 다시";
                retry.SetActive(CanRetry(s));
                group.gameObject.SetActive(true);
            }
            group.alpha = Mathf.MoveTowards(group.alpha, 1f, Time.unscaledDeltaTime * 2f);
            group.interactable = group.alpha > 0.5f;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        // 확정안: 비상 귀환(SEQ08) 중 실패하면 F-5에서 다시. 예전 전력 퍼즐(Emergency)도 그대로 지원
        bool CanRetry(P1MissionState s) => (s.CanRetryImpact || last == P1Stage.Emergency || last == P1Stage.EmergencyRoute) &&
            s.Ending != P1Ending.Returned && ShownEnding != null && Loads != null;

        void Build()
        {
            HoustonUI.EnsureEventSystem();
            var canvas = HoustonUI.Canvas("P1_EndingMenu", 50, transform);   // 엔딩(5) 위, 일시정지(200) 아래
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            var row = HoustonUI.Rect(canvas.transform, "Buttons", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460f, -250f), new Vector2(460f, -190f));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 24f; layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false; layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            retry = Button(row, "비상 귀환부터 다시", Retry);
            Button(row, "처음부터", RestartScene);
            Button(row, "시작 화면으로", () => SceneManager.LoadScene("Boot"));
            canvas.gameObject.SetActive(false);
        }

        static GameObject Button(Transform parent, string text, UnityAction action)
        {
            var b = HoustonUI.Button(parent, "", Vector2.zero, new Vector2(280f, 54f), 22, action);
            b.name = "Button_" + text;
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(b.transform, false);
            var r = label.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var font = P1KoreanScreens.KoreanFont();
            if (font) label.font = font;
            label.text = text; label.fontSize = 24f; label.color = HoustonUI.Phosphor;
            label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
            return b.gameObject;
        }

        void RestartScene()
        {
            var scene = mission.gameObject.scene;
#if UNITY_EDITOR
            // 테스트 씬은 빌드 목록에 없어도 에디터에서 처음부터 실행할 수 있다.
            if (mission.State.AYeon && !Application.CanStreamedLevelBeLoaded(scene.path))
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    scene.path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(scene.name);
        }

        void Retry()
        {
            var s = mission.State;
            if (s.CanRetryImpact || last == P1Stage.EmergencyRoute)
            {
                if (s.CanRetryImpact)
                {
                    s.RetryImpact();
                    last = s.Stage;
                    since = 0f;
                    group.gameObject.SetActive(false);
                    var pilot = Camera.main ? Camera.main.GetComponent<P1BasicControls>() : null;
                    if (pilot) pilot.FocusAimedPanel();
                }
                else s.RetryEmergencyRoute();
                foreach (var w in FindObjectsByType<P1WorldScreens>(FindObjectsInactive.Include)) ShownEnding.SetValue(w, P1Ending.None);
                mission.CheckStatus();
                return;
            }
            var loads = (int[])Loads.GetValue(s);
            for (int i = 0; i < 4; i++) loads[i] = startLoads[i];
            Set(s, nameof(s.Overloads), 0);
            Set(s, nameof(s.Committed), false);
            Set(s, nameof(s.SyncArmed), false);
            Set(s, nameof(s.ErrorRead), false);
            Set(s, nameof(s.Message), "RETURN BURN ACTIVE - READ POWER FAULT");
            Set(s, nameof(s.Ending), P1Ending.None);
            Set(s, nameof(s.Stage), P1Stage.Emergency);
            foreach (var w in FindObjectsByType<P1WorldScreens>(FindObjectsInactive.Include)) ShownEnding.SetValue(w, P1Ending.None);
            last = P1Stage.Emergency;
            mission.CheckStatus();   // 화면 새로 고침
        }

        static void Set(P1MissionState s, string property, object value) =>
            typeof(P1MissionState).GetProperty(property, Hidden).GetSetMethod(true).Invoke(s, new[] { value });
    }
}
