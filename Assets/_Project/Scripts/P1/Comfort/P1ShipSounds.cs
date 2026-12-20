using UnityEngine;
using UnityEngine.InputSystem;

namespace Houston.P1
{
    /// <summary>
    /// 평소 조종실에 깔리는 소리 세 가지 (모두 코드로 만든 소리라 파일이 없다).
    /// 1) 기체 소리: 낮은 기계 울림 + 환기구 바람 소리. 가끔 선체가 온도 차로 "끼익" 삐걱인다. 정전되면 꺼졌다가 복구되면 다시 돌아간다.
    /// 2) 우주 소리: 선체 너머로 낮게 깔리는 웅웅거림. 가끔 작은 우주 먼지가 선체에 "톡" 부딪힌다. 정전 중 조용할 때 더 잘 들린다.
    /// 3) 숨소리: 화면의 숨 흔들림(P1HumanView)과 같은 박자로 들이쉬고 내쉰다. 충돌·연료 경고·정전 때는 가빠지고 커졌다가 천천히 가라앉는다 (전등 깜빡임에는 반응 안 함).
    ///    실제 녹음(Resources/Audio/SFX_P1_Breath: Freesound 471080 "Deep Inhales and Exhales" by Sheyvan, CC0)에서 들숨 6개·날숨 7개를 골라 쓴다. 파일이 없으면 코드로 만든 숨소리.
    /// Test_Wonwoo_Horror 씬에 놓인 P1HullDamage가 실행 중에 붙인다. F9로 켜고 끈다.
    /// </summary>
    [DefaultExecutionOrder(32004)]
    public sealed class P1ShipSounds : MonoBehaviour
    {
        [Range(0f, 1f)] public float shipVolume = .2f, spaceVolume = .12f, breathVolume = .136f, tenseBreathVolume = .272f;   // 숨소리 (사용자 확인: 두 번 줄임, -30% 후 -20%)
        const int Rate = 44100;
        const float CalmRate = 1.35f;   // P1HumanView의 숨 박자 (약 4.6초에 한 번)

        P1Mission mission;
        P1HullDamage hull;
        AudioSource ship, space, breath, pointSrc;
        AudioClip creak, tick, inhale, exhale, inhaleFast, exhaleFast;
        AudioClip[] inhales, exhales;   // 녹음된 숨 (들숨·날숨 여러 개)
        int lastIn = -1, lastOut = -1;

        // SFX_P1_Breath.wav 안의 숨 조각 (초): 들숨 여부, 시작, 길이. tools: 471080 원본에서 깨끗한 숨만 골라 소리 크기를 맞춰 이은 파일
        struct Piece { public bool inhale; public float start, length; public Piece(bool i, float s, float l) { inhale = i; start = s; length = l; } }
        static readonly Piece[] Pieces =
        {
            new Piece(true, 0f, 1.35f), new Piece(true, 1.5f, 1.64f), new Piece(true, 3.29f, 1.53f),
            new Piece(true, 4.97f, 1.59f), new Piece(true, 6.71f, 1.41f), new Piece(true, 8.27f, 1.61f),
            new Piece(false, 10.03f, 1.32f), new Piece(false, 11.5f, 1.5f), new Piece(false, 13.15f, 2.03f),
            new Piece(false, 15.33f, 1.17f), new Piece(false, 16.65f, 1.6f), new Piece(false, 18.4f, 1.51f),
            new Piece(false, 20.06f, 1.52f),
        };
        Vector3 center;
        bool on = true, ready;
        float shipLevel = 1f, mute = 1f, tension, phase;
        int half;
        float nextCreak, nextTick;

