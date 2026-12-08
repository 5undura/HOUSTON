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
        bool wasOutage;
        float outageT;
        UnityEngine.UI.Image dark;
        float ambient0 = -1f;

        public static void Attach(P1Mission m)
        {
            if (!m || m.GetComponent<P1ShipAtmosphere>()) return;
            m.gameObject.AddComponent<P1ShipAtmosphere>().mission = m;
        }

        void Start()
        {
            if (!mission) mission = GetComponent<P1Mission>();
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
            bool redAlert = s.Stage == P1Stage.CourseCorrection;
            if (outage && !wasOutage) { outageT = 0; P2.P2Sfx.Play(P2.P2Sfx.Kind.Error, 0.9f); }
            wasOutage = outage;
            outageT += Time.unscaledDeltaTime;

            // 조명: 정전이면 거의 꺼지고 가끔 깜빡임
            float k = 1f;
            if (outage) k = outageT < 0.6f ? (Random.value < 0.5f ? 0.05f : 0.6f) : (Random.value < 0.01f ? 0.35f : 0.06f);
            for (int i = 0; i < lights.Length; i++) if (lights[i]) lights[i].intensity = baseIntensity[i] * k;
            RenderSettings.ambientIntensity = ambient0 * Mathf.Lerp(0.15f, 1f, k);
            if (dark)
            {
                float a = outage ? Mathf.Lerp(0.45f, 0.15f, k) : 0f;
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
            SetPlaying(engine, s.Moving && !outage, 0.3f);
            SetPlaying(chatter, redAlert, 0.22f);

            if (!cam) return;
            if (!camBaseSet) { camBase = cam.localPosition; camBaseSet = true; }
            float amp = Houston.HoustonSettings.ReduceMotion ? 0f : outage && outageT < 2.5f ? 0.025f * (1f - outageT / 2.5f) + 0.004f :
                        outage ? 0.003f : s.Moving ? 0.004f : redAlert ? 0.002f : 0f;
            float t = Time.unscaledTime * 23f;
            cam.localPosition = camBase + new Vector3(Mathf.PerlinNoise(t, 0) - .5f, Mathf.PerlinNoise(0, t) - .5f, 0) * 2f * amp;
        }

        static void SetPlaying(AudioSource a, bool on, float vol)
        {
            if (!a) return;
            a.volume = Mathf.MoveTowards(a.volume, on ? vol : 0f, Time.unscaledDeltaTime * 1.5f);
            if (on && !a.isPlaying) a.Play();
            else if (!on && a.isPlaying && a.volume <= 0.001f) a.Stop();
        }
    }
}
