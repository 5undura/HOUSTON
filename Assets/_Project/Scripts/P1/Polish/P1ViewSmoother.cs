using UnityEngine;

namespace Houston.P1
{
    public sealed class P1ViewSmoother : MonoBehaviour
    {
        public float turnTime = .32f;

        // Only the transition into a station is eased. Free look follows the mouse directly.
        public bool TurnTo(Quaternion target)
        {
            float t = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4.6f / Mathf.Max(.05f, turnTime));
            transform.rotation = Quaternion.Slerp(transform.rotation, target, t);
            if (Quaternion.Angle(transform.rotation, target) > .1f) return false;
            transform.rotation = target;
            return true;
        }
    }
}