        void Update()
        {
            if (!ready) { Setup(); return; }
            var s = mission.State;
            if (s == null) return;
            float dt = Time.unscaledDeltaTime;

            var kb = Keyboard.current;
            if (P1HullDamage.TestToolsOn && kb != null && kb.f9Key.wasPressedThisFrame)
            {
                on = !on;
                Debug.Log("[HOUSTON P1] F9: 배경 소리(기체·우주·숨소리) " + (on ? "켜짐" : "꺼짐"));
            }
            mute = Mathf.MoveTowards(mute, on && !HoustonPauseMenu.Paused ? 1f : 0f, dt * 1.5f);
            bool ending = s.Ending != P1Ending.None || s.Stage == P1Stage.Ending;

            // 1) 기체 소리: 정전이면 기계가 멈추며 소리가 내려가고, 복구되면 다시 올라간다
            float shipWant = s.Outage ? 0f : 1f;
            shipLevel = Mathf.MoveTowards(shipLevel, shipWant, dt * (shipWant > shipLevel ? .5f : .7f));
            ship.volume = shipVolume * mute * shipLevel;
            ship.pitch = Mathf.Lerp(.55f, 1f, shipLevel);

            // 2) 우주 소리: 기계가 조용해지면 바깥이 더 잘 들린다
            space.volume = spaceVolume * mute * Mathf.Lerp(1.35f, 1f, shipLevel);

            float now = Time.time;
            if (now > nextCreak)
            {
                nextCreak = now + (s.EmergencyAlarm || s.Outage ? Random.Range(12f, 25f) : Random.Range(30f, 70f));
                if (!ending) PlayAt(creak, Random.Range(.25f, .4f), Random.Range(.85f, 1.15f));
            }
            if (now > nextTick)
            {
                nextTick = now + Random.Range(18f, 45f);
                if (!ending) StartCoroutine(Ticks(Random.value < .35f ? Random.Range(2, 4) : 1));
            }

            // 3) 숨소리
            // 충돌(6초)·연료 경고·정전 때 가빠진다. 주기적인 전등 깜빡임에는 반응하지 않는다 (너무 잦아서)
            bool hitRecently = hull && now - hull.LastHit < 6f;
            float want = s.EmergencyAlarm || s.Outage || hitRecently ? 1f : 0f;
            tension = Mathf.MoveTowards(tension, want, dt * (want > tension ? 1.2f : .12f));   // 금방 가빠지고 8초쯤에 걸쳐 가라앉는다
            float rate = Mathf.Lerp(CalmRate, 2.5f, tension);
            phase += rate * Time.deltaTime;
            if (tension < .01f)   // 평온할 때는 화면의 숨 흔들림과 박자를 천천히 맞춘다
            {
                float diff = Mathf.DeltaAngle(phase * Mathf.Rad2Deg, now * CalmRate * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                phase += Mathf.Clamp(diff, -.25f * dt, .25f * dt);
            }
            // sin이 가장 낮을 때 들이쉬기 시작, 가장 높을 때 내쉬기 시작 (P1HumanView: 들이쉬면 시선이 살짝 위로)
            int h = Mathf.FloorToInt((phase + Mathf.PI * .5f) / Mathf.PI);
            if (h != half)
            {
                half = h;
                if (!ending && mute > .01f)
                {
                    bool fast = tension > .5f;
                    bool inBreath = (h & 1) == 0;
                    AudioClip clip;
                    if (inhales != null)
                    {
                        // 녹음된 숨: 같은 조각이 연달아 나오지 않게 고르고, 가쁠 때는 짧은 조각을 조금 빠르게
                        clip = inBreath ? Pick(inhales, ref lastIn, fast) : Pick(exhales, ref lastOut, fast);
                        breath.pitch = fast ? Random.Range(1.12f, 1.18f) : Random.Range(.97f, 1.03f);
                    }
                    else
                    {
                        clip = inBreath ? (fast ? inhaleFast : inhale) : (fast ? exhaleFast : exhale);
                        breath.pitch = Random.Range(.96f, 1.04f);
                    }
                    breath.PlayOneShot(clip, Mathf.Lerp(breathVolume, tenseBreathVolume, tension) * mute);
                }
            }
        }

        // 가쁠 때는 1.45초보다 짧은 조각만 (빠르게 틀어도 다음 숨과 겹치지 않게)
        static AudioClip Pick(AudioClip[] list, ref int last, bool fast)
        {
            int tries = 0, i;
            do { i = Random.Range(0, list.Length); tries++; }
            while (tries < 12 && (i == last || (fast && list[i].length > 1.45f)));
            last = i;
            return list[i];
        }

        // 녹음 파일을 숨 조각마다 따로 잘라 둔다
        void LoadRecordedBreath()
        {
            var src = Resources.Load<AudioClip>("Audio/SFX_P1_Breath");
            if (!src || src.loadState == AudioDataLoadState.Failed) return;
            if (src.loadState != AudioDataLoadState.Loaded) src.LoadAudioData();
            var all = new float[src.samples * src.channels];
            if (!src.GetData(all, 0)) return;
            var ins = new System.Collections.Generic.List<AudioClip>();
            var outs = new System.Collections.Generic.List<AudioClip>();
            int ch = src.channels, hz = src.frequency;
            foreach (var p in Pieces)
            {
                int a = Mathf.Clamp(Mathf.RoundToInt(p.start * hz), 0, src.samples - 1);
                int len = Mathf.Clamp(Mathf.RoundToInt(p.length * hz), 1, src.samples - a);
                var d = new float[len * ch];
                System.Array.Copy(all, a * ch, d, 0, len * ch);
                var c = AudioClip.Create((p.inhale ? "P1_BreathIn_" : "P1_BreathOut_") + (p.inhale ? ins.Count : outs.Count), len, ch, hz, false);
                c.SetData(d, 0);
                (p.inhale ? ins : outs).Add(c);
            }
            if (ins.Count == 0 || outs.Count == 0) return;
            inhales = ins.ToArray(); exhales = outs.ToArray();
        }

        System.Collections.IEnumerator Ticks(int n)
        {
            Vector3 at = WallPoint();
            for (int i = 0; i < n; i++)
            {
                PlayAt(tick, Random.Range(.2f, .38f), Random.Range(.85f, 1.2f), at + Random.insideUnitSphere * .15f);
                yield return new WaitForSeconds(Random.Range(.12f, .5f));
            }
        }

        // 조종실 벽 어딘가 (팔각형 방, 반지름 약 1.6m)
        Vector3 WallPoint()
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            return center + new Vector3(Mathf.Cos(a) * 1.6f, Random.Range(.4f, 2.2f), Mathf.Sin(a) * 1.6f);
        }

