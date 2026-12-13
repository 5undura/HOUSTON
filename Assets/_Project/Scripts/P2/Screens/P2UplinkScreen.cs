using UnityEngine;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>콘솔 가운데 작은 화면: 업링크 상태 (레버로 연다).</summary>
    public sealed class P2UplinkScreen : P2ScreenSurface
    {
        [Tooltip("UI_P2_Screen_Uplink_01")] public Texture frame;
        Text key, seq, objective, pilot;
        static readonly Color Red = new Color(1f, 0.35f, 0.3f);

        protected override void Awake()
        {
            frameSize = new Vector2Int(240, 80);
            base.Awake();
        }

        protected override void BuildContent()
        {
            if (frame) AddBackground(frame);
            key = AddText("", 6, 26, 72, 48, 9, Green, TextAnchor.MiddleCenter);
            seq = AddText("08", 87, 26, 40, 48, 12, Green, TextAnchor.MiddleCenter);   // 마지막 동기화 단계 (플레이 테스트: "--"라 언제 쓰는지 몰랐음)
            objective = AddText("", 137, 26, 98, 48, 7, Green);
            pilot = AddText("", 40, 1, 160, 11, 7, Green, TextAnchor.MiddleCenter);   // 위 제목줄 가운데: 조종사 맥박 (분위기용, PILOT LOST면 일자)
        }

        void Update()
        {
            if (P2Progress.PilotLost)
            {
                pilot.text = "PILOT  ----------------  NO SIGNAL"; pilot.color = Red;
                key.text = "LOST"; key.color = Red; objective.text = "PILOT SIGNAL LOST."; objective.color = Red;
                return;
            }
            // 1.1초마다 한 번 뛰는 맥박이 왼쪽에서 오른쪽으로 지나감
            const int W = 16; int beat = (int)(Time.time * 14f) % 18;
            var c = new char[W]; for (int i = 0; i < W; i++) c[i] = '-';
            if (beat < W) c[beat] = '^'; if (beat - 1 >= 0 && beat - 1 < W) c[beat - 1] = '/';
            pilot.text = "PILOT  " + new string(c) + "  72";
            bool open = P2Uplink.IsOpen;
            // 확정안 SEQ08: 잠김 → 터미널 RETURN 승인 → 레버 → 전송 완료
            bool sent = P2Progress.ReturnSignalSent, ok = P2Progress.ReturnAuthorized;
            key.text = open ? "OPEN\n" + Mathf.CeilToInt(P2Uplink.Remaining).ToString("00") + "s" : sent ? "SENT" : ok ? "READY" : "LOCKED";   // 남은 초 (키 번호로 오해했음)
            key.color = open || (ok && !sent) ? Amber : Green;
            // 전송 뒤에는 관제사 생체 경고를 번갈아 띄워 캡슐로 유도 (HUD 문장 안내 대신 화면 안에서)
            objective.text = sent ? ((int)(Time.time / 4f) % 2 == 0 ? "RETURN SIGNAL SENT.\nTELL PILOT:\nRETURN APPROVED." : "WARNING:\nOPERATOR VITALS LOW\n> MEDPOD")
                           : ok ? "RETURN AUTHORIZED.\nPULL LEVER TO\nSEND SIGNAL."
                           : "LOCKED.\nNEEDS TERMINAL\nRETURN + CODE.";
        }
    }
}
