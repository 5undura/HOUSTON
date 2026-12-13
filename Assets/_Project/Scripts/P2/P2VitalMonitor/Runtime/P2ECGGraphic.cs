using UnityEngine;
using UnityEngine.UI;

// Runtime-generated, always-scrolling ECG. No GIF, texture animation or LineRenderer needed.
// Peaks are anchored to the SAME timestamp that drives the beep audio.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class P2ECGGraphic : MaskableGraphic
{
    [SerializeField] private P2VitalsState state;
    [SerializeField, Range(120, 640)] private int segments = 480;
    [SerializeField, Range(2f, 12f)] private float visibleSeconds = 5.5f;
    [SerializeField, Range(1f, 6f)] private float strokeWidth = 2.4f;
    [SerializeField] private Color traceColor = new Color(0.45f, 1f, 0.67f, 0.96f);
    [SerializeField] private Color gridColor = new Color(0.19f, 0.5f, 0.34f, 0.13f);

    public void Bind(P2VitalsState source) { state = source; SetVerticesDirty(); }

    private void LateUpdate()
    {
        if (state != null && isActiveAndEnabled) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= 1f || r.height <= 1f) return;

        float gridStep = Mathf.Max(24f, r.width / 30f);
        for (float x = r.xMin; x <= r.xMax; x += gridStep)
            AddLine(vh, new Vector2(x, r.yMin), new Vector2(x, r.yMax), 0.8f, gridColor);
        for (float y = r.yMin; y <= r.yMax; y += gridStep)
            AddLine(vh, new Vector2(r.xMin, y), new Vector2(r.xMax, y), 0.8f, gridColor);

        float centerY = r.center.y - r.height * 0.09f;
        float heightScale = r.height * 0.35f;
        float timeNow = state != null ? state.ClockSeconds : 0f;
        float infection01 = state != null ? state.Infection01 : 0f;
        float lastX = r.xMin;
        float lastY = centerY;

        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float x = Mathf.Lerp(r.xMin, r.xMax, u);
            float sampleTime = timeNow - visibleSeconds * (1f - u);
            float wave = EvaluateECG(sampleTime, infection01);
            // Tension-specific tremor; keeps ECG periodic and synchronized with the beats.
            wave += Mathf.Sin(sampleTime * 53f) * (0.001f + infection01 * 0.014f);
            float y = Mathf.Clamp(centerY + wave * heightScale, r.yMin + 2f, r.yMax - 2f);
            if (i > 0)
            {
                // Soft low-alpha edge underneath sharp main trace.
                AddLine(vh, new Vector2(lastX, lastY), new Vector2(x, y), strokeWidth * 3.4f,
                    new Color(traceColor.r, traceColor.g, traceColor.b, 0.12f));
                AddLine(vh, new Vector2(lastX, lastY), new Vector2(x, y), strokeWidth, traceColor);
            }
            lastX = x;
            lastY = y;
        }
    }

    private float EvaluateECG(float sampleTime, float infection01)
    {
        if (state == null) return 0f;
        float value = 0f;
        var beats = state.BeatTimes;
        for (int i = beats.Count - 1; i >= 0; --i)
        {
            float t = sampleTime - beats[i];
            if (t > 0.48f) break;
            if (t < -0.30f) continue;
            value += BeatShape(t, infection01);
        }
        // Predict the P and Q that PRECEDE the next R peak, so they do not
        // pop into existence retroactively once the heartbeat event fires.
        float untilNextR = sampleTime - state.NextBeatTime;
        if (untilNextR >= -0.30f && untilNextR < 0f)
            value += BeatShape(untilNextR, infection01);
        return value;
    }

    private static float BeatShape(float t, float infection01)
    {
        float amplitude = Mathf.Lerp(1f, 1.28f, infection01);
        return 0.10f * Pulse(t, -0.17f, 0.065f)   // P
             - 0.17f * Pulse(t, -0.036f, 0.027f)  // Q
             + amplitude * Pulse(t, 0f, 0.018f)   // R
             - 0.32f * Pulse(t, 0.040f, 0.030f)  // S
             + 0.23f * Pulse(t, 0.245f, 0.12f);  // T
    }

    private static float Pulse(float x, float center, float halfWidth)
    {
        float v = 1f - Mathf.Abs(x - center) / halfWidth;
        return Mathf.Max(0f, v);
    }

    private static void AddLine(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color c)
    {
        Vector2 delta = b - a;
        if (delta.sqrMagnitude < 0.0001f) return;
        Vector2 n = new Vector2(-delta.y, delta.x).normalized * thickness * 0.5f;
        int idx = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;
        v.color = c;
        v.position = a - n; vh.AddVert(v);
        v.position = a + n; vh.AddVert(v);
        v.position = b + n; vh.AddVert(v);
        v.position = b - n; vh.AddVert(v);
        vh.AddTriangle(idx, idx + 1, idx + 2);
        vh.AddTriangle(idx, idx + 2, idx + 3);
    }
}
