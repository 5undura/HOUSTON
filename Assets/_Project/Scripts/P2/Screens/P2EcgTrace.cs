using UnityEngine;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>심박 파형을 텍스처에 그리는 도우미 (상태 화면·환자 모니터 공용).</summary>
    public sealed class P2EcgTrace
    {
        public readonly Texture2D Texture;
        readonly int w, h; readonly Color32[] px; readonly Color32 ink;
        float x, lastY;

        public P2EcgTrace(int width, int height, Color32 color)
        {
            w = width; h = height; ink = color; lastY = h / 2f;
            Texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            px = new Color32[w * h];
            Texture.SetPixels32(px); Texture.Apply();
        }

        public static float Sample(float time, float bpm, float amp)
        {
            if (bpm <= 0f) return 0f;
            float beat = 60f / bpm, p = (time % beat) / beat;
            if (p > 0.22f && p < 0.30f) return -0.1f * amp * Mathf.Sin((p - 0.22f) / 0.08f * Mathf.PI);
            if (p > 0.38f && p < 0.40f) return 0.15f * amp;
            if (p > 0.40f && p < 0.43f) return -1f * amp;
            if (p > 0.43f && p < 0.46f) return 0.45f * amp;
            if (p > 0.62f && p < 0.74f) return -0.18f * amp * Mathf.Sin((p - 0.62f) / 0.12f * Mathf.PI);
            return 0f;
        }

        public void Step(float bpm, float speedPx, Color32? overrideInk = null)
        {
            float nx = x + speedPx * Time.deltaTime;
            var c = overrideInk ?? ink;
            for (int col = (int)x; col < (int)nx; col++)
            {
                int cx = col % w;
                for (int k = 0; k < 5; k++) { int cc = (cx + k) % w; for (int yy = 0; yy < h; yy++) px[yy * w + cc] = default; }
                float y = h / 2f + Sample(Time.time - (nx - col) / speedPx, bpm, h * 0.36f);
                int y0 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(lastY, y)), 0, h - 1), y1 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(lastY, y)), 0, h - 1);
                for (int yy = y0; yy <= y1; yy++) px[(h - 1 - yy) * w + cx] = c;
                lastY = y;
            }
            x = nx % (w * 1000f);
            Texture.SetPixels32(px); Texture.Apply();
        }
    }
}
