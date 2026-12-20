using UnityEngine;
using UnityEngine.InputSystem;

namespace Houston.P1
{
    /// <summary>
    /// SEQ03(소행성대 비행)부터 기체 밖에서 정체 모를 크리쳐 소리가 가끔 들린다.
    /// 소리는 코드로 만든다(외부 파일 없음, 저작권 걱정 없음): 딸깍거리는 울음, 선체를 더듬는 듯한 긁힘·두드림, 멀리서 길게 우는 소리.
    /// 선체 너머라 먹먹하게(높은 소리를 걸러 냄), 조종실 밖 무작위 방향에서 들리고, 우는 동안 천천히 옆으로 지나간다.
    /// 처음 20~35초 뒤, 그다음 35~70초마다 (정전 중에는 조금 더 자주). 충돌·표류 직후에는 잠시 미룬다.
    /// Test_Wonwoo_Horror 씬에 놓인 P1HullDamage가 실행 중에 붙인다. F12로 바로 들어 본다. 미션은 읽기만 한다.
    /// </summary>
    public sealed class P1CreatureSounds : MonoBehaviour
    {
        const int Rate = 44100;
        [Range(0f, 1f)] public float volume = .75f;
        public Vector2 firstDelay = new Vector2(20f, 35f), interval = new Vector2(35f, 70f);

        P1Mission mission;
        P1HullDamage hull;
        AudioSource src;
        AudioClip[] clips = new AudioClip[0];
        string[] names = new string[0];
        float nextAt = -1f, moveStart, moveEnd;
        Vector3 center, from, to;
        int last = -1;
        bool started;

        void Start()
        {
            mission = FindAnyObjectByType<P1Mission>();
            hull = GetComponent<P1HullDamage>();
            var cabin = GameObject.Find("P1_Cabin_01");
            center = cabin ? cabin.transform.position + Vector3.up * 1.2f : (Camera.main ? Camera.main.transform.position : Vector3.zero);
            clips = new[] { Chitter(5), Scratch(7), Howl(9) };   // 낮은 신음은 사용자 요청으로 뺐다
            names = new[] { "딸깍 울음", "선체 긁힘", "먼 울음" };
            var go = new GameObject("P1_CreatureOutside");
            go.transform.SetParent(transform, false);
            src = go.AddComponent<AudioSource>();
            src.playOnAwake = false; src.loop = false;
            src.spatialBlend = .85f;                      // 어느 쪽에서 나는지 느껴지게
            src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 1.5f; src.maxDistance = 14f;
            src.dopplerLevel = 0f;
            var lp = go.AddComponent<AudioLowPassFilter>(); lp.cutoffFrequency = 1400f;   // 선체 너머라 먹먹하게
            Debug.Log("[HOUSTON P1] 기체 밖 크리쳐 소리 준비됨 (SEQ03부터, F12로 바로 듣기)");
        }

        void Update()
        {
            var s = mission ? mission.State : null;
            if (s == null || !src) return;
            var kb = Keyboard.current;
            if (P1HullDamage.TestToolsOn && kb != null && kb.f12Key.wasPressedThisFrame) { Play(); Debug.Log("[HOUSTON P1] F12: 크리쳐 소리"); }

            bool active = s.Stage >= P1Stage.FlightToA && s.Stage != P1Stage.Ending && s.Ending == P1Ending.None;
            if (!active) { started = false; nextAt = -1f; }
            else if (!started) { started = true; nextAt = Time.time + Random.Range(firstDelay.x, firstDelay.y); }

            if (active && nextAt > 0f && Time.time >= nextAt && !HoustonPauseMenu.Paused)
            {
                if (hull && Time.time - hull.LastHit < 5f) nextAt = Time.time + 4f;   // 충돌·표류 연출과 겹치지 않게
                else
                {
                    Play();
                    float wait = Random.Range(interval.x, interval.y) * (s.Outage ? .7f : 1f);
                    nextAt = Time.time + wait;
                }
            }

            // 우는 동안 기체 옆을 천천히 지나간다
            if (src.isPlaying && moveEnd > moveStart)
            {
                float u = Mathf.Clamp01((Time.time - moveStart) / (moveEnd - moveStart));
                src.transform.position = Vector3.Slerp(from - center, to - center, u) + center;
            }
        }

        void Play()
        {
            if (clips.Length == 0) return;
            int i; do i = Random.Range(0, clips.Length); while (clips.Length > 1 && i == last);
            last = i;
            var clip = clips[i];
            // 조종실 밖 무작위 방향 (위·아래 조금, 앞뒤좌우 아무 데나)에서 시작해 옆으로 40~90도 지나간다
            float a = Random.Range(0f, 360f), sweep = Random.Range(40f, 90f) * (Random.value < .5f ? -1f : 1f);
            float y = Random.Range(-1f, 1.5f), dist = Random.Range(3.2f, 5f);
            from = center + Quaternion.Euler(0f, a, 0f) * Vector3.forward * dist + Vector3.up * y;
            to = center + Quaternion.Euler(0f, a + sweep, 0f) * Vector3.forward * dist + Vector3.up * y;
            src.transform.position = from;
            moveStart = Time.time; moveEnd = Time.time + clip.length;
            src.pitch = Random.Range(.88f, 1.08f);
            src.clip = clip; src.volume = volume;
            src.Play();
            Debug.Log($"[HOUSTON P1] 기체 밖 크리쳐 소리: {names[i]} ({clip.length:0.0}초)");
        }

