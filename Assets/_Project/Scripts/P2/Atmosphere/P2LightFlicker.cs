using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Houston.P2
{
    // One component on Ceiling Strips. Each visible fixture has its own
    // independent random timer, sound source and original light intensities.
    [DisallowMultipleComponent]
    public sealed class P2LightFlicker : MonoBehaviour
    {
        [Header("Fixture Selection")]
        [Tooltip("Empty = choose Auto Fixture Count distinct ceiling fixtures at random. Otherwise choose StripLight objects manually; lights sharing one fixture are grouped.")]
        public Light[] selectedLights = new Light[0];
        [Min(1)] public int autoFixtureCount = 3;
        [Tooltip("Also include lights in room2 when choosing automatically.")]
        public bool includeRoom2 = false;
        public float roomMaxX = 6f;
        [Tooltip("How many separate fixtures may flicker at the same time.")]
        [Min(1)] public int maxSimultaneous = 1;
        [Min(0.1f)] public float rendererMatchDistance = 0.95f;

        [Header("Flicker Timing")]
        public Vector2 calmSeconds = new Vector2(6f, 16f);
        public Vector2 firstDelay = new Vector2(2f, 7f);
        [Tooltip("One to three irregular dips per burst, rather than a fast repeating strobe.")]
        public Vector2Int dipCount = new Vector2Int(1, 3);
        public Vector2 dimSeconds = new Vector2(0.16f, 0.48f);
        public Vector2 litSeconds = new Vector2(0.25f, 0.65f);
        public Vector2 dimIntensity = new Vector2(0.08f, 0.35f);
        [Range(0f, 1f)] public float centerDip = 0.12f;

        [Header("Spatial Electrical Sound")]
        [Tooltip("Optional. Otherwise uses Resources/Audio/SFX_FluoTick; if missing, a quiet built-in tick is generated.")]
        public AudioClip flickerClip;
        [Range(0f, 1f)] public float tickVolume = 0.55f;
        [Min(0.1f)] public float soundMinDistance = 1.5f;
        [Min(0.5f)] public float soundMaxDistance = 12f;

        sealed class Fixture
        {
            public Renderer strip;
            public readonly List<Light> lights = new List<Light>();
            public readonly List<float> baseline = new List<float>();
            public MaterialPropertyBlock original, work;
            public bool hasBase, hasEmission;
            public Color baseColor, baseEmission;
            public AudioSource audio;
            public Vector3 center;
            public bool room2;
            public bool active, dim;
            public int dipsLeft;
            public float next, level = 1f;
        }

        readonly List<Fixture> fixtures = new List<Fixture>();
        Light center1, center2;
        float centerBase1, centerBase2;
        bool centerChanged1, centerChanged2;
        bool initialized;
        AudioClip generatedTick;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            for (int i = 0; i < SceneManager.sceneCount; ++i)
                Attach(SceneManager.GetSceneAt(i));
        }

        static void OnLoaded(Scene s, LoadSceneMode mode) => Attach(s);

        static void Attach(Scene s)
        {
            if (!s.isLoaded) return;
            foreach (var root in s.GetRootGameObjects())
            {
                // Both uploaded scene layouts are supported without renaming.
                if (root.name != "P2_Lighting" && root.name != "P2_LightingTest") continue;
                Transform group = root.transform.Find("Ceiling Strips");
                if (group && !group.GetComponent<P2LightFlicker>())
                    group.gameObject.AddComponent<P2LightFlicker>();
            }
        }

        void Start()
        {
            BuildFixtures();
            initialized = true;
            Schedule();
        }

        void OnEnable()
        {
            if (initialized) Schedule();
        }

        static float Range(Vector2 v, float minimum = 0f)
        {
            float a = Mathf.Max(minimum, Mathf.Min(v.x, v.y));
            float b = Mathf.Max(a, Mathf.Max(v.x, v.y));
            return Random.Range(a, b);
        }

        void BuildFixtures()
        {
            var strips = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r.name.StartsWith("CeilingStrip") && r.sharedMaterial) strips.Add(r);

            var groups = new List<Fixture>();
            var byRenderer = new Dictionary<Renderer, Fixture>();
            var byLight = new Dictionary<Light, Fixture>();
            foreach (var light in GetComponentsInChildren<Light>())
            {
                if (!light || !light.enabled || !light.name.StartsWith("StripLight")) continue;
                Renderer closest = null;
                float best = rendererMatchDistance;
                foreach (Renderer r in strips)
                {
                    float d = Vector3.Distance(r.bounds.ClosestPoint(light.transform.position), light.transform.position);
                    if (d < best) { closest = r; best = d; }
                }

                Fixture f;
                if (closest && byRenderer.TryGetValue(closest, out f)) { }
                else
                {
                    f = new Fixture { strip = closest };
                    groups.Add(f);
                    if (closest) byRenderer.Add(closest, f);
                }
                f.lights.Add(light);
                f.baseline.Add(light.intensity);
                byLight.Add(light, f);
            }

            foreach (var f in groups)
            {
                Vector3 sum = Vector3.zero;
                foreach (var light in f.lights) sum += light.transform.position;
                f.center = sum / f.lights.Count;
                f.room2 = f.center.x >= roomMaxX;
            }

            // Manual selections are not constrained by the room filter.
            if (selectedLights != null && selectedLights.Length > 0)
            {
                foreach (var light in selectedLights)
                    if (light && byLight.TryGetValue(light, out var f) && !fixtures.Contains(f))
                        fixtures.Add(f);
                if (fixtures.Count == 0)
                    Debug.LogWarning("[P2LightFlicker] Select enabled StripLight objects under this Ceiling Strips group.", this);
            }
            else
            {
                var candidates = new List<Fixture>();
                foreach (var f in groups)
                    if (includeRoom2 || !f.room2) candidates.Add(f);
                for (int i = 0; i < candidates.Count; i++)
                {
                    int j = Random.Range(i, candidates.Count);
                    var temp = candidates[i]; candidates[i] = candidates[j]; candidates[j] = temp;
                }
                for (int i = 0; i < Mathf.Min(Mathf.Max(1, autoFixtureCount), candidates.Count); i++)
                    fixtures.Add(candidates[i]);
            }

            var c1 = transform.Find("CenterLight_room1");
            var c2 = transform.Find("CenterLight_room2");
            if (c1 && (center1 = c1.GetComponent<Light>())) centerBase1 = center1.intensity;
            if (c2 && (center2 = c2.GetComponent<Light>())) centerBase2 = center2.intensity;

            AudioClip clip = flickerClip ? flickerClip : Resources.Load<AudioClip>("Audio/SFX_FluoTick");
            if (!clip) { generatedTick = CreateFallbackTick(); clip = generatedTick; }
            foreach (var f in fixtures)
            {
                if (f.strip)
                {
                    f.original = new MaterialPropertyBlock();
                    f.work = new MaterialPropertyBlock();
                    f.strip.GetPropertyBlock(f.original);
                    Material mat = f.strip.sharedMaterial;
                    f.hasBase = mat.HasProperty("_BaseColor");
                    f.hasEmission = mat.HasProperty("_EmissionColor");
                    if (f.hasBase) f.baseColor = mat.GetColor("_BaseColor");
                    if (f.hasEmission) f.baseEmission = mat.GetColor("_EmissionColor");
                }

                var audioObject = new GameObject("P2_FlickerAudio_" + f.lights[0].name);
                audioObject.transform.SetParent(transform, false);
                audioObject.transform.position = f.center;
                f.audio = audioObject.AddComponent<AudioSource>();
                f.audio.clip = clip;
                f.audio.spatialBlend = 1f;
                f.audio.rolloffMode = AudioRolloffMode.Linear;
                f.audio.minDistance = soundMinDistance;
                f.audio.maxDistance = Mathf.Max(soundMinDistance + 0.1f, soundMaxDistance);
                f.audio.playOnAwake = false;
                f.audio.loop = false;
                f.audio.dopplerLevel = 0f;
            }
            if (fixtures.Count == 0) Debug.LogWarning("[P2LightFlicker] No eligible ceiling fixtures.", this);
        }

        void Schedule()
        {
            foreach (var f in fixtures)
            {
                f.active = false; f.dim = false; f.dipsLeft = 0;
                f.next = Time.time + Range(firstDelay, 0.2f);
            }
        }

        void Update()
        {
            int activeCount = 0;
            foreach (var f in fixtures) if (f.active) activeCount++;

            foreach (var f in fixtures)
            {
                if (Time.time < f.next) continue;
                if (!f.active)
                {
                    if (activeCount >= Mathf.Max(1, maxSimultaneous))
                    {
                        f.next = Time.time + Random.Range(0.35f, 1.2f);
                        continue;
                    }
                    f.active = true; activeCount++;
                    int low = Mathf.Clamp(Mathf.Min(dipCount.x, dipCount.y), 1, 6);
                    int high = Mathf.Clamp(Mathf.Max(dipCount.x, dipCount.y), low, 6);
                    f.dipsLeft = Random.Range(low, high + 1);
                    SetDim(f);
                }
                else if (f.dim)
                {
                    f.dim = false;
                    Apply(f, 1f);
                    PlayTick(f, 0.7f);
                    f.dipsLeft--;
                    if (f.dipsLeft <= 0)
                    {
                        f.active = false;
                        activeCount--;
                        f.next = Time.time + Range(calmSeconds, 1.5f);
                    }
                    else f.next = Time.time + Range(litSeconds, 0.25f);
                }
                else SetDim(f);
            }

            // The room center reacts once to the largest active dim, independently
            // in each room. No intensity accumulation when several fixtures overlap.
            float dip1 = 0f, dip2 = 0f;
            foreach (var f in fixtures)
            {
                if (!f.active) continue;
                float dip = 1f - Mathf.Clamp01(f.level);
                if (f.room2) dip2 = Mathf.Max(dip2, dip);
                else dip1 = Mathf.Max(dip1, dip);
            }
            ApplyCenter(center1, centerBase1, dip1, ref centerChanged1);
            ApplyCenter(center2, centerBase2, dip2, ref centerChanged2);
        }

        void SetDim(Fixture f)
        {
            f.dim = true;
            Apply(f, Mathf.Clamp01(Range(dimIntensity)));
            PlayTick(f, 1f);
            f.next = Time.time + Range(dimSeconds, 0.16f);
        }

        void PlayTick(Fixture f, float gain)
        {
            if (!f.audio || !f.audio.clip || tickVolume <= 0f) return;
            // Avoid stacking long audio files when an original project's clip is used.
            f.audio.Stop();
            f.audio.volume = Mathf.Clamp01(tickVolume * gain);
            f.audio.pitch = Random.Range(0.95f, 1.04f);
            f.audio.Play();
        }

        void Apply(Fixture f, float level)
        {
            f.level = level;
            for (int i = 0; i < f.lights.Count; ++i)
                if (f.lights[i]) f.lights[i].intensity = f.baseline[i] * level;
            if (!f.strip) return;

            if (level >= 0.999f)
            {
                // Restore the exact pre-existing property block, not a new material.
                f.strip.SetPropertyBlock(f.original);
                return;
            }
            f.strip.GetPropertyBlock(f.work);
            if (f.hasEmission) f.work.SetColor("_EmissionColor", f.baseEmission * level);
            if (f.hasBase)
            {
                Color c = f.baseColor * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(level));
                c.a = f.baseColor.a;
                f.work.SetColor("_BaseColor", c);
            }
            f.strip.SetPropertyBlock(f.work);
        }

        void ApplyCenter(Light lamp, float baseline, float dip, ref bool changed)
        {
            if (!lamp) return;
            if (dip > 0f && centerDip > 0f)
            {
                lamp.intensity = baseline * (1f - centerDip * dip);
                changed = true;
            }
            else if (changed)
            {
                lamp.intensity = baseline;
                changed = false;
            }
        }

        static AudioClip CreateFallbackTick()
        {
            const int rate = 44100;
            const float seconds = 0.12f;
            var data = new float[(int)(rate * seconds)];
            var rng = new System.Random(819);
            float lp = 0f;
            for (int i = 0; i < data.Length; ++i)
            {
                float t = i / (float)rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.12f * (noise - lp);
                float envelope = Mathf.Min(1f, t / 0.0015f) * Mathf.Exp(-t * 45f) *
                                 Mathf.Clamp01((seconds - t) / 0.02f);
                data[i] = ((noise - lp) * 0.12f + Mathf.Sin(t * 2f * Mathf.PI * 135f) * 0.09f) * envelope;
            }
            var clip = AudioClip.Create("P2_FluoTick_Fallback", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        [ContextMenu("Test One Flicker (Play Mode)")]
        void TestOne()
        {
            if (!Application.isPlaying) return;
            foreach (var f in fixtures)
            {
                if (f.active) continue;
                f.next = Time.time;
                break;
            }
        }

        void OnDisable()
        {
            foreach (var f in fixtures)
            {
                Apply(f, 1f);
                f.active = false; f.dim = false;
                if (f.audio) f.audio.Stop();
            }
            ApplyCenter(center1, centerBase1, 0f, ref centerChanged1);
            ApplyCenter(center2, centerBase2, 0f, ref centerChanged2);
        }

        void OnDestroy()
        {
            foreach (var f in fixtures)
                if (f.audio) Destroy(f.audio.gameObject);
            if (generatedTick) Destroy(generatedTick);
        }
    }
}
