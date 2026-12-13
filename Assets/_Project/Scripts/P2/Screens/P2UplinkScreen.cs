using UnityEngine;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>콘솔 가운데 작은 화면: 업링크 상태 (레버로 연다).</summary>
    public sealed class P2UplinkScreen : P2ScreenSurface
    {
        [Tooltip("UI_P2_Screen_Uplink_01")] public Texture frame;
        Text key, seq, objective;

        protected override void Awake()
        {
            frameSize = new Vector2Int(240, 80);
            base.Awake();
        }

        protected override void BuildContent()
        {
            if (frame) AddBackground(frame);
            key = AddText("", 6, 26, 72, 48, 9, Green, TextAnchor.MiddleCenter);
            seq = AddText("07", 87, 26, 40, 48, 12, Green, TextAnchor.MiddleCenter);   // 마지막 동기화 단계 (플레이 테스트: "--"라 언제 쓰는지 몰랐음)
            objective = AddText("", 137, 26, 98, 48, 7, Green);
        }

        void Update()
        {
            bool open = P2Uplink.IsOpen;
            key.text = open ? "OPEN\n" + Mathf.CeilToInt(P2Uplink.Remaining).ToString("00") + "s" : "CLOSED";   // 남은 초 (키 번호로 오해했음)
            key.color = open ? Amber : Green;
            objective.text = open ? "UPLINK OPEN.\nSYNC WITH PILOT NOW." : "FINAL SYNC ONLY.\nPULL ON PILOT'S\nCOUNT.";
        }
    }
}
