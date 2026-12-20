using UnityEngine;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>자유 시점에서는 기체 움직임을 살리고 패널 선택 시 화면 비율에 맞춰 구도를 고정한다.</summary>
    [DefaultExecutionOrder(2000)]
    public sealed class P1HumanView : MonoBehaviour
    {
        public float turnTime = 0.55f;                     // 시점 전환 시간(초)
        P1BasicControls controls;
        [System.NonSerialized] public Vector3 shipTilt;    // 기체가 기울어 생기는 각도 (P1ShipMotion이 매 프레임 넣음)
        internal Vector3 impactTilt;  // 충돌 반동만 패널 고정 중에도 적용
        public float breath = 1f;                          // 숨 흔들림 세기

        struct Pose { public Vector3 eye; public Quaternion rotation; public float fov; }

        // 시점마다 화면에 들어와야 하는 범위 (실제 패널 부품 위치 기준, 세계 좌표)
        static readonly Vector3[] Eyes =
        {
            new Vector3(0f, 1.36f, 0.05f), new Vector3(0.05f, 1.3f, 0f), new Vector3(0f, 1.42f, 0.1f), new Vector3(0f, 1.3f, 0f),
        };

        // 3번은 위쪽 SYSTEM 화면과 조작판을 함께 담는다.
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
        Vector3 seat;               // 카메라가 부모에서 떨어져 있는 거리 (흔들림을 더하기 전)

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
            controls = GetComponent<P1BasicControls>();
            mount = transform.parent;
            seat = transform.position - mount.position;
            views = stationViews;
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
                foreach (var p in content)
                {
                    var d = Quaternion.Inverse(yaw) * (p - from);
                    float elevation = Mathf.Atan2(d.y, d.z) * Mathf.Rad2Deg;
                    top = Mathf.Max(top, elevation); bottom = Mathf.Min(bottom, elevation);
                }
                float gap = (top - bottom) * 0.09f;   // 아래 안내 글이 패널을 덮지 않게 비워 둘 만큼
                bottom -= gap;
                top += 1.4f; // 화면 상단 여백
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

        internal void Restore()
        {
            if (added && Quaternion.Angle(transform.rotation, applied) < 0.1f) transform.rotation = clean;
            added = false;
        }

        void LateUpdate()
        {
            if (!Mathf.Approximately(aspect, cam.aspect)) Fit();
            if (controls.FocusedView) target = Nearest(controls.FocusedView.rotation);
            var smoother = GetComponent<P1ViewSmoother>();
            if (smoother) smoother.turnTime = turnTime;

            float dt = Time.unscaledDeltaTime;
            float k = 1f - Mathf.Exp(-dt * 4.6f / Mathf.Max(0.05f, turnTime));   // P1ViewSmoother와 같은 곡선
            eye = Vector3.Lerp(eye, poses[target].eye, k);
            fov = Mathf.Lerp(fov, poses[target].fov, k);

            Place();
            if (controls.HasFocus && impactTilt == Vector3.zero) return;
            bool calm = HoustonSettings.ReduceMotion;

            float t = Time.time, b = calm || controls.HasFocus ? 0f : breath;
            float inhale = Mathf.Sin(t * 1.35f);   // 약 4.6초에 한 번
            clean = transform.rotation;
            applied = clean * Quaternion.Euler(-inhale * 0.07f * b, 0, 0)
                            * Quaternion.Euler(0, 0, (Mathf.PerlinNoise(t * 0.22f, 7f) - 0.5f) * 0.35f * b);
            applied = Quaternion.Euler(0, (Mathf.PerlinNoise(3f, t * 0.2f) - 0.5f) * 0.2f * b, 0) * applied;
            applied *= Quaternion.Euler((controls.HasFocus ? Vector3.zero : shipTilt) + impactTilt);
            transform.rotation = applied;
            applied = transform.rotation;
            added = true;
        }

        void Place()
        {
            float b = controls.HasFocus || HoustonSettings.ReduceMotion ? 0f : breath;
            mount.position = eye - seat + Vector3.up * (Mathf.Sin(Time.time * 1.35f) * 0.0035f * b);
            cam.fieldOfView = fov;
        }
    }

    /// <summary>P1HumanView가 더한 각도를 마우스 입력을 처리하기 전에 되돌린다.</summary>
    [DefaultExecutionOrder(-300)]
    public sealed class P1HumanViewRestore : MonoBehaviour
    {
        P1HumanView view;
        void Awake() => view = GetComponent<P1HumanView>();
        void Update() { if (view) view.Restore(); }
    }
}
