using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 수리 패널 전원 버튼의 불. 꺼져 있다가 누르면 초록 불이 은은하게 들어와 켜진 것을 알 수 있다.
    /// 전원이 꺼진 채 배선 단자를 누르면 오류음이 난다. 정전이면 불도 꺼진다.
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
        float level;

        public float glow = 0.42f, lampIntensity = 0.025f;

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
            lamp.type = LightType.Point; lamp.color = Green; lamp.range = 0.17f; lamp.intensity = 0f; lamp.shadows = LightShadows.None;
            lamp.transform.position = button.position + (cam.transform.position - button.position).normalized * 0.12f;
        }

        void Refused()
        {
            if (!Waiting) return;
            P2.P2Sfx.Play(P2.P2Sfx.Kind.Error, 0.6f);
        }

        void LateUpdate()
        {
            bool on = mission.State != null && mission.State.PanelPowered && !mission.State.Outage;
            level = Mathf.MoveTowards(level, on ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            overlay.enabled = level > 0.01f;
            lamp.intensity = lampIntensity * level;
            if (!overlay.enabled) return;
            var c = Green; c.a = glow * level;
            block.SetColor(ColorId, c);
            overlay.SetPropertyBlock(block);
            overlay.transform.position = button.position + (cam.transform.position - button.position).normalized * 0.004f;
        }

        void OnDestroy() { if (material) Destroy(material); }
    }
}
