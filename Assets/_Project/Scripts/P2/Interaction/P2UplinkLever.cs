using UnityEngine;

namespace Houston.P2
{
    /// <summary>업링크 상태 (레버 ↔ 콘솔 작은 화면·상태 화면). 확정안 SEQ08: RETURN 승인 뒤 레버로 귀환 신호 전송.</summary>
    public static class P2Uplink
    {
        public static float OpenUntil = -1f;
        public static bool IsOpen => Time.time < OpenUntil;
        public static float Remaining => Mathf.Max(0f, OpenUntil - Time.time);
    }

    /// <summary>콘솔 날개의 업링크 레버: E → 손잡이를 당겨 내리고 업링크를 openSeconds 동안 연다.</summary>
    public sealed class P2UplinkLever : P2Usable
    {
        public Transform handle;
        public float openSeconds = 10f;
        [Tooltip("당겼을 때 손잡이 X축 회전 (도)")] public float pullAngle = 50f;
        Quaternion rest; float anim;

        // 확정안 SEQ08: 터미널 RETURN RT-2751 승인 전에는 잠겨 있고, 승인 뒤 한 번 당기면 귀환 신호가 간다
        public override string Prompt => CanUse ? "업링크 레버 당기기 — 귀환 신호 전송" : "";
        public override bool CanUse => !P2Uplink.IsOpen && P2Progress.ReturnAuthorized && !P2Progress.ReturnSignalSent;

        void Awake()
        {
            if (!handle) handle = transform.Find("Handle");
            if (handle) rest = handle.localRotation;
        }

        public override void Use(P2Interactor who)
        {
            P2Uplink.OpenUntil = Time.time + openSeconds;
            P2Sfx.PlayAt(P2Sfx.Kind.Lever, transform.position);
            P2Progress.ReturnSignalSent = true; P2Progress.Notify();
            who.Flash("귀환 신호 전송 — 조종사에게 승인 완료를 알려라");
        }

        void Update()
        {
            float target = P2Uplink.IsOpen ? 1f : 0f;
            anim = Mathf.MoveTowards(anim, target, Time.deltaTime * 4f);
            if (handle) handle.localRotation = rest * Quaternion.Euler(pullAngle * anim, 0f, 0f);
        }
    }
}
