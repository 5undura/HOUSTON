using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

namespace Houston.P1
{
    /// <summary>모든 P1WorldButton의 onPressed에 실행 중에만 눌림·소리를 덧붙인다.</summary>
    public sealed class P1PressFeedback : MonoBehaviour
    {
        static readonly FieldInfo EventField = typeof(P1WorldButton).GetField("onPressed", BindingFlags.NonPublic | BindingFlags.Instance);
        bool hooked;

        public void HookAll()
        {
            if (hooked || EventField == null) return;
            hooked = true;
            foreach (var b in FindObjectsByType<P1WorldButton>(FindObjectsInactive.Include))
            {
                var ev = EventField.GetValue(b) as UnityEvent;
                var btn = b;
                ev?.AddListener(() => Press(btn.transform));
            }
        }

        void Press(Transform t)
        {
            Houston.P2.P2Sfx.PlayAt(Houston.P2.P2Sfx.Kind.Press, t.position, 0.8f);
            StartCoroutine(Punch(t));
        }

        static IEnumerator Punch(Transform t)
        {
            var s = t.localScale;
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / 0.14f)
            {
                float k = 1f - 0.12f * Mathf.Sin(a * Mathf.PI);
                t.localScale = s * k; yield return null;
            }
            t.localScale = s;
        }
    }
}
