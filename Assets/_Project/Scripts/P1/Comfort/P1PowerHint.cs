using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 수리 패널의 초록 전원 버튼을 처음 보는 사람도 알아보게 한다.
    /// - 전원을 켜야 하는 동안 버튼이 초록으로 깜빡이고 둘레를 비춘다.
    /// - 전원이 꺼진 채 배선 단자를 누르면 오류음과 함께 버튼이 크게 번쩍인다.
    /// 버튼 옆 POWER 글자는 P1PanelText 그림에, 화면 안내 문구는 P1KoreanLayout에 있다.
    /// 퍼즐 규칙은 바꾸지 않는다. 실행 중에만 붙는다.
    /// </summary>
    [DefaultExecutionOrder(2200)]   // P1PanelGlow 다음
    public sealed class P1PowerHint : MonoBehaviour
    {
        static readonly Color Green = new Color(0.35f, 1f, 0.45f);
        static readonly int ColorId = Shader.PropertyToID("_Color");

        P1Mission mission;
        Transform button;
        MeshRenderer overlay;
        Light lamp;
        MaterialPropertyBlock block;
        Material material;
        Camera cam;
        float alarm;

        bool Waiting => mission.State != null && mission.State.Stage == P1Stage.Diagnosis && !mission.State.PanelPowered;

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
            if (!mission || !FindAnyObjectByType<P1BasicControls>() || mission.GetComponent<P1PowerHint>()) return;
            mission.gameObject.AddComponent<P1PowerHint>().mission = mission;
        }

        void Start()
        {
            cam = Camera.main;
            var shader = Shader.Find("Sprites/Default");
            var pressed = typeof(P1WorldButton).GetField("onPressed", BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (var b in FindObjectsByType<P1WorldButton>(FindObjectsInactive.Exclude))
            {
                if (b.name == "Button_Power") button = b.transform;
                else if (b.name.StartsWith("Terminal_")) (pressed?.GetValue(b) as UnityEvent)?.AddListener(Refused);
            }
            var filter = button ? button.GetComponent<MeshFilter>() : null;
            if (!cam || !shader || !filter) { enabled = false; return; }

            block = new MaterialPropertyBlock();
            material = new Material(shader) { name = "P1PowerHint" };
            var g = new GameObject("PowerHint");
            g.layer = button.gameObject.layer;
            g.transform.SetParent(button, false);
            g.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            overlay = g.AddComponent<MeshRenderer>();
            overlay.sharedMaterial = material;
            overlay.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; overlay.receiveShadows = false; overlay.enabled = false;

            lamp = new GameObject("PowerHintLight").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.type = LightType.Point; lamp.color = Green; lamp.range = 0.45f; lamp.intensity = 0f; lamp.shadows = LightShadows.None;
            lamp.transform.position = button.position + (cam.transform.position - button.position).normalized * 0.12f;
        }

        void Refused()
        {
            if (!Waiting) return;
            alarm = 1f;
            P2.P2Sfx.Play(P2.P2Sfx.Kind.Error, 0.6f);
        }

        void LateUpdate()
        {
            alarm = Mathf.MoveTowards(alarm, 0f, Time.unscaledDeltaTime / 1.2f);
            bool on = Waiting;
            overlay.enabled = on;
            if (!on) { lamp.intensity = 0f; return; }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (alarm > 0f ? 16f : 3.6f));
            float level = Mathf.Lerp(0.15f, alarm > 0f ? 1f : 0.75f, pulse);
            var c = Green; c.a = level;
            block.SetColor(ColorId, c);
            overlay.SetPropertyBlock(block);
            overlay.transform.position = button.position + (cam.transform.position - button.position).normalized * 0.004f;
            lamp.intensity = level * 0.35f;
        }

        void OnDestroy() { if (material) Destroy(material); }
    }
}
