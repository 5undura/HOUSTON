using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Houston.P1
{
    /// <summary>
    /// [시험용] SEQ 08에서 경유지 02(E-4)에 도착한 뒤, REBOOT 전에 4번 패널 슬라이더로 전력을 맞추는 단계.
    /// 규칙은 관제실의 PR-20 수칙 종이와 같다.
    ///   - 합계가 20을 넘는 동안에는 어떤 장치도 올리지 않는다. 먼저 내린다
    ///   - ENG는 바꾸지 않는다
    ///   - 세 번 어기면 차단. 여기서는 엔딩 대신 시작 값으로 되돌린다
    /// 시작 LIFE 8 · NAV 8 · COMM 2 · ENG 6 (합계 24) → 정답 6 · 5 · 3 · 6 (합계 20)
    ///
    /// 다른 P1 스크립트와 달리 스스로 붙지 않는다. 이 컴포넌트를 넣어 둔 씬(Test_Wonwoo_Slider)에서만 동작한다.
    /// 슬라이더 조작과 규칙 판정은 예전 전력 퍼즐(P1Stage.Emergency) 코드를 그대로 쓰고, 풀리면 EmergencyRoute로 돌려놓는다.
    /// F8: 앞 단계를 건너뛰고 E-4에 막 도착한 상태로 만든다 (시험용).
    /// </summary>
    [DefaultExecutionOrder(32002)]   // P1LoadPanel(32001)이 4번 화면을 쓴 다음에 덮어쓴다
    public sealed class P1SliderPuzzle : MonoBehaviour
    {
        const int Limit = 20, MaxViolations = 3;
        const float HoldSeconds = 0.8f, NoticeSeconds = 5f;
        const string Warn = "<color=#FF6142>", End = "</color>";
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

        [Tooltip("시작 전력: LIFE, NAV, COMM, ENG")]
        [SerializeField] int[] startLoads = { 8, 8, 2, 6 };

        P1Mission mission;
        TMP_Text panel, pc, monitor;   // 4번 화면, 3번 PC, 그 위의 큰 화면
        bool active, solved;
        int violations;
        float readyFor, noticeUntil;
        string notice;

        void Start() => mission = FindAnyObjectByType<P1Mission>();

        void Update()
        {
            var s = mission ? mission.State : null;
            if (s == null || HoustonPauseMenu.Paused) return;
            var kb = Keyboard.current;
            if (kb != null && kb.f8Key.wasPressedThisFrame && s.Ending == P1Ending.None) { JumpToE4(s); return; }

            if (!s.Waypoint2Done) { solved = active = false; return; }   // 비상 귀환을 다시 하면 이 단계도 다시
            if (s.Stage == P1Stage.EmergencyRoute && !s.Rebooted && !s.Moving && !solved) { Begin(s); return; }
            active = s.Stage == P1Stage.Emergency;
            if (!active) return;

            if (s.Overloads > 0) Violate(s);
            if (s.Message == "COMMIT LOADS AND CONFIRM UPLINK") Say(s, "REBOOT DISABLED - FAULT PWR-07");   // 아직 REBOOT를 누를 수 없다

            var c = P1RepairControls.Active;
            readyFor = s.PowerReady && !(c && c.Dragging) ? readyFor + Time.deltaTime : 0f;
            if (readyFor >= HoldSeconds) Finish(s);
        }

        void Begin(P1MissionState s)
        {
            active = true;
            violations = 0; readyFor = 0f; noticeUntil = 0f;
            SetLoads(s);
            Set(s, nameof(s.Overloads), 0);
            Set(s, nameof(s.Committed), false);
            Set(s, nameof(s.SyncArmed), false);
            Set(s, nameof(s.ErrorRead), false);
            Set(s, nameof(s.Stage), P1Stage.Emergency);
            mission.CheckStatus();   // 화면 새로 고침
            P2.P2Sfx.Play(P2.P2Sfx.Kind.Error, 0.8f);
        }

        // 세 번째 위반이 엔딩으로 이어지지 않게 횟수는 여기서 따로 센다
        void Violate(P1MissionState s)
        {
            Set(s, nameof(s.Overloads), 0);
            violations++;
            notice = $"위반 {violations}/{MaxViolations} PR-20";
            if (violations >= MaxViolations)
            {
                violations = 0;
                SetLoads(s);
                notice = "차단! 처음부터";
            }
            noticeUntil = Time.unscaledTime + NoticeSeconds;
            mission.CheckStatus();
            P2.P2Sfx.Play(P2.P2Sfx.Kind.Error, 1f);
        }

        void Finish(P1MissionState s)
        {
            solved = true; active = false;
            Set(s, nameof(s.Committed), false);
            Set(s, nameof(s.SyncArmed), false);
            Set(s, nameof(s.ErrorRead), false);
            Set(s, nameof(s.Stage), P1Stage.EmergencyRoute);
            Say(s, "WAYPOINT 02 COMPLETE - REBOOT AVAILABLE");
            P2.P2Sfx.Play(P2.P2Sfx.Kind.Enter, 1f);
        }

        // ---------- 화면 ----------

        void LateUpdate()
        {
            var s = mission ? mission.State : null;
            if (s == null) return;
            bool done = solved && s.Stage == P1Stage.EmergencyRoute && !s.Rebooted;
            if (!active && !done) return;
            if (!panel) panel = Screen("P1_RepairPanel_01", "Screen_Power");
            if (!pc) pc = Screen("P1_SystemPC_01", "Screen_Error");
            if (!monitor) { var big = GameObject.Find("SystemMonitor/Canvas/Label"); monitor = big ? big.GetComponent<TMP_Text>() : null; }
            if (done) { Write(panel, "전력 정상 20/20\n\nREBOOT 가능"); return; }

            var c = P1RepairControls.Active;
            int Level(int i) => c ? c.Level(i) : s.Slider(i);
            string V(int i) => c && !c.Powered(i) ? "OFF" : Level(i).ToString();
            int total = Level(0) + Level(1) + Level(2) + Level(3);
            bool told = Time.unscaledTime < noticeUntil;
            // 왜 어긴 것인지는 알려 주지 않는다. PR-20 수칙은 관제만 볼 수 있다
            string state = told ? Warn + notice + End
                : total > Limit ? "REBOOT 잠김"
                : total < Limit ? "전력 부족"
                : s.PowerReady ? "확인 중..." : "최소 전력 미달";
            string sum = total > Limit ? $"합계 {total}/{Limit} 초과" : $"합계 {total}/{Limit}";
            Write(panel, $"1 LIFE {V(0)}  2 NAV {V(1)}\n3 COMM {V(2)}  4 ENG {V(3)}\n최소 6 · 5 · 3 · 6\n{sum}\n{state}");

            string head = s.Message.StartsWith("REBOOT DISABLED") ? "재부팅 불가" : total > Limit ? "전력 초과" : "전력 조정 중";
            string body = head + "\n수칙 PR-20\n4번 패널";
            Write(pc, body); Write(monitor, body);
        }

        static TMP_Text Screen(string model, string screen)
        {
            var t = GameObject.Find($"{model}/{screen}/WorldScreen_{screen}/Text");
            return t ? t.GetComponent<TMP_Text>() : null;
        }

        static void Write(TMP_Text t, string value)
        {
            if (t && t.text != value) t.text = value;
        }

        // ---------- 상태 바꾸기 (팀원 코드는 그대로 두고 실행 중 값만 바꾼다) ----------

        void SetLoads(P1MissionState s)
        {
            var loads = (int[])typeof(P1MissionState).GetField("loads", Any).GetValue(s);
            for (int i = 0; i < loads.Length; i++) loads[i] = startLoads[i];
        }

        void Say(P1MissionState s, string message)
        {
            Set(s, nameof(s.Message), message);
            mission.CheckStatus();
        }

        static void Set(P1MissionState s, string property, object value) =>
            typeof(P1MissionState).GetProperty(property, Any).GetSetMethod(true).Invoke(s, new[] { value });

        // 시험용: 배선과 정전을 끝낸 것으로 하고 경유지 02에 세운다
        void JumpToE4(P1MissionState s)
        {
            var type = typeof(P1MissionState);
            var wires = (int[])type.GetField("wires", Any).GetValue(s);
            var target = (int[])type.GetField("WireTarget", Any).GetValue(null);
            for (int i = 0; i < target.Length; i++) wires[i] = target[i];
            Set(s, nameof(s.PanelPowered), true);
            Set(s, nameof(s.Outage), false);
            s.RetryEmergencyRoute();
            type.GetMethod("SetSector", Any).Invoke(s, new object[] { 5, 4 });
            Set(s, nameof(s.Waypoint1Done), true);
            Set(s, nameof(s.Waypoint2Done), true);
            solved = false;
            Say(s, "WAYPOINT 02 COMPLETE - REBOOT AVAILABLE");
            Debug.Log("[HOUSTON P1] F8: E-4 도착 상태로 이동 (4번 패널에서 슬라이더 조절)");
        }
    }
}
