using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 4번 수리 장치를 구조도대로 쓰게 한다. 퍼즐 규칙과 정답은 P1MissionState 그대로다.
    /// - SEQ 04 정전: 3번 콘솔 아래의 임시 노브를 숨기고, 4번 패널의 노브 두 개로 맞춘다.
    ///   관제가 알려 주는 1단계 각도는 노브 1, 2단계 각도는 노브 2. 둘 다 맞는 각도에 잠시 두면 전원이 돌아온다.
    /// - SEQ 08 비상 귀환: 스위치 1~3은 LIFE·NAV·COMM 전원 ON/OFF, 슬라이더는 끌어서 조절, 노브는 같은 값을 천천히 조절.
    ///   4번 ENG는 스위치가 없다.
    /// 씬 파일은 그대로 두고 실행 중에만 붙는다.
    /// </summary>
    [DefaultExecutionOrder(-200)]   // 클릭을 P1BasicControls보다 먼저 본다
    public sealed class P1RepairControls : MonoBehaviour
    {
        const float SettleSeconds = 1.2f;    // 두 노브가 맞는 각도에서 이만큼 머물면 확정
        const float KnobGain = 0.35f;        // 노브는 슬라이더보다 천천히 (세부 조정)
        const float TrackLength = 0.31f;     // 슬라이더 홈 길이. 원래는 가운데 12cm만 움직여서 한 칸이 잘 안 보였다

        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo EventField = typeof(P1WorldButton).GetField("onPressed", Hidden);

        /// <summary>움직이는 부품 하나. 처음 위치는 P1RepairPart가 기억해 둔 값을 쓴다.</summary>
        internal sealed class Part
        {
            public Transform mesh;
            public Vector3 axis, restPosition;
            public Quaternion restRotation;
            public float degrees, shown;
        }

        P1Mission mission;
        Camera cam;
        P1BasicControls controls;
        readonly Part[] sliders = new Part[4], knobs = new Part[3], switches = new Part[3];
        readonly bool[] powered = { true, true, true };
        bool ready, wasEmergency;

        int bus = -1; bool byKnob; int from, preview;   // 끄는 중인 장치
        Vector2 grab, along; float perLevel;         // 화면에서 잡은 자리, 손잡이가 움직이는 방향, 한 칸의 픽셀 수
        readonly int[] outageAngle = new int[2];   // 정전 때 노브 1·2의 각도
        float settled;

        Material glowMaterial;
        readonly MeshRenderer[] glows = new MeshRenderer[3];
        Light glowLight;
        MaterialPropertyBlock block;

        public static P1RepairControls Active { get; private set; }
        public bool Powered(int i) => (AYeon && !Emergency) || i > 2 || powered[i];
        public int Level(int i) => i == bus ? preview : mission.State.Slider(i);
        public bool Dragging => bus >= 0;
        public int OutageAngle(int i) => AYeon ? mission.State.Angle(i) : outageAngle[i];
        /// <summary>지금 놓으면 규칙 위반이 되는지.</summary>
        public bool WouldViolate => (!AYeon || Emergency) && bus >= 0 && preview != from && (bus == 3 || (mission.State.Total > 20 && preview > from));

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
            if (!mission || !FindAnyObjectByType<P1BasicControls>() || mission.GetComponent<P1RepairControls>()) return;
            mission.gameObject.AddComponent<P1RepairControls>().mission = mission;
        }

        void Start()
        {
            Active = this;
            cam = Camera.main;
            controls = cam ? cam.GetComponent<P1BasicControls>() : null;
            if (EventField == null || !cam) { enabled = false; return; }
            foreach (var p in FindObjectsByType<P1RepairPart>(FindObjectsInactive.Include)) Read(p);
            for (int i = 0; i < 4; i++)
                if (sliders[i] == null || (i < 3 && (knobs[i] == null || switches[i] == null))) { enabled = false; return; }   // 패널 구성이 다르면 원래대로 둔다

            foreach (var b in FindObjectsByType<P1WorldButton>(FindObjectsInactive.Include))
            {
                int n = Number(b.name);
                if (n < 1) continue;
                // 부품만 한 크기라 빗나가기 쉬운 클릭 범위를 홈·스위치판 크기로 넓힌다
                if (b.TryGetComponent<BoxCollider>(out var box))
                {
                    if (b.name.StartsWith("Slider_")) box.size = new Vector3(0.1f, TrackLength + 0.06f, box.size.z);
                    else if (b.name.StartsWith("Switch_")) box.size = new Vector3(0.1f, 0.17f, box.size.z);
                }
                if (b.name.StartsWith("Slider_") && n <= 4) Replace(b, () => { if (!Dragging) mission.StepSlider(n); });
                else if (b.name.StartsWith("Knob_") && n <= 3) Replace(b, () => PressKnob(n));
                else if (b.name.StartsWith("Switch_") && n <= 3) Replace(b, () => PressSwitch(n));
            }
            HideOldKnob();
            BuildGlow();
            ready = true;
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            if (glowMaterial) Destroy(glowMaterial);
        }

        static int Number(string name)
        {
            int at = name.LastIndexOf('_');
            return at > 0 && int.TryParse(name.Substring(at + 1), out int n) ? n : -1;
        }

        void Read(P1RepairPart p)
        {
            object Get(string field) => typeof(P1RepairPart).GetField(field, Hidden)?.GetValue(p);
            var mesh = Get("movingMesh") as Transform;
            if (!mesh || !(Get("number") is int n)) return;
            string kind = Get("kind")?.ToString();
            var list = kind == "Slider" ? sliders : kind == "Knob" ? knobs : kind == "Switch" ? switches : null;
            if (list == null || n < 1 || n > list.Length) return;
            list[n - 1] = new Part
            {
                mesh = mesh, axis = (Vector3)Get("localAxis"), restPosition = (Vector3)Get("restPosition"), restRotation = (Quaternion)Get("restRotation"),
                degrees = (float)Get("degreesPerStep"),
            };
        }

        /// <summary>씬에 걸린 동작을 실행 중에만 끄고 새 동작으로 바꾼다. 씬은 저장되지 않는다.</summary>
        static void Replace(P1WorldButton b, UnityAction action)
        {
            if (!(EventField.GetValue(b) is UnityEvent e)) return;
            for (int i = 0; i < e.GetPersistentEventCount(); i++) e.SetPersistentListenerState(i, UnityEventCallState.Off);
            e.AddListener(action);
        }

        // ---------- 조작 ----------

        bool Emergency => mission.State != null && mission.State.Stage == P1Stage.Emergency;
        bool AYeon => mission.State != null && mission.State.AYeon;
        bool Adjustable => mission.State.AdjustingLoads || (Emergency && mission.State.ErrorRead && !mission.State.Committed);

        void PressKnob(int n)
        {
            if (!AYeon && mission.State.Outage)
            {
                if (n > 2) return;
                outageAngle[n - 1] = (outageAngle[n - 1] + 30) % 360;
                settled = 0f;
                // 3번 화면에 남은 "각도 틀림"을 지운다 (한 바퀴라 각도는 그대로)
                if (mission.State.Message.Contains("REJECTED")) for (int i = 0; i < 12; i++) mission.TurnSystemKnob();
                return;
            }
            if (!Dragging) mission.TurnKnob(n);
        }

        void PressSwitch(int n)
        {
            if (!Emergency) { mission.ToggleSwitch(n); return; }
            if (!Adjustable) return;
            powered[n - 1] = !powered[n - 1];
            if (!powered[n - 1]) mission.SetSlider(n, 0);   // 전원을 끄면 그 장치가 쓰는 전력은 0
        }

        void Update()
        {
            if (!ready || mission.State == null) return;
            // 귀환이 시작될 때와 엔딩 뒤에 다시 할 때는 모두 켠 채로 시작한다
            if (Emergency && !wasEmergency) for (int i = 0; i < 3; i++) powered[i] = true;
            wasEmergency = Emergency;
            if (!AYeon) Settle();
            Drag();
        }

        // 두 노브가 맞는 각도에 잠시 머물면, 원래 퍼즐의 1단계·2단계를 차례로 넣어 준다.
        void Settle()
        {
            var s = mission.State;
            if (!s.Outage || HoustonPauseMenu.Paused) return;
            if (outageAngle[0] != P1MissionState.KnobStep1 || outageAngle[1] != P1MissionState.KnobStep2) { settled = 0f; return; }
            settled += Time.unscaledDeltaTime;
            if (settled < SettleSeconds) return;
            settled = 0f;
            for (int step = 0; step < 2 && s.Outage; step++)
            {
                int want = s.KnobStepOneDone ? P1MissionState.KnobStep2 : P1MissionState.KnobStep1;
                for (int i = 0; i < 12 && s.SystemKnobAngle != want; i++) mission.TurnSystemKnob();
                mission.RestartSystem();
            }
            P2.P2Sfx.PlayAt(P2.P2Sfx.Kind.Enter, knobs[0].mesh.position, 1f);
        }

        void Drag()
        {
            var mouse = Mouse.current;
            if (mouse == null || !Adjustable || !controls || !controls.CanOperate(sliders[0].mesh)) { bus = -1; return; }
            Vector2 pointer = mouse.position.ReadValue();
            if (bus < 0)
            {
                if (!mouse.leftButton.wasPressedThisFrame) return;
                if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) return;
                if (!Physics.Raycast(cam.ScreenPointToRay(pointer), out var hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
                var b = hit.collider.GetComponentInParent<P1WorldButton>();
                if (!b) return;
                bool knob = (!AYeon || Emergency) && b.name.StartsWith("Knob_");
                int n = Number(b.name);
                if (n < 1 || n > (knob ? 3 : 4) || (!knob && !b.name.StartsWith("Slider_"))) return;
                var p = sliders[n - 1];
                var whole = p.mesh.parent.TransformVector(p.axis.normalized * TrackLength);
                bus = n - 1; byKnob = knob;
                from = preview = mission.State.Slider(bus);
                Vector2 track = cam.WorldToScreenPoint(p.mesh.position + whole * 0.5f) - cam.WorldToScreenPoint(p.mesh.position - whole * 0.5f);
                along = track.normalized; perLevel = Mathf.Max(4f, track.magnitude / P1MissionState.MaxLoad);
                grab = pointer;
                return;
            }
            if (Powered(bus))
            {
                // 마우스가 움직인 만큼만 센다. 화면이 흔들려도 손잡이가 저절로 움직이지 않는다
                float moved = Vector2.Dot(pointer - grab, along) / perLevel * (byKnob ? KnobGain : 1f);
                bool risky = (!AYeon || Emergency) && (bus == 3 || (moved > 0f && mission.State.Total > 20));
                int steps = risky ? (int)moved : Mathf.RoundToInt(moved);   // 위반이 되는 쪽은 한 칸을 꽉 채워 끌어야 움직인다
                int next = Mathf.Clamp(from + steps, 0, P1MissionState.MaxLoad);
                if (next != preview)
                {
                    bool before = WouldViolate;
                    preview = next;
                    bool warn = WouldViolate && !before;
                    P2.P2Sfx.PlayAt(warn ? P2.P2Sfx.Kind.Error : P2.P2Sfx.Kind.Click, sliders[bus].mesh.position, warn ? 0.8f : 0.5f);
                }
            }
            if (mouse.leftButton.isPressed) return;
            int released = bus, level = preview;
            bus = -1;
            if (level != from) mission.SetSlider(released + 1, level);   // 손을 뗄 때 한 번만 반영
        }

        // ---------- 보이는 모습 ----------

        // 3번 콘솔의 임시 노브. 자동 점검이 이름으로 누르므로 오브젝트는 남기고 보이지도 눌리지도 않게만 한다.
        static void HideOldKnob()
        {
            foreach (var view in FindObjectsByType<P1SystemKnobView>(FindObjectsInactive.Include))
            {
                foreach (var r in view.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foreach (var c in view.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
        }

        // 정전 중에는 어두워서 만질 노브가 안 보인다. 쓰는 노브 두 개만 천천히 빛나게 한다.
        void BuildGlow()
        {
            gameObject.AddComponent<P1RepairControlsPose>().owner = this;
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return;
            block = new MaterialPropertyBlock();
            for (int i = 0; i < (AYeon ? knobs.Length : 2); i++)
            {
                var filter = knobs[i].mesh.GetComponentInChildren<MeshFilter>();
                if (!filter) continue;
                var source = filter.GetComponent<MeshRenderer>();
                if (!glowMaterial) glowMaterial = new Material(shader) { name = "P1KnobGlow", mainTexture = source && source.sharedMaterial ? source.sharedMaterial.mainTexture : null };
                var g = new GameObject("KnobGlow") { layer = filter.gameObject.layer };
                g.transform.SetParent(filter.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var r = glows[i] = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = glowMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false;
            }

            glowLight = new GameObject("KnobGlowLight").AddComponent<Light>();
            glowLight.transform.SetParent(transform, false);
            var at = AYeon ? knobs[1].mesh.position : (knobs[0].mesh.position + knobs[1].mesh.position) * 0.5f;   // 두 노브 사이
            glowLight.transform.position = at + (cam.transform.position - at).normalized * 0.16f;
            glowLight.type = LightType.Point; glowLight.range = 0.34f; glowLight.intensity = 0f; glowLight.shadows = LightShadows.None;
            glowLight.color = new Color(1f, 0.72f, 0.45f);
        }

        /// <summary>다른 코드가 부품을 움직인 다음에 불린다.</summary>
        internal void Pose()
        {
            if (!ready || mission.State == null) return;
            var s = mission.State;
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f);
            for (int i = 0; i < 4; i++)
            {
                var p = sliders[i];
                p.shown = Mathf.Lerp(p.shown, Level(i), k);
                p.mesh.localPosition = p.restPosition + p.axis.normalized * (TrackLength * (p.shown / P1MissionState.MaxLoad - 0.5f));   // 처음 위치가 홈 가운데다
            }
            for (int i = 0; i < 3; i++)
            {
                var p = knobs[i];
                // 비상 귀환 전까지 노브 1·2는 정전 때 맞춘 각도를 보여 준다
                float angle = Emergency || (!s.AYeon && s.Stage == P1Stage.Ending)
                    ? p.degrees * Level(i) : s.AYeon ? s.Angle(i) : i < 2 ? outageAngle[i] : 0f;
                if (angle < p.shown - 180f && s.Outage) p.shown -= 360f;   // 330 → 0으로 넘어갈 때 거꾸로 돌지 않게
                p.shown = Mathf.Lerp(p.shown, angle, k);
                p.mesh.localRotation = p.restRotation * Quaternion.AngleAxis(p.shown, p.axis);

                var w = switches[i];
                w.shown = Mathf.Lerp(w.shown, (s.AYeon && !Emergency ? s.Switch(i) : powered[i]) ? 1f : 0f, k);
                w.mesh.localRotation = w.restRotation * Quaternion.AngleAxis(Mathf.Lerp(w.degrees, -2.2f * w.degrees, w.shown), w.axis);   // 켜면 위(ON), 끄면 아래(OFF). 위에서 내려다보므로 위쪽은 더 세워야 티가 난다
            }
            if (!glowLight) return;
            bool on = s.Outage && (!s.AYeon || s.Recovery == P1Recovery.Knobs);
            foreach (var g in glows) if (g && g.enabled != on) g.enabled = on;
            float beat = on ? 0.6f + 0.4f * Mathf.Cos(Time.unscaledTime * 4f) : 0f;
            glowLight.intensity = 0.16f * (on ? 0.5f + 0.5f * beat : 0f);
            if (!on) return;
            var c = new Color(1f, 0.86f, 0.7f) * (1f + beat); c.a = 0.35f + 0.45f * beat;
            block.SetColor("_Color", c);
            foreach (var g in glows)
            {
                if (!g) continue;
                g.SetPropertyBlock(block);
                Vector3 at = g.transform.parent.position;
                g.transform.position = at + (cam.transform.position - at).normalized * 0.002f;
            }
        }
    }

    /// <summary>P1SmoothTransform이 움직인 다음에 자리를 확정한다.</summary>
    [DefaultExecutionOrder(2050)]
    public sealed class P1RepairControlsPose : MonoBehaviour
    {
        internal P1RepairControls owner;
        void LateUpdate() { if (owner) owner.Pose(); }
    }
}
