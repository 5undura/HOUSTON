using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 의자에 앉은 사람의 눈처럼 보이게 한다.
    /// - 1~4 시점마다 눈 위치·화각을 패널이 꽉 차게 맞추고, 약 0.5초에 걸쳐 방향과 함께 부드럽게 바꾼다 (화면 비율이 달라도 자동).
    /// - 숨 쉬는 듯한 아주 작은 흔들림, 마우스를 따라 살짝 도는 시선.
    /// - "화면 흔들림 줄이기"가 켜져 있으면 숨·시선 움직임을 끈다.
    /// 방향 전환 자체는 원래 코드(P1BasicControls → P1ViewSmoother)를 그대로 쓴다. 여기서는 그 결과에 작은 각도만 더했다가
    /// 다음 프레임에 빼고 돌려준다. 씬 파일은 그대로 두고 실행 중에만 붙는다.
    /// </summary>
    [DefaultExecutionOrder(2000)]   // P1ViewSmoother(1000) 다음
    public sealed class P1HumanView : MonoBehaviour
    {
        public float turnTime = 0.55f;                     // 시점 전환 시간(초)
        public float lookYaw = 3.5f, lookPitch = 1.4f;     // 마우스를 화면 끝까지 옮겼을 때 도는 각도
        [System.NonSerialized] public Vector3 shipTilt;    // 기체가 기울어 생기는 각도 (P1ShipMotion이 매 프레임 넣음)
        public float breath = 1f;                          // 숨 흔들림 세기

        struct Pose { public Vector3 eye; public Quaternion rotation; public float fov; }

        // 시점마다 화면에 들어와야 하는 범위 (실제 패널 부품 위치 기준, 세계 좌표)
        static readonly Vector3[] Eyes =
        {
            new Vector3(0f, 1.36f, 0.05f), new Vector3(0.05f, 1.3f, 0f), new Vector3(0f, 1.42f, 0.1f), new Vector3(0f, 1.3f, 0f),
        };

        // 3번은 위쪽 SYSTEM 화면과 조작판을 함께 담는다. 정전이면 콘솔 앞면 아래의 노브까지 들어오게 물러난다.
        const int SystemPc = 2;
        static readonly Vector3 KnobEye = new Vector3(0f, 1.42f, 0.35f), Knob = new Vector3(-0.84f, 0.44f, -0.98f);

        static readonly float[] Yaws = { 0f, 90f, 180f, 270f };
        static readonly Vector3[][] Content =
        {
            new[] { new Vector3(-0.68f, 1.88f, 1.45f), new Vector3(0.66f, 1.92f, 1.45f), new Vector3(-0.68f, 0.97f, 1.10f), new Vector3(0.68f, 0.97f, 1.10f) },
            new[] { new Vector3(1.38f, 1.82f, 0.68f), new Vector3(1.38f, 1.82f, -0.66f), new Vector3(1.38f, 0.72f, 0.68f), new Vector3(1.38f, 0.72f, -0.66f) },
            new[] { new Vector3(0.62f, 2.05f, -1.48f), new Vector3(-0.62f, 2.05f, -1.48f), new Vector3(0.80f, 0.93f, -1.08f), new Vector3(-0.80f, 0.93f, -1.08f) },
            new[] { new Vector3(-1.37f, 1.94f, -0.72f), new Vector3(-1.37f, 1.94f, 0.68f), new Vector3(-1.37f, 0.57f, -0.72f), new Vector3(-1.37f, 0.57f, 0.68f) },
        };

        Camera cam;
        Transform mount;            // 카메라 부모 (카메라 자신의 위치는 P1ShipAtmosphere가 흔들림에 쓴다)
        Transform[] views;
        readonly Pose[] poses = new Pose[4];
        float aspect;
        int target;
        Vector3 eye; float fov;
        Quaternion clean, applied;  // 내가 각도를 더하기 전 / 더한 뒤
        bool added;
        P1Mission mission;
        bool showKnob;
        Vector3 seat;               // 카메라가 부모에서 떨어져 있는 거리 (흔들림을 더하기 전)
        Vector2 look;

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
            var controls = FindAnyObjectByType<P1BasicControls>();
            var display = FindAnyObjectByType<P1StationDisplay>();
            if (!controls || !display || controls.GetComponent<P1HumanView>()) return;
            if (display.views == null || display.views.Length < 4 || !controls.transform.parent) return;
            controls.gameObject.AddComponent<P1HumanView>().Setup(display.views);
            controls.gameObject.AddComponent<P1HumanViewRestore>();
        }

        void Setup(Transform[] stationViews)
        {
            cam = GetComponent<Camera>();
            mount = transform.parent;
            seat = transform.position - mount.position;
            views = stationViews;
            mission = FindAnyObjectByType<P1Mission>();
            target = Nearest(transform.rotation);
            Fit();
            transform.rotation = views[target].rotation;
            eye = poses[target].eye; fov = poses[target].fov;
            Place();
        }

        // 눈 위치에서 패널이 위아래·좌우로 꽉 차는 방향과 화각을 계산한다
        void Fit()
        {
            aspect = cam.aspect;
            for (int i = 0; i < 4; i++)
            {
                var yaw = Quaternion.Euler(0, Yaws[i], 0);
                float top = -90f, bottom = 90f;
                var from = Eyes[i]; var content = Content[i];
                if (i == SystemPc && showKnob) { from = KnobEye; content = new[] { content[0], content[1], content[2], content[3], Knob }; }
                foreach (var p in content)
                {
                    var d = Quaternion.Inverse(yaw) * (p - from);
                    float elevation = Mathf.Atan2(d.y, d.z) * Mathf.Rad2Deg;
                    top = Mathf.Max(top, elevation); bottom = Mathf.Min(bottom, elevation);
                }
                float gap = (top - bottom) * 0.09f;   // 아래 안내 글이 패널을 덮지 않게 비워 둘 만큼
                bottom -= gap;
                top += lookPitch;                     // 마우스가 화면 아래에 있어도 윗줄이 잘리지 않게
                var rotation = yaw * Quaternion.Euler(-(top + bottom) * 0.5f, 0, 0);
                float need = 0f;
                foreach (var p in content)
                {
                    var d = Quaternion.Inverse(rotation) * (p - from);
                    need = Mathf.Max(need, Mathf.Abs(d.y / d.z), Mathf.Abs(d.x / d.z) / aspect);
                }
                need = Mathf.Max(need, Mathf.Tan((top - bottom) * 0.5f * Mathf.Deg2Rad));
                poses[i] = new Pose { eye = from, rotation = rotation, fov = Mathf.Clamp(2f * Mathf.Atan(need * 1.03f) * Mathf.Rad2Deg, 36f, 75f) };
                views[i].rotation = rotation;   // 시점 전환 코드와 화면 전환 코드가 같은 기준을 쓰도록 (실행 중에만)
            }
        }

        int Nearest(Quaternion q)
        {
            int best = 0; float angle = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
            {
                float a = Quaternion.Angle(q, views[i].rotation);
                if (a < angle) { angle = a; best = i; }
            }
            return best;
        }

        /// <summary>P1ViewSmoother보다 먼저: 더했던 각도를 빼서 돌려준다. 그 사이 조종 코드가 방향을 바꿨으면 새 목표로 본다.</summary>
        internal void Restore()
        {
            if (added && Quaternion.Angle(transform.rotation, applied) < 0.01f) transform.rotation = clean;
            else if (added) target = Nearest(transform.rotation);
            added = false;

            bool outage = mission && mission.State != null && mission.State.Outage;
            if (outage == showKnob) return;
            showKnob = outage;
            Fit();
            if (target == SystemPc) transform.rotation = poses[target].rotation;   // P1ViewSmoother가 부드럽게 따라간다
        }

        void LateUpdate()
        {
            if (!Mathf.Approximately(aspect, cam.aspect))
            {
                Fit();
                transform.rotation = poses[target].rotation;
            }
            var smoother = GetComponent<P1ViewSmoother>();
            if (smoother) smoother.turnTime = turnTime;

            float dt = Time.unscaledDeltaTime;
            float k = 1f - Mathf.Exp(-dt * 4.6f / Mathf.Max(0.05f, turnTime));   // P1ViewSmoother와 같은 곡선
            eye = Vector3.Lerp(eye, poses[target].eye, k);
            fov = Mathf.Lerp(fov, poses[target].fov, k);

            bool calm = HoustonSettings.ReduceMotion;
            var mouse = Mouse.current;
            if (!HoustonPauseMenu.Paused)   // 메뉴가 열려 있으면 시선을 멈춘다
            {
                Vector2 want = Vector2.zero;
                if (!calm && mouse != null && Application.isFocused)
                {
                    var p = mouse.position.ReadValue();
                    want = new Vector2(Mathf.Clamp(p.x / Mathf.Max(1, Screen.width) * 2f - 1f, -1f, 1f),
                                       Mathf.Clamp(p.y / Mathf.Max(1, Screen.height) * 2f - 1f, -1f, 1f));
                }
                look = Vector2.Lerp(look, want, 1f - Mathf.Exp(-dt * 5f));
            }

            Place();

            float t = Time.time, b = calm ? 0f : breath;
            float inhale = Mathf.Sin(t * 1.35f);   // 약 4.6초에 한 번
            clean = transform.rotation;
            applied = clean * Quaternion.Euler(-look.y * lookPitch - inhale * 0.07f * b, 0, 0)
                            * Quaternion.Euler(0, 0, (Mathf.PerlinNoise(t * 0.22f, 7f) - 0.5f) * 0.35f * b);
            applied = Quaternion.Euler(0, look.x * lookYaw + (Mathf.PerlinNoise(3f, t * 0.2f) - 0.5f) * 0.2f * b, 0) * applied;
            applied *= Quaternion.Euler(shipTilt);
            transform.rotation = applied;
            applied = transform.rotation;
            added = true;
        }

        void Place()
        {
            float b = HoustonSettings.ReduceMotion ? 0f : breath;
            mount.position = eye - seat + Vector3.up * (Mathf.Sin(Time.time * 1.35f) * 0.0035f * b);
            cam.fieldOfView = fov;
        }
    }

    /// <summary>P1HumanView가 더한 각도를 P1ViewSmoother가 읽기 전에 되돌린다.</summary>
    [DefaultExecutionOrder(900)]
    public sealed class P1HumanViewRestore : MonoBehaviour
    {
        P1HumanView view;
        void Awake() => view = GetComponent<P1HumanView>();
        void LateUpdate() { if (view) view.Restore(); }
    }
}
