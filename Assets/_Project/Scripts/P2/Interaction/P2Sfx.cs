using System.Collections.Generic;
using UnityEngine;

namespace Houston.P2
{
    /// <summary>
    /// 효과음 (소리 파일이 아직 없어서 코드로 합성). 나중에 진짜 효과음이 생기면 clipOverrides에 넣으면 그게 우선이다.
    /// </summary>
    public sealed class P2Sfx : MonoBehaviour
    {
        public enum Kind { Key, Enter, Error, Beep, Lever, Pill, Paper, Focus, Click, Hum, Swivel, Press, Flatline, Confirm }

        [System.Serializable] public struct Override { public Kind kind; public AudioClip clip; }
        public Override[] clipOverrides;
        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(0f, 1f)] public float humVolume = 0.12f;

        static P2Sfx inst;
        readonly Dictionary<Kind, AudioClip> clips = new Dictionary<Kind, AudioClip>();
        AudioSource oneShot, varied, hum;
        const int Rate = 44100;

        static P2Sfx I
        {
            get
            {
                if (inst) return inst;
                inst = FindAnyObjectByType<P2Sfx>();
                if (!inst) inst = new GameObject("P2_Sfx").AddComponent<P2Sfx>();
                return inst;
            }
        }

        void Awake()
        {
            inst = this;
            oneShot = gameObject.AddComponent<AudioSource>(); oneShot.playOnAwake = false; oneShot.spatialBlend = 0f;
            // 2026-12-18 리뷰: 피치를 바꾸는 소리(타자 등)는 따로. 같은 소스면 울리고 있던 다른 소리 음정까지 흔들렸음
            varied = gameObject.AddComponent<AudioSource>(); varied.playOnAwake = false; varied.spatialBlend = 0f;
            hum = gameObject.AddComponent<AudioSource>(); hum.loop = true; hum.playOnAwake = false; hum.spatialBlend = 0f;
            hum.clip = Get(Kind.Hum); hum.volume = humVolume * masterVolume; hum.Play();
        }

        public static void Play(Kind k, float volume = 1f, float pitch = 1f)
        {
            var s = I; if (!s.oneShot) return;
            if (k == Kind.Key) pitch *= Random.Range(0.94f, 1.04f);   // 위쪽은 좁게: 밝아지지 않게
            if (pitch == 1f) { s.oneShot.PlayOneShot(s.Get(k), volume * s.masterVolume); return; }
            s.varied.pitch = pitch;
            s.varied.PlayOneShot(s.Get(k), volume * s.masterVolume);
        }

        public static void PlayAt(Kind k, Vector3 pos, float volume = 1f)
        {
            var s = I;
            var go = new GameObject("Sfx_" + k); go.transform.position = pos;
            var a = go.AddComponent<AudioSource>();
            a.clip = s.Get(k); a.volume = volume * s.masterVolume; a.spatialBlend = 1f; a.minDistance = 0.8f; a.maxDistance = 7f;
            a.rolloffMode = AudioRolloffMode.Linear; a.Play();
            Destroy(go, a.clip.length + 0.1f);
        }

        AudioClip Get(Kind k)
        {
            if (clips.TryGetValue(k, out var c)) return c;
            if (clipOverrides != null) foreach (var o in clipOverrides) if (o.kind == k && o.clip) return clips[k] = o.clip;
            var file = Resources.Load<AudioClip>("Audio/SFX_" + k);   // Assets/_Project/Resources/Audio/SFX_<Kind>.wav
            // 심박 Beep은 0.9초라 72~132bpm으로 쏘면 자기끼리 겹쳐 웅 소리가 됐음 → 0.28초로 자르고 끝을 줄인다
            if (file && k == Kind.Beep && file.length > 0.35f) file = Trim(file, 0.28f);
            if (file) return clips[k] = file;
            return clips[k] = Synth(k);
        }

        static AudioClip Trim(AudioClip src, float seconds)
        {
            int n = Mathf.Min(src.samples, (int)(src.frequency * seconds));
            var d = new float[n * src.channels];
            if (!src.GetData(d, 0)) return src;
            int fade = Mathf.Min(n, src.frequency / 20);
            for (int i = 0; i < fade; i++) { float g = i / (float)fade; for (int c = 0; c < src.channels; c++) d[(n - 1 - i) * src.channels + c] *= g; }
            var clip = AudioClip.Create(src.name + "_Short", n, src.channels, src.frequency, false);
            clip.SetData(d, 0);
            return clip;
        }

