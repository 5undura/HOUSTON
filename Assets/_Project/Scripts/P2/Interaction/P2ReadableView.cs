using UnityEngine;

namespace Houston.P2
{
    /// <summary>
    /// 종이·도면·매뉴얼·현황판·화이트보드: E → 카메라가 정면으로 다가가 크게 보기.
    /// Paper: 바닥·선반에 눕힌 종이 (면 방향 = transform.up, 글자 위쪽 = -transform.forward. Blender 종이 규칙)
    /// Wall: 벽에 건 판 (면 방향 = transform.forward, 위쪽 = 월드 위)
    /// </summary>
    public sealed class P2ReadableView : P2Focusable
    {
        public enum Facing { Paper, Wall }

        public Facing facing = Facing.Paper;
        [Tooltip("0이면 크기에 맞춰 자동")] public float distance = 0f;
        [Tooltip("월드 기준 보정 (예: 화이트보드는 판 높이로)")] public Vector3 centerOffset;
        public string prompt = "읽기";
        Renderer rend;

        public override string Prompt => prompt;
        public override float FocusFov => 50f;

        void Awake() { rend = GetComponentInChildren<Renderer>(); }

        public override void GetFocusPose(out Vector3 position, out Quaternion rotation)
        {
            if (!rend) rend = GetComponentInChildren<Renderer>();
            var b = rend ? rend.bounds : new Bounds(transform.position, Vector3.one * 0.3f);
            Vector3 normal, up;
            if (facing == Facing.Paper) { normal = transform.up; up = -transform.forward; }
            else { normal = transform.forward; up = Vector3.up; }
            float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
            float d = distance > 0f ? distance : size * 0.5f / Mathf.Tan(FocusFov * 0.5f * Mathf.Deg2Rad) * 0.95f;
            position = b.center + centerOffset + normal * d;
            rotation = Quaternion.LookRotation(-normal, up);
        }
    }
}