        void PlayAt(AudioClip clip, float vol, float pitch) => PlayAt(clip, vol, pitch, WallPoint());

        void PlayAt(AudioClip clip, float vol, float pitch, Vector3 at)
        {
            if (mute < .01f || !clip) return;
            pointSrc.transform.position = at;
            pointSrc.pitch = pitch;
            pointSrc.PlayOneShot(clip, vol * mute);
        }

        void Setup()
        {
            if (!mission) mission = FindAnyObjectByType<P1Mission>();
            if (!mission || mission.State == null) return;
            hull = GetComponent<P1HullDamage>();
            var cabin = GameObject.Find("P1_Cabin_01");
            center = cabin ? cabin.transform.position : Vector3.zero;

            ship = Loop("P1_ShipHum", MakeShipHum(), shipVolume);
            space = Loop("P1_SpaceDrone", MakeSpaceDrone(), spaceVolume);
            breath = Source("P1_Breath", 1f);   // 크기는 PlayOneShot에 넘기는 값으로 정한다 (스피커 볼륨이 0이면 아무 소리도 안 난다)
            var go = new GameObject("P1_HullSound");
            go.transform.SetParent(transform, false);
            pointSrc = go.AddComponent<AudioSource>();
            pointSrc.playOnAwake = false; pointSrc.spatialBlend = .8f; pointSrc.minDistance = .8f; pointSrc.maxDistance = 6f; pointSrc.dopplerLevel = 0f;

            creak = MakeCreak(); tick = MakeTick();
            inhale = MakeBreath(true, false); exhale = MakeBreath(false, false);
            inhaleFast = MakeBreath(true, true); exhaleFast = MakeBreath(false, true);
            LoadRecordedBreath();

            phase = Time.time * CalmRate;
            half = Mathf.FloorToInt((phase + Mathf.PI * .5f) / Mathf.PI);
            nextCreak = Time.time + Random.Range(15f, 30f);
            nextTick = Time.time + Random.Range(8f, 20f);
            ready = true;
            Debug.Log($"[HOUSTON P1] 배경 소리 켜짐: 기체 소리·우주 소리·숨소리({(inhales != null ? $"녹음 들숨 {inhales.Length}·날숨 {exhales.Length}" : "코드로 만든 소리")}) (F9로 켜기/끄기)");
        }

        AudioSource Source(string name, float vol)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = 0f; a.volume = vol;
            return a;
        }

