using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 4번 패널 화면. SEQ 08 비상 귀환의 전력 조절과 SEQ 04 정전 때의 노브를 알아볼 수 있게 한다.
    /// - 비상 귀환: 슬라이더 번호(1~4)와 이름(LIFE·NAV·COMM·ENG), 지금 값(끄면 OFF), 합계, 다음 할 일
    /// - 정전: 오류 코드, 노브 1·2의 각도 (관제가 말하는 1단계·2단계)
    /// - POWER 위 불빛: 합계가 20이면 초록, 아니면 빨강. 노랑은 쓰지 않는다
    /// P2가 알려 줄 목표 배분은 보여 주지 않는다. 상태는 읽기만 하고, 두 상황이 아니면 아무것도 바꾸지 않는다.
    /// </summary>
    [DefaultExecutionOrder(32001)]   // P1KoreanScreens(32000)가 화면 글자를 쓴 다음에 덮어쓴다
    public sealed class P1LoadPanel : MonoBehaviour
    {
        const int Limit = 20;
        static readonly Color Green = new Color(0.35f, 1f, 0.45f), Red = new Color(1f, 0.16f, 0.08f), Dark = new Color(0.02f, 0.01f, 0.01f);
        static readonly int ColorId = Shader.PropertyToID("_Color");

        sealed class Lamp { public MeshRenderer overlay; public Light light; public Color color; }

        P1Mission mission;
        TMP_Text screen;
        readonly Lamp[] lamps = new Lamp[3];   // 초록, 노랑, 빨강 순서로 달려 있다
        Material material;
        MaterialPropertyBlock block;
        string shown;
        int key = -1;
        int violations; float violatedAt = -100f; string reason;
        Color normal; bool tinted;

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
            if (!mission || !FindAnyObjectByType<P1BasicControls>() || mission.GetComponent<P1LoadPanel>()) return;
            mission.gameObject.AddComponent<P1LoadPanel>().mission = mission;
        }

        void Start()
        {
            var panel = GameObject.Find("P1_RepairPanel_01");
            var shader = Shader.Find("Sprites/Default");
            var cam = Camera.main;
            if (!panel || !shader || !cam) return;
            block = new MaterialPropertyBlock();
            material = new Material(shader) { name = "P1LoadLamp" };
            foreach (var filter in panel.GetComponentsInChildren<MeshFilter>())
            {
                int i = filter.name == "Light_Power_01" ? 0 : filter.name == "Light_Power_02" ? 1 : filter.name == "Light_Power_03" ? 2 : -1;
                if (i < 0 || lamps[i] != null) continue;
                var g = new GameObject("LoadLamp") { layer = filter.gameObject.layer };
                g.transform.SetParent(filter.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var o = g.AddComponent<MeshRenderer>();
                o.sharedMaterial = material;
                o.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; o.receiveShadows = false; o.enabled = false;

                var l = new GameObject("LoadLampLight").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                var at = filter.GetComponent<MeshRenderer>().bounds.center;
                l.transform.position = at + (cam.transform.position - at).normalized * 0.12f;
                l.type = LightType.Point; l.range = 0.2f; l.intensity = 0f; l.shadows = LightShadows.None;
                lamps[i] = new Lamp { overlay = o, light = l, color = i == 0 ? Green : Red };
                l.color = lamps[i].color;
            }
        }

        void OnDestroy() { if (material) Destroy(material); }

        void LateUpdate()
        {
            var s = mission ? mission.State : null;
            bool on = s != null && s.Stage == P1Stage.Emergency;
            bool recovery = s != null && s.AYeon && s.Outage;
            bool showLamps = on || recovery;
            int lit = recovery ? (s.Switch(2) ? 0 : 2) : !on ? -1 : s.Total == Limit ? 0 : 2;
            // 빨강은 천천히 깜빡여서 할 일이 남았음을 알린다
            float beat = lit == 2 ? 0.72f + 0.28f * Mathf.Cos(Time.unscaledTime * 4.5f) : 1f;
            for (int i = 0; i < lamps.Length; i++)
            {
                var l = lamps[i];
                if (l == null) continue;
                l.overlay.enabled = showLamps;
                l.light.intensity = i == lit ? 0.05f * beat : 0f;
                if (!showLamps) continue;
                var c = i == lit ? l.color * beat : Dark;
                c.a = i == lit ? 0.92f : 0.8f;
                l.overlay.GetPropertyBlock(block);
                block.SetColor(ColorId, c);
                l.overlay.SetPropertyBlock(block);
            }
            bool outage = s != null && s.Outage;
            if (tinted && (!on || !Alarm(s))) { tinted = false; if (screen) screen.color = normal; }
            if (!on) violations = 0;
            bool diagnosis = s != null && s.AYeon && s.Stage == P1Stage.Diagnosis;
            if (!on && !outage && !diagnosis) return;

            if (!screen)
            {
                // 화면은 P1WorldScreens가 나중에 만든다
                var t = GameObject.Find("P1_RepairPanel_01/Screen_Power/WorldScreen_Screen_Power/Text");
                screen = t ? t.GetComponent<TMP_Text>() : null;
                if (!screen) return;
                normal = screen.color;
            }
            var c4 = P1RepairControls.Active;
            if (diagnosis || recovery)
            {
                var readout = diagnosis ? Maintenance(s) : RecoveryPanel(s, c4);
                if (screen.text != readout) screen.text = readout;
                return;
            }
            if (on && s.Overloads > violations)   // 방금 위반: 왜 걸렸는지 잠시 알려 준다
            {
                violatedAt = Time.unscaledTime;
                reason = s.Message.Contains("ENGINE") ? "ENG 조절 금지" : "먼저 내려야 함";
            }
            violations = s.Overloads;
            bool told = on && Alarm(s);
            if (told && !tinted) { tinted = true; screen.color = new Color(1f, 0.38f, 0.26f); }
            int now;
            if (outage) now = -10 - Angle(c4, 0) - Angle(c4, 1) * 1000;
            else
            {
                now = Level(c4, s, 0) + Level(c4, s, 1) * 11 + Level(c4, s, 2) * 121 + Level(c4, s, 3) * 1331 + s.Overloads * 14641;
                for (int i = 0; i < 3; i++) if (c4 && !c4.Powered(i)) now += 60000 << i;
                if (s.Committed) now += 600000;
                if (c4 && c4.Dragging) now += 1200000;
                if (Time.unscaledTime - violatedAt < 5f) now += 2400000;
            }
            if (now != key) { key = now; shown = outage ? Knob(c4) : Readout(c4, s, Time.unscaledTime - violatedAt < 5f ? reason : null); }
            if (screen.text != shown) screen.text = shown;
        }

        // 놓으면 위반이거나 방금 위반했으면 글자를 빨갛게
        bool Alarm(P1MissionState s) => Time.unscaledTime - violatedAt < 5f || (P1RepairControls.Active && P1RepairControls.Active.WouldViolate);

        static int Level(P1RepairControls c, P1MissionState s, int i) => c ? c.Level(i) : s.Slider(i);

        // 정답 각도는 관제가 알려 준다
        static string Knob(P1RepairControls c) =>
            $"SX6543 주전원차단\n1단계 노브1 {Angle(c, 0)}도\n2단계 노브2 {Angle(c, 1)}도\n각도는 관제에\n문의";

        static int Angle(P1RepairControls c, int i) => c ? c.OutageAngle(i) : 0;

        // 한 줄에 반각 17자까지 (한글은 2자)
        static string Maintenance(P1MissionState s)
        {
            if (!s.Authorized) return "항법 회로 오류\n매뉴얼 R-3\n시스템 PC 인증";
            if (!s.PanelPowered) return "정비 모드 승인\nPOWER 대기";
            if (s.WiringDone)
                return s.CircuitReady ? "항법 회로 준비\n배선 정상\n퓨즈 정상\nPC 회로 인증"
                    : "배선 정상\nFUSE 1 정상\nFUSE 2 고장\n" +
                      (s.Message == "FUSE SELECTION ERROR" ? "퓨즈 선택 오류" : "고장 퓨즈 교체");
            string Terminal(int i) => s.Wire(i) == 0 ? "-" : s.Wire(i).ToString();
            string state = s.Message switch
            {
                "WIRE ORDER ERROR" => "전선 순서 오류",
                "TERMINAL ERROR" => "단자 번호 오류",
                "COMPLETE WIRING FIRST" => "배선 미완료",
                _ => "R-3 배선 정비"
            };
            return $"{state}\n빨강 {Terminal(0)}  파랑 {Terminal(1)}\n노랑 {Terminal(2)}  주황 {Terminal(3)}";
        }

        static string RecoveryPanel(P1MissionState s, P1RepairControls controls)
        {
            string Bit(int i) => s.Switch(i) ? "ON" : "OFF";
            string error = s.Message switch
            {
                "SWITCH ORDER ERROR" => "스위치 순서 오류",
                "MAIN RESTORE DENIED" => "주전원 복구 거부",
                "KNOB LOCKED" => "노브 잠김",
                "POWER ADJUSTMENT LOCKED" => "슬라이더 잠김",
                "ENG LOCKED" => "ENG 잠김",
                _ => null
            };
            if (s.Recovery == P1Recovery.Knobs)
                return $"SX6543 보정\n1 방어 {s.Angle(0)}도\n2 전력 {s.Angle(1)}도\n3 통신 {s.Angle(2)}도\n" +
                    (error ?? "클릭당 30도");
            if (s.AdjustingLoads)
            {
                int a = Level(controls, s, 0), b = Level(controls, s, 1);
                int c = Level(controls, s, 2), d = Level(controls, s, 3);
                int sum = a + b + c + d;
                string status = s.Message == "CALIBRATION COMPLETE" ? "보정 완료" :
                    sum == Limit && !(controls && controls.Dragging) ? "배분 재확인" : "전력 재분배";
                return $"PR-20  합계 {sum}/20\n1 LIFE {a}  2 NAV {b}\n3 COMM {c}  4 ENG {d}\n" +
                    (error ?? status) +
                    (controls && controls.Dragging ? "\n놓으면 적용" : "\n슬라이더 끌기");
            }
            string next = s.Recovery switch
            {
                P1Recovery.MainOn => "전력 배분 완료",
                P1Recovery.AuxOff => "전원 정상화 중",
                P1Recovery.Code => "PC 복구 인증",
                P1Recovery.Reboot => "REBOOT 가능",
                _ => "전원 전환"
            };
            return $"SX6543\n1 MAIN {Bit(0)}\n2 AUX  {Bit(1)}\n3 COMM {Bit(2)}\n{error ?? next}";
        }

        // 한 줄에 반각 17자까지 (한글은 2자)
        static string Readout(P1RepairControls c, P1MissionState s, string violated)
        {
            string V(int i) => c && !c.Powered(i) ? "OFF" : Level(c, s, i).ToString();
            int total = 0, off = -1;
            for (int i = 0; i < 4; i++) { total += Level(c, s, i); if (off < 0 && c && !c.Powered(i)) off = i; }
            int gap = total - Limit;
            string todo = s.Committed ? "확정 · 3번 PC로"
                : c && c.WouldViolate ? "놓으면 위반!"
                : violated != null ? violated
                : gap > 0 ? gap + " 더 내리기"
                : off >= 0 ? $"스위치 {off + 1} 꺼짐"
                : gap < 0 ? -gap + " 더 올리기"
                : c && c.Dragging ? "놓으면 적용"
                : s.PowerReady ? "3번 PC에서 E" : "관제에 배분 확인";
            return $"1 LIFE {V(0)}  2 NAV {V(1)}\n3 COMM {V(2)}  4 ENG {V(3)}\n" +
                   $"합계 {total}/{Limit}" + (s.Overloads > 0 ? " 위반 " + s.Overloads : "") + "\n" +
                   $"{(violated != null ? $"위반 {s.Overloads}/3회!" : s.Committed ? "조절 잠김" : "슬라이더 끌기")}\n{todo}";
        }
    }
}
