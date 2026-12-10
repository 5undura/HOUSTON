using UnityEngine;

namespace Houston.P2
{
    /// <summary>업링크 상태 (레버 ↔ 콘솔 작은 화면·상태 화면). SEQ07 "P1·P2 동시 조작" 자리.</summary>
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

        public override string Prompt => P2Uplink.IsOpen ? "" : "업링크 레버 당기기";
        public override bool CanUse => !P2Uplink.IsOpen;

        void Awake()
        {
            if (!handle) handle = transform.Find("Handle");
            if (handle) rest = handle.localRotation;
        }

        public override void Use(P2Interactor who)
        {
            P2Uplink.OpenUntil = Time.time + openSeconds;
            P2Sfx.PlayAt(P2Sfx.Kind.Lever, transform.position);
            who.Flash("업링크 개방 — " + openSeconds.ToString("0") + "초");
        }

        void Update()
        {
            float target = P2Uplink.IsOpen ? 1f : 0f;
            anim = Mathf.MoveTowards(anim, target, Time.deltaTime * 4f);
            if (handle) handle.localRotation = rest * Quaternion.Euler(pullAngle * anim, 0f, 0f);
        }
    }
}
