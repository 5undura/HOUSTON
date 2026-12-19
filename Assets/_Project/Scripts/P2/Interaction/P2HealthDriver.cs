using UnityEngine;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// P2 체력(감염도) 진행. 노션: 보이지 않는 체력 바, 일정 시간·움직임을 넘기면 화면이 붉어짐 → 약 또는 수면(회복 캡슐),
    /// 악화되면 말을 할 수 없음(안내 문구), 무시하면 기절 후 사망.
    /// 감염도 자체는 기존 P2InfectionStatus(0~100)를 그대로 쓰고, 증상 연출은 기존 P2CameraEffects가 맡는다.
    /// 수치는 구현설계 문서 3-2 제안값 (분당). 플레이 테스트 후 인스펙터에서 조정.
    /// </summary>
    public sealed class P2HealthDriver : MonoBehaviour
    {
        public P2InfectionStatus infection;
        public P2FirstPersonController controller;
        public P2Interactor interactor;

        [Header("P2 통합")]
        [Tooltip("기존 감염 진행/카메라/쓰러짐을 그대로 둡니다. 약과 엔딩 이벤트만 연결.")]
        public bool bridgeOnly = false;

        [Header("감염도 변화 (분당)")]
        public float startInfection = 20f;
        public float idlePerMin = 0.5f;
        public float walkingPerMin = 1.0f;
        public float workingPerMin = 4f;
        public float restingPerMin = -30f;
        [Header("약")]
        public float medicineAmount = 30f;

        [Header("단계")]
        public float redFrom = 50f;
        public float muteFrom = 80f;
        public float collapseAt = 100f;

        public bool Resting { get; set; }
        P2InfectionProgression teamProgression; bool teamSearched;
        P2InfectionCollapse teamCollapse;   // 정훈 님 쓰러짐·기어가기·3회째 사망 (있으면 쓰러짐 판정은 그쪽이 함)
        public bool Collapsed { get; private set; }
        public event System.Action OnCollapsed;

        Image red, dark;
        Text notice;
        float pending;

        void Reset()
        {
            infection = GetComponent<P2InfectionStatus>();
            controller = GetComponent<P2FirstPersonController>();
            interactor = GetComponent<P2Interactor>();
        }

        void Start()
        {
            if (bridgeOnly)
            {
                ConnectExistingCollapse();
                return;
            }
            if (infection) infection.SetInfection(startInfection);
            BuildOverlay();
        }

        void BuildOverlay()
        {
            var canvas = new GameObject("P2_HealthOverlay", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            canvas.transform.SetParent(transform, false);
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1280, 720);
            red = Full(canvas.transform, new Color(0.55f, 0f, 0f, 0f));
            dark = Full(canvas.transform, new Color(0f, 0f, 0f, 0f));
            notice = new GameObject("Notice", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            notice.transform.SetParent(canvas.transform, false);
            notice.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            notice.fontSize = 26; notice.alignment = TextAnchor.MiddleCenter; notice.color = new Color(1f, 0.85f, 0.8f, 0.95f);
            notice.raycastTarget = false;
            var rt = notice.rectTransform; rt.anchorMin = new Vector2(0, 0.12f); rt.anchorMax = new Vector2(1, 0.22f); rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static Image Full(Transform parent, Color c)
        {
            var img = new GameObject("Tint", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.color = c; img.raycastTarget = false;
            var rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return img;
        }

        private void ConnectExistingCollapse()
        {
            if (teamCollapse) return;
            teamCollapse = GetComponent<P2InfectionCollapse>();
            if (!teamCollapse && infection)
                teamCollapse = infection.GetComponent<P2InfectionCollapse>();
            if (!teamCollapse) return;
            teamCollapse.onDeath ??= new UnityEngine.Events.UnityEvent();
            teamCollapse.onDeath.AddListener(Collapse);
        }

        public void TakeMedicine()
        {
            if (infection && !Collapsed)
                infection.SetInfection(Mathf.Clamp(infection.Level - Mathf.Max(0f, medicineAmount), 0f, 100f));
        }

        void Update()
        {
            if (!infection || Collapsed) return;
            if (bridgeOnly)
            {
                ConnectExistingCollapse();
                if (P2Hud.Instance)
                    P2Hud.Instance.SetStatus(infection.Level >= muteFrom ? "● 무전 불가" : "");
                return;
            }
            // 팀원 감염 진행(P2InfectionProgression)이 켜져 있으면 감염 증가는 그쪽에 맡긴다 (두 번 오르지 않게).
            // 휴식 회복·약·붉은 화면·쓰러짐은 그대로 여기서
            if (!teamSearched)
            {
                // 2026-12-12 플레이 테스트: 팀원 컴포넌트가 다른 오브젝트에 있어 못 찾음 → 감염이 2배로 오름
                teamProgression = GetComponent<P2InfectionProgression>();
                if (!teamProgression && infection) teamProgression = infection.GetComponent<P2InfectionProgression>();
                if (!teamProgression) teamProgression = FindFirstObjectByType<P2InfectionProgression>();
                // 12/13 겹침 정리: 정훈 님 P2InfectionCollapse가 붙어 있으면 100 도달 즉시 쓰러뜨리지 않고
                // 그쪽 연출(100에서 버티면 쓰러짐 → 회복, 정해진 횟수째 사망)이 끝나 onDeath가 올 때 엔딩으로 넘긴다
                teamCollapse = GetComponent<P2InfectionCollapse>();
                if (!teamCollapse && infection) teamCollapse = infection.GetComponent<P2InfectionCollapse>();
                if (!teamCollapse) teamCollapse = FindFirstObjectByType<P2InfectionCollapse>();
                if (teamCollapse) { teamCollapse.onDeath ??= new UnityEngine.Events.UnityEvent(); teamCollapse.onDeath.AddListener(Collapse); }
                teamSearched = true;
            }
            if (!teamCollapse)   // 나중에 붙는 경우도 있어 가볍게 다시 찾는다 (자기·감염 오브젝트만)
            {
                teamCollapse = GetComponent<P2InfectionCollapse>();
                if (!teamCollapse && infection) teamCollapse = infection.GetComponent<P2InfectionCollapse>();
                if (teamCollapse) { teamCollapse.onDeath ??= new UnityEngine.Events.UnityEvent(); teamCollapse.onDeath.AddListener(Collapse); }
            }
            bool teamGrows = teamProgression && teamProgression.isActiveAndEnabled && teamProgression.enableGrowth;
            float rate = teamGrows ? (Resting ? restingPerMin : 0f) : Resting ? restingPerMin
                       : interactor && interactor.IsWorking ? workingPerMin
                       : controller && controller.IsWalking ? walkingPerMin : idlePerMin;
            // P2InfectionStatus는 아주 작은 변화를 버리므로 모았다가 0.25 단위로 넣는다 (구현설계 3-1)
            pending += rate / 60f * Time.deltaTime;
            if (Mathf.Abs(pending) >= 0.25f) { infection.AddInfection(pending); pending = 0f; }

            float lv = infection.Level;
            red.color = new Color(0.55f, 0f, 0f, Mathf.InverseLerp(redFrom, collapseAt, lv) * 0.38f);
            dark.color = new Color(0f, 0f, 0f, Resting ? 0.55f : 0f);
            // 2026-12-13 사용자: 문장 안내가 AI 말투·PPT 배치 같음 → 붉은 시야·숨소리로 알리고, 규칙(말 금지)만 작은 상태 표시로
            notice.text = "";
            if (P2Hud.Instance) P2Hud.Instance.SetStatus(lv >= muteFrom && !Resting ? "● 무전 불가" : "");

            if (lv >= collapseAt && !teamCollapse) Collapse();
        }

        void Collapse()
        {
            if (Collapsed) return;
            Collapsed = true;
            if (bridgeOnly)
            {
                // 기존 쓰러짐 시스템의 사망 연출은 건드리지 않는다.
                if (interactor) interactor.Locked = true;
                if (P2Hud.Instance) P2Hud.Instance.SetStatus("");
                OnCollapsed?.Invoke();
                return;
            }
            if (interactor) { interactor.Exit(); interactor.Locked = true; }
            if (controller) controller.SetInteractionMode(true);
            dark.color = Color.black;
            red.color = new Color(0, 0, 0, 0);
            notice.text = "";
            if (P2Hud.Instance) P2Hud.Instance.SetStatus("");
            OnCollapsed?.Invoke();
        }

        void OnDestroy()
        {
            if (teamCollapse && teamCollapse.onDeath != null)
                teamCollapse.onDeath.RemoveListener(Collapse);
        }
    }
}