        void OnDestroy() { foreach (var c in clips) if (c) Destroy(c); }

        // ───────────────────────── 코드로 만든 소리 ─────────────────────────

        static AudioClip Clip(string name, float[] d)
        {
            // 멀리서 울리는 느낌: 짧은 메아리 몇 개
            var e = new float[d.Length + Rate];
            int[] dl = { (int)(.07f * Rate), (int)(.13f * Rate), (int)(.23f * Rate), (int)(.37f * Rate) };
            float[] g = { .35f, .25f, .18f, .12f };
            for (int i = 0; i < d.Length; i++)
            {
                e[i] += d[i];
                for (int k = 0; k < dl.Length; k++) if (i + dl[k] < e.Length) e[i + dl[k]] += d[i] * g[k];
            }
            float peak = 0f;
            foreach (var v in e) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0f) for (int i = 0; i < e.Length; i++) e[i] *= .9f / peak;
            int fade = Rate / 4;
            for (int i = 0; i < fade; i++) e[e.Length - 1 - i] *= (float)i / fade;
            var c = AudioClip.Create(name, e.Length, 1, Rate, false);
            c.SetData(e, 0);
            return c;
        }

        // 2극 공명 필터(목소리의 모음 같은 울림)
        struct Reso
        {
            float y1, y2;
            public float Run(float x, float f, float q)
            {
                float w = 2f * Mathf.PI * f / Rate, r = Mathf.Exp(-w / (2f * q));
                float y = x * (1f - r) + 2f * r * Mathf.Cos(w) * y1 - r * r * y2;
                y2 = y1; y1 = y;
                return y;
            }
        }

        // 딸깍 울음: 곤충처럼 빠르게 딸깍딸깍 우는 소리가 몇 번 이어진다 (낮은 딸깍, 날카롭지 않게)
        static AudioClip Chitter(int seed)
        {
            var rng = new System.Random(seed);
            int n = (int)(Rate * 2.6f);
            var d = new float[n];
            float t0 = .05f;
            for (int burst = 0; burst < 3; burst++)
            {
                float blen = .35f + (float)rng.NextDouble() * .45f, rate = 22f + (float)rng.NextDouble() * 14f;
                for (float t = 0f; t < blen; t += 1f / rate * (.8f + (float)rng.NextDouble() * .4f))
                {
                    int s0 = (int)((t0 + t) * Rate);
                    float f = 420f + (float)rng.NextDouble() * 380f, amp = Mathf.Sin(Mathf.PI * t / blen) * (.6f + (float)rng.NextDouble() * .4f);
                    for (int j = 0; j < Rate / 40 && s0 + j < n; j++)
                    {
                        float tt = (float)j / Rate;
                        d[s0 + j] += Mathf.Sin(2 * Mathf.PI * f * tt) * Mathf.Exp(-tt * 90f) * amp;
                    }
                }
                t0 += blen + .2f + (float)rng.NextDouble() * .35f;
            }
            return Clip("CreatureChitter" + seed, d);
        }

        // 선체 긁힘: 무언가 바깥 벽을 천천히 긁고 지나가며 둔탁하게 두세 번 두드린다 (낮은 소리 위주)
        static AudioClip Scratch(int seed)
        {
            var rng = new System.Random(seed);
            int n = (int)(Rate * 3.4f);
            var d = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float w = (float)rng.NextDouble() * 2 - 1;
                lp += (w - lp) * .05f; lp2 += (lp - lp2) * .2f;
                float grain = Mathf.PerlinNoise(t * 38f, 1.7f);                          // 거칠게 끊기는 긁힘
                float drag = Mathf.Clamp01(t * 2f) * Mathf.Clamp01((2.4f - t) * 2f);
                d[i] = (lp - lp2 * .6f) * 3f * grain * grain * drag;
            }
            foreach (float at in new[] { 2.55f, 2.85f, 3.05f })
            {
                int s0 = (int)(at * Rate);
                for (int j = 0; j < Rate / 3 && s0 + j < n; j++)
                {
                    float tt = (float)j / Rate;
                    d[s0 + j] += (Mathf.Sin(2 * Mathf.PI * 70f * tt) + .5f * Mathf.Sin(2 * Mathf.PI * 140f * tt)) * Mathf.Exp(-tt * 14f) * .9f;
                }
            }
            return Clip("CreatureScratch" + seed, d);
        }

        // 먼 울음: 고래처럼 길게 올라갔다 내려오는 울음 (멀리서)
        static AudioClip Howl(int seed)
        {
            var rng = new System.Random(seed);
            float len = 4.5f;
            int n = (int)(Rate * len);
            var d = new float[n];
            float ph = 0f;
            Reso a = default;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, u = t / len;
                float f = 140f + 170f * Mathf.Sin(Mathf.PI * Mathf.Pow(u, .7f)) - 40f * u;
                ph += 2 * Mathf.PI * f / Rate;
                float x = Mathf.Sin(ph) + .45f * Mathf.Sin(ph * 2f) + .2f * Mathf.Sin(ph * 3f) + ((float)rng.NextDouble() * 2 - 1) * .08f;
                float y = a.Run(x, f * 2.2f, 3f) * .5f + x * .6f;
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 2f) * (1f + .2f * Mathf.Sin(t * 2 * Mathf.PI * 3f));
                d[i] = y * env;
            }
            return Clip("CreatureHowl" + seed, d);
        }
    }
}
