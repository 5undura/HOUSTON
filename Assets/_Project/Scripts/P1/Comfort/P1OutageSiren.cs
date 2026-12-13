using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// 정전(SEQ 04, SX6543) 동안 천장 경고등 8개가 비상 사이렌처럼 함께 깜빡이며 어두운 선실을 붉게 덮는다.
    /// 불이 꺼지는 것, 경보음, 흔들림은 P1ShipAtmosphere가 이미 하고 있어서 그 위에 빛만 더한다. 박자는 경보음에 맞춘다.
    /// "화면 흔들림 줄이기"가 켜져 있으면 깜빡임을 약하고 부드럽게 바꾼다.
    /// 씬 파일은 그대로 두고 실행 중에만 붙는다.
    /// </summary>
    [DefaultExecutionOrder(2200)]   // P1ShipAtmosphere가 정한 경고등 색 위에 덮어쓴다
    public sealed class P1OutageSiren : MonoBehaviour
    {
        public float peak = 1.4f;            // 경고등 하나의 최대 세기
        public float range = 5f;
        public float tint = 0.06f;           // 화면을 덮는 붉은빛의 최대 진하기
        const float FlashSeconds = 0.6f;     // 한 번 켜졌다 꺼지는 시간
        const float FirstFlash = 0.7f;       // 불이 나간 뒤 첫 번째 깜빡임까지
        static readonly Color Red = new Color(1f, 0.08f, 0.04f);
        static readonly Color Off = new Color(0.2f, 0.2f, 0.2f);
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor");
        static readonly FieldInfo AlarmField = typeof(P1ShipAtmosphere).GetField("alarm", BindingFlags.NonPublic | BindingFlags.Instance);

        P1Mission mission;
        AudioSource alarm;
        readonly List<Renderer> fixtures = new List<Renderer>();
        readonly List<Light> lights = new List<Light>();
        MaterialPropertyBlock block;
        Image overlay;
        float since, wave;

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
            if (!mission || !FindAnyObjectByType<P1BasicControls>() || mission.GetComponent<P1OutageSiren>()) return;
            mission.gameObject.AddComponent<P1OutageSiren>().mission = mission;
        }

        // 정전이 처음 날 때 만든다 (그 전에는 조명이 늘지 않게)
        void Build()
        {
            block = new MaterialPropertyBlock();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (!r.name.StartsWith("WarningLight")) continue;
                fixtures.Add(r);
                var l = new GameObject("P1_SirenLight").AddComponent<Light>();
                l.type = LightType.Point; l.color = Red; l.range = range; l.intensity = 0f; l.shadows = LightShadows.None;
                l.transform.position = r.bounds.center;
                lights.Add(l);
            }
            overlay = HoustonUI.Fill(HoustonUI.Canvas("P1_SirenTint", 4).transform, new Color(Red.r, Red.g, Red.b, 0f));   // 정전 어둠(3) 위, 안내(5) 아래
            overlay.raycastTarget = false;
            var atmosphere = GetComponent<P1ShipAtmosphere>();
            if (atmosphere && AlarmField != null) alarm = AlarmField.GetValue(atmosphere) as AudioSource;
        }

        void LateUpdate()
        {
            if (!mission || mission.State == null) return;
            bool outage = mission.State.Outage;
            if (!outage && wave <= 0f) { since = 0f; return; }
            if (block == null) Build();
            if (HoustonPauseMenu.Paused) return;

            since += Time.deltaTime;
            bool calm = HoustonSettings.ReduceMotion;
            float want = 0f;
            if (outage && since > FirstFlash)
            {
                // 경보음 한 바퀴에 한 번씩
                float period = alarm && alarm.clip && alarm.clip.length > 0.8f ? alarm.clip.length : 1.6f;
                float at = alarm && alarm.isPlaying ? alarm.time : Mathf.Repeat(since, period);
                want = calm ? 0.25f + 0.1f * Mathf.Sin(at / period * Mathf.PI * 2f)
                            : at < FlashSeconds ? Mathf.Sin(at / FlashSeconds * Mathf.PI) : 0f;
            }
            // 전원이 돌아오면 남은 빛이 부드럽게 사라진다
            wave = outage ? want : Mathf.MoveTowards(wave, 0f, Time.deltaTime * 2.5f);
            Apply(outage);
        }

        void Apply(bool outage)
        {
            foreach (var l in lights) if (l) l.intensity = peak * wave;
            overlay.color = new Color(Red.r, Red.g, Red.b, tint * wave);
            if (!outage && wave <= 0f) return;   // 경고등 색은 원래 코드에 돌려준다
            foreach (var r in fixtures)
            {
                if (!r) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColor, Color.Lerp(Off, Red, wave));
                block.SetColor(Emission, Red * (3f * wave));
                r.SetPropertyBlock(block);
            }
        }
    }
}
