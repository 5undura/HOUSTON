using UnityEngine;

namespace Houston.P1
{
    /// <summary>
    /// 노션 SEQ04·05 연출: 정전(SX6543) 때 조명 꺼짐·경보·흔들림, SEQ05(경로 이탈) 때 붉은 비상등과 알아들을 수 없는 방송.
    /// 이동 중에는 미세한 흔들림. P1Polish가 자동으로 붙인다.
    /// </summary>
    public sealed class P1ShipAtmosphere : MonoBehaviour
    {
        P1Mission mission;
        Light[] lights;
        float[] baseIntensity;
        Renderer[] warning;
        MaterialPropertyBlock mpb;
        AudioSource alarm, engine, chatter;
        Transform cam;
        Vector3 camBase;
        bool camBaseSet;
        bool wasOutage, wasFuelAlarm;
        float lossSeconds;
        float outageT;
        UnityEngine.UI.Image dark;
        float ambient0 = -1f;
        Color ambientColor0;

        // 2026-12-12 사용자: "P1은 좀 더 어둡고 톤이 빨간색" → 회색 하늘빛 주변광·흰 태양광 대신 어두운 붉은 조명
        public static Color MoodAmbient = new Color(0.075f, 0.022f, 0.02f);
        public static Color MoodSun = new Color(1f, 0.32f, 0.26f);
        public const float MoodSunIntensity = 0.3f;

