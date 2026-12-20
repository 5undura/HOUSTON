using UnityEngine;
using UnityEngine.InputSystem;

namespace Houston.P1
{
    /// <summary>
    /// 평소에도 탐사선이 우주에 떠 있는 느낌: 기체가 아주 천천히 기울었다 돌아오고(자세 제어로 계속 바로잡는 느낌), 살짝 오르내린다.
    /// 모든 코드가 끝난 뒤(LateUpdate 맨 끝)에 카메라를 움직이고 다음 프레임 맨 처음에 되돌리므로,
    /// 화면에는 보이지만 클릭 위치·시점 조작·다른 연출 코드는 흔들리지 않은 카메라를 본다.
    /// 패널을 보고 있을 때는 글자가 읽히도록 작게, 정전 중에는 자세 제어가 멈춰 조금 더 크게 흔들린다.
    /// "화면 흔들림 줄이기"가 켜져 있으면 끈다. Test_Wonwoo_Horror 씬에 놓인 P1HullDamage가 실행 중에 붙인다. F8로 켜고 끈다.
    /// 충돌하면 Impact()로 화면이 세게 덜컹 흔들린다 (F8과 상관없이. "화면 흔들림 줄이기"가 켜져 있으면 약하게).
    /// 표류하면 Drift()로 몇 초 동안 기체가 크게 기우뚱기우뚱 휘청인다 (평소 흔들림보다 훨씬 크게, 같은 규칙).
    /// </summary>
    [DefaultExecutionOrder(32003)]
    public sealed class P1ShipFloat : MonoBehaviour
    {
        public float roll = 1.6f, pitch = .8f, yaw = .6f;    // 도 (눈에 보이게, 처음 시험판의 약 3배)
        public float heave = .016f, sway = .01f;             // 미터
        public float speed = 1.45f;                          // 출렁임 빠르기 (1 = 8~13초에 한 번)
        public float focusScale = .3f, outageScale = 1.4f;

        P1Mission mission;
        P1BasicControls controls;
        Camera cam;
        float amount, seed;
        bool on = true, moved;
        Vector3 savedPos, shownPos; Quaternion savedRot, shownRot;
        float kickLeft, kickTotal = 1f, kickPower, kickSeed;
        float driftLeft, driftTotal = 1f, driftSeed;

        // 표류: 자세 제어를 잃고 크게 기울며 휘청이다가 천천히 잡힌다
        internal void Drift(float seconds = 4.5f)
        {
            driftTotal = driftLeft = seconds;
            driftSeed = Random.value * 100f;
        }

        // 충돌: 처음에 뒤로 확 밀렸다가 1.4초 동안 덜덜 떨리며 잦아든다
        internal void Impact(float power = 1f)
        {
            float now = kickLeft > 0f ? kickPower * kickLeft / kickTotal : 0f;
            kickPower = Mathf.Max(now, power);
            kickTotal = kickLeft = 1.4f;   // 선체가 크게 울리며 오래 떤다
            kickSeed = Random.value * 100f;
        }

        void OnEnable()
        {
            seed = Random.value * 50f;
            Debug.Log("[HOUSTON P1] 떠다니는 흔들림 켜짐 (F8로 켜기/끄기)");
            if (!GetComponent<P1ShipFloatRestore>()) gameObject.AddComponent<P1ShipFloatRestore>();
        }

        void OnDisable() => Restore();

        void Update()
        {
            if (!mission) mission = FindAnyObjectByType<P1Mission>();
            if (!controls) controls = FindAnyObjectByType<P1BasicControls>();
            var kb = Keyboard.current;
            if (P1HullDamage.TestToolsOn && kb != null && kb.f8Key.wasPressedThisFrame)
            {
                on = !on;
                Debug.Log("[HOUSTON P1] F8: 떠다니는 흔들림 " + (on ? "켜짐" : "꺼짐"));
            }
            float want = !on || HoustonSettings.ReduceMotion || HoustonPauseMenu.Paused ? 0f : 1f;
            if (want > 0f && controls && controls.HasFocus) want = focusScale;
            if (want > 0f && mission && mission.State != null && mission.State.Outage) want *= outageScale;
            amount = Mathf.MoveTowards(amount, want, Time.unscaledDeltaTime * .5f);   // 켜고 끌 때도 2초에 걸쳐 부드럽게
        }

