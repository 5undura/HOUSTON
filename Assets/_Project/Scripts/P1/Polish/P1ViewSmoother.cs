using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

namespace Houston.P1
{
    /// <summary>P1BasicControls가 카메라 회전을 바꾸면 그 방향으로 부드럽게 따라간다.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class P1ViewSmoother : MonoBehaviour
    {
        public float turnTime = 0.32f;
        Quaternion shown, target; bool init;

        void LateUpdate()
        {
            if (!init) { shown = target = transform.rotation; init = true; return; }
            if (Quaternion.Angle(transform.rotation, shown) > 0.01f)
            {
                // 조종 코드가 이번 프레임에 회전을 바꿨다 → 새 목표
                if (Quaternion.Angle(transform.rotation, target) > 20f) Houston.P2.P2Sfx.Play(Houston.P2.P2Sfx.Kind.Swivel, 0.7f);
                target = transform.rotation;
            }
            shown = Quaternion.Slerp(shown, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4.6f / Mathf.Max(0.05f, turnTime)));
            if (Quaternion.Angle(shown, target) < 0.05f) shown = target;
            transform.rotation = shown;
        }
    }
}