        AudioSource Loop(string name, AudioClip clip, float vol)
        {
            var a = Source(name, vol);
            a.clip = clip; a.loop = true;
            a.time = Random.Range(0f, clip.length * .9f);
            a.Play();
            return a;
        }

        // ───────────────────────── 코드로 만든 소리 ─────────────────────────

        static AudioClip Clip(string name, float[] d, float peakTo = .9f)
        {
            float peak = 0f;
            foreach (var v in d) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0f) for (int i = 0; i < d.Length; i++) d[i] *= peakTo / peak;
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        // 끝 1초를 처음 1초에 겹쳐 이음매 없이 반복되게 한다 (노이즈는 주기가 없으므로)
        static float[] Seamless(float[] d, int keep)
        {
            int fade = d.Length - keep;
            var o = new float[keep];
            for (int i = 0; i < keep; i++) o[i] = d[i];
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                o[i] = d[i] * Mathf.Sqrt(k) + d[keep + i] * Mathf.Sqrt(1f - k);
            }
            return o;
        }

        static float LowPass(ref float y, float x, float a) { y += a * (x - y); return y; }
        static float Coef(float hz) => 1f - Mathf.Exp(-2f * Mathf.PI * hz / Rate);

        // 상태변수 필터: band 출력 (q가 작을수록 좁고 울린다)
        struct Band
        {
            float low, band;
            public float Run(float x, float hz, float q)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(hz, Rate * .2f) / Rate);
                float high = x - low - q * band;
                band += f * high; low += f * band;
                return band;
            }
        }

        // 1) 기체 소리 12초 반복: 58·62Hz 맥놀이(기계 울림) + 116·174·232Hz 배음(노트북 스피커에서도 들리게) + 환기구 바람 + 아주 작은 전기음
        static AudioClip MakeShipHum()
        {
            const float L = 12f;
            int n = (int)(Rate * (L + 1f)), keep = (int)(Rate * L);
            var d = new float[n];
            var rnd = new System.Random(71);
            float lp1 = 0f, lp2 = 0f; var hiss = new Band();
            float aLow = Coef(420f), aLow2 = Coef(90f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = 2f * Mathf.PI * t;
                float drone = .4f * Mathf.Sin(w * 58f) + .3f * Mathf.Sin(w * 62f + .7f) + .36f * Mathf.Sin(w * 116f + .3f)
                            + .2f * Mathf.Sin(w * 174f + 1.1f) + .1f * Mathf.Sin(w * 232f + 2f);
                drone *= .82f + .18f * Mathf.Sin(w / L * 2f);
                float white = (float)(rnd.NextDouble() * 2.0 - 1.0);
                float vent = LowPass(ref lp1, white, aLow) * 2.2f - LowPass(ref lp2, white, aLow2) * 1.2f;   // 90~420Hz 바람
                vent += hiss.Run(white, 1500f, 1.2f) * .12f;                                                     // 쉬익 하는 공기
                vent *= .85f + .15f * Mathf.Sin(w / 6f);
                float whine = .006f * Mathf.Sin(w * 2400f) * (.5f + .5f * Mathf.Sin(w / 4f));
                d[i] = drone * .5f + vent * .9f + whine;
            }
            return Clip("P1_ShipHum", Seamless(d, keep), .7f);
        }

        // 2) 우주 소리 16초 반복: 73.4·73.7Hz 느린 맥놀이 + 110·146.9Hz, 천천히 쓸리는 바람 같은 노이즈, 아주 작은 높은 울림 (16초에 딱 맞는 주파수라 이음매가 없다)
        static AudioClip MakeSpaceDrone()
        {
            const float L = 16f;
            int n = (int)(Rate * (L + 1f)), keep = (int)(Rate * L);
            var d = new float[n];
            var rnd = new System.Random(19);
            var air = new Band();
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = 2f * Mathf.PI * t;
                float pad = .4f * Mathf.Sin(w * 73.4375f) + .36f * Mathf.Sin(w * 73.6875f + 1f)
                          + .3f * Mathf.Sin(w * 110f + .4f) * (.6f + .4f * Mathf.Sin(w / L * 2f))
                          + .2f * Mathf.Sin(w * 146.875f + 2f) * (.5f + .5f * Mathf.Sin(w / L * 3f + 1f));
                float sweep = 450f + 300f * Mathf.Sin(w / L);
                float white = (float)(rnd.NextDouble() * 2.0 - 1.0);
                float wind = air.Run(white, sweep, .35f) * (.6f + .4f * Mathf.Sin(w / L * 2f + 2f));
                float shimmer = .025f * Mathf.Sin(w * 1760f) * Mathf.Max(0f, Mathf.Sin(w / L * 2f - 1f));
                d[i] = pad * .5f + wind * 1.1f + shimmer;
            }
            return Clip("P1_SpaceDrone", Seamless(d, keep), .7f);
        }

        // 선체가 온도 차로 늘었다 줄며 나는 "끼이익" (낮은 마찰음이 끊어지며 이어진다)
        static AudioClip MakeCreak()
        {
            int n = (int)(Rate * 1.3f);
            var d = new float[n];
            var rnd = new System.Random(5);
            var b1 = new Band(); var b2 = new Band();
            float ph = 0f, grip = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, u = t / 1.3f;
                float hz = Mathf.Lerp(78f, 52f, u) * (1f + .04f * Mathf.Sin(t * 23f));
                ph += hz / Rate; if (ph > 1f) ph -= 1f;
                float saw = ph * 2f - 1f;
                if (rnd.NextDouble() < 26.0 / Rate) grip = 1f;   // 붙었다 미끄러지는 마찰
                grip *= .9995f;
                float env = Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.15f)) * (.55f + .45f * grip);
                float x = saw * env;
                d[i] = b1.Run(x, 320f, .5f) * .7f + b2.Run(x, 640f, .4f) * .35f;
            }
            return Clip("P1_HullCreak", d, .8f);
        }

        // 작은 우주 먼지가 선체에 "톡": 짧은 충격 + 금속 울림 두 개 + 낮은 쿵
        static AudioClip MakeTick()
        {
            int n = (int)(Rate * .35f);
            var d = new float[n];
            var rnd = new System.Random(3);
            var r1 = new Band(); var r2 = new Band(); var r3 = new Band();
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float hitN = i < 90 ? (float)(rnd.NextDouble() * 2.0 - 1.0) * (1f - i / 90f) : 0f;
                d[i] = r1.Run(hitN, 1850f, .03f) * Mathf.Exp(-t * 18f) * .5f
                     + r2.Run(hitN, 3150f, .04f) * Mathf.Exp(-t * 26f) * .3f
                     + r3.Run(hitN, 190f, .2f) * Mathf.Exp(-t * 30f) * 1.4f;
            }
            return Clip("P1_DebrisTick", d, .85f);
        }

        // 숨소리: 들이쉬기는 조금 높고 점점 커지다 멈추고, 내쉬기는 낮고 따뜻하게 빠르게 나왔다 길게 잦아든다. 가쁜 숨은 짧고 떨린다.
        static AudioClip MakeBreath(bool inBreath, bool fast)
        {
            float len = inBreath ? (fast ? .85f : 1.55f) : (fast ? 1.05f : 2.05f);
            int n = (int)(Rate * len);
            var d = new float[n];
            var rnd = new System.Random((inBreath ? 11 : 23) + (fast ? 100 : 0));
            var b1 = new Band(); var b2 = new Band();
            float lp = 0f, aLp = Coef(2600f);
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n, t = (float)i / Rate;
                float env = inBreath ? Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, u / .75f)) * Mathf.Clamp01((1f - u) / .12f)
                                     : Mathf.Clamp01(u / .12f) * Mathf.Pow(1f - u, 1.6f);
                if (fast) env *= .8f + .2f * Mathf.Sin(t * 2f * Mathf.PI * 7f);   // 떨림
                float white = LowPass(ref lp, (float)(rnd.NextDouble() * 2.0 - 1.0), aLp);
                float x = inBreath ? b1.Run(white, Mathf.Lerp(700f, 1150f, u), .9f) + b2.Run(white, 2200f, 1.2f) * .2f
                                   : b1.Run(white, Mathf.Lerp(560f, 380f, u), .8f) + b2.Run(white, 1100f, 1.1f) * .45f;
                d[i] = x * env;
            }
            return Clip(inBreath ? (fast ? "P1_InhaleFast" : "P1_Inhale") : (fast ? "P1_ExhaleFast" : "P1_Exhale"), d, .8f);
        }
    }
}
