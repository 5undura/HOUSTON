using UnityEngine;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// 서쪽 벽 CRT: P2(OP-2217) 자신의 심박 파형과 임무 경과 시간.
    /// 2026-12-19 사용자 결정: 조종사 대신 P2 생체 신호. 숫자 없이 감염이 심할수록 빨라지고 색이 변한다 (의무실 환자 모니터와 같은 값).
    /// P2가 쓰러지면(엔딩 03) 일자 파형, 조종사를 잃으면(엔딩 02) LINK 칸에 PILOT LOST.
    /// </summary>
    public sealed class P2VitalScreen : P2ScreenSurface
    {
        [Tooltip("UI_P2_Screen_Vital_01")] public Texture frame;
        [Tooltip("감염 0일 때 분당 심박 (감염 100이면 132)")] public float bpm = 72f;
        public P2InfectionStatus infection;
        float phase, lv;
        bool pilotLost;

        const int W = 308, H = 64;   // 2026-12-20 사용자: 심전도는 작게, 감염도는 숫자로
        Texture2D wave;
        Color32[] px;
        float x, lastY = H / 2f;
        float startTime;
        Text elapsed, link, power, nav, comm, infNum;
        bool flat;

        protected override void Awake()
        {
            if (!infection) infection = FindAnyObjectByType<P2InfectionStatus>();
            base.Awake();
        }

        protected override void BuildContent()
        {
            if (frame) AddBackground(frame);
            wave = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            px = new Color32[W * H];
            wave.SetPixels32(px); wave.Apply();
            var img = AddImage(wave, 6, 61, W, H);
            img.color = Color.white;
            var panel = AddImage(Texture2D.whiteTexture, 6, 128, W, 58); panel.color = new Color(0.01f, 0.05f, 0.025f);
            AddText("INFECTION", 12, 132, 120, 14, 9, Dim);
            infNum = AddText("0%", 12, 144, 296, 40, 30, Green);
            infNum.fontSize = 36;   // 픽셀 폰트 배수(12)로 크게
            infNum.verticalOverflow = VerticalWrapMode.Overflow;
            elapsed = AddText("", 10, 192, 146, 14, 9, Amber);
            link = AddText("SIGNAL WEAK", 174, 192, 136, 14, 8, Green);
            power = AddText("--", 10, 36, 90, 10, 7, Green);
            nav = AddText("--", 113, 36, 90, 10, 7, Green);
            comm = AddText("--", 216, 36, 90, 10, 7, Green);
            startTime = Time.time;
        }

        public void SetFlatline(bool on) { flat = on; link.text = on ? "NO SIGNAL" : "SIGNAL WEAK"; link.color = on ? Red : Green; }
        public void SetPilotLost() { pilotLost = true; link.text = "PILOT LOST"; link.color = Red; }
        bool shipOverride;
        public void SetShipSystems(string p, string n, string c) { shipOverride = true; power.text = p; nav.text = n; comm.text = c; }

        // 관제실이 아는 만큼만 (터미널 조회·항로 계산 기준). 2026-12-20 플레이테스트: 끝까지 "--"였음
        void UpdateShip()
        {
            bool fixedPower = P2Progress.PowerGuided && (P2Progress.Surveys != 0 || P2Progress.FuelFaultSeen);
            Set(power, fixedPower || !P2Progress.PowerFault ? "OK" : P2Progress.PowerGuided ? "AUX" : "FAIL",
                fixedPower || !P2Progress.PowerFault ? Green : P2Progress.PowerGuided ? Amber : Red);
            Set(nav, P2Progress.ReturnAuthorized ? "RETURN" : P2Progress.EmergencyRoute ? "E-07" : P2Progress.FuelFaultSeen ? "FUEL LOW" : P2Progress.RouteSet ? "ROUTE OK" : "OFFLINE",
                P2Progress.ReturnAuthorized || (P2Progress.RouteSet && !P2Progress.FuelFaultSeen) ? Green : P2Progress.FuelFaultSeen && !P2Progress.EmergencyRoute ? Red : Amber);
            Set(comm, pilotLost || P2Progress.PilotLost ? "LOST" : P2Progress.ReturnAuthorized ? "UPLINK" : "WEAK",
                pilotLost || P2Progress.PilotLost ? Red : P2Progress.ReturnAuthorized ? Green : Amber);
        }
        static void Set(Text t, string v, Color c) { if (t.text != v) t.text = v; t.color = c; }

        float Sample(float p)                       // p: 0..1 한 박동
        {
            if (flat) return 0f;
            // P파 · QRS · T파 (파형 텍스처 UI_P2_Wave_Normal_01과 같은 모양)
            if (p > 0.22f && p < 0.30f) return -2.4f * Mathf.Sin((p - 0.22f) / 0.08f * Mathf.PI);
            if (p > 0.38f && p < 0.40f) return 3.5f;
            if (p > 0.40f && p < 0.43f) return -22f;
            if (p > 0.43f && p < 0.46f) return 10f;
            if (p > 0.62f && p < 0.74f) return -4f * Mathf.Sin((p - 0.62f) / 0.12f * Mathf.PI);
            return 0f;
        }

        void Update()
        {
            if (!wave) return;
            float speed = 60f;                      // px/s
            float nx = x + speed * Time.deltaTime;
            if (!infection && Time.frameCount % 30 == 0) infection = FindAnyObjectByType<P2InfectionStatus>();   // 플레이어가 화면보다 늦게 켜짐
            lv = infection ? infection.Normalized : 0f;
            float rate = Mathf.Lerp(bpm, bpm * 132f / 72f, lv) / 60f;     // 박동/초
            var ink = flat ? new Color32(235, 70, 55, 255) : lv > 0.8f ? new Color32(255, 90, 70, 255) : lv > 0.5f ? new Color32(255, 190, 80, 255) : new Color32(140, 255, 160, 255);
            for (int col = (int)x; col < (int)nx; col++)
            {
                int cx = col % W;
                for (int k = 0; k < 6; k++) ClearColumn((cx + k) % W);   // 쓸고 지나가는 빈칸
                phase = (phase + rate / speed) % 1f;    // 한 칸 = 1/speed 초. 심박이 바뀌어도 파형이 튀지 않게 누적
                float y = H / 2f + Sample(phase);
                int y0 = Mathf.RoundToInt(Mathf.Min(lastY, y)), y1 = Mathf.RoundToInt(Mathf.Max(lastY, y));
                for (int yy = Mathf.Clamp(y0, 0, H - 1); yy <= Mathf.Clamp(y1, 0, H - 1); yy++)
                    px[(H - 1 - yy) * W + cx] = ink;
                lastY = y;
            }
            x = nx % (W * 1000f);
            wave.SetPixels32(px); wave.Apply();

            if (!flat && !pilotLost) { link.text = P2Uplink.IsOpen ? "UPLINK OPEN " + Mathf.CeilToInt(P2Uplink.Remaining) : "SIGNAL WEAK"; link.color = P2Uplink.IsOpen ? Amber : Green; }
            if (!shipOverride) UpdateShip();
            int pct = Mathf.RoundToInt(lv * 100f);
            infNum.text = flat ? "--" : pct + "%";
            infNum.color = flat ? (Color)Red : lv > 0.8f ? (Color)Red : lv > 0.5f ? (Color)Amber : (Color)Green;
            int s = (int)(Time.time - startTime);
            elapsed.text = $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}";
        }

        void ClearColumn(int cx)
        {
            for (int yy = 0; yy < H; yy++) px[yy * W + cx] = new Color32(0, 0, 0, 0);
        }
    }
}
