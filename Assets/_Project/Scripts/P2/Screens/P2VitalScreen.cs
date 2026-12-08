using UnityEngine;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// 서쪽 벽 CRT: 조종사 심박 파형이 실제로 흐르고, 임무 경과 시간이 올라간다.
    /// P2 자신의 체력은 표시하지 않는다 (노션: 보이지 않는 체력 바). 엔딩 02에서 SetFlatline(true).
    /// </summary>
    public sealed class P2VitalScreen : P2ScreenSurface
    {
        [Tooltip("UI_P2_Screen_Vital_01")] public Texture frame;
        [Tooltip("분당 심박")] public float bpm = 72f;

        const int W = 308, H = 110;
        Texture2D wave;
        Color32[] px;
        float x, lastY = H / 2f;
        float startTime;
        Text elapsed, link, power, nav, comm;
        bool flat;

        protected override void BuildContent()
        {
            if (frame) AddBackground(frame);
            wave = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            px = new Color32[W * H];
            wave.SetPixels32(px); wave.Apply();
            var img = AddImage(wave, 6, 61, W, H);
            img.color = Color.white;
            elapsed = AddText("", 10, 192, 146, 14, 9, Amber);
            link = AddText("SIGNAL WEAK", 174, 192, 136, 14, 8, Green);
            power = AddText("--", 10, 36, 90, 10, 7, Green);
            nav = AddText("--", 113, 36, 90, 10, 7, Green);
            comm = AddText("--", 216, 36, 90, 10, 7, Green);
            startTime = Time.time;
        }

        public void SetFlatline(bool on) { flat = on; link.text = on ? "NO SIGNAL" : "SIGNAL WEAK"; link.color = on ? Red : Green; }
        public void SetShipSystems(string p, string n, string c) { power.text = p; nav.text = n; comm.text = c; }

        float Sample(float t)
        {
            if (flat) return 0f;
            float beat = 60f / Mathf.Max(30f, bpm);
            float p = (t % beat) / beat;            // 0..1 한 박동
            // P파 · QRS · T파 (파형 텍스처 UI_P2_Wave_Normal_01과 같은 모양)
            if (p > 0.22f && p < 0.30f) return -4f * Mathf.Sin((p - 0.22f) / 0.08f * Mathf.PI);
            if (p > 0.38f && p < 0.40f) return 6f;
            if (p > 0.40f && p < 0.43f) return -38f;
            if (p > 0.43f && p < 0.46f) return 18f;
            if (p > 0.62f && p < 0.74f) return -7f * Mathf.Sin((p - 0.62f) / 0.12f * Mathf.PI);
            return 0f;
        }

        void Update()
        {
            if (!wave) return;
            float speed = 60f;                      // px/s
            float nx = x + speed * Time.deltaTime;
            for (int col = (int)x; col < (int)nx; col++)
            {
                int cx = col % W;
                for (int k = 0; k < 6; k++) ClearColumn((cx + k) % W);   // 쓸고 지나가는 빈칸
                float y = H / 2f + Sample(Time.time - (nx - col) / speed);
                int y0 = Mathf.RoundToInt(Mathf.Min(lastY, y)), y1 = Mathf.RoundToInt(Mathf.Max(lastY, y));
                for (int yy = Mathf.Clamp(y0, 0, H - 1); yy <= Mathf.Clamp(y1, 0, H - 1); yy++)
                    px[(H - 1 - yy) * W + cx] = flat ? new Color32(235, 70, 55, 255) : new Color32(140, 255, 160, 255);
                lastY = y;
            }
            x = nx % (W * 1000f);
            wave.SetPixels32(px); wave.Apply();

            if (!flat) { link.text = P2Uplink.IsOpen ? "UPLINK OPEN " + Mathf.CeilToInt(P2Uplink.Remaining) : "SIGNAL WEAK"; link.color = P2Uplink.IsOpen ? Amber : Green; }
            int s = (int)(Time.time - startTime);
            elapsed.text = $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}";
        }

        void ClearColumn(int cx)
        {
            for (int yy = 0; yy < H; yy++) px[yy * W + cx] = new Color32(0, 0, 0, 0);
        }
    }
}
