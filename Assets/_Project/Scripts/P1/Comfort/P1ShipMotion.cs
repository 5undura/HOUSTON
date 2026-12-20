using UnityEngine;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 기체가 움직이는 느낌: 떠다니는 먼지, 천장등의 가끔 깜빡임, 이동 중 엔진음 높낮이, 추진·회전 때 몸이 쏠리는 흔들림.
    /// 조명·엔진·기본 흔들림은 P1ShipAtmosphere가 매 프레임 정한 값 위에 덧붙인다.
    /// "화면 흔들림 줄이기"가 켜져 있으면 흔들림을 끈다. 씬 파일은 그대로 두고 실행 중에만 붙는다.
    /// </summary>
    [DefaultExecutionOrder(1900)]   // P1HumanView(2000) 바로 앞
    public sealed class P1ShipMotion : MonoBehaviour
    {
        public float shake = 0.007f;        // 추진 중 흔들림(미터)
        public float thrustLean = 1.1f;     // 추진할 때 뒤로 젖혀지는 각도
        public float turnLean = 2.4f;       // 회전할 때 옆으로 쏠리는 각도

        P1Mission mission;
        P1HumanView view;
        Transform cam;
        Light lamp;
        AudioSource engine;
        AudioSource impactSound;
        AudioClip impactClip;
        int lastImpact;
        ParticleSystem dust;
        P1Direction heading;
        int turning;                        // -1 왼쪽, 1 오른쪽, 0 회전 안 함
        Vector2 lean, leanSpeed;            // x = 앞뒤, y = 좌우
        Vector3 drift;
        float push;                         // 추진 세기 0~1
        float flickerEnd, nextFlicker, flickerSeed;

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
            if (!mission || !FindAnyObjectByType<P1BasicControls>() || mission.GetComponent<P1ShipMotion>()) return;
            mission.gameObject.AddComponent<P1ShipMotion>().mission = mission;
        }

        void Start()
        {
            var c = Camera.main;
            if (!c) { enabled = false; return; }
            cam = c.transform;
            view = c.GetComponent<P1HumanView>();
            nextFlicker = Time.time + Random.Range(6f, 12f);
            MakeDust();
        }

        void MakeDust()
        {
            var shader = Shader.Find("Sprites/Default");   // 항상 빌드에 들어가는 셰이더
            if (!shader) return;
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false) { name = "P1Dust", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1.2f - new Vector2(x - 3.5f, y - 3.5f).magnitude / 3.5f)));
            tex.Apply();

            var go = new GameObject("P1_Dust");
            go.transform.position = new Vector3(0f, 1.35f, 0f);
            dust = go.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 13f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.007f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.62f, 0.5f, 0.35f), new Color(1f, 0.8f, 0.7f, 0.6f));
            main.maxParticles = 120;
            main.prewarm = true; main.loop = true;
            var emission = dust.emission; emission.rateOverTime = 9f;
            var shape = dust.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(2.5f, 1.5f, 2.5f);
            var noise = dust.noise; noise.enabled = true; noise.strength = 0.018f; noise.frequency = 0.5f; noise.scrollSpeed = 0.15f;
            var fade = dust.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var velocity = dust.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            SetDrift(Vector3.zero);
            var r = dust.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = new Material(shader) { name = "P1Dust", mainTexture = tex };
            r.maxParticleSize = 0.008f;     // 눈앞을 지나가도 커 보이지 않게
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            dust.Play();
        }

        void SetDrift(Vector3 v)
        {
            var velocity = dust.velocityOverLifetime;
            velocity.x = v.x; velocity.y = v.y; velocity.z = v.z;
        }

        void LateUpdate()
        {
            if (mission.State == null) return;
            var s = mission.State;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            if (s.Heading != heading)
            {
                int step = ((int)s.Heading - (int)heading + 4) % 4;
                turning = step == 3 ? -1 : 1;
                heading = s.Heading;
            }
            if (!s.Moving) turning = 0;
            bool thrust = s.Moving && turning == 0;
            push = Mathf.MoveTowards(push, thrust ? 1f : turning != 0 ? 0.45f : 0f, dt * 2.2f);

            // 몸이 쏠렸다가 출렁이며 돌아오는 스프링
            var want = new Vector2(thrust ? -thrustLean : 0f, turning * turnLean);
            leanSpeed += ((want - lean) * 55f - leanSpeed * 7.5f) * dt;
            lean += leanSpeed * dt;

            bool calm = HoustonSettings.ReduceMotion;
            if (s.AYeon) UpdateImpact(s, calm);
            if (view) view.shipTilt = calm ? Vector3.zero : new Vector3(lean.x, 0f, lean.y);
            if (!calm && push > 0.001f)
            {
                float t = Time.time * 9f;   // 느리고 묵직한 떨림 (빠른 떨림은 P1ShipAtmosphere가 이미 준다)
                cam.localPosition += new Vector3(Mathf.PerlinNoise(t, 11f) - 0.5f, (Mathf.PerlinNoise(5f, t) - 0.5f) * 1.4f, 0f) * (2f * shake * push);
            }

            if (dust)
            {
                // 추진하면 먼지가 뒤로, 회전하면 반대쪽으로 밀린다
                drift = Vector3.Lerp(drift, new Vector3(-turning * 0.16f, 0f, thrust ? -0.22f : 0f), 1f - Mathf.Exp(-dt * 2.5f));
                SetDrift(drift + new Vector3(0.006f, -0.004f, 0.004f));
            }

            Engine(dt);
            Flicker(s);
        }

        void UpdateImpact(P1MissionState s, bool calm)
        {
            if (lastImpact != s.ImpactSerial)
            {
                lastImpact = s.ImpactSerial;
                if (!impactSound)
                {
                    impactSound = gameObject.AddComponent<AudioSource>();
                    impactSound.playOnAwake = false;
                    impactClip = P1HullDamage.MakeBang();
                }
                impactSound.Stop();
                impactSound.PlayOneShot(impactClip, s.CanRetryImpact ? .95f : .78f);
            }
            if (!view) return;
            if (calm || s.ImpactLeft <= 0)
            {
                view.impactTilt = Vector3.zero;
                return;
            }

            // 순간적으로 고개가 꺾인 뒤 서로 다른 주기로 반동이 감쇠한다.
            float t = P1MissionState.ImpactDuration - s.ImpactLeft;
            float fade = s.ImpactLeft / P1MissionState.ImpactDuration;
            float side = (lastImpact & 1) == 0 ? 1f : -1f;
            view.impactTilt = new Vector3(
                7f * Mathf.Cos(32f * t) + 1.5f * Mathf.Sin(77f * t),
                side * 3.5f * Mathf.Sin(42f * t),
                side * 5.5f * Mathf.Cos(25f * t)) * (fade * fade * (s.CanRetryImpact ? 1.3f : 1f));
        }

        void OnDestroy()
        {
            if (impactClip) Destroy(impactClip);
        }

        // 출발할 때 낮게 시작해 올라가고, 멈출 때 내려간다
        void Engine(float dt)
        {
            if (!engine)
            {
                var clip = P1Sounds.Engine();
                foreach (var a in mission.GetComponents<AudioSource>()) if (a.clip == clip) engine = a;
                if (!engine) return;
            }
            float pitch = Mathf.Lerp(0.72f, 1.14f, push) + (turning != 0 ? 0.12f : 0f) + (Mathf.PerlinNoise(Time.time * 1.7f, 2f) - 0.5f) * 0.06f
                + 0.35f * mission.State.EngineBoost;   // 확정안 SEQ08 경유지 01: 엔진 가속음
            engine.pitch = Mathf.Lerp(engine.pitch, pitch, 1f - Mathf.Exp(-dt * 6f));
        }

        // 천장등이 가끔 짧게 어두워진다. 이동 중에는 조금 더 자주. 정전 때는 P1ShipAtmosphere의 깜빡임만.
        void Flicker(P1MissionState s)
        {
            if (!lamp)
            {
                var g = GameObject.Find("P1_RedCeilingLamp");
                if (!g) return;
                lamp = g.GetComponent<Light>();
            }
            if (s.Outage) { nextFlicker = Time.time + 4f; flickerEnd = 0f; return; }
            if (Time.time > nextFlicker)
            {
                flickerEnd = Time.time + Random.Range(0.15f, 0.45f);
                nextFlicker = flickerEnd + (s.Moving ? Random.Range(2f, 5f) : Random.Range(9f, 20f));
                flickerSeed = Random.value * 100f;
            }
            // P1ShipAtmosphere가 매 프레임 원래 밝기로 되돌리므로 곱하기만 하면 된다
            if (Time.time < flickerEnd) lamp.intensity *= Mathf.Lerp(0.45f, 1f, Mathf.PerlinNoise(Time.time * 14f, flickerSeed));
            else if (push > 0f) lamp.intensity *= 1f - 0.12f * push * Mathf.PerlinNoise(Time.time * 7f, 3f);
        }
    }
}