        // 파일이 없을 때(LFS를 안 받은 경우 등) 대신 내는 소리. 2026-12-18 리뷰: 880·1040·2400Hz 삑은 취향과 반대 → 낮게
        static AudioClip Synth(Kind k)
        {
            float len = k switch { Kind.Key => 0.03f, Kind.Enter => 0.09f, Kind.Error => 0.32f, Kind.Beep => 0.07f, Kind.Lever => 0.35f,
                                   Kind.Pill => 0.4f, Kind.Paper => 0.25f, Kind.Focus => 0.22f, Kind.Click => 0.05f, Kind.Swivel => 0.38f, Kind.Press => 0.08f, Kind.Confirm => 1.8f, _ => 4f };
            int n = (int)(Rate * len);
            var d = new float[n];
            var rng = new System.Random((int)k * 97 + 3);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, u = t / len;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float v = 0f;
                switch (k)
                {
                    case Kind.Key: v = noise * Mathf.Exp(-u * 8f) * 0.5f + Mathf.Sin(t * 2 * Mathf.PI * 140) * Mathf.Exp(-u * 12f) * 0.3f; break;
                    case Kind.Enter: v = Mathf.Sin(t * 2 * Mathf.PI * 110) * 0.35f * (1 - u); break;
                    case Kind.Error: v = Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * (u < 0.5f ? 220 : 165))) * 0.2f * (u % 0.5f < 0.42f ? 1 : 0); break;
                    case Kind.Beep: v = Mathf.Sin(t * 2 * Mathf.PI * 260) * 0.3f * Mathf.Min(1, (1 - u) * 4); break;
                    case Kind.Lever:
                        lp += (noise - lp) * 0.08f;
                        v = lp * Mathf.Exp(-u * 6f) * 1.6f + Mathf.Sin(t * 2 * Mathf.PI * 70) * Mathf.Exp(-u * 5f) * 0.5f; break;
                    case Kind.Pill: v = noise * (Mathf.Repeat(u * 7.3f, 1f) < 0.12f ? 0.5f : 0.02f) * (1 - u); break;
                    case Kind.Paper: lp += (noise - lp) * 0.3f; v = (noise - lp) * 0.35f * Mathf.Sin(u * Mathf.PI); break;
                    case Kind.Focus: lp += (noise - lp) * 0.05f; v = lp * 0.6f * Mathf.Sin(u * Mathf.PI); break;
                    case Kind.Click: v = noise * Mathf.Exp(-u * 20f) * 0.6f; break;
                    case Kind.Swivel: lp += (noise - lp) * 0.04f; v = lp * 0.9f * Mathf.Sin(u * Mathf.PI) + Mathf.Sin(t * 2 * Mathf.PI * (180 - 60 * u)) * 0.05f * Mathf.Sin(u * Mathf.PI); break;
                    case Kind.Press: v = noise * Mathf.Exp(-u * 25f) * 0.5f + Mathf.Sin(t * 2 * Mathf.PI * 320) * Mathf.Exp(-u * 18f) * 0.4f; break;
                    // 코드가 처음 받아들여졌을 때: 낮은 두 음(98→147Hz), 천천히 사라짐
                    case Kind.Confirm:
                    {
                        float f = u < 0.28f ? 98f : 147f, local = u < 0.28f ? u / 0.28f : (u - 0.28f) / 0.72f;
                        float env = Mathf.Min(1f, local * 30f) * (u < 0.28f ? 1f - local * 0.4f : Mathf.Exp(-local * 3.2f));
                        v = (Mathf.Sin(t * 2 * Mathf.PI * f) + Mathf.Sin(t * 2 * Mathf.PI * f * 2f) * 0.18f) * 0.38f * env;
                        break;
                    }
                    case Kind.Hum:
                        lp += (noise - lp) * 0.01f;
                        v = Mathf.Sin(t * 2 * Mathf.PI * 60) * 0.25f + Mathf.Sin(t * 2 * Mathf.PI * 120) * 0.12f + Mathf.Sin(t * 2 * Mathf.PI * 180) * 0.05f + lp * 0.5f;
                        break;
                }
                d[i] = Mathf.Clamp(v, -1f, 1f);
            }
            var clip = AudioClip.Create("P2_" + k, n, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