        // 여러 주기를 섞어 규칙이 안 보이게: 6~9초에 한 번 출렁인다
        float Wave(float t, float a, float b, float c) =>
            Mathf.Sin(t * a + seed) * .55f + Mathf.Sin(t * b + seed * 1.7f) * .3f + (Mathf.PerlinNoise(t * c, seed) - .5f) * .3f;

        void LateUpdate()
        {
            Restore();
            float k = 0f, u = 0f;
            if (kickLeft > 0f && !HoustonPauseMenu.Paused)
            {
                kickLeft -= Time.deltaTime;
                u = 1f - Mathf.Clamp01(kickLeft / kickTotal);                 // 0 → 1
                k = kickPower * Mathf.Pow(1f - u, 1.5f) * (HoustonSettings.ReduceMotion ? .25f : 1f);
            }
            float dr = 0f, du = 0f;
            if (driftLeft > 0f && !HoustonPauseMenu.Paused)
            {
                driftLeft -= Time.deltaTime;
                du = 1f - Mathf.Clamp01(driftLeft / driftTotal);                // 0 → 1
                dr = Mathf.Clamp01(du / .08f) * Mathf.Pow(1f - du, .7f) * (HoustonSettings.ReduceMotion ? .25f : 1f);   // 확 기울고 서서히 잡힘
            }
            if (amount <= .001f && k <= .0001f && dr <= .0001f) return;
            if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
            if (!cam) return;
            var tr = cam.transform;
            savedPos = tr.position; savedRot = tr.rotation;
            float t = Time.time * speed;
            var tilt = new Vector3(Wave(t, .61f, 1.13f, .09f) * pitch, Wave(t + 31f, .47f, .83f, .07f) * yaw, Wave(t + 77f, .53f, .97f, .08f) * roll) * amount;
            Vector3 offset = (Vector3.up * Wave(t + 13f, .74f, 1.31f, .11f) * heave + tr.right * Wave(t + 53f, .58f, 1.07f, .1f) * sway) * amount;
            if (dr > 0f)
            {
                // 크고 느린 기우뚱 (1~2초에 한 번) + 자세 제어 엔진이 툭툭 바로잡으려는 작은 떨림
                float q = (Time.time + driftSeed) ;
                float W(float a, float o) => Mathf.Sin(q * a + o) * .7f + (Mathf.PerlinNoise(q * a * .6f, o) - .5f) * .6f;
                float J(float o) => (Mathf.PerlinNoise(q * 13f + o, driftSeed) - .5f) * 2f;
                tilt += new Vector3(W(3.1f, 1f) * 5f + J(3f) * .8f, W(2.3f, 7f) * 6f, W(3.7f, 13f) * 9f + J(9f) * 1.2f) * dr;
                offset += (tr.right * W(2.7f, 21f) * .06f + Vector3.up * W(3.3f, 29f) * .04f) * dr;
            }
            if (k > 0f)
            {
                // 빠르게 덜덜 (초당 약 20번) + 처음 0.1초 동안 뒤·아래로 확 밀림
                float q = Time.time * 21f;
                float N(float o) => (Mathf.PerlinNoise(q + o, kickSeed) - .5f) * 2f;
                float jolt = Mathf.Clamp01(1f - u * 9f);
                tilt += new Vector3(N(0f) * 7f + jolt * 5f, N(11f) * 3.5f, N(23f) * 9f) * k;
                offset += (tr.right * N(37f) * .07f + Vector3.up * (N(51f) * .05f - jolt * .04f) - tr.forward * jolt * .07f) * k;
            }
            tr.SetPositionAndRotation(savedPos + offset, savedRot * Quaternion.Euler(tilt));
            tr.GetPositionAndRotation(out shownPos, out shownRot);
            moved = true;
        }

        // 다음 프레임 맨 처음: 그 사이 다른 코드가 카메라를 옮기지 않았을 때만 원래대로
        internal void Restore()
        {
            if (!moved) return;
            moved = false;
            if (!cam) return;
            var tr = cam.transform;
            tr.GetPositionAndRotation(out var p, out var q);
            if ((p - shownPos).sqrMagnitude < 1e-8f && Quaternion.Angle(q, shownRot) < .01f) tr.SetPositionAndRotation(savedPos, savedRot);
        }
    }

    /// <summary>P1ShipFloat가 더한 흔들림을 다른 코드보다 먼저 되돌린다.</summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class P1ShipFloatRestore : MonoBehaviour
    {
        P1ShipFloat f;
        void Update() { if (!f) f = GetComponent<P1ShipFloat>(); if (f) f.Restore(); }
    }
}
