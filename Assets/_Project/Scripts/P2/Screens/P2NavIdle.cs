using UnityEngine;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// 가운데 CRT 첫 화면(좌표 입력 대기)의 움직이는 부분. 2026-12-20 사용자: 첫 화면이 멈춘 그림이라 부자연스러움.
    /// 왼쪽 탐지 원, 위쪽 흐르는 별, 아래쪽 약한 신호 파형, 대기 시간. 원 안의 점은 바퀴마다 자리가 바뀌는 잡음이라 좌표와 관계없다.
    /// 자리는 UI_P2_Screen_NavInput_01 틀(ArtSource/P2/_tools/build_p2_nav_idle_frame.py)과 맞춰 둔다. 화면이 꺼지면 같이 멈춘다.
    /// </summary>
    public sealed class P2NavIdle : MonoBehaviour
    {
        const int Rad = 112, StarW = 306, StarH = 80, SigW = 430, SigH = 40;
        const float RadarStep = 1f / 12f, StarStep = 1f / 10f, SigStep = 1f / 15f, Turn = 4.5f;
        const int Stars = 64, Blips = 5;

        Texture2D radarTex, starTex, sigTex;
        Color32[] radarPx, starPx, sigPx;
        float[] angle;       // 원 안 픽셀의 각도(0~1), 밖이면 -1
        bool[] ring;
        readonly float[] sx = new float[Stars];
        readonly int[] sy = new int[Stars], depth = new int[Stars];
        readonly int[] bx = new int[Blips], by = new int[Blips];
        readonly float[] bAngle = new float[Blips];
        float sweep, nextRadar, nextStar, nextSig, startTime;
        int sigOffset, shownSecond = -1, shownHalf = -1;
        Text title, status;

        public static P2NavIdle Create(RectTransform root, Font font)
        {
            var go = new GameObject("NavIdle", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(root, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            var idle = go.AddComponent<P2NavIdle>();
            idle.Build(font);
            return idle;
        }

        void Build(Font font)
        {
            startTime = Time.unscaledTime;
            radarTex = NewTexture(Rad, Rad); radarPx = new Color32[Rad * Rad];
            starTex = NewTexture(StarW, StarH); starPx = new Color32[StarW * StarH];
            sigTex = NewTexture(SigW, SigH); sigPx = new Color32[SigW * SigH];

            angle = new float[Rad * Rad]; ring = new bool[Rad * Rad];
            float c = (Rad - 1) * 0.5f;
            for (int y = 0; y < Rad; y++)
                for (int x = 0; x < Rad; x++)
                {
                    float dx = x - c, dy = y - c, d = Mathf.Sqrt(dx * dx + dy * dy);
                    int i = y * Rad + x;
                    angle[i] = d > 55f ? -1f : Mathf.Repeat(Mathf.Atan2(dx, dy) / (Mathf.PI * 2f), 1f);   // 위에서 시작해 시계 방향
                    ring[i] = Mathf.Abs(d - 54.5f) < 0.6f || Mathf.Abs(d - 36f) < 0.5f || Mathf.Abs(d - 18f) < 0.5f;
                }
            for (int i = 0; i < Stars; i++)
            {
                sx[i] = Random.Range(0f, StarW); sy[i] = Random.Range(1, StarH - 2);
                depth[i] = i % 7 == 0 ? 3 : i % 3 == 0 ? 2 : 1;
            }
            sweep = 0.35f;
            for (int i = 0; i < Blips; i++) MoveBlip(i, Random.value);

            AddImage(starTex, 134, 18, StarW, StarH);
            AddImage(radarTex, 10, 18, Rad, Rad);
            AddImage(sigTex, 9, 153, SigW, SigH);
            title = AddText(font, "항로 없음", 134, 50, StarW, 16, P2ScreenSurface.Amber, TextAnchor.MiddleCenter);
            status = AddText(font, "", 12, 137, 300, 14, P2ScreenSurface.Green, TextAnchor.MiddleLeft);
            DrawRadar(); DrawStars(); DrawSignal();
            DrawText();
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now >= nextRadar) { nextRadar = now + RadarStep; StepRadar(); DrawRadar(); }
            if (now >= nextStar) { nextStar = now + StarStep; StepStars(); DrawStars(); }
            if (now >= nextSig) { nextSig = now + SigStep; sigOffset += 3; DrawSignal(); }
            DrawText();
        }

        void OnDestroy()
        {
            if (radarTex) Destroy(radarTex);
            if (starTex) Destroy(starTex);
            if (sigTex) Destroy(sigTex);
        }

        void StepRadar()
        {
            float before = sweep;
            sweep = Mathf.Repeat(sweep + RadarStep / Turn, 1f);
            // 빛줄기가 닿기 직전에 자리를 옮겨서, 한 바퀴마다 다른 곳에 잠깐 떴다 사라진다
            for (int i = 0; i < Blips; i++)
                if (Mathf.Repeat(sweep - bAngle[i], 1f) > 0.9f && Mathf.Repeat(before - bAngle[i], 1f) <= 0.9f) MoveBlip(i, Random.Range(0.01f, 0.09f));
        }

        void MoveBlip(int i, float ahead)
        {
            float a = Mathf.Repeat(sweep + ahead, 1f), d = Random.Range(12f, 48f), c = (Rad - 1) * 0.5f;
            bAngle[i] = a;
            bx[i] = Mathf.RoundToInt(c + Mathf.Sin(a * Mathf.PI * 2f) * d);
            by[i] = Mathf.RoundToInt(c + Mathf.Cos(a * Mathf.PI * 2f) * d);
        }

        void DrawRadar()
        {
            for (int i = 0; i < radarPx.Length; i++)
            {
                float a = angle[i];
                if (a < 0f) { radarPx[i] = default; continue; }
                float behind = Mathf.Repeat(sweep - a, 1f);
                float v = behind < 0.012f ? 0.95f : behind < 0.3f ? Mathf.Floor((1f - behind / 0.3f) * 6f) / 6f * 0.42f : 0f;
                if (ring[i]) v = Mathf.Max(v, 0.36f);
                radarPx[i] = Ink(0.05f + v);
            }
            for (int i = 0; i < Blips; i++)
            {
                float behind = Mathf.Repeat(sweep - bAngle[i], 1f);
                if (behind > 0.6f) continue;
                var ink = Ink(Mathf.Ceil((1f - behind / 0.6f) * 5f) / 5f);
                for (int y = 0; y < 3; y++)
                    for (int x = 0; x < 3; x++) radarPx[(by[i] + y - 1) * Rad + bx[i] + x - 1] = ink;
            }
            radarTex.SetPixels32(radarPx); radarTex.Apply(false);
        }

        void StepStars()
        {
            for (int i = 0; i < Stars; i++)
            {
                sx[i] -= depth[i] * 0.7f;
                if (sx[i] < 0f) { sx[i] += StarW; sy[i] = Random.Range(1, StarH - 2); }
            }
        }

        void DrawStars()
        {
            System.Array.Clear(starPx, 0, starPx.Length);
            for (int i = 0; i < Stars; i++)
            {
                int x = Mathf.Min((int)sx[i], StarW - 1), at = sy[i] * StarW + x;
                var ink = Ink(depth[i] == 3 ? 0.9f : depth[i] == 2 ? 0.55f : 0.32f);
                starPx[at] = ink;
                if (depth[i] == 3 && x + 1 < StarW) { starPx[at + 1] = ink; starPx[at + StarW] = ink; starPx[at + StarW + 1] = ink; }
            }
            starTex.SetPixels32(starPx); starTex.Apply(false);
        }

        static float Noise(int n) { unchecked { n = (n << 13) ^ n; return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 1073741824f - 1f; } }

        // 거의 잡음, 가끔 약한 신호 덩어리가 지나간다
        static float Wave(int n)
        {
            float y = Noise(n / 2) * 2.2f;
            int p = n % 260;
            if (p > 60 && p < 130) y += Mathf.Sin(p * 0.75f) * 13f * Mathf.Sin((p - 60) / 70f * Mathf.PI);
            return y;
        }

        void DrawSignal()
        {
            System.Array.Clear(sigPx, 0, sigPx.Length);
            for (int x = 0; x < SigW; x += 4) sigPx[SigH / 2 * SigW + x] = Ink(0.3f);
            int last = SigH / 2 + Mathf.RoundToInt(Wave(sigOffset));
            var ink = Ink(0.8f);
            for (int x = 0; x < SigW; x++)
            {
                int y = Mathf.Clamp(SigH / 2 + Mathf.RoundToInt(Wave(sigOffset + x)), 0, SigH - 1);
                for (int k = Mathf.Min(last, y); k <= Mathf.Max(last, y); k++) sigPx[k * SigW + x] = ink;
                last = y;
            }
            sigTex.SetPixels32(sigPx); sigTex.Apply(false);
        }

        // 글자는 바뀔 때만 새로 만든다 (1초에 한 번)
        void DrawText()
        {
            float t = Time.unscaledTime - startTime;
            int half = (int)(t / 0.8f) % 4;
            if (half != shownHalf) { shownHalf = half; title.enabled = half != 3; }
            int s = (int)t;
            if (s == shownSecond) return;
            shownSecond = s;
            status.text = "신호 대기  " + (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        static Color32 Ink(float v)
        {
            v = Mathf.Clamp01(v);
            return new Color32((byte)(70f * v), (byte)(245f * v), (byte)(115f * v), 255);
        }

        static Texture2D NewTexture(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "P2_NavIdle" };

        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        void AddImage(Texture tex, float x, float y, float w, float h)
        {
            var img = new GameObject("Image", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            img.gameObject.layer = 5;
            img.transform.SetParent(transform, false);
            img.texture = tex; img.raycastTarget = false;
            Place(img.rectTransform, x, y, w, h);
        }

        Text AddText(Font font, string text, float x, float y, float w, float h, Color color, TextAnchor align)
        {
            var t = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.gameObject.layer = 5;
            t.transform.SetParent(transform, false);
            t.font = font; t.fontSize = 12; t.color = color; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false; t.text = text;
            Place(t.rectTransform, x, y, w, h);
            return t;
        }
    }
}
