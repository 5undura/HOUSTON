using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 수리 패널에서 빠져 있는 전선을 왼쪽 단자에 늘어진 모습으로 그린다.
    /// P1RepairPart는 빠진 선(0번)을 숨기기만 해서, 처음부터 빠져 있는 주황 선과 배선 중에 밀려난 선이 보이지 않았다.
    /// 색·굵기는 원래 전선(Cable_색)을 그대로 따른다. 실행 중에만 붙는다.
    /// </summary>
    [DefaultExecutionOrder(2300)]
    public sealed class P1LooseWire : MonoBehaviour
    {
        sealed class Wire
        {
            public int index;
            public LineRenderer line, tip;
            public Transform start, far, panel;
        }

        // 단자 사이 거리를 1로 본 늘어진 모양 (오른쪽, 아래). 배선 창 안에서 끝난다.
        static readonly Vector2[] Shape =
        {
            new Vector2(0f, 0f), new Vector2(0.06f, -0.01f), new Vector2(0.115f, 0.02f),
            new Vector2(0.15f, 0.07f), new Vector2(0.165f, 0.125f), new Vector2(0.17f, 0.175f),
        };
        const float TipLength = 0.035f;
        static readonly Color TipColor = new Color(0.62f, 0.56f, 0.48f);

        P1Mission mission;
        readonly List<Wire> wires = new List<Wire>();
        Material tipMaterial;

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
            if (!mission || !FindAnyObjectByType<P1BasicControls>() || mission.GetComponent<P1LooseWire>()) return;
            mission.gameObject.AddComponent<P1LooseWire>().mission = mission;
        }

        static T Get<T>(P1RepairPart part, string field) where T : class =>
            typeof(P1RepairPart).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(part) as T;

        void Start()
        {
            var number = typeof(P1RepairPart).GetField("number", BindingFlags.NonPublic | BindingFlags.Instance);
            tipMaterial = new Material(Shader.Find("Sprites/Default")) { name = "P1LooseWireTip" };
            foreach (var part in FindObjectsByType<P1RepairPart>(FindObjectsInactive.Exclude))
            {
                var cable = Get<LineRenderer>(part, "cable");
                var start = Get<Transform>(part, "wireStart");
                var ends = Get<Transform[]>(part, "terminals");
                if (!cable || !start || ends == null || ends.Length == 0 || !ends[0] || number == null) continue;
                int i = (int)number.GetValue(part) - 1;
                if (i < 0 || i >= P1MissionState.WireCount) continue;
                var line = Line("Loose_" + cable.name, cable, Shape.Length);
                var tip = Line("Loose_" + cable.name + "_Tip", cable, 2);
                tip.sharedMaterial = tipMaterial; tip.startColor = tip.endColor = TipColor;
                wires.Add(new Wire { index = i, line = line, tip = tip, start = start, far = ends[0], panel = cable.transform.parent });
            }
        }

        LineRenderer Line(string label, LineRenderer like, int points)
        {
            var g = new GameObject(label);
            g.layer = like.gameObject.layer;
            g.transform.SetParent(transform, false);
            var l = g.AddComponent<LineRenderer>();
            l.sharedMaterial = like.sharedMaterial;
            l.colorGradient = like.colorGradient;
            l.widthCurve = like.widthCurve; l.widthMultiplier = like.widthMultiplier;
            l.alignment = like.alignment; l.textureMode = like.textureMode;
            l.numCapVertices = like.numCapVertices; l.numCornerVertices = like.numCornerVertices;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.useWorldSpace = true; l.positionCount = points; l.enabled = false;
            return l;
        }

        void LateUpdate()
        {
            if (mission.State == null) return;
            foreach (var w in wires)
            {
                bool loose = mission.State.Wire(w.index) == 0;
                w.line.enabled = w.tip.enabled = loose;
                if (!loose) continue;
                Vector3 front = w.panel ? w.panel.forward : Vector3.zero;
                Vector3 across = w.far.position - w.start.position; across.y = 0f;
                float size = across.magnitude;
                Vector3 right = across / Mathf.Max(size, 1e-4f);
                float sway = Mathf.Sin(Time.time * 1.3f + w.index) * 0.008f;   // 빠진 선이라 아주 조금 흔들린다
                Vector3 last = Vector3.zero, dir = Vector3.down;
                for (int i = 0; i < Shape.Length; i++)
                {
                    float u = i / (Shape.Length - 1f);
                    var p = w.start.position + right * ((Shape[i].x + sway * u * u) * size) + Vector3.down * (Shape[i].y * size)
                        + front * (0.035f + 0.03f * Mathf.Sin(Mathf.Min(1f, u * 1.4f) * Mathf.PI * 0.5f));   // P1SmoothCable과 같은 앞뒤 위치
                    if (i > 0) dir = (p - last).normalized;
                    w.line.SetPosition(i, p);
                    last = p;
                }
                w.tip.SetPosition(0, last);
                w.tip.SetPosition(1, last + dir * (TipLength * size));
            }
        }

        void OnDestroy() { if (tipMaterial) Destroy(tipMaterial); }
    }
}
