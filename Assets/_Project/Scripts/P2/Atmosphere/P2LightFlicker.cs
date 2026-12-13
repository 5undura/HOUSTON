using UnityEngine;
using UnityEngine.SceneManagement;

namespace Houston.P2
{
    /// <summary>
    /// 관제실 천장 형광등 하나가 가끔 혼자 깜빡인다. 깜빡일 때마다 그 자리에서 형광등 '틱' 소리 (SFX_FluoTick, 3D).
    /// 씬 파일은 건드리지 않고, P2 씬(P2_Lighting/Ceiling Strips가 있는 씬)이 열리면 실행 중에만 붙는다.
    /// 어느 등이 깜빡일지는 판마다 관제실(room1) 천장등 중에서 무작위.
    /// </summary>
    public sealed class P2LightFlicker : MonoBehaviour
    {
        [Tooltip("다음 깜빡임까지 기다리는 시간 (초, 최소~최대)")]
        public Vector2 calmSeconds = new Vector2(5f, 16f);
        [Tooltip("관제실 범위 (x 좌표 이보다 작으면 관제실 room1)")]
        public float roomMaxX = 6f;

        [Tooltip("깜빡일 때 방 중앙 조명도 같이 이만큼 흔들림 (천장등이 많아서 하나만 꺼지면 티가 덜 남)")]
        [Range(0f, 1f)] public float centerDip = 0.3f;

        Light lamp, center;
        float baseIntensity, centerBase;
        Renderer strip;
        MaterialPropertyBlock mpb;
        Color baseColor, baseEmission;
        AudioSource tick;
        float next;
        int toggles;
        bool on = true;
        float toggleAt;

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
            var group = GameObject.Find("P2_Lighting/Ceiling Strips");
            if (!group || group.GetComponent<P2LightFlicker>()) return;
            group.AddComponent<P2LightFlicker>();
        }

        void Start()
        {
            var candidates = new System.Collections.Generic.List<Light>();
            foreach (var l in GetComponentsInChildren<Light>())
                if (l.name.StartsWith("StripLight") && l.transform.position.x < roomMaxX) candidates.Add(l);
            if (candidates.Count == 0) { enabled = false; return; }
            lamp = candidates[Random.Range(0, candidates.Count)];
            baseIntensity = lamp.intensity;
            var ct = transform.Find("CenterLight_room1");
            if (ct && (center = ct.GetComponent<Light>())) centerBase = center.intensity;

            // 불빛 자리에서 가장 가까운 천장 형광등 몸체 (CeilingStrip_xx, 벽 재질이라 색을 같이 어둡게)
            float best = 0.8f;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.name.StartsWith("CeilingStrip") || !r.sharedMaterial) continue;
                float d = Vector3.Distance(r.bounds.ClosestPoint(lamp.transform.position), lamp.transform.position);
                if (d < best) { best = d; strip = r; }
            }
            mpb = new MaterialPropertyBlock();
            if (strip && strip.sharedMaterial.HasProperty("_BaseColor")) baseColor = strip.sharedMaterial.GetColor("_BaseColor");
            if (strip && strip.sharedMaterial.HasProperty("_EmissionColor")) baseEmission = strip.sharedMaterial.GetColor("_EmissionColor");

            tick = lamp.gameObject.AddComponent<AudioSource>();
            tick.clip = Resources.Load<AudioClip>("Audio/SFX_FluoTick");
            tick.spatialBlend = 1f; tick.rolloffMode = AudioRolloffMode.Linear;
            tick.minDistance = 1.5f; tick.maxDistance = 14f; tick.playOnAwake = false; tick.volume = 0.8f;
            next = Time.time + Random.Range(2f, 6f);
        }

        void Update()
        {
            if (!lamp) return;
            if (toggles == 0)
            {
                if (Time.time < next) return;
                toggles = Random.Range(3, 10) * 2;          // 짝수: 끝나면 다시 켜진 상태
                toggleAt = Time.time;
            }
            if (Time.time < toggleAt) return;

            on = !on;
            Apply(on ? Random.Range(0.75f, 1.15f) : Random.Range(0f, 0.12f));
            if (tick && tick.clip) { tick.pitch = Random.Range(0.85f, 1.15f); tick.PlayOneShot(tick.clip, on ? 1f : 0.6f); }
            toggles--;
            // 꺼진 채로 잠깐 머무르는 때가 있어야 '고장 난 형광등' 같다
            float wait = on ? Random.Range(0.03f, 0.14f) : (Random.value < 0.2f ? Random.Range(0.4f, 1.6f) : Random.Range(0.02f, 0.1f));
            toggleAt = Time.time + wait;
            if (toggles == 0) { Apply(1f); on = true; next = Time.time + Random.Range(calmSeconds.x, calmSeconds.y); }
        }

        void Apply(float k)
        {
            lamp.intensity = baseIntensity * k;
            if (center) center.intensity = centerBase * (1f - centerDip * (1f - Mathf.Clamp01(k)));
            if (!strip) return;
            strip.GetPropertyBlock(mpb);
            mpb.SetColor("_EmissionColor", baseEmission * k);
            var c = baseColor * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(k)); c.a = baseColor.a;
            mpb.SetColor("_BaseColor", c);
            strip.SetPropertyBlock(mpb);
        }

        void OnDisable() { if (lamp) Apply(1f); }
    }
}