        void ApplyRedMood()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = MoodAmbient;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l.type == LightType.Directional) { l.color = MoodSun; l.intensity = MoodSunIntensity; }
            // 천장 쪽 붉은 비상 조명 하나 + 발밑에서 올라오는 아주 약한 붉은빛
            var c = Camera.main;
            Vector3 p = c ? c.transform.position : new Vector3(0, 1.6f, 0);
            AddLamp("P1_RedCeilingLamp", p + Vector3.up * 0.9f, new Color(1f, 0.24f, 0.17f), 1.1f, 4.5f, LightShadows.Soft);
            AddLamp("P1_RedFloorGlow", p + Vector3.down * 1.2f, new Color(0.9f, 0.1f, 0.06f), 0.35f, 2.5f, LightShadows.None);
        }

        static void AddLamp(string name, Vector3 pos, Color color, float intensity, float range, LightShadows shadows)
        {
            if (GameObject.Find(name)) return;
            var l = new GameObject(name).AddComponent<Light>();
            l.type = LightType.Point; l.transform.position = pos;
            l.color = color; l.intensity = intensity; l.range = range; l.shadows = shadows;
        }

        public static void Attach(P1Mission m)
        {
            if (!m || m.GetComponent<P1ShipAtmosphere>()) return;
            m.gameObject.AddComponent<P1ShipAtmosphere>().mission = m;
        }

        void Start()
        {
            if (!mission) mission = GetComponent<P1Mission>();
            ApplyRedMood();
            lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) baseIntensity[i] = lights[i].intensity;
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                if (r.name.StartsWith("WarningLight")) list.Add(r);
            warning = list.ToArray();
            mpb = new MaterialPropertyBlock();
            alarm = Loop(P1Sounds.Alarm(), 0.35f);
            engine = Loop(P1Sounds.Engine(), 0.25f);
            chatter = Loop(P1Sounds.Chatter(), 0.3f);
            var c = Camera.main; if (c) cam = c.transform;
            // 정전 때 화면 전체를 어둡게 (주변광이 강한 씬이라 조명만 줄여서는 티가 덜 남)
            var cv = HoustonUI.Canvas("P1_Blackout", 3);
            dark = HoustonUI.Fill(cv.transform, new Color(0, 0, 0, 0));
            dark.raycastTarget = false;
            ambient0 = RenderSettings.ambientIntensity;
            ambientColor0 = RenderSettings.ambientLight;
        }

        AudioSource Loop(AudioClip clip, float vol)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.clip = clip; a.loop = true; a.volume = vol; a.spatialBlend = 0; a.playOnAwake = false;
            return a;
        }

        void Update()
        {
            if (!mission || mission.State == null) return;
            var s = mission.State;
            bool outage = s.Outage;
            // 확정안 SEQ07~08: 귀환 연료 부족(SX3852)부터 E-4 도착까지 경고음·붉은 경고등
            bool shipLost = s.Ending == P1Ending.Overload;
            lossSeconds = shipLost ? lossSeconds + Time.deltaTime : 0f;
            bool fuelAlarm = s.EmergencyAlarm || (shipLost && lossSeconds < .8f);
            bool redAlert = s.Stage == P1Stage.CourseCorrection || fuelAlarm;
            if (fuelAlarm && !wasFuelAlarm) P2.P2Sfx.Play(P2.P2Sfx.Kind.Error, 0.9f);
            wasFuelAlarm = fuelAlarm;
            if (outage && !wasOutage) { outageT = 0; P2.P2Sfx.Play(P2.P2Sfx.Kind.Error, 0.9f); }
            wasOutage = outage;
            outageT += Time.unscaledDeltaTime;

            // 조명: 정전이면 거의 꺼지고 가끔 깜빡임
            float k = 1f;
            if (outage) k = outageT < 0.6f ? (Random.value < 0.5f ? 0.05f : 0.6f) : (Random.value < 0.01f ? 0.35f : 0.06f);
            else if (fuelAlarm) k = Random.value < 0.02f ? 0.3f : 0.55f;   // E-4 도착하면 조명 복구
            if (shipLost) k *= Mathf.Clamp01(1f - lossSeconds);
            for (int i = 0; i < lights.Length; i++) if (lights[i]) lights[i].intensity = baseIntensity[i] * k;
            RenderSettings.ambientIntensity = ambient0 * Mathf.Lerp(0.15f, 1f, k);
            RenderSettings.ambientLight = ambientColor0 * Mathf.Lerp(0.15f, 1f, k);   // Flat 주변광은 색으로 줄여야 함
            if (dark)
            {
                float a = outage || fuelAlarm ? Mathf.Lerp(0.45f, 0.15f, k) : 0f;
                if (shipLost) a = Mathf.SmoothStep(0f, 1f, lossSeconds);
                var dc = dark.color; dc.a = Mathf.MoveTowards(dc.a, a, Time.unscaledDeltaTime * (outage ? 6f : 1.2f)); dark.color = dc;
            }

            // 비상등: 정전=주황 회전, SEQ05=붉은 점멸
            float blink = Mathf.PingPong(Time.unscaledTime * 2.2f, 1f);
            Color wc = outage ? new Color(1f, .35f, 0f) * (0.3f + 2.5f * blink) :
                       redAlert ? new Color(1f, 0f, 0f) * (0.2f + 3f * blink) : Color.black;
            foreach (var r in warning)
            {
                if (!r) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", wc);
                mpb.SetColor("_BaseColor", outage || redAlert ? Color.Lerp(new Color(.3f, .1f, .1f), wc, .5f) : new Color(.25f, .22f, .2f));
                r.SetPropertyBlock(mpb);
            }

            SetPlaying(alarm, outage || redAlert, outage ? 0.4f : 0.25f);
            SetPlaying(engine, (s.Moving || s.EngineRunning) && !outage, 0.3f + 0.25f * s.EngineBoost, s.AtEarth ? 0.12f : 1.5f);   // B-1: 엔진이 천천히 잦아듦
            SetPlaying(chatter, redAlert, 0.22f);

            if (!cam) return;
            if (!camBaseSet) { camBase = cam.localPosition; camBaseSet = true; }
            float amp = Houston.HoustonSettings.ReduceMotion ? 0f : outage && outageT < 2.5f ? 0.025f * (1f - outageT / 2.5f) + 0.004f :
                        outage ? 0.003f : s.Moving ? 0.004f : redAlert ? 0.002f : 0f;
            if (!Houston.HoustonSettings.ReduceMotion) amp += s.Jolt;   // 귀환 가동·경유지 통과 때 크게 흔들림
            float t = Time.unscaledTime * 23f;
            cam.localPosition = camBase + new Vector3(Mathf.PerlinNoise(t, 0) - .5f, Mathf.PerlinNoise(0, t) - .5f, 0) * 2f * amp;
        }

        static void SetPlaying(AudioSource a, bool on, float vol, float rate = 1.5f)
        {
            if (!a) return;
            a.volume = Mathf.MoveTowards(a.volume, on ? vol : 0f, Time.unscaledDeltaTime * rate);
            if (on && !a.isPlaying) a.Play();
            else if (!on && a.isPlaying && a.volume <= 0.001f) a.Stop();
        }
    }
}
