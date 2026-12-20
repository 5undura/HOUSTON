using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Houston.P1
{
    /// <summary>
    /// 지금 손으로 만져야 하는 4번 수리 패널 부품만 정전 때 노브처럼 천천히 빛나게 한다 (Test_AYeon 규칙의 순서 그대로).
    /// - 정전 복구: 스위치 단계엔 스위치 3개 모두 → 노브 3개 → 슬라이더 4개 → 다시 스위치 3개 → (코드) → 재시작 버튼
    /// - 항법 오류 진단: (전원 버튼은 빛내지 않음) → 왼쪽 전선 단자 4개 모두 (정답은 알려 주지 않음) → 퓨즈 2개 모두
    /// 노브는 원래 가운데 노브에만 불빛이 있었는데, 노브마다 하나씩 비춰 세 개가 고르게 보이게 한다.
    /// 화면(코드 입력 등)은 P1StepFeedback의 초록 테두리가 맡는다. 미션 규칙은 건드리지 않고 읽기만 한다.
    /// Test_Wonwoo_Horror 씬에 놓인 P1HullDamage가 실행 중에 붙인다.
    /// </summary>
    [DefaultExecutionOrder(32006)]   // 부품이 움직인 뒤(P1RepairControlsPose 2050), 카메라가 정해진 뒤
    public sealed class P1ControlGlow : MonoBehaviour
    {
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
        static readonly Color Warm = new Color(1f, .86f, .7f), LightColor = new Color(1f, .72f, .45f);
        // 전선 단자는 베이지색이라 따뜻한 빛이 잘 안 보인다: 이을 전선의 색으로 빛내 "이 색을 여기에" 가 보이게 (RED, BLUE, YELLOW, ORANGE 순)
        static readonly Color[] WireColors = { new Color(1f, .22f, .18f), new Color(.25f, .75f, 1f), new Color(1f, .9f, .25f), new Color(1f, .5f, .15f) };

        sealed class Glow
        {
            public Transform root;
            public readonly List<MeshRenderer> overlays = new List<MeshRenderer>();
            public Light light;
            public bool on;
        }

        P1Mission mission;
        Camera cam;
        P1HullDamage hull;
        readonly Dictionary<string, P1WorldButton> buttons = new Dictionary<string, P1WorldButton>();
        readonly Dictionary<string, Glow> glows = new Dictionary<string, Glow>();
        readonly Dictionary<Texture, Material> mats = new Dictionary<Texture, Material>();
        readonly HashSet<string> want = new HashSet<string>();
        readonly Dictionary<string, Color> tint = new Dictionary<string, Color>();
        MaterialPropertyBlock block;
        Shader shader;
        FieldInfo repairLight;
        string lastLog;

        void Start()
        {
            mission = FindAnyObjectByType<P1Mission>();
            hull = GetComponent<P1HullDamage>();
            cam = Camera.main;
            shader = Shader.Find("Sprites/Default");
            if (!mission || !cam || !shader) { enabled = false; return; }
            block = new MaterialPropertyBlock();
            foreach (var b in FindObjectsByType<P1WorldButton>(FindObjectsInactive.Include))
                if (b.transform.parent && b.transform.parent.name.StartsWith("P1_RepairPanel") || b.name == "Button_Restart")
                    buttons[b.name] = b;
            repairLight = typeof(P1RepairControls).GetField("glowLight", Any);
            Debug.Log($"[HOUSTON P1] 조작할 부품 빛내기 켜짐: 수리 패널 부품 {buttons.Count}개");
        }

        void OnDestroy() { foreach (var m in mats.Values) if (m) Destroy(m); }

        void LateUpdate()
        {
            var s = mission.State;
            want.Clear(); tint.Clear();
            if (s != null && s.AYeon) Targets(s);

            // 노브는 P1RepairControls가 노브 모양을 이미 빛내고 가운데에만 불을 둔다: 그 불은 끄고 노브마다 하나씩 둔다
            if (want.Contains("Knob_02") && P1RepairControls.Active && repairLight?.GetValue(P1RepairControls.Active) is Light l && l) l.intensity = 0f;

            float t = Time.unscaledTime;
            float beat = HoustonSettings.ReduceMotion ? .7f : .6f + .4f * Mathf.Cos(t * 4f);   // 정전 노브와 같은 박자
            bool dark = hull && hull.BlackedOut;
            // 정전 중에는 노브와 같은 은은한 빛. 불이 켜진 진단 때는 주변이 밝아 묻히므로 더 세게 (블룸이 걸리게)
            bool lit = s == null || !s.Outage;
            float gain = lit ? 1.8f + 1.6f * beat : 1f + beat, alpha = dark ? 0f : lit ? .55f + .4f * beat : .35f + .45f * beat;

            foreach (var name in want) if (!glows.ContainsKey(name) && buttons.TryGetValue(name, out var b)) glows[name] = Build(b);
            foreach (var kv in glows)
            {
                var g = kv.Value;
                bool on = want.Contains(kv.Key) && g.root && g.root.gameObject.activeInHierarchy;
                if (on != g.on) { g.on = on; foreach (var r in g.overlays) if (r) r.enabled = on; }
                if (g.light) g.light.intensity = on && !dark ? (lit ? .4f : .15f) * (.5f + .5f * beat) : 0f;
                if (!on) continue;
                bool colored = tint.TryGetValue(kv.Key, out var tc);
                // 색 단자는 너무 밝히면 하얗게 날아가 색이 안 보인다: 색이 살 만큼만
                var c = colored ? tc * (1.15f + .55f * beat) : Warm * gain; c.a = dark ? 0f : colored ? .7f + .3f * beat : alpha;
                block.SetColor("_Color", c);
                g.light.color = colored ? tc : LightColor;
                foreach (var r in g.overlays)
                {
                    if (!r) continue;
                    r.SetPropertyBlock(block);
                    var src = r.transform.parent;
                    r.transform.position = src.position + (cam.transform.position - src.position).normalized * .002f;   // 원래 모양 바로 앞에 겹친다
                }
                var center = Center(g.root);
                g.light.transform.position = center + (cam.transform.position - center).normalized * .12f;
            }

            string log = string.Join(", ", want);
            if (log != lastLog) { lastLog = log; if (log.Length > 0) Debug.Log("[HOUSTON P1] 지금 만질 부품: " + log); }
        }

        void Targets(P1MissionState s)
        {
            if (s.Outage)
            {
                switch (s.Recovery)
                {
                    // 스위치 단계에서는 스위치 3개를 모두 빛낸다 (어느 것을 누를지는 다음 할 일 문구가 알려 준다)
                    case P1Recovery.MainOff: case P1Recovery.MainOn: case P1Recovery.AuxOn: case P1Recovery.AuxOff: case P1Recovery.CommOn:
                        for (int i = 0; i < 3; i++) want.Add("Switch_0" + (i + 1)); break;
                    case P1Recovery.Knobs: for (int i = 0; i < 3; i++) want.Add("Knob_0" + (i + 1)); break;
                    case P1Recovery.Loads: for (int i = 0; i < 4; i++) want.Add("Slider_0" + (i + 1)); break;
                    case P1Recovery.Reboot: want.Add("Button_Restart"); break;
                }
                return;
            }
            if (s.Stage != P1Stage.Diagnosis || !s.Authorized) return;
            if (!s.PanelPowered) return;                 // 패널 전원 버튼은 빛내지 않는다 (사용자 요청)
            if (!s.WiringDone)
            {
                // 정답(순서·꽂을 단자)을 알려 주지 않도록 왼쪽 전선 단자 4개를 모두, 각자 자기 전선 색으로 빛낸다.
                // 맞게 꽂아도 꺼지지 않는다 (꺼지면 맞았다는 힌트가 되므로). 전선을 다 이으면 함께 꺼진다
                for (int w = 0; w < WireColors.Length; w++)
                {
                    string from = "Terminal_L_0" + (w + 1);
                    want.Add(from); tint[from] = WireColors[w];
                }
                return;
            }
            if (!s.Fuse(1)) { want.Add("Fuse_01"); want.Add("Fuse_02"); }   // 퓨즈 2개를 모두 빛낸다
        }

        Glow Build(P1WorldButton b)
        {
            var g = new Glow { root = b.transform };
            bool knob = b.name.StartsWith("Knob_");   // 노브 모양은 P1RepairControls가 이미 빛낸다
            bool terminal = b.name.StartsWith("Terminal_");
            if (!knob)
                foreach (var f in b.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!f.sharedMesh || f.name == "ControlGlow") continue;
                    var src = f.GetComponent<MeshRenderer>();
                    if (!src) continue;
                    var tex = src.sharedMaterial ? src.sharedMaterial.mainTexture : null;
                    var key = tex ? tex : Texture2D.whiteTexture;
                    if (!mats.TryGetValue(key, out var mat)) mats[key] = mat = new Material(shader) { name = "P1ControlGlow", mainTexture = tex };
                    var o = new GameObject("ControlGlow") { layer = f.gameObject.layer };
                    o.transform.SetParent(f.transform, false);
                    if (terminal) o.transform.localScale = Vector3.one * 1.35f;   // 작은 단자는 테두리처럼 조금 크게 감싼다
                    o.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                    var r = o.AddComponent<MeshRenderer>();
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false;
                    g.overlays.Add(r);
                }
            g.light = new GameObject("ControlGlowLight").AddComponent<Light>();
            g.light.transform.SetParent(transform, false);
            g.light.type = LightType.Point; g.light.range = terminal ? .09f : .26f;   // 단자는 옆 단자까지 물들지 않게 좁게
            g.light.intensity = 0f; g.light.shadows = LightShadows.None;
            g.light.color = LightColor;
            return g;
        }

        static Vector3 Center(Transform t)
        {
            var rs = t.GetComponentsInChildren<MeshRenderer>();
            if (rs.Length == 0) return t.position;
            Bounds b = default; bool any = false;
            foreach (var r in rs) { if (r.name == "ControlGlow") continue; if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; } }
            if (!any) return t.position;
            return b.center;
        }
    }
}
