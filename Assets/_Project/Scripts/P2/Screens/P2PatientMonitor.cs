using UnityEngine;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// room2 의료 구역 생체 모니터: P2 자신의 심박. 숫자 없이 감염이 심할수록 빨라지고 색이 변한다 (보이지 않는 체력 바의 간접 단서).
    /// </summary>
    public sealed class P2PatientMonitor : P2ScreenSurface
    {
        public P2InfectionStatus infection;
        P2EcgTrace trace;
        Text state;
        float beatPhase;

        protected override void Awake()
        {
            frameSize = new Vector2Int(160, 120);
            if (!infection) infection = FindFirstObjectByType<P2InfectionStatus>();
            base.Awake();
        }

        protected override void BuildContent()
        {
            AddText("PATIENT  OP-2217", 6, 4, 150, 10, 7, Green);
            trace = new P2EcgTrace(148, 70, new Color32(140, 255, 160, 255));
            AddImage(trace.Texture, 6, 22, 148, 70);
            state = AddText("", 6, 98, 150, 14, 8, Green);
        }

        void Update()
        {
            float lv = infection ? infection.Normalized : 0f;
            float bpm = Mathf.Lerp(72f, 132f, lv);
            var ink = lv > 0.8f ? new Color32(255, 90, 70, 255) : lv > 0.5f ? new Color32(255, 190, 80, 255) : new Color32(140, 255, 160, 255);
            trace?.Step(bpm, 42f, ink);
            // 심박 삑 (R파 지날 때, 모니터 위치에서 작게)
            beatPhase += Time.deltaTime * bpm / 60f;
            if (beatPhase >= 1f) { beatPhase -= 1f; if (target) P2Sfx.PlayAt(P2Sfx.Kind.Beep, target.bounds.center, 0.25f); }
            if (state) { state.text = lv > 0.8f ? "CRITICAL" : lv > 0.5f ? "REST ADVISED" : "STABLE"; state.color = ink; }
        }
    }
}
