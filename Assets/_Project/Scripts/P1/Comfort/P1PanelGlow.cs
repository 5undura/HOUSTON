using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 패널 근처 보조광과 버튼 발광.
    /// - 버튼은 어두운 조명에서도 보일 만큼만 은은하게 빛나고, 마우스를 올리면 밝아지고, 누르면 번쩍인다.
    /// - 전체 톤은 P1ShipAtmosphere에 맡긴다. 정전이면 같이 꺼진다.
    /// 발광은 같은 메시를 조명 영향 없이 겹쳐 그려서 낸다. 재질의 발광 키워드는 쓰는 재질이 없으면 빌드에서 빠질 수 있어 쓰지 않는다.
    /// 씬·재질 파일은 그대로 두고 실행 중에만 붙는다.
    /// </summary>
    [DefaultExecutionOrder(2100)]   // 카메라가 자리를 잡은 다음
    public sealed class P1PanelGlow : MonoBehaviour
    {
        public float idle = 0.16f, hover = 0.5f, pressed = 0.9f;
        public float lampIntensity = 0.32f;

        sealed class Glow
        {
            public Transform root;
            public Renderer[] source, overlay;
            public bool lit;            // 평소에도 빛나는 버튼인지 (수리 부품은 마우스를 올릴 때만)
            public float level, flash;
        }

        static readonly Color Tint = new Color(1f, 0.82f, 0.72f);
        static readonly int ColorId = Shader.PropertyToID("_Color");

        // 조작부 바로 위에서 비추는 보조광 (세계 좌표)
        static readonly Vector3[] LampSpots =
        {
            new Vector3(-0.05f, 1.42f, 0.98f), new Vector3(0.95f, 1.2f, 0.05f), new Vector3(-0.1f, 1.42f, -0.98f), new Vector3(-0.95f, 1.1f, 0.05f),
        };

        P1Mission mission;
        Camera cam;
        P1BasicControls controls;
        readonly List<Glow> glows = new List<Glow>();
        readonly Dictionary<Transform, Glow> byRoot = new Dictionary<Transform, Glow>();
        readonly Dictionary<Texture, Material> materials = new Dictionary<Texture, Material>();
        readonly List<Light> lamps = new List<Light>();
        MaterialPropertyBlock block;
        Shader shader;
        float power = 1f;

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
            if (!mission || !FindAnyObjectByType<P1BasicControls>() || mission.GetComponent<P1PanelGlow>()) return;
            mission.gameObject.AddComponent<P1PanelGlow>().mission = mission;
        }

        void Start()
        {
            cam = Camera.main;
            controls = cam ? cam.GetComponent<P1BasicControls>() : null;
            shader = Shader.Find("Sprites/Default");   // 항상 빌드에 들어가는 셰이더
            if (!cam || !shader) { enabled = false; return; }
            block = new MaterialPropertyBlock();
            P1PanelText.LabelMoveButton();   // 발광을 만들기 전에 글자부터
            foreach (var b in FindObjectsByType<P1WorldButton>(FindObjectsInactive.Exclude)) Add(b);
            foreach (var p in LampSpots)
            {
                var l = new GameObject("P1_PanelLamp").AddComponent<Light>();
                l.type = LightType.Point; l.transform.position = p;
                l.color = new Color(1f, 0.46f, 0.31f); l.range = 1.1f; l.intensity = 0f; l.shadows = LightShadows.None;
                lamps.Add(l);
            }
        }

        void Add(P1WorldButton button)
        {
            var sources = new List<Renderer>(); var overlays = new List<Renderer>();
            foreach (var r in button.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = r.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh || !r.sharedMaterial) continue;
                var tex = r.sharedMaterial.mainTexture;
                if (!tex) tex = Texture2D.whiteTexture;
                if (!materials.TryGetValue(tex, out var mat))
                    materials[tex] = mat = new Material(shader) { name = "P1ButtonGlow", mainTexture = tex };
                var g = new GameObject("Glow");
                g.layer = r.gameObject.layer;
                g.transform.SetParent(r.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var o = g.AddComponent<MeshRenderer>();
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                o.sharedMaterials = mats;
                o.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; o.receiveShadows = false; o.enabled = false;
                sources.Add(r); overlays.Add(o);
            }
            if (sources.Count == 0) return;
            string n = button.name;
            var glow = new Glow
            {
                root = button.transform, source = sources.ToArray(), overlay = overlays.ToArray(),
                lit = n.StartsWith("Button_") || n.StartsWith("Key_") || n.StartsWith("NavKey_"),
            };
            glows.Add(glow); byRoot[button.transform] = glow;
        }

        Glow Under()
        {
            var mouse = Mouse.current;
            if (mouse == null || HoustonPauseMenu.Paused) return null;
            if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) return null;
            if (!Physics.Raycast(cam.ScreenPointToRay(mouse.position.ReadValue()), out var hit, 6f)) return null;
            var b = hit.collider.GetComponentInParent<P1WorldButton>();
            return b && controls && controls.CanOperate(b.transform) && byRoot.TryGetValue(b.transform, out var g) ? g : null;
        }

        void LateUpdate()
        {
            if (mission.State == null) return;
            float dt = Time.unscaledDeltaTime;
            bool outage = mission.State.Outage;
            power = Mathf.MoveTowards(power, outage ? 0.04f : 1f, dt * (outage ? 6f : 1.5f));
            for (int i = 0; i < lamps.Count; i++) lamps[i].intensity = lampIntensity * power * (i % 2 == 1 ? 0.75f : 1f);   // 세로 패널은 정면이라 약하게

            var under = Under();
            var m = Mouse.current;
            if (under != null && m != null && m.leftButton.wasPressedThisFrame) under.flash = 1f;

            float idleNow = idle * power * (0.94f + 0.06f * Mathf.Sin(Time.time * 1.6f));
            foreach (var g in glows)
            {
                float want = g == under ? hover : g.lit ? idleNow : 0f;   // 정전 중에도 올린 버튼은 보이게
                g.level = Mathf.Lerp(g.level, want, 1f - Mathf.Exp(-dt * 14f));
                g.flash = Mathf.MoveTowards(g.flash, 0f, dt * 3.5f);
                float a = Mathf.Max(g.level, pressed * g.flash);
                var c = Tint * Mathf.Lerp(1f, 2.2f, Mathf.InverseLerp(idle, hover, a)); c.a = a;   // 어두운 버튼도 티가 나게
                block.SetColor(ColorId, c);
                for (int i = 0; i < g.overlay.Length; i++)
                {
                    if (!g.overlay[i] || !g.source[i]) continue;
                    bool on = a > 0.01f && g.source[i].enabled;
                    if (g.overlay[i].enabled != on) g.overlay[i].enabled = on;
                    if (!on) continue;
                    g.overlay[i].SetPropertyBlock(block);
                    // 원래 면과 겹쳐 지글거리지 않게 눈 쪽으로 2mm 당긴다
                    Vector3 at = g.source[i].transform.position;
                    g.overlay[i].transform.position = at + (cam.transform.position - at).normalized * 0.002f;
                }
            }
        }

        void OnDestroy()
        {
            foreach (var m in materials.Values) if (m) Destroy(m);
        }
    }
}
