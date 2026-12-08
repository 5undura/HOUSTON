using UnityEngine;

namespace Houston.P1
{
    /// <summary>시스템 PC 노브(SEQ04). 클릭할 때마다 30° 시계 방향, 실제 각도는 P1MissionState가 가진다.</summary>
    public sealed class P1SystemKnobView : MonoBehaviour
    {
        public P1Mission mission;
        public Transform knob;
        public Vector3 localAxis = Vector3.up;
        Quaternion rest;
        float shown;

        void Awake() { if (knob) rest = knob.localRotation; }

        void Update()
        {
            if (!mission || mission.State == null || !knob) return;
            float target = mission.State.SystemKnobAngle;
            // 330 → 0 으로 넘어갈 때 거꾸로 돌지 않게
            if (target < shown - 180f) shown -= 360f;
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 360f);
            knob.localRotation = rest * Quaternion.AngleAxis(shown, localAxis);
        }
    }
}
